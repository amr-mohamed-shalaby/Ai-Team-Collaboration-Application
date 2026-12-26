$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repoRoot
try {
    dotnet run --project .\src\AI.TeamHub.App\AI.TeamHub.App.csproj -f net11.0-windows10.0.19041.0
}
finally { Pop-Location }
