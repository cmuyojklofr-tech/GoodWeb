param(
    [string]$RepoRoot = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
}

$target = Join-Path $RepoRoot "src\App\MainWindow.xaml.cs"
if (-not (Test-Path $target)) {
    throw "Target file not found: $target"
}

$artifactsDir = Join-Path $RepoRoot "artifacts"
$metricsDir = Join-Path $artifactsDir "metrics"
$docsDir = Join-Path $RepoRoot "docs"
$jsonPath = Join-Path $metricsDir "mainwindow.metrics.json"
$mdPath = Join-Path $docsDir "優化靜態度量.md"

New-Item -ItemType Directory -Path $metricsDir -Force | Out-Null

$lines = (Get-Content -Path $target -Encoding UTF8 | Measure-Object -Line).Lines

$patterns = @(
    "ShowToast\(",
    "TransitionSiteAsync",
    "ProcessFailed",
    "Popup",
    "EnsureWebViewAsync",
    "TrySuspendAsync",
    "Dispatcher"
)

$counts = @{}
foreach ($p in $patterns) {
    $counts[$p] = (Select-String -Path $target -Pattern $p -Encoding UTF8).Count
}

$payload = [PSCustomObject]@{
    schemaVersion = "1.0"
    generatedAtUtc = [DateTime]::UtcNow.ToString("o")
    sourceFile = "src/App/MainWindow.xaml.cs"
    command = "powershell -ExecutionPolicy Bypass -File .\scripts\generate-optimization-metrics.ps1"
    lineCount = $lines
    patternCounts = $counts
}

$payload | ConvertTo-Json -Depth 5 | Set-Content -Path $jsonPath -Encoding UTF8

$md = @()
$md += "# 優化靜態度量報告"
$md += ""
$md += "- generatedAtUtc: $($payload.generatedAtUtc)"
$md += "- sourceFile: " + $payload.sourceFile
$md += "- command: " + $payload.command
$md += "- lineCount: $($payload.lineCount)"
$md += ""
$md += "| Pattern | Count |"
$md += "|---|---|"
foreach ($k in $patterns) {
    $md += "| " + $k + " | " + $counts[$k] + " |"
}
$md += ""
$md += "- json: artifacts/metrics/mainwindow.metrics.json"

$md | Set-Content -Path $mdPath -Encoding UTF8

Write-Output "Metrics generated:"
Write-Output " - $jsonPath"
Write-Output " - $mdPath"
