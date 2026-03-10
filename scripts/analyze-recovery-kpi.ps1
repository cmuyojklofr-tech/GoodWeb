param(
    [string]$InputPath = "",
    [string]$JsonReportPath = "",
    [string]$MarkdownReportPath = ""
)

$ErrorActionPreference = "Stop"

function Get-DefaultInputPath {
    return (Join-Path $env:LOCALAPPDATA "GoodWeb\logs\events.jsonl")
}

function Parse-ResourceMessage {
    param([string]$Message)
    if ([string]::IsNullOrWhiteSpace($Message)) { return $null }
    $match = [regex]::Match($Message, "WS\s+(?<ws>\d+)MB\s+/ CPU\s+(?<cpu>\d+(\.\d+)?)%")
    if (-not $match.Success) { return $null }
    return [pscustomobject]@{
        WorkingSetMb = [double]$match.Groups["ws"].Value
        CpuPercent = [double]$match.Groups["cpu"].Value
    }
}

function Get-PercentileValue {
    param([double[]]$Values, [double]$Percentile)
    if ($null -eq $Values -or $Values.Count -eq 0) { return 0.0 }
    $sorted = $Values | Sort-Object
    $index = [int][Math]::Ceiling(($Percentile / 100.0) * $sorted.Count) - 1
    if ($index -lt 0) { $index = 0 }
    if ($index -ge $sorted.Count) { $index = $sorted.Count - 1 }
    return [double]$sorted[$index]
}

if ([string]::IsNullOrWhiteSpace($InputPath)) { $InputPath = Get-DefaultInputPath }
if ([string]::IsNullOrWhiteSpace($JsonReportPath)) { $JsonReportPath = ".\artifacts\reports\recovery-kpi-report.json" }
if ([string]::IsNullOrWhiteSpace($MarkdownReportPath)) { $MarkdownReportPath = ".\docs\recovery-kpi-report.md" }

$root = Resolve-Path (Join-Path $PSScriptRoot "..")
Push-Location $root
try {
    if (-not (Test-Path $InputPath)) {
        throw "Input events file not found: $InputPath"
    }

    $jsonDir = Split-Path -Parent $JsonReportPath
    $mdDir = Split-Path -Parent $MarkdownReportPath
    if (-not [string]::IsNullOrWhiteSpace($jsonDir)) { New-Item -ItemType Directory -Path $jsonDir -Force | Out-Null }
    if (-not [string]::IsNullOrWhiteSpace($mdDir)) { New-Item -ItemType Directory -Path $mdDir -Force | Out-Null }

    $events = New-Object System.Collections.Generic.List[object]
    $resourceSamples = New-Object System.Collections.Generic.List[object]
    $siteEnvironmentMap = @{}
    $parseErrorCount = 0

    foreach ($line in [System.IO.File]::ReadLines((Resolve-Path $InputPath))) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }

        try {
            $evt = $line | ConvertFrom-Json
        }
        catch {
            $parseErrorCount++
            continue
        }

        $ts = $null
        try { $ts = [DateTimeOffset]::Parse([string]$evt.timestamp).ToUniversalTime() }
        catch { continue }

        $siteId = [string]$evt.siteId
        $environmentKey = [string]$evt.environmentKey
        if (-not [string]::IsNullOrWhiteSpace($siteId) -and -not [string]::IsNullOrWhiteSpace($environmentKey)) {
            $siteEnvironmentMap[$siteId] = $environmentKey
        }

        $eventType = [string]$evt.eventType
        $events.Add([pscustomobject]@{
            TimestampUtc = $ts
            EventType = $eventType
            SiteId = $siteId
            WorkspaceId = [string]$evt.workspaceId
            OperationId = [string]$evt.operationId
            TransitionPhase = [string]$evt.transitionPhase
            ActionTaken = [string]$evt.actionTaken
            ErrorKind = [string]$evt.errorKind
            ExceptionKind = [string]$evt.exceptionKind
            EnvironmentKey = [string]$evt.environmentKey
            Attribution = [string]$evt.attribution
            Message = [string]$evt.message
            Pid = if ($null -eq $evt.pid) { $null } else { [int]$evt.pid }
        }) | Out-Null

        if ($eventType -eq "ResourceSample") {
            $parsed = Parse-ResourceMessage -Message ([string]$evt.message)
            if ($null -eq $parsed) { continue }
            $resourceSamples.Add([pscustomobject]@{
                TimestampUtc = $ts
                SiteId = $siteId
                Pid = if ($null -eq $evt.pid) { $null } else { [int]$evt.pid }
                Attribution = [string]$evt.attribution
                RawEnvironmentKey = [string]$evt.environmentKey
                WorkingSetMb = $parsed.WorkingSetMb
                CpuPercent = $parsed.CpuPercent
            }) | Out-Null
        }
    }

    foreach ($sample in $resourceSamples) {
        $resolved = $null
        if (-not [string]::IsNullOrWhiteSpace($sample.RawEnvironmentKey)) {
            $resolved = $sample.RawEnvironmentKey
        }
        elseif (-not [string]::IsNullOrWhiteSpace($sample.SiteId) -and $siteEnvironmentMap.ContainsKey($sample.SiteId)) {
            $resolved = [string]$siteEnvironmentMap[$sample.SiteId]
        }
        elseif ([string]$sample.Attribution -like "shared*") {
            $resolved = "shared"
        }
        elseif ([string]$sample.Attribution -eq "per-site" -and -not [string]::IsNullOrWhiteSpace($sample.SiteId)) {
            $resolved = "site:$($sample.SiteId)"
        }
        else {
            $resolved = "unknown"
        }

        $sample | Add-Member -NotePropertyName ResolvedEnvironmentKey -NotePropertyValue $resolved
    }

    $eventArray = $events.ToArray()
    $resourceArray = $resourceSamples.ToArray()

    $intentOps = @($eventArray | Where-Object {
        -not [string]::IsNullOrWhiteSpace($_.OperationId) -and $_.TransitionPhase -eq "intent"
    })
    $commitOps = @($eventArray | Where-Object {
        -not [string]::IsNullOrWhiteSpace($_.OperationId) -and $_.TransitionPhase -eq "committed"
    })
    $suppressedOps = @($eventArray | Where-Object {
        -not [string]::IsNullOrWhiteSpace($_.OperationId) -and $_.TransitionPhase -eq "suppressed"
    })

    $operationGroups = @($eventArray | Where-Object { -not [string]::IsNullOrWhiteSpace($_.OperationId) } | Group-Object OperationId)
    $mttrValues = New-Object System.Collections.Generic.List[double]
    $completedOperationCount = 0
    foreach ($group in $operationGroups) {
        $intentEvent = @($group.Group | Where-Object { $_.TransitionPhase -eq "intent" } | Sort-Object TimestampUtc | Select-Object -First 1)
        $commitEvent = @($group.Group | Where-Object { $_.TransitionPhase -eq "committed" } | Sort-Object TimestampUtc | Select-Object -First 1)
        if ($intentEvent.Count -eq 1 -and $commitEvent.Count -eq 1) {
            $delta = ($commitEvent[0].TimestampUtc - $intentEvent[0].TimestampUtc).TotalSeconds
            if ($delta -ge 0) {
                $mttrValues.Add([double]$delta) | Out-Null
                $completedOperationCount++
            }
        }
    }

    $intentOperationCount = (@($intentOps | Select-Object -ExpandProperty OperationId -Unique)).Count
    $successRate = if ($intentOperationCount -gt 0) { [Math]::Round(($completedOperationCount * 100.0) / $intentOperationCount, 2) } else { 0.0 }
    $suppressionRate = if ($intentOperationCount -gt 0) {
        $suppressedOpCount = (@($suppressedOps | Select-Object -ExpandProperty OperationId -Unique)).Count
        [Math]::Round(($suppressedOpCount * 100.0) / $intentOperationCount, 2)
    } else { 0.0 }

    $mttrArray = $mttrValues.ToArray()
    $mttrAvg = if ($mttrArray.Count -gt 0) { [Math]::Round((($mttrArray | Measure-Object -Average).Average), 3) } else { 0.0 }
    $mttrMax = if ($mttrArray.Count -gt 0) { [Math]::Round((($mttrArray | Measure-Object -Maximum).Maximum), 3) } else { 0.0 }
    $mttrP95 = if ($mttrArray.Count -gt 0) { [Math]::Round((Get-PercentileValue -Values $mttrArray -Percentile 95), 3) } else { 0.0 }

    $processEvents = @($eventArray | Where-Object { $_.EventType -eq "ProcessEvent" })
    $sitesWithProcessFailure = @($processEvents | Where-Object { -not [string]::IsNullOrWhiteSpace($_.SiteId) } | Select-Object -ExpandProperty SiteId -Unique)
    $flappingSites = New-Object System.Collections.Generic.HashSet[string]
    foreach ($siteId in $sitesWithProcessFailure) {
        $siteEvents = @($processEvents | Where-Object { $_.SiteId -eq $siteId } | Sort-Object TimestampUtc)
        for ($i = 0; $i -lt $siteEvents.Count; $i++) {
            $start = $siteEvents[$i].TimestampUtc
            $countInWindow = 1
            for ($j = $i + 1; $j -lt $siteEvents.Count; $j++) {
                $diff = ($siteEvents[$j].TimestampUtc - $start).TotalSeconds
                if ($diff -gt 120) { break }
                $countInWindow++
            }
            if ($countInWindow -ge 3) {
                $flappingSites.Add($siteId) | Out-Null
                break
            }
        }
    }
    $flappingRate = if ($sitesWithProcessFailure.Count -gt 0) {
        [Math]::Round(($flappingSites.Count * 100.0) / $sitesWithProcessFailure.Count, 2)
    } else { 0.0 }

    $environmentJitter = @($resourceArray |
        Group-Object ResolvedEnvironmentKey |
        ForEach-Object {
            $samples = @($_.Group | Sort-Object TimestampUtc)
            $deltas = New-Object System.Collections.Generic.List[double]
            for ($i = 1; $i -lt $samples.Count; $i++) {
                $delta = [Math]::Abs([double]$samples[$i].WorkingSetMb - [double]$samples[$i - 1].WorkingSetMb)
                $deltas.Add($delta) | Out-Null
            }
            $wsAvg = if ($samples.Count -gt 0) { (($samples | Measure-Object WorkingSetMb -Average).Average) } else { 0.0 }
            $meanAbsDelta = if ($deltas.Count -gt 0) { (($deltas.ToArray() | Measure-Object -Average).Average) } else { 0.0 }
            $jitterIndex = if ($wsAvg -gt 0) { [Math]::Round(($meanAbsDelta / $wsAvg), 4) } else { 0.0 }

            [pscustomobject]@{
                EnvironmentKey = $_.Name
                SampleCount = $samples.Count
                WorkingSetAvgMb = [Math]::Round([double]$wsAvg, 2)
                MeanAbsDeltaMb = [Math]::Round([double]$meanAbsDelta, 2)
                JitterIndex = $jitterIndex
            }
        } |
        Sort-Object JitterIndex -Descending)

    $overallJitterIndex = if ($environmentJitter.Count -gt 0) {
        [Math]::Round((($environmentJitter | Measure-Object JitterIndex -Average).Average), 4)
    } else { 0.0 }

    $report = [ordered]@{
        timestampUtc = (Get-Date).ToUniversalTime().ToString("o")
        input = [ordered]@{
            path = (Resolve-Path $InputPath).Path
            totalParsedEvents = $eventArray.Count
            parseErrorCount = $parseErrorCount
            processEventCount = $processEvents.Count
            resourceSampleCount = $resourceArray.Count
        }
        kpi = [ordered]@{
            mttrSeconds = [ordered]@{
                operationCount = $completedOperationCount
                avg = $mttrAvg
                max = $mttrMax
                p95 = $mttrP95
            }
            successRatePercent = $successRate
            suppressionRatePercent = $suppressionRate
            flappingRatePercent = $flappingRate
            overallResourceJitterIndex = $overallJitterIndex
        }
        topFlappingSites = @($flappingSites | Select-Object -First 20)
        topEnvironmentJitter = @($environmentJitter | Select-Object -First 10)
    }

    $report | ConvertTo-Json -Depth 10 | Set-Content -Path $JsonReportPath -Encoding UTF8

    $topJitterLines = @()
    foreach ($item in ($environmentJitter | Select-Object -First 8)) {
        $topJitterLines += "- ``$($item.EnvironmentKey)`` | samples=$($item.SampleCount) | wsAvg=$($item.WorkingSetAvgMb)MB | meanAbsDelta=$($item.MeanAbsDeltaMb)MB | jitterIndex=$($item.JitterIndex)"
    }
    if ($topJitterLines.Count -eq 0) { $topJitterLines = @("- (no resource samples)") }

    $markdown = @"
# Recovery KPI Report

- GeneratedAtUtc: $((Get-Date).ToUniversalTime().ToString("o"))
- InputFile: $((Resolve-Path $InputPath).Path)
- TotalParsedEvents: $($eventArray.Count)
- ParseErrorCount: $parseErrorCount
- ProcessEventCount: $($processEvents.Count)
- ResourceSampleCount: $($resourceArray.Count)

## MTTR
- OperationCount: $completedOperationCount
- MTTR Avg/Max/P95 (sec): $mttrAvg / $mttrMax / $mttrP95

## Success and Suppression
- SuccessRate(%): $successRate
- SuppressionRate(%): $suppressionRate

## Flapping and Jitter
- FlappingRate(% of sites with process failures): $flappingRate
- OverallResourceJitterIndex: $overallJitterIndex

## Top Environment Jitter
$($topJitterLines -join "`n")

## Notes
- MTTR is computed from operationId-linked intent->committed transitions.
- Flapping is defined as >=3 ProcessEvent records within 120 seconds for a site.
- Resource jitter index is mean absolute WS delta divided by environment average WS.
"@

    Set-Content -Path $MarkdownReportPath -Value $markdown -Encoding UTF8

    Write-Host "Recovery KPI analysis PASS"
    Write-Host "JSON report: $(Resolve-Path $JsonReportPath)"
    Write-Host "Markdown report: $(Resolve-Path $MarkdownReportPath)"
}
finally {
    Pop-Location
}
