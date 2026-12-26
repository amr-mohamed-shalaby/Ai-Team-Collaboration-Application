$ErrorActionPreference = 'Stop'
$homeFile = Join-Path $PSScriptRoot '..\src\AI.TeamHub.App\Components\Pages\Home.razor'
$content = Get-Content -Raw $homeFile
$bad = [regex]::Matches($content, 'disabled="(?!@)[^"]+"')
if ($bad.Count -gt 0) {
    $bad | ForEach-Object { Write-Error "Unbound disabled attribute: $($_.Value)" }
    exit 1
}
Write-Host 'UI binding verification passed: all dynamic disabled attributes use Razor expressions.' -ForegroundColor Green
