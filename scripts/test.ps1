$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repoRoot
try {
    Write-Host 'Checking .NET SDK...' -ForegroundColor Cyan
    dotnet --version

    Write-Host 'Restoring solution...' -ForegroundColor Cyan
    dotnet restore .\AI-Team-Hub.sln

    Write-Host 'Running workspace, configuration, and task-reference tests...' -ForegroundColor Cyan
    dotnet test .\tests\AI.TeamHub.Infrastructure.Tests\AI.TeamHub.Infrastructure.Tests.csproj -c Debug
}
finally { Pop-Location }
