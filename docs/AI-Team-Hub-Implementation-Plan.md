# AI Team Hub — Implementation Plan

**Document version:** 1.0  
**Companion document:** `AI-Team-Hub-Product-Specification.md`  
**Implementation target:** .NET MAUI Blazor Hybrid, Windows first  
**Execution style:** Small vertical slices, test each slice before moving on  

---

## 1. Implementation principles

1. Build a useful local application before adding any automation.
2. Keep `.ai-team` YAML/Markdown files as the source of truth.
3. Use SQLite only as a rebuildable cache and search index.
4. Do not implement direct AI APIs or automatic agent invocation in v1.
5. Do not automatically run Git network operations.
6. Preserve the existing AI Team Collaboration Kit format where possible.
7. Make every write safe: validate, backup where appropriate, detect external changes, then write atomically.
8. Use real collaboration-kit fixtures and test migrations before connecting a real repository.
9. Build a working UI slice end-to-end instead of creating all layers without visible progress.

## 2. Proposed solution structure

```text
AI-Team-Hub/
├── AI-Team-Hub.sln
├── Directory.Build.props
├── global.json
├── src/
│   ├── AI.TeamHub.Domain/
│   ├── AI.TeamHub.Application/
│   ├── AI.TeamHub.Infrastructure/
│   └── AI.TeamHub.App/
└── tests/
    ├── AI.TeamHub.Domain.Tests/
    ├── AI.TeamHub.Application.Tests/
    └── AI.TeamHub.Infrastructure.Tests/
```

`AI.TeamHub.App` is the .NET MAUI Blazor Hybrid host. The MAUI project contains the Windows-specific target and native integrations; Blazor components provide the feature UI.

## 3. Phase 0 — Repository and environment verification

### Tasks

- [ ] Verify `dotnet --info` and installed SDKs.
- [ ] Verify `dotnet workload list` includes the MAUI Windows workload needed by the selected SDK.
- [ ] Verify Visual Studio / Windows App SDK prerequisites.
- [ ] Create the solution and project skeleton.
- [ ] Add shared build properties, nullable reference types, analyzers, and consistent formatting.
- [ ] Add README with prerequisites and run instructions.
- [ ] Create test projects and a CI-friendly `dotnet test` command.
- [ ] Add a test-fixtures directory containing copies of supported collaboration-kit layouts (including older versions).

### Deliverables

- Compiling solution.
- MAUI Blazor Hybrid app starts on Windows.
- Domain, Application, Infrastructure, and test projects reference each other in the intended direction.
- Environment setup documented.

### Exit criteria

A clean checkout can be built and the empty app launched on the target Windows development machine.

## 4. Phase 1 — App shell and project launcher

### Tasks

- [ ] Create the MAUI Blazor Hybrid app shell and register `BlazorWebView`.
- [ ] Implement the main window layout, navigation sidebar, top bar, theme support, and responsive content area.
- [ ] Create `IProjectFolderPicker` and a Windows implementation using the native Windows folder picker.
- [ ] Add recent-project list (local app settings only; do not store secrets).
- [ ] Add selected-project path validation.
- [ ] Implement bounded workspace-marker detection.
- [ ] Display detection outcomes: Ready, Needs Migration, Partial, Conflict, Not Found.
- [ ] Add a diagnostics panel for missing files, malformed YAML, and permission failures.

### Deliverables

- Project Launcher page.
- Main app shell.
- Workspace detection service and tests.

### Exit criteria

User can select an arbitrary folder and receive a correct, explainable workspace-detection result without a full recursive scan.

## 5. Phase 2 — Workspace format, parser, and safe initialization

### Tasks

- [ ] Define the canonical workspace schema version.
- [ ] Define typed DTOs for CONFIG, agent registry, model profiles, roles, fallback chains, tasks, ownership, and message metadata.
- [ ] Implement YAML serialization/deserialization and validation.
- [ ] Implement Markdown parsing and YAML front-matter extraction.
- [ ] Preserve unknown fields where possible; report unsupported data instead of silently dropping it.
- [ ] Implement legacy workspace adapters for the existing collaboration-kit versions.
- [ ] Implement `IWorkspaceRepository` for local file access.
- [ ] Implement safe atomic file writer and content-hash conflict detection.
- [ ] Implement initialization preview and collision detection.
- [ ] Add backup-before-migration behavior.
- [ ] Bundle or load a versioned starter template for new workspaces.

### Deliverables

- Workspace parser/repository.
- Versioned schema.
- New workspace wizard.
- Legacy detection and migration tests.

### Exit criteria

A new workspace can be initialized safely, an existing workspace can be loaded, and a simulated concurrent edit prevents silent overwrite.

## 6. Phase 3 — Agent registry and configuration center

### Tasks

- [ ] Build Agent System Profile editor.
- [ ] Support system types: Codex, OpenCode, Claude Web, ChatGPT Web, ChatGPT Desktop, Antigravity App, Custom.
- [ ] Support multiple model profiles per system.
- [ ] Add capability tags, confidence levels, notes, and last-verified dates.
- [ ] Add user-maintained availability states and quota notes.
- [ ] Add privacy/data-sensitivity classifications.
- [ ] Build role editor with built-in roles and custom roles.
- [ ] Build role-to-agent assignment matrix.
- [ ] Build ordered fallback-chain editor for each role.
- [ ] Implement eligibility checks and explainable recommendations.
- [ ] Add validation for duplicate IDs, unknown agents, disabled models, empty chains, and incompatible privacy classifications.
- [ ] Add configuration preview and save confirmation.

### Deliverables

- Team & Roles screen.
- Agent/model registry persistence.
- Role assignment and fallback resolver.

### Exit criteria

The user can change all agent profiles, role assignments, and per-role fallback orders through the UI and verify that the canonical files contain the changes.

## 7. Phase 4 — Plans, tasks, and assignments

### Tasks

- [ ] Implement task Markdown contract and parser.
- [ ] Implement task creation, editing, assignment, priority, and status updates.
- [ ] Implement role requirements, reviewer assignment, in/out-of-scope paths, deliverables, and acceptance criteria.
- [ ] Implement task dependencies and blocked-by relationships.
- [ ] Detect dependency cycles and invalid references.
- [ ] Build task list, Kanban board, and task details view.
- [ ] Build plan view showing parallel work and sequential dependencies.
- [ ] Generate portable agent task briefs.
- [ ] Add copy-to-clipboard for `TEAM:SCAN`, `TEAM:START`, `TEAM:REPORT`, and related commands.

### Deliverables

- Tasks & Plans screen.
- Task repository and validation.
- Prompt/command preparation service.

### Exit criteria

A user can create a plan with parallel tasks, assign different agents, define scope and acceptance criteria, and copy a task-specific instruction packet.

## 8. Phase 5 — Ownership and change requests

### Tasks

- [ ] Define ownership claim schema.
- [ ] Implement file path normalization and project-root containment checks.
- [ ] Detect overlapping file claims and task scopes.
- [ ] Build file ownership browser/tree.
- [ ] Add owner/task/status filters.
- [ ] Implement change request creation, review, approval, rejection, and reassignment workflow.
- [ ] Implement hand-off note creation for changes requested outside an agent's scope.
- [ ] Display Git working-tree changes near file claims.
- [ ] Clearly label claims as advisory, not hard locks.

### Deliverables

- File Ownership screen.
- Change Request workflow.
- Conflict warnings.

### Exit criteria

When a requested file overlaps another active claim, the app warns the user and provides a change-request workflow instead of encouraging silent reassignment.

## 9. Phase 6 — Communication Center

### Tasks

- [ ] Define message front matter and supported message types.
- [ ] Read inbox, reports, hand-offs, change requests, decisions, and activity files.
- [ ] Group messages by task, thread, and agent.
- [ ] Build chronological timeline and Inbox/Outbox views.
- [ ] Add filters and full-text search.
- [ ] Render Markdown safely and provide raw-source view.
- [ ] Add import/paste dialog for web-agent responses.
- [ ] Preview parsed metadata before saving a pasted letter.
- [ ] Add reviewed/unreviewed state without altering original agent-authored content.
- [ ] Add thread export to Markdown.
- [ ] Add broken-link and orphan-message diagnostics.

### Deliverables

- Communication Center.
- Message repository and search.
- Manual web-agent letter workflow.

### Exit criteria

A Claude/ChatGPT response can be pasted into the app, validated, saved as a canonical message file, and displayed in the same timeline as Codex/OpenCode reports.

## 10. Phase 7 — Git inspection and workspace diagnostics

### Tasks

- [ ] Implement `IGitService` using the installed Git executable.
- [ ] Detect Git installation and repository root.
- [ ] Read branch and short status after explicit user action.
- [ ] Show changed files and selected diffs.
- [ ] Add Open Terminal at Project Root.
- [ ] Add Open Project Folder.
- [ ] Handle missing Git, non-Git folders, detached HEAD, and command failures.
- [ ] Ensure no automatic fetch/pull/push/commit/stage/merge/reset behavior.
- [ ] Add workspace diagnostics: invalid YAML, stale references, duplicate IDs, missing task documents, and unrecognized schema versions.

### Deliverables

- Git & Diagnostics screen/panel.
- Safe Git CLI adapter.

### Exit criteria

The app can inspect local Git state without making repository changes or contacting a remote.

## 11. Phase 8 — Polish, resilience, and release

### Tasks

- [ ] Apply consistent visual design system, typography, spacing, iconography, and transitions.
- [ ] Complete light and dark themes.
- [ ] Add loading, empty, offline, conflict, validation, and error states.
- [ ] Add keyboard navigation and accessibility labels.
- [ ] Add structured application logs with sensitive-path redaction where appropriate.
- [ ] Add a local SQLite cache and rebuild-from-files behavior if profiling proves it is needed.
- [ ] Add backup/restore tests and schema migration tests.
- [ ] Test with large project folders while ensuring detection stays bounded.
- [ ] Test path traversal and symlink/junction escape protections.
- [ ] Package the Windows application and document runtime prerequisites.
- [ ] Write user guide and a pilot checklist.

### Deliverables

- Release candidate.
- User guide.
- Installation/publishing instructions.
- Test report.

### Exit criteria

The application meets the v1 acceptance criteria in the product specification and has been tested against at least one real project workspace and one new workspace.

## 12. Test strategy

### Unit tests

- Workspace marker detection.
- YAML validation and round-trip serialization.
- Markdown/front-matter parsing.
- Legacy schema normalization.
- Role eligibility and fallback selection.
- Task dependency validation and cycle detection.
- File ownership overlap detection.
- Path normalization and project-root containment.
- Message/thread grouping.
- Safe write conflict detection.

### Integration tests

Use temporary fixture repositories:

- Empty folder.
- New Git repository with no team.
- Existing workspace from each supported kit version.
- Partial workspace with only the skill installed.
- Malformed `CONFIG.yaml`.
- Unknown future schema version.
- Duplicate agent/task IDs.
- External edit between load and save.
- Conflicting ownership claims.
- Imported Claude/ChatGPT letter.
- Git missing / Git repository / non-Git folder.

### Manual UI tests

- Open project and detect existing team.
- Initialize new team without overwriting files.
- Change a fallback chain and reopen the project.
- Assign parallel tasks to different agents.
- View a Codex/OpenCode report file.
- Paste a ChatGPT/Claude report and save it.
- Create a change request for another agent's active file.
- Inspect Git status without changing the repository.
- Switch theme and resize the window.

## 13. Suggested implementation milestones

| Milestone | Includes | Outcome |
|---|---|---|
| M0 — Foundation | Phase 0–1 | App runs and detects workspaces |
| M1 — Workspace | Phase 2 | Safe create/open/migrate |
| M2 — Team setup | Phase 3 | Agent/role/fallback configuration |
| M3 — Work planning | Phase 4 | Tasks, plans, and copied agent briefs |
| M4 — Coordination | Phase 5 | File ownership and change requests |
| M5 — Communication | Phase 6 | Visual message center and paste hand-offs |
| M6 — Local Git | Phase 7 | Safe Git inspection |
| M7 — Release | Phase 8 | Usable Windows v1 |

## 14. Recommended first coding task

Start with **M0 — Foundation**, but implement a visible vertical slice:

1. Create the MAUI Blazor Hybrid solution.
2. Show a polished Project Launcher screen.
3. Add a Windows folder picker.
4. Select a fixture project folder.
5. Detect `.ai-team/CONFIG.yaml` and `.agents/skills/ai-team-collaboration/SKILL.md`.
6. Display the detection state and diagnostics.
7. Add tests for Ready, Partial, Conflict, and Not Found.

Do not start the configuration editor, task board, communication timeline, or Git integration until workspace detection is reliable.

## 15. Definition of Done for every phase

A phase is complete only when:

- Its code builds successfully.
- Tests for its behavior pass.
- Existing workspace data is preserved.
- Errors and edge cases are surfaced in the UI.
- The feature is documented.
- The implementation updates this plan with completed tasks and any deviations.
- No hidden network or AI API behavior has been introduced.

