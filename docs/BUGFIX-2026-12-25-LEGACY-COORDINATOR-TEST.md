# M2 Hotfix — Legacy Coordinator Alias Test

## Symptom

`TeamConfigurationRepositoryTests.SaveAsync_PreservesLegacyCoordinatorChainAliasForOrchestratorRole` failed after saving a legacy workspace.

## Root cause

The production serializer correctly retained the `orchestrator` role under `role_policy.roles` and retained the legacy `coordinator` key under `fallback_policy.chains`.

The test searched the entire YAML document for `    orchestrator:` and incorrectly treated the valid role entry as an invalid fallback-chain entry. The assertion did not scope the check to `fallback_policy`.

## Fix

- Scope `coordinator` / `orchestrator` fallback-chain assertions to the `fallback_policy` YAML section.
- Explicitly assert that the `orchestrator` role remains present after reload.
- Explicitly assert that the legacy `coordinator` fallback chain remains present and the modern `orchestrator` fallback-chain key is absent.
- Replace the `Where(...)+Assert.Single(...)` test assertion with xUnit's predicate overload to remove analyzer warning `xUnit2031`.

## Production behavior

No production serializer change is required for this failure. The existing serializer intentionally preserves the role name and legacy fallback alias as separate concepts.

## Verification

The test source was statically inspected and the archive was integrity-checked. This environment does not have the .NET SDK, so `dotnet test` must be run on Windows.
