# Manual test checklist — AI Team Hub 0.2.0-preview

## M0/M1 — Launcher and initialization

- [ ] Open an empty folder and confirm Not Found.
- [ ] Preview and initialize a workspace.
- [ ] Reopen it and confirm Ready.
- [ ] Confirm existing files are never overwritten.
- [ ] Verify partial/legacy/conflict detection outcomes.

## M2 — Team configuration

- [ ] Open a Ready workspace and navigate to Team & roles. Confirm a shared-skill update warning appears when `SKILL.md` does not reference `references/team-configuration.md`, and is hidden when the reference is present.
- [ ] Change team name and an endpoint label; verify dirty state and Save.
- [ ] Edit endpoint platform, surface, active model, availability, quota, access mode, privacy, context and capabilities.
- [ ] Confirm custom permission values from the existing YAML remain selectable and unchanged until you edit them.
- [ ] Add a custom AI endpoint, save and reload.
- [ ] Add a model profile linked to an endpoint, save and reload.
- [ ] Choose a model profile as an endpoint's active model. Confirm existing free-text model labels remain visible/preserved until replaced. Move a selected profile to a different endpoint and confirm validation blocks the mismatched assignment until corrected.
- [ ] Add a role; confirm stable ID creation and user approval required by default.
- [ ] Try to save an enabled role without any candidate; confirm validation blocks it until at least one eligible endpoint is chosen.
- [ ] Edit role description, required capabilities, data sensitivity and disallowed endpoint list.
- [ ] Add/remove eligible candidates and preferred agents. Confirm preferred cannot remain selected after its candidate is unchecked.
- [ ] Configure file-change, command-execution, independent-review and user-approval switches.
- [ ] Reorder/add/remove fallback endpoints independently for two different roles. Confirm the UI warns when a fallback endpoint is not an eligible candidate or is explicitly disallowed for that role, without silently rewriting the chain.
- [ ] Open a workspace produced by the earlier kit with `fallback_policy.chains.coordinator`; confirm the chain appears on the `orchestrator` role and survives saving.
- [ ] Confirm a new workspace uses the corrected `orchestrator` chain key.
- [ ] Disable fallback globally, save and reload; confirm chains are retained.
- [ ] Try to save duplicate or malformed IDs; confirm validation blocks the save.
- [ ] Try to save an unknown endpoint/model reference; confirm validation blocks the save.
- [ ] Try to remove an endpoint referenced by a model profile, role, fallback chain or task metadata; confirm deletion is blocked.
- [ ] Disable an endpoint that cannot safely be removed; confirm it persists as disabled.
- [ ] Try to remove a role referenced by task metadata; confirm deletion is blocked.
- [ ] Try to remove a model profile referenced by task metadata; confirm deletion is blocked.
- [ ] Edit a value and press Reload; confirm discard warning, then choose Keep editing.
- [ ] Edit a value and navigate to Overview using the sidebar; confirm the unsaved-changes prompt prevents accidental loss when Cancel is selected.
- [ ] Edit a value and press Reload again; choose Discard and reload.
- [ ] Open CONFIG.yaml in an external editor while the app is open, change a value, then press Save in the app. Confirm optimistic concurrency rejects the save.
- [ ] Reload latest configuration and reapply changes; confirm successful save creates a unique timestamped backup.
- [ ] Inspect saved YAML: unrelated top-level policy blocks, unknown future fields on agents/models/roles, and fallback order remain intact.
- [ ] Confirm no Git commands/network operations or AI-provider calls are initiated.

## Edge / safety checks

- [ ] Test a configuration with CRLF line endings.
- [ ] Test a configuration missing `role_policy` and/or `fallback_policy` sections.
- [ ] Test `.ai-team/backups` as a reparse point; save must be blocked.
- [ ] Test `.ai-team/CONFIG.yaml` as a reparse point; load/save must be blocked.
- [ ] Test task reference scan with nested Markdown files.
- [ ] Test unreadable task folder or reparse-point task file; deletion must fail closed.
- [ ] Verify backup exists and can be used to restore the previous CONFIG.yaml manually.
