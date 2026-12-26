# AI Team Hub — M0, M1 and M2 Preview

**Version:** 0.2.0-preview  
**Target:** Windows 10/11  
**UI:** .NET MAUI Blazor Hybrid  
**Scope:** Foundation, workspace launcher and Team & Configuration Management

AI Team Hub is a local desktop control center for the file-based AI Team Collaboration Kit. The project workspace under `.ai-team/` remains the collaboration source of truth. The app does not call model APIs, launch agents, or perform Git network operations.

## Implemented milestones

### M0 — Foundation

- .NET MAUI Blazor Hybrid Windows application with layered Domain, Application, Infrastructure, App and Infrastructure.Tests projects.
- Native Windows folder picker abstraction.
- Local recent-project history (paths and timestamps only).
- Embedded starter template based on AI Team Collaboration Kit v0.2.0.
- Tests for workspace detection, initialization and configuration persistence.

### M1 — App Shell and Project Launcher

- Project folder selection and recent-project reopening.
- Bounded marker detection with Ready, Needs Migration, Partial, Conflict and Not Found outcomes.
- Diagnostic messages and new-team initialization preview.
- No-overwrite initialization with rollback of files created by a failed attempt.
- Reparse-point checks for workspace paths before initialization.

### M2 — Team & Configuration Management

- **AI systems:** add/edit/enable/disable endpoints such as Codex, OpenCode, Claude, ChatGPT, Google Antigravity and custom interfaces. Stable IDs are immutable after creation.
- **Access and capability metadata:** manual capability tags, access permissions, availability, quota notes, privacy classification, context capacity/fit and verification notes. These are user-maintained declarations, not live measurements.
- **Model profiles:** add/edit/enable/disable named models, associate each with an AI endpoint, and record provider, free-tier status, quota, context capacity, capabilities, reliability and privacy notes.
- **Roles:** edit responsibilities, required capabilities, eligible candidates, preferred agents, disallowed agents and data-sensitivity boundaries.
- **Execution policy:** configure file-change permission, command-execution permission, independent review and user-approval requirements per role. New/unspecified roles default to requiring user approval.
- **Independent fallback chains:** configure ordered endpoint lists separately for each role and enable/disable fallback policy globally. The app stores these choices but never invokes or switches agents automatically. Earlier kit workspaces that used `coordinator` for the `orchestrator` role remain supported; newly initialized templates use the consistent `orchestrator` key. The UI warns when a fallback contains an endpoint outside that role's current candidate/exclusion policy.
- **Validation:** stable-ID validation, duplicate detection, endpoint/model/role reference validation, active-model-to-endpoint consistency, candidate/preferred consistency and fallback-chain validation.
- **Safe persistence:** local save to `.ai-team/CONFIG.yaml` only after explicit user action; optimistic concurrency check; lock file; timestamped backup; temporary-file write and replace.
- **Deletion safeguards:** endpoint/model/role removal is blocked while known role/model/fallback or task Markdown metadata references remain. Disabling an endpoint or role is the safer alternative.
- **Forward compatibility:** unknown fields on existing agent, model and role entries are preserved when managed entries are rewritten; unrelated top-level and sibling policy blocks are retained. A backup is created before every successful replacement.

## Important behavior and scope boundaries

- Availability, quota, pricing/free-tier, context and privacy values are manually maintained. AI Team Hub does not query provider APIs or verify subscriptions.
- This build has no AI provider API integration and does not launch Codex, OpenCode, Claude, ChatGPT or Antigravity. Agent invocation and correspondence remain manual.
- Git is not invoked. The app does not stage, commit, push or pull. Use your normal Git client when you choose.
- The app edits only the managed portions of `.ai-team/CONFIG.yaml`. Unknown field values inside agent/model/role entries are retained, but comments and formatting inside those rewritten entries may be normalized. A timestamped backup is made under `.ai-team/backups/` before the file is replaced.
- Newly initialized workspaces include the updated `team-configuration.md` skill reference so agents can interpret the M2 execution-policy fields. Existing workspaces are not silently overwritten or auto-updated; the Team page checks whether the shared skill references the configuration contract and warns when it does not. Update the existing skill separately before relying on the newer policy fields in agent planning. The app shows role settings as stored metadata but does not enforce them against external AI products itself.
- Task-reference checks inspect Markdown files under `.ai-team/tasks/` and fail closed on inaccessible paths or reparse points. They do not claim to find references in arbitrary documents outside that folder.
- The task board, communication timeline, visual file-ownership browser, Git status/diff UI and SQLite cache are not implemented yet.
- The Windows folder picker is currently the only platform implementation. Other platforms can be added behind the picker abstraction later.

## Requirements

1. Windows 10 build 19041 or newer, or Windows 11.
2. .NET SDK 11.0.101 or compatible .NET 11 feature-band SDK.
3. .NET MAUI and MAUI Windows workloads.
4. Windows App SDK prerequisites required by the installed MAUI workload.

Check the environment:

```powershell
dotnet --info
dotnet workload list
```

If PowerShell blocks local scripts, allow them for the current PowerShell process only:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force
```

## Restore, test, build and run

From the extracted repository root:

```powershell
dotnet restore .\AI-Team-Hub.sln
dotnet test .\tests\AI.TeamHub.Infrastructure.Tests\AI.TeamHub.Infrastructure.Tests.csproj -c Debug
dotnet build .\src\AI.TeamHub.App\AI.TeamHub.App.csproj -c Debug -f net11.0-windows10.0.19041.0
dotnet run --project .\src\AI.TeamHub.App\AI.TeamHub.App.csproj -f net11.0-windows10.0.19041.0
```

Or use the scripts:

```powershell
.\scripts\test.ps1
.\scripts\run.ps1
```

## M2 manual test checklist

1. Open a project with a Ready `.ai-team` workspace, then open **Team & roles**.
2. Edit the team name and an existing agent label. Confirm the Save button becomes enabled.
3. Edit an existing endpoint's platform, surface, active model profile, access mode, permissions, capability tags, availability, quota note, privacy and context notes.
4. Add a custom AI system; save; reload the page; verify it persists.
5. Add a model profile for the new endpoint; set provider, free-tier status, quota, context capacity, capabilities and privacy; save and reload.
6. In Roles & fallbacks, edit a role description, candidates, preferred agents, required capabilities, data sensitivity and execution policy. Verify a preferred agent must also be a candidate.
7. Reorder a role's fallback chain; add and remove endpoints; disable fallback policy; save and reload to verify ordering and state.
8. Confirm **Require user approval** is enabled by default for a newly created role and for roles with no explicit value in an older config.
9. Try to remove an endpoint still referenced by model profiles, roles, fallback chains or task metadata. Expected: removal is blocked with reasons; disabling remains available.
10. Try to remove a role/model referenced by task metadata in `.ai-team/tasks/`. Expected: removal is blocked.
11. Edit a field, then press Reload. Expected: a discard confirmation appears.
12. While the page is open, modify `.ai-team/CONFIG.yaml` externally, then press Save. Expected: save is rejected due to external modification; your external change remains.
13. Inspect `.ai-team/backups/` after a successful save. Expected: previous `CONFIG.yaml` is present in a uniquely named timestamped backup.
14. Verify unknown future agent/model/role fields and unrelated top-level policy blocks survive a save.
15. Open the saved YAML in another editor and confirm that the UI changes are represented. No Git commit/push/pull and no AI-provider network call should occur.

## M0/M1 manual test checklist

1. Select an empty project folder: expect Not Found.
2. Preview and initialize a new workspace.
3. Reopen the folder: expect Ready.
4. Try initialization where one template path already exists: expect a collision and no overwrite.
5. Test partial, legacy and conflicting workspace marker combinations.

## Workspace data locations

- Collaboration source of truth: `<project>\.ai-team\` and `<project>\.agents\skills\ai-team-collaboration\`.
- Recent-project list: `%LOCALAPPDATA%\AI Team Hub\recent-projects.json` (paths and timestamps only).
- Configuration backups: `<project>\.ai-team\backups\`.

## Troubleshooting

- If the static web-assets target is missing, confirm the app project uses `Microsoft.NET.Sdk.Razor` and references `Microsoft.Maui.Controls` plus `Microsoft.AspNetCore.Components.WebView.Maui`.
- If Windows reports a missing Windows App Runtime, install the runtime required by the installed MAUI/Windows App SDK workload.
- If Save reports an external change, reload the configuration and reapply your edits; this is intentional protection against overwriting an agent's newer change.
- If an item cannot be removed, read the displayed references and update those assignments/tasks first, or disable the item.

## M2.0.1 hotfix

The legacy `coordinator` fallback-alias regression test now scopes its assertions to `fallback_policy`, while separately verifying that the `orchestrator` role remains under `role_policy`. This corrects a false-positive test failure; no production serializer change was needed. The xUnit analyzer warning in the same test file was also corrected.

See `docs/BUGFIX-2026-12-25-LEGACY-COORDINATOR-TEST.md` for details.
