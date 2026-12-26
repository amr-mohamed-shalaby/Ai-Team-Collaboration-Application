# Build Hotfix — 2026-12-25

## Symptom

`MSB4057: The target "StaticWebAssetsPrepareForRun" does not exist in the project.`

## Root cause

The MAUI Blazor Hybrid app project used `Microsoft.NET.Sdk` rather than `Microsoft.NET.Sdk.Razor`. The Razor SDK imports the Razor/static-web-assets build targets required by BlazorWebView.

The MAUI project also lacked the explicit `Microsoft.Maui.Controls` package reference required by the installed MAUI workload, which produced warning `MA002`.

## Changes

In `src/AI.TeamHub.App/AI.TeamHub.App.csproj`:

1. Changed the project SDK to `Microsoft.NET.Sdk.Razor`.
2. Added `Microsoft.Maui.Controls` version `11.0.0`.
3. Kept the existing BlazorWebView package reference at `11.0.20` and the other project settings unchanged.

## Rebuild on Windows

Run these commands from the repository root in PowerShell:

```powershell
# Remove old generated build files so Razor static-web-assets targets are regenerated.
Get-ChildItem -Path . -Directory -Recurse -Force |
    Where-Object { $_.Name -in @('bin', 'obj') } |
    Sort-Object FullName -Descending |
    Remove-Item -Recurse -Force

# Restore and build the Windows target.
dotnet restore .\AI-Team-Hub.sln
dotnet build .\AI-Team-Hub.sln -c Debug -f net11.0-windows10.0.19041.0

# Run the app after the build succeeds.
dotnet run --project .\src\AI.TeamHub.App\AI.TeamHub.App.csproj -f net11.0-windows10.0.19041.0
```

The hotfix was source-checked and the project XML was parsed. It was not compiled in the packaging environment because the .NET SDK/Windows MAUI workload isn't available there.
