# Phase 2c — Implementation report (2026-11-28)

## Summary

Phase 2c completes the **MCP Phase 2** agent-operation platform: lifecycle notifications, Approval Center history, `wiki.page.move`, `wiki.page.label.add`, and approval-policy documentation. No Phase 3 work.

**Live MCP E2E:** not executed (no sandbox credentials in CI). See §7 for a repeatable procedure.

**Phase 2 recommendation:** Feature-complete for on-prem MCP **create / update / move / label** with requester-only approval, notifications, and history. Optional follow-up: live E2E script, email templates tuned for `agent.*` kinds.

---

## 1. Implemented

| Area | Detail |
|------|--------|
| Notifications | `IAgentOperationNotifier` + `WikiAgentOperationNotifier`; phases pending/approved/rejected/expired/committed/failed/cancelled; idempotent `(EventId, RecipientId)`; failures logged, never roll back operations |
| Recipients | **Requester only** (ADR-061); deep link `/me/agent-approvals` in bell + emailer |
| History UI | Status filter, pagination, outcome/error columns, move/label previews |
| `wiki.page.move` | `WikiPageMoveAgentOperationHandler` — revision-bound, cycle check, `PageService.MoveAsync` |
| `wiki.page.label.add` | `WikiPageLabelAddAgentOperationHandler` — `PageService.AddLabelAsync` (idempotent if label exists) |
| MCP | `move_page`, `add_page_label` tools |
| Policy doc | [APPROVAL_POLICY.md](./APPROVAL_POLICY.md) — future delegated approval / executor |

---

## 2. API changes

- `GET /api/v1/agent-operations?status=&skip=&take=` → `{ items, total }`
- `AgentOperationDto` adds `rejectedAt`, `cancelledAt`, `errorCode`, `result`

---

## 3. Tests executed

| Suite | Result |
|-------|--------|
| `dotnet test --filter FullyQualifiedName~Raavi.Tests.Agents` | **17/17 pass** |
| `mcp npm test` | **18/18 pass** |
| `frontend npm run build` | **pass** |
| Live tenant E2E | **Pending** |

---

## 4. Live E2E procedure (when credentials available)

1. `cd mcp && RAAVI_BASE_URL=https://<tenant-host> RAAVI_PAT=<token> RAAVI_MCP_PROFILE=KnowledgeEditor npm start`
2. `create_page` → note `operationId`
3. Browser: sign in → `/me/agent-approvals` → approve
4. `commit_agent_operation`
5. Repeat for `update_page`, `move_page`, `add_page_label`
6. Verify rejection, expiry (short TTL sandbox config), duplicate commit idempotency

Do not log PAT or document bodies.

---

## 5. Files (principal)

- `Raavi.Application/Abstractions/Agents/IAgentOperationNotifier.cs`
- `Raavi.Wiki/Application/AgentOperations/WikiAgentOperationNotifier.cs`
- `Raavi.Wiki/Application/AgentOperations/WikiPageMoveAgentOperationHandler.cs`
- `Raavi.Wiki/Application/AgentOperations/WikiPageLabelAddAgentOperationHandler.cs`
- `Raavi.Agents/Application/AgentOperationService.cs`
- `frontend/.../AgentApprovalsView.vue`, `NotificationBell.vue`
- `mcp/src/agent-operations/tools.ts`

---

## 6. Known limitations

- Email subject lines for `agent.*` use generic notification template fallbacks unless extended further.
- Expiry persistence on list-only views is best-effort (notify on read/commit paths).
- Delegated approvers not implemented (documented only).