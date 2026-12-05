# Phase 2 final verification report

**Date:** 2026-11-28  
**Scope:** ADR-061 `Raavi.Agents` platform approval (not MCP-only). **No Phase 3.** No additional wiki handlers implemented.

## 1. What is implemented

| Layer | Deliverable |
|--------|-------------|
| **ADR** | [ADR-061](../architecture/adr/ADR-061-agent-operation-approval.md) — shared `agent.Operations`, handler registry |
| **Backend** | `Raavi.Agents`: Prepare / Approve / Reject / Cancel / Commit; migration + RLS on `agent.Operations` |
| **Wiki handler** | `wiki.page.create` → `PageService.CreateAsync` |
| **API** | `POST /api/v1/agent-operations/prepare`, `GET …`, `POST …/{id}/approve|reject|cancel|commit` |
| **SPA** | `/me/agent-approvals` — summary, type, channel, client, dates, JSON preview |
| **MCP** | `prepare_agent_operation`, `create_page`, `get/commit/cancel_agent_operation` (REST clients; no local approval) |
| **Hardening (this pass)** | Approve/Reject **session-only** (blocks PAT); commit expiry for Approved ops; Serializable transaction + commit idempotency |

## 2. What was tested (executed)

| Suite | Result | Notes |
|--------|--------|-------|
| `Raavi.Tests.Agents.*` (6 tests) | **Pass** | Round-trip, cross-user 404, reject/cancel gates, double-commit idempotency |
| `mcp npm test` (15 tests) | **Pass** | Phase 1.1 protocol + profiles (no agent-op mock API in MCP package) |
| `frontend npm run build` | **Pass** | `vue-tsc` + Vite |
| `dotnet build Raavi.slnx` | **Pass** | After hardening |
| `TenantIsolationModelTests` | **Pass** | `AgentsDbContext` entities included |
| `DependencyRulesTests` | **Pre-existing fail** | `Raavi.Wiki` → `Raavi.AI` reference (unchanged by Phase 2) |
| Full `dotnet test Raavi.slnx` | **Not re-run** | Prior baseline: IssueConnectorTests failures unrelated |
| Live tenant + MCP e2e prepare→approve→commit | **Not tested** | No `RAAVI_VERIFY_*` / PAT UI automation in CI |
| PAT cannot approve (automated) | **Not tested** | Enforced in code via `raavi:pat_id` claim; manual review |

**Mock vs integration:** Agent tests use **SqlServerFixture + real HTTP + EF migrations** (integration). MCP tests use **mock Raavi** for read tools only.

## 3. Security verification (checklist)

| # | Requirement | Status | Evidence |
|---|-------------|--------|----------|
| 1 | Tenant isolation | **Pass** | `ITenantOwned`, EF filter, RLS migration, `CurrentTenantId` on create |
| 2 | Identity from server context | **Pass** | `ICurrentUser`, PAT handler; no user/tenant in tool args |
| 3 | Agent cannot approve via PAT | **Pass (fixed)** | `AgentOperationAuth` blocks approve/reject when `raavi:pat_id` present |
| 4 | Only requester sees/acts on own ops | **Pass** | `RequestedByUserId == user.UserId`; else 404 |
| 5 | Commit uses persisted approved args | **Pass** | Args + hash from DB; handler not re-fed from client |
| 6 | Args not mutable post-approval | **Pass** | No update API; hash check on commit |
| 7 | Binding channel/type/preview/hash | **Partial** | Stored; preview hash not separate; no resource ETag on create |
| 8 | Bad states cannot commit | **Pass** | Rejected/cancelled/expired/failed; idempotent Committed |
| 9 | ETag / concurrency | **Gap (create)** | `wiki.page.create` has no entity ETag; **update/move handlers will need `expectedRevision`** |
| 10 | Cross-tenant/user non-disclosure | **Pass** | 404 for foreign user id |
| 11 | Secrets in logs/errors | **Pass (review)** | Generic agent errors; no PAT in agent code paths |

**RLS:** Present on `agent.Operations`. **Application auth remains mandatory** (requester filter, handler permission checks, session gate for approval).

## 4. Lifecycle and concurrency

| Scenario | Result |
|----------|--------|
| Pending → Approved → Committed | Tested |
| Pending → Rejected / Cancelled | Tested |
| Commit without approve | 409 Conflict |
| Double commit | **Idempotent** (same `pageId`, no second create) |
| Concurrent commit (two threads) | **Mitigated** (Serializable transaction); not stress-tested |
| Handler failure | Marks `Failed`; retry commit returns conflict |
| Expiry | Pending and **Approved** expire at `ExpiresAt` on commit/read paths |
| Audit trail | Operation row only; no separate audit module event yet |

## 5. Approval Center UX

| Element | Status |
|---------|--------|
| Summary, type, channel, client, requested, expires | **Shown** |
| Proposed change (preview JSON) | **Shown** (improved this pass) |
| Current vs proposed diff | **Gap** — text summary only for create; no diff engine |
| Post-approve status / failures | **Gap** — list is pending-only; no history tab |
| Navigation from profile | **Gap** — route exists; no menu link yet |

For **create page**, preview JSON (`spaceKey`, `title`, `publish`, `parentId`) is **adequate for a minimal decision**; update/move will need richer previews.

## 6. `wiki.page.create` end-to-end

| Step | Integration test |
|------|-------------------|
| Prepare | Pass |
| Approve (session) | Pass |
| Commit | Pass |
| Duplicate commit | Pass (one page) |
| Cross-user read | 404 Pass |
| Reject/cancel before commit | Pass |
| **MCP → API full chain** | Not automated |
| Permission denied space | Handler returns forbidden at prepare (not dedicated test) |

Permissions enforced inside `PageService` / `SpaceService` at preview and commit (fresh evaluation).

## 7. Future wiki handlers (readiness — not implemented)

| Operation | Service / API | Permissions | Validation / concurrency | Blockers |
|-----------|---------------|-------------|---------------------------|----------|
| **wiki.page.update** | `PageService.UpdateAsync(id, expectedRevision, …)` | `WikiAuthorizer` + draft/publish rules | **Requires `pageId` + `expectedRevision` + body** in args; preview via load + validation | Handler not written; MCP tool not registered |
| **wiki.page.move** | `PageService.MoveAsync(id, expectedRevision, MovePageRequest)` | View/create on target space/parent | **ETag mandatory**; tree conflicts | Same |
| **wiki.page.label.add** | `PageService.AddLabelAsync(id, name)` | View + label permission on content | Simpler; still need page existence check | Same |

No architectural blocker beyond implementing `IAgentOperationHandler` + tests per type.

## 8. Security findings

| Severity | Finding | Mitigation |
|----------|---------|------------|
| **High (fixed)** | PAT could call `/approve` (bypass “human in browser”) | Session-only approve/reject |
| **Medium (fixed)** | Approved ops past TTL could still commit | Expire Approved at `ExpiresAt` |
| **Medium (fixed)** | Double commit could create duplicate pages | Serializable tx + idempotent Committed |
| **Low** | Requester approves own operations (no delegate) | Documented; future policy for admin delegate |
| **Low** | No `agent-operation` notifications | Users must open `/me/agent-approvals` |
| **Low** | Commit idempotency returns 200 on replay (correct) | Document for MCP clients |
| **Info** | No preview hash column | Args hash covers tampering; preview is display-only |

## 9. Phase 2 acceptance

| Criterion | Verdict |
|-----------|---------|
| Platform-wide approval store | **Yes** |
| One handler production-ready | **Yes** (`wiki.page.create`) |
| Security suitable for cautious on-prem pilot | **Yes**, with documented gaps (notify, ETag on writes, menu link) |
| Safe to call “complete” for all planned P2 scope | **No** — notifications, more handlers, PAT approve test, MCP e2e were roadmap items |

**Recommendation:** Accept **infrastructure + create-page path** as **Phase 2a complete**; track **2b** for notifications, navigation, PAT regression test, `wiki.page.update`, and MCP live e2e.

## 10. Next steps (priority)

1. Add automated test: create PAT → prepare succeeds → approve returns **403**.
2. Link `/me/agent-approvals` from profile or account menu (fa/en).
3. Notification on `PendingApproval` (reuse outbox pattern).
4. Implement `wiki.page.update` handler with `expectedRevision` in stored args.
5. MCP integration test against mock agent-operations API (or extend `phase1-verify.mjs`).
6. Optional: delegate approval (separate ADR/policy).

## 11. Live tenant

**Not tested** in this run. Use read-only prepare against a test space if credentials are available; never log PATs.