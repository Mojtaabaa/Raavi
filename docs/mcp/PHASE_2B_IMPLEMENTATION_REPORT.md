# Phase 2b — Implementation report (2026-11-28)

## Summary

Phase 2b extends the shared **ADR-061** agent-operation platform with `wiki.page.update`, PAT approval regression tests, Approval Center UX/navigation, and MCP `update_page`. No parallel approval store; no Phase 3 work.

**Recommendation:** Phase 2 is **acceptable for production use** for MCP **create + update** flows with the documented limitations below. Remaining Phase 2 polish: `wiki.page.move`, `wiki.page.label.add`, pending-approval **notifications**, Approval Center **history** tab, live MCP E2E (non-mock).

---

## 1. Implemented functionality

| Area | Detail |
|------|--------|
| `wiki.page.update` | `WikiPageUpdateAgentOperationHandler` — binds `expectedRevision` at prepare, `DocumentDiff` preview, commit via `PageService.UpdateAsync` |
| PAT security | `AgentOperationPatTests` — PAT prepare/commit OK; approve/reject → `403 agent.approval_requires_session` |
| Update scenarios | `WikiPageUpdateAgentOperationTests` — round-trip, reject/expired, stale revision, idempotent/concurrent commit, invalid body, cross-tenant 404, archived page, PAT path |
| Navigation | Profile → **Agent operation approvals** link (`/me/agent-approvals`), fa/en |
| Approval UI | Structured before/after for page updates (title, plain-text body, revision) |
| MCP | `update_page` tool + `agent-operations.test.ts` |
| Commit expiry | `agent.expired` on commit returns **409 Conflict** (consistent with tests) |

---

## 2. Files and components changed

| Path | Change |
|------|--------|
| `backend/Raavi.Wiki/Application/AgentOperations/WikiPageUpdateAgentOperationHandler.cs` | New handler |
| `backend/Raavi.Wiki/WikiModule.cs` | DI registration |
| `backend/Raavi.Agents/Application/AgentOperationService.cs` | Expired commit → `ErrorKind.Conflict` |
| `backend/Raavi.Tests/Agents/*.cs` | PAT + update test suites |
| `backend/Raavi.Tests/Infrastructure/Browser.cs` | `BearerClient` for PAT HTTP |
| `backend/Raavi.Tests/Identity/IdentityTestKit.cs` | `CreatePatAsync` |
| `frontend/src/modules/identity/views/ProfileView.vue` | Nav link |
| `frontend/src/modules/identity/views/AgentApprovalsView.vue` | Update preview UI |
| `frontend/src/core/i18n/messages/{en,fa}.json` | Strings |
| `mcp/src/agent-operations/tools.ts`, `profiles.ts` | `update_page` |
| `mcp/src/agent-operations.test.ts` | MCP tests |

---

## 3. API and MCP

- **Operation type:** `wiki.page.update`
- **Prepare arguments (client):** `{ pageId, title, body, changeSummary? }` — server adds `expectedRevision`.
- **MCP tool:** `update_page` (KnowledgeEditor profile) → `POST /api/v1/agent-operations/prepare` with `wiki.page.update`.
- No new REST routes beyond existing agent-operations surface.

---

## 4. Security and authorization

| Phase | Identity | Permission check |
|-------|----------|-------------------|
| **Prepare** | PAT or session (requester) | Handler `NormalizeArgumentsAsync` / `PreviewAsync` → `PageService.GetAsync`, `CanEdit` |
| **Approve / Reject** | Session only; **requester only** | Orchestrator; PAT blocked (`raavi:pat_id`) |
| **Commit** | PAT or session (**same requester**) | Handler `CommitAsync` → `UpdateAsync` with stored `expectedRevision`; **no elevation** from approval |

Approval does not grant the requester rights they lacked at prepare time. Commit re-runs wiki authorization and revision checks.

---

## 5. Revision / concurrency

- `expectedRevision` captured from live page at **prepare** (not client-supplied).
- **Commit** calls `PageService.UpdateAsync(pageId, expectedRevision, …)`; mismatch → `precondition.failed` (no auto-rebase).
- **Idempotent commit:** serializable transaction; second commit returns stored result.
- Concurrent commits: tested (at least one success; no double version apply).

---

## 6. Automated test results (executed)

| Suite | Result |
|-------|--------|
| `dotnet test --filter FullyQualifiedName~Raavi.Tests.Agents` | **14/14 pass** |
| `mcp npm test` | **18/18 pass** |
| `frontend npm run build` | **pass** |
| `dotnet build Raavi.slnx` | **pass** |
| Live tenant MCP E2E | **not run** (no credentials in CI) |

---

## 7. Notifications and history (assessment only)

**Notifications:** `NotificationService` (Wiki) delivers in-app/email/push for comments, watches, tasks, etc. There is **no** event today for `agent.Operations` entering `PendingApproval`.

**Smallest later integration:**

1. After successful `PrepareAsync` save, enqueue a user-targeted notification (type e.g. `agent.operation.pending`, deep link `/me/agent-approvals`).
2. Reuse existing preference gates (`emailEnabled`, `browserPush`).
3. Optional: notify on `Committed`/`Failed` for the requester’s MCP client (out of band).

**History view:** `GET /api/v1/agent-operations?status=` already supports filtering; persistence retains all statuses and timestamps. UI currently requests `PendingApproval` only — a status filter (or “Recent”) needs no schema change.

---

## 8. Known limitations

- No `wiki.page.move` / `wiki.page.label.add` handlers yet.
- No push/email when a prepare completes.
- Approval Center shows pending only (no history).
- MCP integration tests use schema/profile checks; **mock** HTTP server does not exercise full prepare→approve→commit.
- Delegate approval (another user approves on behalf of requester) not supported — by design in ADR-061.

---

## 9. Remaining Phase 2 work (priority)

1. Notifications on `PendingApproval` (small Wiki or Agents hook).
2. Approval Center history + optional status filter.
3. `wiki.page.move` (ETag + target validation).
4. `wiki.page.label.add`.
5. Live MCP E2E script against sandbox tenant.

---

## 10. Phase 2 completion verdict

| Criterion | Status |
|-----------|--------|
| Shared infrastructure | **Complete** |
| Secure create + update | **Complete** |
| PAT cannot approve | **Tested** |
| UX sufficient for update decisions | **Adequate** (plain-text diff; not full rich editor diff) |
| Full Phase 2 catalog (move, label, notify) | **Open** |

**Verdict:** Phase **2b objectives met**. Mark **Phase 2 “feature complete”** only after notifications + move/label handlers (or explicit product deferral).