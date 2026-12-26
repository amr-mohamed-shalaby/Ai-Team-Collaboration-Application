# AI Team Hub — Agent Instructions

## Project intent
Build a Windows-first .NET MAUI Blazor Hybrid application that visualizes and manages the existing file-based AI Team Collaboration Kit. The project collaboration files under each selected project remain the source of truth.

## Architecture boundaries
- `AI.TeamHub.Domain`: framework-independent domain types and rules.
- `AI.TeamHub.Application`: use cases and abstractions; no MAUI or filesystem-specific dependencies.
- `AI.TeamHub.Infrastructure`: file-system implementations, local recent-project persistence, template initialization, and later YAML/Markdown/Git adapters.
- `AI.TeamHub.App`: MAUI host, Windows-specific picker, Blazor components, and UI.
- `tests`: automated tests. Keep file-system tests isolated in temporary directories.

## Required behavior
- Do not add direct AI-provider APIs or automatic agent launching unless the user explicitly changes the product scope.
- Do not run Git fetch/pull/push/commit/stage/merge automatically. Later Git operations must be explicit user actions.
- Keep `.ai-team` and `.agents/skills/ai-team-collaboration` as canonical project-local collaboration paths.
- Detection must remain bounded to known marker paths; never recursively scan the entire project to locate a workspace.
- Never overwrite existing collaboration files during initialization. Preview first, detect collisions, and require an explicit user action.
- Never trust template ZIP paths; reject rooted paths, traversal segments, alternate data stream separators, and reparse-point/junction escapes.
- Keep local recent-project history free of credentials and project contents.
- Be explicit when behavior is marker-level rather than full YAML/schema validation.

## Development rules
- Keep nullable reference types enabled.
- Add tests for each detection or initialization behavior.
- Do not claim that tests/builds ran unless the command was actually executed and passed.
- Avoid adding UI-only business logic to Razor components; move behavior into Application/Infrastructure services.
- Preserve unknown collaboration fields when the later parser/editor is introduced.
