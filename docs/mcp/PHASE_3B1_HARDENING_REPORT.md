# Phase 3b.1 — Task agent operations hardening (2026-11-28)

## Architecture verification

| Question | Finding |
|----------|---------|
| Handler location (`Raavi.Wiki/Application/AgentOperations/`) | **Correct.** Tasks are part of the Wiki feature module in this codebase (`TaskService` lives in `Raavi.Wiki`; domain `Tasks` namespace in `Raavi.Domain`). Wiki does **not** reference another feature module for tasks. |
| Who owns handlers? | **Wiki module** implements `IAgentOperationHandler` for `task.*` types, same as `wiki.page.*`. **Raavi.Agents** owns orchestration only (`agent.Operations`, Prepare/Approve/Commit). |
| Business logic | Handlers delegate exclusively to existing application services (`TaskService`, `TaskTransitionService`, `TaskCollaborationService`, `TaskTimeService`). No duplicated rules in MCP. |
| Module boundaries | No new cross-module references. `Raavi.Agents` ← contract types in `Raavi.Application.Abstractions.Agents`; Wiki registers handlers via DI. Consistent with ADR-061 and wiki page handlers. **No file moves required.** |

### Residual design note

Some validations (e.g. invalid `parentTaskId` on **create**) run at **commit** via `TaskService`, not at **prepare** preview. Approvers may see a pending operation that will fail on commit. Documented under risks; optional follow-up is to deepen read-only validation in `PreviewAsync` without duplicating rules.

---

## Tests added (API integration, LocalDB)

New suite: `Raavi.Tests.Agents.TaskAgentOperationHardeningTests` (**13 tests** — includes mandatory-checklist transition gate).

| Area | Tests |
|------|-------|
| Security | Permission revoked before commit; PAT cannot approve/reject task ops; cross-tenant isolation; viewer cannot prepare update/assign; expired approval |
| Business | Invalid parent / cycle / max depth (commit → `Failed` + error code); transition blocked by mandatory checklist + open children; assign multiple Responsible + invalid user; time log + `actualSpentMatchesEntries` + commit idempotency + correct `userId` |
| Integration | Task prepare emits requester notification (`agent.*`) |

**Existing** task agent coverage (unchanged): `TaskAgentOperationTests` (**6**), plus shared agent suite (`AgentOperationPatTests`, `AgentOperationSecurityTests`, wiki agent tests) exercising the same `AgentOperationService` pipeline.

**MCP:** `mcp npm test` **21/21** (schema/profile; mock Raavi HTTP — **not** live task API).

**Live tenant E2E:** **not run.**

---

## Test execution summary

| Suite | Result |
|-------|--------|
| `dotnet test --filter FullyQualifiedName~Raavi.Tests.Agents` | **36/36 pass** |
| `mcp npm test` | **21/21 pass** |
| Live MCP Prepare → Approve → Commit on tenant | **Pending** |

### Mapping to requested scenarios

| # | Scenario | Coverage |
|---|----------|----------|
| 1 | Permission revoked Prepare→Commit | **New** hardening test |
| 2 | PAT cannot approve/reject | **New** (task); existing `AgentOperationPatTests` (wiki) |
| 3 | Cross-tenant | **New** (task + foreign prepare) |
| 4–5 | Unauthorized update/assign | **New** viewer tests |
| 6 | Expired approval | **New** |
| 7 | Duplicate commit | **Existing** `TaskAgentOperationTests.Duplicate_commit_is_idempotent` |
| 8 | Concurrent commit | **Existing** `WikiPageUpdateAgentOperationTests` (shared `CommitAsync`); task-specific parallel run not added (same orchestrator) |
| 9–16 | Task business rules via agent | **New** hardening tests (incl. mandatory checklist via transition) + unchanged direct `TaskTests` |
| 17 | Permission revocation | **New** (#1) |

---

## MCP / approval integration

| Check | Status |
|-------|--------|
| Errors surfaced as Problem+JSON (`code` field) | Yes — MCP client maps HTTP errors to tool text |
| Conflicts need new Prepare after stale revision | Yes — `precondition.failed` on commit |
| Commit has no business body | Yes — `POST …/commit` with empty payload |
| Args bound via hash at prepare | Yes — `AgentOperationService` |
| Approval Center task previews | Yes — Phase 3b UI + preview JSON from handlers |
| Notifications | Yes — requester-only; task prepare covered by new notification test |
| History (`Failed` + `errorCode`) | Yes — open-children transition test asserts `errorCode` |

---

## Security findings

- No architectural isolation breach identified.
- PAT approval gate and cross-tenant operation listing behave as for wiki operations.
- Commit re-checks task permissions (revoked edit → 403).

---

## Remaining risks

1. **Prepare-time validation gap** for some create/update/assign rules (failure deferred to commit after approval).
2. **Max assignee count** — no product cap in `TaskService`; not applicable to automated agent tests.
3. **Live MCP E2E** still pending.
4. **Concurrent** double-commit for `task.*` relies on shared agent orchestration tests (wiki parallel commit).

---

## Phase 3b acceptance

**Conditionally accepted** for on-prem use: architecture and security pipeline match wiki agent operations; automated API coverage materially expanded. Recommend treating **prepare-time business validation** as a small follow-up before calling 3b “closed.”

---

## Phase 3c recommendation

Proceed with **calendar write** agent operations using the same handler placement (`Raavi.Wiki` / calendar services) and expand Approval Center previews; reuse hardening test patterns from this report.