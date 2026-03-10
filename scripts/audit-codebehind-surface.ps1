param(
    [string]$Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
)

$ErrorActionPreference = "Stop"

$mainWindow = Join-Path $Root "src\App\MainWindow.xaml.cs"
if (-not (Test-Path $mainWindow)) {
    throw "MainWindow file not found: $mainWindow"
}

$content = Get-Content $mainWindow -Raw

$lineCount = ($content -split "`r?`n").Count
$directDiagnosticWrites = ([regex]::Matches($content, "_logger\.WriteAsync\s*\(")).Count +
    ([regex]::Matches($content, "new\s+DiagnosticEvent\s*\(")).Count
$telemetryWrites = ([regex]::Matches($content, "_telemetryAppService\.Write(Site|Environment)EventAsync\s*\(")).Count
$appServiceFields = ([regex]::Matches($content, "private readonly Site[A-Za-z]+AppService")).Count
$loggerFieldCount = ([regex]::Matches($content, "private readonly JsonlDiagnosticLogger")).Count

$pass = $true
$violations = @()

if ($directDiagnosticWrites -ne 0) {
    $pass = $false
    $violations += "MainWindow still contains direct DiagnosticEvent writes: $directDiagnosticWrites"
}

if ($telemetryWrites -lt 10) {
    $pass = $false
    $violations += "Telemetry forwarding count too low: $telemetryWrites (expected >= 10)"
}

if ($appServiceFields -lt 4) {
    $pass = $false
    $violations += "AppService field count too low: $appServiceFields (expected >= 4)"
}

if ($loggerFieldCount -ne 0) {
    $pass = $false
    $violations += "MainWindow should not own JsonlDiagnosticLogger field."
}

$artifactDir = Join-Path $Root "artifacts\metrics"
New-Item -ItemType Directory -Path $artifactDir -Force | Out-Null
$artifactPath = Join-Path $artifactDir "codebehind-surface.json"

$report = [ordered]@{
    timestampUtc = (Get-Date).ToUniversalTime().ToString("o")
    file = $mainWindow
    metrics = [ordered]@{
        lineCount = $lineCount
        directDiagnosticWrites = $directDiagnosticWrites
        telemetryWrites = $telemetryWrites
        appServiceFields = $appServiceFields
        loggerFieldCount = $loggerFieldCount
    }
    pass = $pass
    violations = $violations
}

$report | ConvertTo-Json -Depth 6 | Set-Content -Path $artifactPath -Encoding UTF8

if ($pass) {
    Write-Host "Code-behind surface audit PASS"
    Write-Host "Artifact: $artifactPath"
    exit 0
}

Write-Error ("Code-behind surface audit FAIL`n" + ($violations -join "`n"))
