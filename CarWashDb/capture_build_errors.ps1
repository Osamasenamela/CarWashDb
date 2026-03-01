# capture_build_errors.ps1
# This script builds the .NET solution and captures any errors to build_errors.log

$solutionPath = "$(Get-Location)"
$logFile = Join-Path $solutionPath "build_errors.log"

# Run dotnet build and capture output
$buildResult = dotnet build "$solutionPath" 2>&1 | Tee-Object -FilePath $logFile

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed. See build_errors.log for details."
    exit $LASTEXITCODE
} else {
    Write-Host "Build succeeded. No errors captured."
    # Optionally clear log if no errors
    Set-Content -Path $logFile -Value "Build succeeded with no errors."
    exit 0
}
