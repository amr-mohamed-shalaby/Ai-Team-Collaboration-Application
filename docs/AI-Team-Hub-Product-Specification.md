# AI Team Hub — Product Specification

**Document version:** 1.0  
**Status:** Proposed baseline for implementation  
**Product:** AI Team Hub  
**Initial platform:** Windows 10/11 desktop  
**Technology:** .NET MAUI Blazor Hybrid  
**Collaboration model:** File-based, Git-backed, manually operated  

---

## 1. Product vision

AI Team Hub is a local desktop control center for managing a configurable team of AI assistants that collaborate on software projects through shared files rather than direct AI-to-AI APIs.

The application does not attempt to become another AI agent, coding assistant, or orchestration service. Its job is to make the collaboration protocol understandable and manageable:

- Select a project folder.
- Detect whether the project already has an AI Team collaboration workspace.
- Open the existing workspace or initialize a new one without overwriting existing files.
- Configure AI systems, model profiles, roles, assignments, capability preferences, and ordered fallback chains.
- View tasks, ownership, messages, reports, hand-offs, decisions, and activity in a visual interface.
- Prepare portable `TEAM:*` commands and task briefs for manual use in Codex, OpenCode, Claude, ChatGPT, and Google Antigravity.
- Read and write the collaboration files locally, then let the user manage Git operations explicitly.

The shared collaboration files remain the source of truth. AI Team Hub is a visual manager and editor for those files, not a replacement for them.

## 2. Confirmed product decisions

| Decision | Selected behavior |
|---|---|
| Platform | Windows desktop first |
| UI framework | .NET MAUI Blazor Hybrid |
| User interface | Modern, responsive, dark/light theme |
| Project selection | User selects a project folder |
| Existing workspace | Detect and open it |
| New workspace | Offer a guided initialization wizard |
| Git | Use locally installed Git; user controls fetch/pull/push/commit |
| Agent invocation | Manual; the app never launches agents automatically |
| AI provider APIs | None in the initial product |
| Communication | Shared files and manual hand-offs |
| Configuration | Editable at any time through the UI |
| Source of truth | Versioned YAML and Markdown files in the project repository |
| Local database | Rebuildable cache only; never authoritative |

## 3. Goals

### 3.1 Primary goals

1. Make an existing AI Team workspace discoverable in seconds.
2. Make setup of a new workspace safe and understandable.
3. Let the user manage the roster and responsibilities of AI systems without editing YAML manually.
4. Allow multiple agents to share roles and one agent to perform multiple roles.
5. Support independent ordered fallback chains per role. No agent is permanently the boss.
6. Make task ownership, file ownership, dependencies, hand-offs, and conflicts visible.
7. Present Markdown communication as readable messages and timelines.
8. Make it easy to prepare the right command or context for the right AI interface.
9. Preserve compatibility with the existing AI Team Collaboration Kit and provide safe migrations.

### 3.2 Non-goals for the first release

- Calling OpenAI, Anthropic, Google, DeepSeek, Kimi, or other model APIs.
- Automatically invoking Codex, OpenCode, Claude, ChatGPT, or Antigravity.
- Automatically monitoring or querying provider quotas.
- Automatically pushing, pulling, fetching, merging, or committing Git changes.
- Automatically merging code changes from different agents.
- Enforcing filesystem locks against external AI tools.
- Replacing GitHub, Git, IDEs, or the existing collaboration skill.
- Running penetration tests or security scans itself.

The application may display user-maintained availability and quota information, but must not claim that it has verified a provider's live quota unless a supported integration is added in a future release.

## 4. Users and primary workflows

### 4.1 Open a project with an existing team

1. User selects **Open Project**.
2. User chooses the project root folder.
3. AI Team Hub checks known collaboration marker paths.
4. It validates the detected schema and kit version.
5. It displays a detection result:
   - Complete workspace found.
   - Workspace found but needs migration.
   - Partial installation found (for example, skill exists but state/config is missing).
   - Multiple or conflicting workspace markers found.
   - No workspace found.
6. For a complete workspace, user opens the dashboard.
7. The application loads the latest local files and indicates the last local refresh time and Git working-tree state when available.

### 4.2 Initialize a new team workspace

1. User selects a project folder with no complete team workspace.
2. Application offers **Initialize AI Team**.
3. Wizard explains which files and folders will be created.
4. User selects a starter template or starts with a minimal configuration.
5. User configures agent systems, model profiles, roles, and fallback chains.
6. Application previews the files it will create.
7. Application verifies that it will not overwrite existing files. Conflicts require explicit user decisions.
8. On confirmation, files are written atomically and the new workspace is reopened.

### 4.3 Manage agents and roles

1. User opens **Team & Roles**.
2. User adds, edits, disables, or removes an agent profile.
3. User records its interface (Codex, OpenCode, Claude Web, ChatGPT Web, ChatGPT Desktop, Antigravity App, or a custom entry), model profile, capabilities, access method, and availability.
4. User assigns the agent to one or more roles.
5. User edits the ordered fallback chain for each role.
6. Configuration is validated and saved to the project's canonical files.

### 4.4 Prepare and perform a manual hand-off

1. User selects a task and chooses **Prepare for Agent**.
2. The app checks task status, role requirements, dependencies, file scope, current ownership, and configured role assignment.
3. It generates a portable prompt containing the selected `TEAM:*` command plus relevant context and file paths.
4. User copies the prompt and pastes it into the chosen AI product.
5. The AI agent works within its assigned scope and follows the shared skill.
6. The agent writes a report/hand-off file where it has repository write access, or the user pastes its response into **Import Agent Letter**.
7. User refreshes the workspace. The app parses and displays the new communication.

### 4.5 Review communications

1. User opens **Communication Center**.
2. User filters by task, agent, message type, date, or status.
3. User opens a formatted message, report, or hand-off.
4. User can inspect its source Markdown, related task, file list, and Git changes.
5. User can mark a message as reviewed in the collaboration state, without altering the original agent-authored message.

## 5. Supported AI system profiles

The product must not hard-code a fixed hierarchy or permanent model ranking.

Initial suggested system types:

- Codex
- OpenCode
- Claude Web (normal Claude interface)
- ChatGPT Web
- ChatGPT Desktop
- Google Antigravity application
- Custom AI interface

Each system profile should support:

| Field | Purpose |
|---|---|
| `id` | Stable identifier, e.g. `codex-main` |
| `displayName` | Human-readable name |
| `systemType` | Codex, OpenCode, Claude Web, ChatGPT Web/Desktop, Antigravity, Custom |
| `enabled` | Whether the profile can be selected |
| `accessMode` | Local repository, GitHub read/write, manual copy/paste, or mixed |
| `modelProfiles` | One or more models available through this system |
| `capabilities` | User-maintained capability tags and notes |
| `availability` | Available, unavailable, quota exhausted, disabled, unknown |
| `quotaNote` | Optional user-maintained note/reset time; not live verified |
| `privacyClass` | Data-handling restriction and allowed project sensitivity |
| `instructions` | Optional agent-specific guidance |
| `lastVerifiedAt` | When the user last checked the profile information |

Model profiles are children of system profiles. For example, OpenCode may contain DeepSeek, Gemini, Kimi, or other configured model profiles; Antigravity may contain its currently available models. The application must not assume a model is currently available just because an old profile exists.

### 5.1 Capability catalogue

Capabilities are descriptive inputs to assignment recommendations, not benchmark claims. Initial tags:

- Planning and decomposition
- Architecture and design
- Repository analysis
- Research
- Backend implementation
- Frontend implementation
- Refactoring
- Documentation
- Unit testing
- Integration testing
- QA and acceptance validation
- Code review
- Security review
- Authorized security testing
- Performance analysis
- Visual/UI analysis
- Tool execution
- Long-context analysis

Capability confidence should be user-editable (for example: Unknown, Low, Medium, High) with notes and a verification date. The app must label these as user-maintained assessments.

## 6. Roles and assignment engine

### 6.1 Initial built-in roles

- Orchestrator
- Planner / Architect
- Researcher
- Developer
- Refactoring Specialist
- Documentation Engineer
- Test Engineer
- QA / Acceptance Validator
- Code Reviewer
- Security Analyst
- Authorized Security Tester
- Performance Engineer
- Integration Engineer
- Release Manager

Users can add, rename, disable, or remove custom roles, subject to validation that active tasks do not reference a deleted role.

### 6.2 Assignment rules

Each role can have:

- Preferred agent/model.
- Ordered fallback list.
- Required capabilities.
- Disallowed agents or models.
- Allowed data sensitivity levels.
- Whether independent review is required.
- Whether the role may modify files.
- Whether the role may execute commands or tests.
- Whether user approval is needed before starting.

The assignment resolver should produce an **explainable recommendation**, not silently reassign work. It should show why an agent is eligible or ineligible: enabled state, availability, capability fit, privacy compatibility, access mode, and fallback order.

### 6.3 Independent fallback chains

Fallback is configured separately for every role. Example only:

```yaml
fallbackChains:
  planner:
    - claude-web
    - chatgpt-web
    - codex-main
    - opencode-main
  developer:
    - codex-main
    - opencode-main
    - antigravity-app
  reviewer:
    - chatgpt-web
    - claude-web
    - codex-main
  security-reviewer:
    - security-agent-profile
    - codex-main
```

These are sample values, not recommended permanent rankings. The user can reorder chains at any time.

Fallback behavior in v1 is advisory/manual:

1. User marks an agent unavailable or quota-exhausted, or selects **Choose next fallback**.
2. The app finds the next eligible profile in that role's chain.
3. The app explains the selection and any skipped profiles.
4. User confirms or chooses another profile.
5. The assignment record and activity log are updated.
6. The app prepares a hand-off prompt for the selected agent.

No agent is expected to query another provider's quota.

## 7. Task and plan management

Every task should have a stable ID and a structured Markdown representation with front matter.

Required task properties:

- ID and title.
- Description and objective.
- Status: Draft, Ready, Assigned, In Progress, Blocked, Awaiting Review, Completed, Cancelled.
- Priority.
- Required role(s).
- Assigned agent/model profile.
- Reviewer(s).
- Dependencies and blocked-by relationships.
- In-scope files/directories.
- Out-of-scope files/directories.
- Expected outputs/deliverables.
- Acceptance criteria.
- Required tests/validation.
- Created, updated, started, and completed timestamps.
- Links to reports, hand-offs, change requests, and decisions.

A plan may contain parallel tasks, sequential dependencies, and review gates. The visual task board should show dependencies and warn about cycles or missing prerequisites.

## 8. File ownership and change coordination

File ownership is advisory coordination metadata, not an operating-system lock.

Each file claim should contain:

- File path or glob pattern.
- Owning task.
- Assigned agent.
- Claim status: Proposed, Active, Released, Completed, Contested.
- Claim start and optional expiry/review date.
- Last confirmation timestamp.

### 8.1 Required agent behavior

Before modifying a file outside its declared scope, an agent must:

1. Read the ownership registry.
2. Check for an active claim or unfinished task covering that path.
3. If another agent owns it, avoid modifying it.
4. Create a change request describing the file, requested change, reason, urgency, and affected task.
5. Add a hand-off note for the owner.
6. Continue only on files within its own scope.
7. Wait for an explicit ownership transfer, approval, or integration task before editing the contested file.

### 8.2 App behavior

The app must:

- Show file-to-agent and file-to-task ownership.
- Display overlapping claims and conflicts.
- Show uncommitted Git changes alongside claims where Git is available.
- Warn when a task's scope overlaps another active task.
- Provide a change-request form and timeline.
- Never represent an advisory claim as a guaranteed file lock.

External agents can ignore a convention, so Git diffs and review remain necessary.

## 9. Communication Center

This is a core feature, not a secondary Markdown browser.

### 9.1 Message types

- Planner letter
- Task assignment
- Progress update
- Completion report
- Review report
- Change request
- Hand-off
- Blocker / question
- Decision
- User instruction
- System event

### 9.2 Message metadata

All new communication files should use YAML front matter with:

- `messageId`
- `type`
- `fromAgent`
- `toAgents`
- `taskId`
- `createdAt`
- `status`
- `relatedFiles`
- `relatedMessageIds`

The Markdown body contains the human-readable message. Legacy messages without front matter must still be displayed with inferred fields marked as **Unknown / inferred**, not silently treated as verified facts.

### 9.3 UI requirements

- Unified chronological timeline.
- Inbox and Outbox filters.
- Group by task, agent, or communication thread.
- Search message titles and contents.
- Filters for message type, agent, task, status, date, and unread/reviewed state.
- Rich Markdown rendering.
- Toggle to inspect raw Markdown and front matter.
- Related task, file, report, and decision links.
- Import/paste dialog for Claude Web and ChatGPT Web/Desktop responses that cannot be written directly to the repository.
- Export selected conversation/thread to Markdown.

### 9.4 Manual web-agent hand-off

For web-based agents:

1. App prepares a prompt and context packet.
2. User copies it into the AI website/desktop interface.
3. User asks the agent to return a structured letter using the shared format.
4. User pastes the result into **Import Agent Letter**.
5. App previews metadata and content, validates required fields, then writes a Markdown message file after confirmation.

For local coding agents with repository write access, the agent can create the report file and user can refresh the app.

## 10. Portable TEAM commands

The skill defines portable prompt commands. They are not guaranteed to be native slash commands in every AI client.

Initial command set:

| Command | Expected behavior |
|---|---|
| `TEAM:SETUP` | Read the collaboration protocol and help initialize/configure a team |
| `TEAM:SCAN` | Read-only scan of current agent identity, tasks, role, scope, ownership, dependencies, blockers, and next action |
| `TEAM:STATUS` | Summarize project and team status |
| `TEAM:NEXT` | Recommend the next permitted action for this agent |
| `TEAM:PLAN` | Create or update a plan and decompose it into tasks |
| `TEAM:START <TASK-ID>` | Begin an assigned task after checking preconditions and scope |
| `TEAM:REPORT <TASK-ID>` | Produce a structured progress/completion report |
| `TEAM:HANDOFF <TASK-ID>` | Prepare a hand-off to another agent |
| `TEAM:REVIEW <TASK-ID>` | Review task outputs against requirements and acceptance criteria |
| `TEAM:SYNC` | Read latest local collaboration files and report differences; no Git network operation |
| `TEAM:REASSIGN <TASK-ID>` | Propose or record a reassignment following user approval |
| `TEAM:PAUSE <TASK-ID>` | Pause safely and record remaining work/blockers |
| `TEAM:RESUME <TASK-ID>` | Re-read context and resume a paused task |

AI Team Hub should display these commands and generate a context-aware prompt for copying. It must not assume that typing a command in the app executes the AI agent.

## 11. Main application navigation and screens

### 11.1 Project Launcher

- Recent project list.
- Browse for project folder.
- Path validation and permission errors.
- Detection result and workspace version.
- Open Existing Team / Initialize New Team / Repair Partial Workspace.

### 11.2 Overview Dashboard

- Active project and workspace status.
- Active, blocked, completed, and awaiting-review task counts.
- Agents by availability.
- Pending hand-offs and change requests.
- Recent messages and decisions.
- Git branch and working-tree state when available.
- Last refreshed timestamp.

### 11.3 Tasks & Plans

- Kanban view and table view.
- Task detail panel.
- Assignment and reviewer editor.
- Scope and acceptance criteria editor.
- Dependency visualization.
- Create plan and generate task templates.

### 11.4 Team & Roles

- Agent roster cards/list.
- Model profiles grouped by AI system.
- Capability matrix.
- Role editor.
- Drag-and-drop fallback-chain editor with keyboard-accessible alternatives.
- Availability and quota note editor.
- Data/privacy eligibility warnings.

### 11.5 Communication Center

- Timeline, Inbox, Outbox, and Threads.
- Rich Markdown reader.
- Raw source view.
- Paste/import letter dialog.
- Search and filters.
- Copy/export actions.

### 11.6 File Ownership

- Project file tree with collaboration scope emphasis.
- Owner, task, claim status, and conflict markers.
- Filter by agent/task/status.
- Change-request creation and review.
- Git diff/uncommitted-change indicator where available.

### 11.7 Configuration

- General workspace settings.
- Agent profiles and model profiles.
- Roles and assignment rules.
- Fallback chains.
- Permissions and data sensitivity.
- Command behavior and templates.
- Schema version and migration history.
- Advanced YAML/source view with validation and backup.

### 11.8 Activity & Decisions

- Append-only activity feed where practical.
- Configuration changes.
- Assignment/reassignment history.
- Hand-off and review events.
- Decision records with rationale and status.

### 11.9 Git & Workspace Diagnostics

- Git executable detection.
- Repository root, branch, upstream (if configured), and local status.
- Explicit refresh/status action.
- Open project folder / open terminal in project root.
- No automatic fetch/pull/push/commit.
- Clear distinction between local uncommitted changes and remote synchronization (which the app does not perform).

## 12. Project workspace file contract

The app should preserve the existing collaboration-kit layout where possible and detect legacy variants. The following is the normalized target layout for new workspaces:

```text
ProjectRoot/
├── .agents/
│   └── skills/
│       └── ai-team-collaboration/
│           ├── SKILL.md
│           ├── references/
│           └── templates/
│
└── .ai-team/
    ├── CONFIG.yaml
    ├── VERSION.md
    ├── registry/
    │   ├── AGENTS.yaml
    │   ├── MODELS.yaml
    │   ├── ROLES.yaml
    │   └── FALLBACK-CHAINS.yaml
    ├── state/
    │   ├── CURRENT-PLAN.md
    │   ├── CURRENT-STATUS.md
    │   ├── DECISIONS.md
    │   └── FILE-OWNERSHIP.yaml
    ├── tasks/
    │   └── TASK-0001.md
    ├── inbox/
    ├── reports/
    ├── handoffs/
    ├── change-requests/
    ├── activity/
    └── templates/
```

The app must not assume every existing workspace has this exact layout. It must read the workspace version and known legacy paths, then map them into an internal normalized model.

### 12.1 Source-of-truth rules

- YAML/Markdown files in `.ai-team` are canonical.
- `.agents/skills/...` contains shared agent instructions and templates.
- SQLite is a local, rebuildable cache for indexing, search, and UI performance.
- A cache record must never override a newer canonical file.
- If parsing fails, show a diagnostic and preserve the original file.
- Never silently discard unknown YAML fields or unsupported Markdown front matter.

### 12.2 Safe file writes

- Write to a temporary file then atomically replace the target where supported.
- Before overwriting, re-read the target and compare its last-known hash/timestamp.
- If it changed externally, show a conflict and let the user reload, compare, or save as a separate file.
- Make a backup before schema migrations or bulk changes.
- Do not modify project files outside `.ai-team` and the installed collaboration-skill directory unless the user explicitly requests it.

## 13. Workspace detection and initialization rules

Detection should be fast and bounded. It should inspect the selected project root and known marker paths, not recursively index the entire codebase.

Detection indicators:

1. `.ai-team/CONFIG.yaml` — primary team marker.
2. `.ai-team/VERSION.md` or equivalent schema marker.
3. `.agents/skills/ai-team-collaboration/SKILL.md` — shared skill marker.
4. Known legacy collaboration markers from previous kit versions.

Detection outcomes:

- **Ready:** config and required state files validate.
- **Needs migration:** recognized older version.
- **Partial:** only some markers exist.
- **Conflict:** multiple configs or ambiguous structures.
- **Not found:** offer initialization.

Initialization must preview all files and never overwrite unknown files. If a target exists, the user chooses Skip, Compare, Backup and Replace, or Cancel. The default is Cancel/Skip, never overwrite.

## 14. Git behavior

The application uses the locally installed Git executable through a narrow `IGitService` abstraction.

Allowed initial operations, only after user action:

- Detect Git installation and repository root.
- Read `git status --short --branch`.
- Read current branch and recent local commits.
- Show changed files and diffs.
- Open a terminal at the project root.
- Open the repository in the configured Git client, if available.

Not allowed automatically:

- `git fetch`, `pull`, `push`, `merge`, `rebase`, `reset`, `clean`, or `checkout`.
- Creating commits or staging files without an explicit future feature and user confirmation.

Git output is untrusted process output. Commands must be executed without shell-string concatenation; arguments must be passed safely and paths quoted/escaped by the process API.

## 15. Technical architecture

### 15.1 UI technology

- .NET MAUI Blazor Hybrid.
- MAUI hosts the desktop window and native platform integration.
- Blazor components render the dashboard, task board, configuration pages, communication reader, and visual ownership views inside `BlazorWebView`.
- Windows is the first target. Keep platform-specific behavior behind interfaces.

### 15.2 Proposed solution structure

```text
AI-Team-Hub/
├── AI-Team-Hub.sln
├── Directory.Build.props
├── global.json                  # pin installed SDK/workload policy when confirmed
├── src/
│   ├── AI.TeamHub.Domain/
│   ├── AI.TeamHub.Application/
│   ├── AI.TeamHub.Infrastructure/
│   └── AI.TeamHub.App/           # .NET MAUI Blazor Hybrid
├── tests/
│   ├── AI.TeamHub.Domain.Tests/
│   ├── AI.TeamHub.Application.Tests/
│   ├── AI.TeamHub.Infrastructure.Tests/
│   └── AI.TeamHub.App.Tests/     # only practical UI/smoke tests
├── docs/
│   ├── architecture.md
│   ├── workspace-format.md
│   └── user-guide.md
└── README.md
```

### 15.3 Layer responsibilities

**Domain**
- AgentSystem, ModelProfile, Capability, Role, RoleAssignment, FallbackChain.
- Workspace, Task, Dependency, FileClaim, ChangeRequest.
- CommunicationMessage, Report, Handoff, Decision, ActivityEvent.
- Enums and domain validation rules.
- No MAUI, filesystem, Git, or SQLite dependencies.

**Application**
- Use cases and interfaces.
- DetectWorkspace, OpenWorkspace, InitializeWorkspace, MigrateWorkspace.
- Load/SaveConfiguration, ResolveRoleCandidate, ReorderFallbackChain.
- ListTasks, UpdateAssignment, CheckFileOwnership, CreateChangeRequest.
- ListMessages, ImportAgentLetter, SearchCommunications.
- RefreshWorkspace, GetGitStatus, PrepareAgentPrompt.

**Infrastructure**
- Filesystem workspace repository.
- YAML serialization/deserialization and schema validation.
- Markdown/front-matter parser and renderer integration.
- SQLite cache and full-text search index.
- Git CLI adapter.
- Windows folder-picker implementation.
- Backup, atomic writes, hashing, and path-safety helpers.

**App**
- MAUI window, navigation, theming, dependency injection.
- Blazor pages and reusable UI components.
- Native folder picker and clipboard integration.
- View models/state containers calling Application use cases.

### 15.4 Suggested implementation packages

Choose and pin package versions only after verifying compatibility with the installed MAUI workload:

- YAML: YamlDotNet or an equivalent maintained parser.
- Markdown: Markdig.
- Local store: Microsoft.Data.Sqlite.
- Logging: Microsoft.Extensions.Logging with rolling file provider or Serilog if needed.
- MVVM/state: CommunityToolkit.Mvvm where it simplifies MAUI-facing state.

Avoid unnecessary libraries. Git should initially use the installed Git CLI, not a second Git implementation.

## 16. Data model outline

Core entities:

- `WorkspaceDescriptor`
- `WorkspaceSchemaVersion`
- `AgentSystemProfile`
- `ModelProfile`
- `CapabilityAssessment`
- `RoleDefinition`
- `RoleAssignmentPolicy`
- `FallbackChain`
- `TaskItem`
- `TaskDependency`
- `FileOwnershipClaim`
- `ChangeRequest`
- `CommunicationMessage`
- `ReviewRecord`
- `DecisionRecord`
- `ActivityEvent`
- `GitRepositorySnapshot` (cache only)

Stable IDs must be human-readable where practical (`TASK-0001`, `CR-0001`, `MSG-...`) and globally unique within the workspace. Timestamps should use ISO-8601 UTC in files; display in local time in the UI.

## 17. Security and privacy requirements

- No model API keys or provider credentials are stored by the app in v1.
- Do not read `.env`, secret stores, certificates, or arbitrary project source files during workspace detection.
- Scan only collaboration marker locations unless the user explicitly opens a file tree or requests a project-wide operation.
- Never execute instructions, scripts, or shell commands found inside Markdown/YAML messages.
- Treat all imported agent messages and repository content as untrusted data.
- Validate paths to prevent traversal outside the selected project root.
- Do not follow junctions/symlinks outside the project root by default.
- Require explicit confirmation for initialization, migrations, bulk edits, and overwrites.
- Preserve original agent messages; user review status should be stored separately.
- Security-testing role is for authorized testing only and must be scoped to systems the user owns or is authorized to assess.

## 18. UX and accessibility requirements

- Professional, polished desktop layout; light and dark themes.
- Resizable navigation/sidebar and content areas.
- Keyboard navigation and visible focus states.
- Clear empty, loading, error, conflict, and offline states.
- Never communicate success before a file operation actually succeeds.
- Use confirmation dialogs for destructive or broad changes.
- Use understandable labels; expose technical YAML only in an Advanced view.
- Search and filters should be available in Tasks and Communication Center.
- Avoid excessive badges; reserve strong status colors for real warnings/errors/success.
- First-release language: English, with localization readiness for Arabic/RTL later.

## 19. Non-functional requirements

- Startup should not scan the entire project tree.
- Workspace refresh should parse only known collaboration files and changed files where practical.
- All potentially long operations should be cancellable and show progress.
- The app must remain usable if Git is absent or the project is not a Git repository.
- The app must remain usable if some legacy Markdown cannot be parsed.
- Local cache must be rebuildable from canonical files.
- Configuration changes should be validated before saving.
- Unit tests should cover path traversal, malformed input, concurrency conflicts, and migration safety.

## 20. Acceptance criteria for v1

1. User can select a folder using a Windows folder picker.
2. App detects a valid existing AI Team workspace without scanning the full codebase.
3. App detects partial, legacy, malformed, and conflicting workspaces and explains the result.
4. User can initialize a new workspace without overwriting existing files.
5. User can edit every supported agent/model/role/fallback field through the UI.
6. Fallback chains are independent per role and can be reordered.
7. User can create, assign, filter, and inspect tasks.
8. User can view active file claims and change requests.
9. User can read, search, filter, and export communication messages.
10. User can paste a web-agent response and save it as a standardized Markdown message.
11. User can prepare and copy the correct portable `TEAM:*` prompt for an agent/task.
12. User can inspect Git status and open a terminal, with no automatic network Git operations.
13. External changes are detected before the app overwrites a file.
14. The app never claims to know live quota or agent execution state without verified integration.
15. The SQLite cache can be deleted and rebuilt without losing canonical collaboration data.

## 21. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Existing kit formats differ | Version markers, legacy detection, migrations, and fixtures from real kit versions |
| Multiple agents edit the same Markdown file | Hash checks, atomic writes, conflict UI, Git diff, and separate per-message files |
| External agent ignores ownership rules | Advisory warning only; require review and Git diff |
| ChatGPT/Claude web cannot write repository files | Paste/import letter workflow |
| Provider quotas cannot be queried | User-maintained availability and manual fallback selection |
| YAML schema evolves | Schema versioning, backups, validation, unknown-field preservation |
| Large project folder slows scanning | Bounded marker detection; no recursive full-source scan by default |
| Local Git missing | Degraded Git panel with installation/help status; all other features remain usable |

## 22. Open decisions to settle during implementation

These do not block the product baseline but should be finalized before the corresponding phase:

- Exact .NET SDK and MAUI workload version after checking the development PC.
- Exact YAML schema and compatibility adapters for the current collaboration kit versions.
- Whether the app should bundle the collaboration skill templates or load a user-selected kit folder.
- Whether communication message IDs use GUIDs, timestamp-based IDs, or a hybrid.
- Whether SQLite search uses FTS5 in the first release.
- App icon, product branding, and final visual design system.

---

## 23. Reference documentation

- Microsoft Learn — [.NET MAUI supported platforms](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms)
- Microsoft Learn — [Blazor Hybrid](https://learn.microsoft.com/en-us/aspnet/core/blazor/hybrid/)
- Microsoft Learn — [What is .NET MAUI?](https://learn.microsoft.com/en-us/dotnet/maui/what-is-maui)
- Microsoft Learn — [.NET MAUI .NET 11 notes](https://learn.microsoft.com/en-us/dotnet/maui/whats-new/dotnet-11)

