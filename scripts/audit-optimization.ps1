param(
    [string]$RepoRoot = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
}

$docsDir = Join-Path $RepoRoot "docs"
$scriptsDir = Join-Path $RepoRoot "scripts"
$taskListPath = Join-Path $docsDir "優化任務清單.md"
$planPath = Join-Path $docsDir "優化方案_v1.1.md"
$specPath = Join-Path $docsDir "進程檢驗規範.md"
$metricsJsonPath = Join-Path $RepoRoot "artifacts\metrics\mainwindow.metrics.json"
$metricsMdPath = Join-Path $docsDir "優化靜態度量.md"
$reportPath = Join-Path $docsDir "優化審核報告.md"
$metricsScriptPath = Join-Path $scriptsDir "generate-optimization-metrics.ps1"

function New-Result {
    param([string]$Id, [string]$Name, [bool]$Pass, [string]$Detail)
    [PSCustomObject]@{
        Id = $Id
        Name = $Name
        Pass = $Pass
        Detail = $Detail
    }
}

$results = New-Object System.Collections.Generic.List[object]

function Add-Check {
    param([string]$Id, [string]$Name, [scriptblock]$Body)
    try {
        $o = & $Body
        if ($o -is [hashtable]) {
            $pass = [bool]$o.Pass
            $detail = [string]$o.Detail
        } else {
            $pass = [bool]$o
            $detail = if ($pass) { "PASS" } else { "FAIL" }
        }
        $results.Add((New-Result -Id $Id -Name $Name -Pass $pass -Detail $detail))
    }
    catch {
        $results.Add((New-Result -Id $Id -Name $Name -Pass $false -Detail $_.Exception.Message))
    }
}

function Get-Text([string]$path) {
    if (-not (Test-Path $path)) { return "" }
    return Get-Content -Path $path -Raw -Encoding UTF8
}

Add-Check -Id "A101" -Name "Generate static metrics JSON" -Body {
    & powershell -ExecutionPolicy Bypass -File $metricsScriptPath -RepoRoot $RepoRoot | Out-Null
    $ok = Test-Path $metricsJsonPath
    @{ Pass = $ok; Detail = if ($ok) { "Metrics json exists." } else { "Metrics json missing." } }
}

Add-Check -Id "A102" -Name "Generate static metrics markdown" -Body {
    $ok = Test-Path $metricsMdPath
    @{ Pass = $ok; Detail = if ($ok) { "Metrics markdown exists." } else { "Metrics markdown missing." } }
}

Add-Check -Id "A103" -Name "Optimization plan v1.1 exists and has required clauses" -Body {
    if (-not (Test-Path $planPath)) { return @{ Pass = $false; Detail = "Missing $planPath" } }
    $raw = Get-Text $planPath
    $required = @("schemaVersion", "idempotencyKey", "sequence", "ProcessFailed", "BrowserProcessExited")
    $miss = $required | Where-Object { $raw -notmatch [Regex]::Escape($_) }
    @{ Pass = ($miss.Count -eq 0); Detail = if ($miss.Count -eq 0) { "Required clauses found." } else { "Missing: $($miss -join ', ')" } }
}

Add-Check -Id "A104" -Name "Process audit spec exists" -Body {
    @{ Pass = (Test-Path $specPath); Detail = if (Test-Path $specPath) { "Spec exists." } else { "Spec missing." } }
}

Add-Check -Id "A105" -Name "Metrics script exists" -Body {
    @{ Pass = (Test-Path $metricsScriptPath); Detail = if (Test-Path $metricsScriptPath) { "Script exists." } else { "Script missing." } }
}

Add-Check -Id "A106" -Name "Audit script exists" -Body {
    $path = Join-Path $scriptsDir "audit-optimization.ps1"
    @{ Pass = (Test-Path $path); Detail = if (Test-Path $path) { "Script exists." } else { "Script missing." } }
}

Add-Check -Id "A107" -Name "Build succeeds" -Body {
    Push-Location $RepoRoot
    try {
        $out = dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal 2>&1 | Out-String
        $ok = $LASTEXITCODE -eq 0
        @{ Pass = $ok; Detail = if ($ok) { "Build success." } else { "Build failed: $out" } }
    }
    finally { Pop-Location }
}

Add-Check -Id "A108" -Name "Core tests succeed" -Body {
    Push-Location $RepoRoot
    try {
        $out = dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-build --no-restore -v minimal 2>&1 | Out-String
        $ok = $LASTEXITCODE -eq 0
        @{ Pass = $ok; Detail = if ($ok) { "Tests passed." } else { "Tests failed: $out" } }
    }
    finally { Pop-Location }
}

Add-Check -Id "A109" -Name "Privacy redline clauses exist" -Body {
    $raw = Get-Text $planPath
    $required = @("rawUrl", "addressBarText", "searchQueryText")
    $ok = $true
    foreach ($r in $required) {
        if ($raw -notmatch [Regex]::Escape($r)) { $ok = $false }
    }
    @{ Pass = $ok; Detail = if ($ok) { "Privacy redline terms found." } else { "Missing privacy redline terms." } }
}

Add-Check -Id "A110" -Name "K1 coordination clause exists" -Body {
    $raw = Get-Text $planPath
    $ok = $raw -match "事件順序不保證" -and $raw -match "environmentKey"
    @{ Pass = $ok; Detail = if ($ok) { "K1 coordination clause found." } else { "K1 coordination clause missing." } }
}

Add-Check -Id "A111" -Name "UDF multi-process coordination clause exists" -Body {
    $raw = Get-Text $planPath
    $ok = $raw -match "UDF" -and ($raw -match "多進程" -or $raw -match "多 process")
    @{ Pass = $ok; Detail = if ($ok) { "UDF coordination clause found." } else { "UDF coordination clause missing." } }
}

Add-Check -Id "A112" -Name "environmentKey aggregation clause exists" -Body {
    $raw = Get-Text $planPath
    $ok = $raw -match "environmentKey" -and $raw -match "聚合"
    @{ Pass = $ok; Detail = if ($ok) { "environmentKey aggregation clause found." } else { "Aggregation clause missing." } }
}

Add-Check -Id "A113" -Name "Checked tasks have valid evidence paths" -Body {
    if (-not (Test-Path $taskListPath)) {
        return @{ Pass = $false; Detail = "Missing task list: $taskListPath" }
    }

    $lines = Get-Content -Path $taskListPath -Encoding UTF8
    $bad = @()

    foreach ($line in $lines) {
        if ($line -match '^- \[x\] `T\d{3}`.*\| evidence: `([^`]+)`') {
            $ev = $Matches[1]
            if ($ev -eq "N/A") { continue }
            $full = Join-Path $RepoRoot $ev
            if (-not (Test-Path $full)) {
                $bad += $ev
            }
        }
    }

    @{ Pass = ($bad.Count -eq 0); Detail = if ($bad.Count -eq 0) { "All checked tasks have valid evidence." } else { "Missing evidence: $($bad -join ', ')" } }
}

if (Test-Path $taskListPath) {
    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.AddRange([string[]](Get-Content -Path $taskListPath -Encoding UTF8))
    $map = @{}
    foreach ($r in $results) { $map[$r.Id] = $r.Pass }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match "<!-- AUTO:(A\d{3}) -->") {
            $id = $Matches[1]
            if ($map.ContainsKey($id)) {
                $mark = if ($map[$id]) { "x" } else { " " }
                $lines[$i] = $lines[$i] -replace "^- \[[ x]\]", "- [$mark]"
            }
        }
    }

    Set-Content -Path $taskListPath -Value $lines -Encoding UTF8
}

$passCount = @($results | Where-Object { $_.Pass }).Count
$failItems = @($results | Where-Object { -not $_.Pass })
$failCount = $failItems.Count

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("# 優化審核報告")
[void]$sb.AppendLine("")
[void]$sb.AppendLine("- generatedAt: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')")
[void]$sb.AppendLine("- repo: $RepoRoot")
[void]$sb.AppendLine("- result: PASS $passCount / FAIL $failCount")
[void]$sb.AppendLine("")
[void]$sb.AppendLine("| ID | Check | Result | Detail |")
[void]$sb.AppendLine("|---|---|---|---|")

foreach ($r in $results) {
    $state = if ($r.Pass) { "PASS" } else { "FAIL" }
    $detail = ($r.Detail -replace "\r?\n", " ")
    if ($detail.Length -gt 220) { $detail = $detail.Substring(0, 220) + "..." }
    [void]$sb.AppendLine("| $($r.Id) | $($r.Name) | $state | $detail |")
}

if ($failCount -gt 0) {
    [void]$sb.AppendLine("")
    [void]$sb.AppendLine("## Failures")
    foreach ($f in $failItems) {
        [void]$sb.AppendLine("")
        [void]$sb.AppendLine("### $($f.Id) $($f.Name)")
        [void]$sb.AppendLine('```text')
        [void]$sb.AppendLine($f.Detail)
        [void]$sb.AppendLine('```')
    }
}

Set-Content -Path $reportPath -Value $sb.ToString() -Encoding UTF8
Write-Output "Report generated: $reportPath"
Write-Output "PASS=$passCount FAIL=$failCount"

if ($failCount -gt 0) { exit 1 }
