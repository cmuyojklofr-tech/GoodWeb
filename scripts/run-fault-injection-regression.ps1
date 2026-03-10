param(
    [string]$Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
)

$ErrorActionPreference = "Stop"

Push-Location $Root
try {
    $testProject = ".\tests\Core.Tests\GoodWeb.Core.Tests.csproj"
    $filter = "FullyQualifiedName~ProcessFailureDecisionPolicyTests"

    $previousLang = $env:DOTNET_CLI_UI_LANGUAGE
    $env:DOTNET_CLI_UI_LANGUAGE = "en"
    $output = dotnet test $testProject --no-restore -v minimal --filter $filter 2>&1
    if ([string]::IsNullOrWhiteSpace($previousLang)) {
        Remove-Item Env:DOTNET_CLI_UI_LANGUAGE -ErrorAction SilentlyContinue
    }
    else {
        $env:DOTNET_CLI_UI_LANGUAGE = $previousLang
    }
    $outputText = ($output | Out-String)
    $exitCode = $LASTEXITCODE

    $passed = $false
    $total = 0
    $passedCount = 0
    $failedCount = -1
    $containsEnglishSuccess = $outputText -match "Passed!"

    if ($outputText -match "Passed:\s*(\d+)") {
        $passedCount = [int]$Matches[1]
    }

    if ($outputText -match "Total:\s*(\d+)") {
        $total = [int]$Matches[1]
    }

    if ($outputText -match "Failed:\s*(\d+)") {
        $failedCount = [int]$Matches[1]
    }

    $passed = ($exitCode -eq 0) `
        -and $containsEnglishSuccess `
        -and -not ($outputText -match "Failed:\s*[1-9]\d*")

    if ($passed -and $total -gt 0 -and $passedCount -gt 0) {
        $passed = $passed -and ($passedCount -eq $total)
    }

    $artifactDir = Join-Path $Root "artifacts\reports"
    New-Item -ItemType Directory -Path $artifactDir -Force | Out-Null
    $artifactPath = Join-Path $artifactDir "fault-injection-regression.json"

    $report = [ordered]@{
        timestampUtc = (Get-Date).ToUniversalTime().ToString("o")
        command = "dotnet test $testProject --no-restore -v minimal --filter $filter"
        exitCode = $exitCode
        pass = $passed
        passedCount = $passedCount
        failedCount = $failedCount
        total = $total
        outputSnippet = $outputText.Trim()
    }
    $report | ConvertTo-Json -Depth 6 | Set-Content -Path $artifactPath -Encoding UTF8

    if (-not $passed) {
        Write-Error "Fault injection regression failed. Artifact: $artifactPath"
    }

    Write-Host "Fault injection regression PASS"
    Write-Host "Artifact: $artifactPath"
}
finally {
    Pop-Location
}
