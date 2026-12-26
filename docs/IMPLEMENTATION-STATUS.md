# Implementation status

**Current version:** 0.2.0-preview  
**Completed:** M0, M1 and M2  
**Not yet implemented:** M3+ task planning and task board, communications center, visual file ownership, Git inspection UI, SQLite cache and optional automation.

## M0 — Foundation

- [x] MAUI Blazor Hybrid Windows solution and layered projects.
- [x] Windows project folder picker abstraction.
- [x] Recent-project storage.
- [x] Embedded collaboration-kit template.
- [x] Infrastructure tests for detection and initialization.

## M1 — Workspace launcher

- [x] Project selection and recent project reopening.
- [x] Bounded detection of known collaboration markers.
- [x] Ready / Partial / Conflict / Needs Migration / Not Found outcomes.
- [x] Safe initializer preview, no-overwrite collision handling and rollback.
- [x] Interactive buttons and initialization flow.

## M2 — Team configuration

- [x] YAML configuration repository for managed sections.
- [x] Agent system endpoint list and editor.
- [x] Model profile list/editor linked to endpoints.
- [x] Role definition, candidates, preferred agents and restrictions.
- [x] Independent, ordered fallback chains per role.
- [x] Role execution policy switches.
- [x] Configuration validation and unsaved-change handling.
- [x] Backup, lock, optimistic concurrency and atomic replacement.
- [x] Unknown per-entry YAML field preservation.
- [x] Legacy `coordinator` fallback-chain alias support for the `orchestrator` role.
- [x] Task metadata reference checks before removal.
- [x] Unit tests for repository behavior, validation and task-reference scanning.

## Validation status

- Source-level review and package-structure checks are performed in the build workspace.
- The current build workspace does not contain the .NET SDK or MAUI workload, so a native Windows build and `dotnet test` cannot be run here. Run the restore/test/build commands in the README on the target Windows machine before treating this preview as compile-verified.
- No claim of successful M2 compilation is made until the Windows test output is reviewed.

## Known limitations

- Model availability, quotas, free-tier terms, context values and privacy ratings are manually maintained.
- The app does not call providers, launch agents or automate Git.
- Role execution-policy values are stored and exposed to planners through the updated shared-skill reference bundled in newly initialized workspaces. Existing workspaces must update that skill separately; this build does not silently replace it.
- Task-reference deletion checks scan `.ai-team/tasks/**/*.md` only.
- Managed YAML entry comments/formatting may normalize during save; unknown values are preserved and a backup is always created before replacement.
