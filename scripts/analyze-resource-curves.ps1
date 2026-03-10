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

function Build-Stats {
    param([object[]]$Samples)

    if ($Samples.Count -eq 0) {
        return [pscustomobject]@{
            Count = 0
            WorkingSetAvgMb = 0.0
            WorkingSetMaxMb = 0.0
            WorkingSetP95Mb = 0.0
            CpuAvgPercent = 0.0
            CpuMaxPercent = 0.0
            CpuP95Percent = 0.0
            PidCount = 0
            DistinctSiteCount = 0
        }
    }

    $wsValues = @($Samples | ForEach-Object { [double]$_.WorkingSetMb })
    $cpuValues = @($Samples | ForEach-Object { [double]$_.CpuPercent })
    $wsMeasure = $wsValues | Measure-Object -Average -Maximum
    $cpuMeasure = $cpuValues | Measure-Object -Average -Maximum

    return [pscustomobject]@{
        Count = $Samples.Count
        WorkingSetAvgMb = [Math]::Round([double]$wsMeasure.Average, 2)
        WorkingSetMaxMb = [Math]::Round([double]$wsMeasure.Maximum, 2)
        WorkingSetP95Mb = [Math]::Round((Get-PercentileValue -Values $wsValues -Percentile 95), 2)
        CpuAvgPercent = [Math]::Round([double]$cpuMeasure.Average, 2)
        CpuMaxPercent = [Math]::Round([double]$cpuMeasure.Maximum, 2)
        CpuP95Percent = [Math]::Round((Get-PercentileValue -Values $cpuValues -Percentile 95), 2)
        PidCount = (@($Samples | ForEach-Object { $_.Pid } | Where-Object { $_ -ne $null } | Select-Object -Unique)).Count
        DistinctSiteCount = (@($Samples | ForEach-Object { $_.SiteId } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique)).Count
    }
}

if ([string]::IsNullOrWhiteSpace($InputPath)) { $InputPath = Get-DefaultInputPath }
if ([string]::IsNullOrWhiteSpace($JsonReportPath)) { $JsonReportPath = ".\artifacts\reports\resource-curve-analysis.json" }
if ([string]::IsNullOrWhiteSpace($MarkdownReportPath)) { $MarkdownReportPath = ".\docs\資源曲線分析報告.md" }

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

    $siteEnvironmentMap = @{}
    $resourceSamples = New-Object System.Collections.Generic.List[object]
    $totalEvents = 0
    $resourceSampleEvents = 0
    $parseErrorCount = 0
    $messageParseMissCount = 0

    foreach ($line in [System.IO.File]::ReadLines((Resolve-Path $InputPath))) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }

        try {
            $evt = $line | ConvertFrom-Json
        }
        catch {
            $parseErrorCount++
            continue
        }

        $totalEvents++
        $siteId = [string]$evt.siteId
        $environmentKey = [string]$evt.environmentKey
        if (-not [string]::IsNullOrWhiteSpace($siteId) -and -not [string]::IsNullOrWhiteSpace($environmentKey)) {
            $siteEnvironmentMap[$siteId] = $environmentKey
        }

        if ([string]$evt.eventType -ne "ResourceSample") { continue }
        $resourceSampleEvents++

        $parsedMetrics = Parse-ResourceMessage -Message ([string]$evt.message)
        if ($null -eq $parsedMetrics) {
            $messageParseMissCount++
            continue
        }

        $timestamp = $null
        try { $timestamp = [DateTimeOffset]::Parse([string]$evt.timestamp) }
        catch { $timestamp = [DateTimeOffset]::UtcNow }

        $resourceSamples.Add([pscustomobject]@{
            TimestampUtc = $timestamp.ToUniversalTime()
            SiteId = $siteId
            WorkspaceId = [string]$evt.workspaceId
            Pid = if ($null -eq $evt.pid) { $null } else { [int]$evt.pid }
            Attribution = [string]$evt.attribution
            RawEnvironmentKey = [string]$evt.environmentKey
            WorkingSetMb = $parsedMetrics.WorkingSetMb
            CpuPercent = $parsedMetrics.CpuPercent
        }) | Out-Null
    }

    foreach ($sample in $resourceSamples) {
        $resolvedKey = $null
        $resolvedSource = $null

        if (-not [string]::IsNullOrWhiteSpace($sample.RawEnvironmentKey)) {
            $resolvedKey = $sample.RawEnvironmentKey
            $resolvedSource = "event"
        }
        elseif (-not [string]::IsNullOrWhiteSpace($sample.SiteId) -and $siteEnvironmentMap.ContainsKey($sample.SiteId)) {
            $resolvedKey = [string]$siteEnvironmentMap[$sample.SiteId]
            $resolvedSource = "site-map"
        }
        elseif ([string]$sample.Attribution -like "shared*") {
            $resolvedKey = "shared"
            $resolvedSource = "inferred-shared"
        }
        elseif ([string]$sample.Attribution -eq "per-site" -and -not [string]::IsNullOrWhiteSpace($sample.SiteId)) {
            $resolvedKey = "site:$($sample.SiteId)"
            $resolvedSource = "inferred-per-site"
        }
        else {
            $resolvedKey = "unknown"
            $resolvedSource = "unknown"
        }

        $sample | Add-Member -NotePropertyName ResolvedEnvironmentKey -NotePropertyValue $resolvedKey
        $sample | Add-Member -NotePropertyName EnvironmentResolutionSource -NotePropertyValue $resolvedSource

        $minuteBucket = [DateTimeOffset]::new(
            $sample.TimestampUtc.Year,
            $sample.TimestampUtc.Month,
            $sample.TimestampUtc.Day,
            $sample.TimestampUtc.Hour,
            $sample.TimestampUtc.Minute,
            0,
            [TimeSpan]::Zero).ToString("yyyy-MM-ddTHH:mm:00Z")
        $sample | Add-Member -NotePropertyName MinuteBucketUtc -NotePropertyValue $minuteBucket
    }

    $sampleArray = $resourceSamples.ToArray()
    $overallStats = Build-Stats -Samples $sampleArray
    $rangeStart = if ($sampleArray.Count -gt 0) { ($sampleArray | Measure-Object TimestampUtc -Minimum).Minimum.ToString("o") } else { $null }
    $rangeEnd = if ($sampleArray.Count -gt 0) { ($sampleArray | Measure-Object TimestampUtc -Maximum).Maximum.ToString("o") } else { $null }

    $siteStats = @($sampleArray |
        Group-Object SiteId |
        ForEach-Object {
            $stats = Build-Stats -Samples @($_.Group)
            [pscustomobject]@{
                SiteId = $_.Name
                Stats = $stats
            }
        } |
        Sort-Object { $_.Stats.WorkingSetMaxMb } -Descending)

    $environmentStats = @($sampleArray |
        Group-Object ResolvedEnvironmentKey |
        ForEach-Object {
            $stats = Build-Stats -Samples @($_.Group)
            $resolutionSources = @($_.Group | Group-Object EnvironmentResolutionSource | Sort-Object Name | ForEach-Object {
                [pscustomobject]@{ Source = $_.Name; Count = $_.Count }
            })
            [pscustomobject]@{
                EnvironmentKey = $_.Name
                Stats = $stats
                ResolutionSources = $resolutionSources
            }
        } |
        Sort-Object { $_.Stats.WorkingSetMaxMb } -Descending)

    $environmentCurves = @($sampleArray |
        Group-Object ResolvedEnvironmentKey,MinuteBucketUtc |
        ForEach-Object {
            $parts = $_.Name -split ",\s*"
            $envKey = if ($parts.Count -ge 1) { $parts[0] } else { "unknown" }
            $bucket = if ($parts.Count -ge 2) { $parts[1] } else { "unknown" }
            $wsMax = (($_.Group | Measure-Object WorkingSetMb -Maximum).Maximum)
            $cpuAvg = (($_.Group | Measure-Object CpuPercent -Average).Average)
            [pscustomobject]@{
                EnvironmentKey = $envKey
                MinuteBucketUtc = $bucket
                WorkingSetMaxMb = [Math]::Round([double]$wsMax, 2)
                CpuAvgPercent = [Math]::Round([double]$cpuAvg, 2)
                SampleCount = $_.Count
            }
        } |
        Sort-Object EnvironmentKey, MinuteBucketUtc)

    $report = [ordered]@{
        timestampUtc = (Get-Date).ToUniversalTime().ToString("o")
        input = [ordered]@{
            path = (Resolve-Path $InputPath).Path
            totalEvents = $totalEvents
            resourceSampleEvents = $resourceSampleEvents
            parsedResourceSamples = $sampleArray.Count
            parseErrorCount = $parseErrorCount
            messageParseMissCount = $messageParseMissCount
        }
        range = [ordered]@{
            startUtc = $rangeStart
            endUtc = $rangeEnd
        }
        overall = $overallStats
        topSitesByWorkingSet = @($siteStats | Select-Object -First 10)
        topEnvironmentsByWorkingSet = @($environmentStats | Select-Object -First 10)
        environmentCurveByMinute = @($environmentCurves)
    }

    $report | ConvertTo-Json -Depth 10 | Set-Content -Path $JsonReportPath -Encoding UTF8

    $topEnvLines = @()
    foreach ($env in ($environmentStats | Select-Object -First 8)) {
        $topEnvLines += "- ``$($env.EnvironmentKey)`` | samples=$($env.Stats.Count) | wsAvg=$($env.Stats.WorkingSetAvgMb)MB | wsMax=$($env.Stats.WorkingSetMaxMb)MB | cpuAvg=$($env.Stats.CpuAvgPercent)% | cpuMax=$($env.Stats.CpuMaxPercent)%"
    }
    if ($topEnvLines.Count -eq 0) { $topEnvLines = @("- (no environment resource samples parsed)") }

    $topSiteLines = @()
    foreach ($site in ($siteStats | Select-Object -First 8)) {
        $topSiteLines += "- ``$($site.SiteId)`` | samples=$($site.Stats.Count) | wsAvg=$($site.Stats.WorkingSetAvgMb)MB | wsMax=$($site.Stats.WorkingSetMaxMb)MB | cpuAvg=$($site.Stats.CpuAvgPercent)% | cpuMax=$($site.Stats.CpuMaxPercent)%"
    }
    if ($topSiteLines.Count -eq 0) { $topSiteLines = @("- (no site resource samples parsed)") }

    $markdown = @"
# Resource Curve Analysis Report

- GeneratedAtUtc: $((Get-Date).ToUniversalTime().ToString("o"))
- InputFile: $((Resolve-Path $InputPath).Path)
- TotalEvents: $totalEvents
- ResourceSampleEvents: $resourceSampleEvents
- ParsedResourceSamples: $($sampleArray.Count)
- JsonParseErrorCount: $parseErrorCount
- MessageParseMissCount: $messageParseMissCount
- RangeUtc: $rangeStart ~ $rangeEnd

## Overall
- WorkingSet Avg/Max/P95: $($overallStats.WorkingSetAvgMb)MB / $($overallStats.WorkingSetMaxMb)MB / $($overallStats.WorkingSetP95Mb)MB
- CPU Avg/Max/P95: $($overallStats.CpuAvgPercent)% / $($overallStats.CpuMaxPercent)% / $($overallStats.CpuP95Percent)%
- Distinct PID: $($overallStats.PidCount)
- Distinct Site: $($overallStats.DistinctSiteCount)

## Top Environments
$($topEnvLines -join "`n")

## Top Sites
$($topSiteLines -join "`n")

## Notes
- Environment aggregation uses `environmentKey` first.
- If a sample has no `environmentKey`, the script falls back to site map or attribution inference.
- Samples marked `shared/not-attributable` are not treated as precise per-site attribution.
"@

    Set-Content -Path $MarkdownReportPath -Value $markdown -Encoding UTF8

    Write-Host "Resource curve analysis PASS"
    Write-Host "JSON report: $(Resolve-Path $JsonReportPath)"
    Write-Host "Markdown report: $(Resolve-Path $MarkdownReportPath)"
}
finally {
    Pop-Location
}
