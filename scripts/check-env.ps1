$ErrorActionPreference = 'Continue'

Write-Host '=== .NET SDK ===' -ForegroundColor Cyan
dotnet --info
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== Installed workloads ===" -ForegroundColor Cyan
dotnet workload list

Write-Host "`nIf the MAUI workload is missing, run: dotnet workload install maui" -ForegroundColor Yellow
Write-Host 'This application currently targets Windows only.' -ForegroundColor Yellow
