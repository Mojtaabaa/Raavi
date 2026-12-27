# Approval model (platform-wide, Phase 2+)

**Authoritative design:** [ADR-061](../architecture/adr/ADR-061-agent-operation-approval.md) — shared by MCP, integrations, and future agents. **Not** an MCP-only store.

## States

`PendingApproval` → `Approved` | `Rejected` | `Expired` | `Cancelled`  
`Approved` → `Committed` | `Failed`

## Prepare

1. Authenticate (PAT or session).
2. Resolve `IAgentOperationHandler` for `operationType`.
3. Normalize and hash arguments.
4. Handler runs **read-only** preview (existing services).
5. Insert `agent.Operations` (RLS).
6. Return `{ operationId, summary, preview, expiresAt }` — **no mutation**.

## Notifications (Phase 2c)

In-app notifications (`agent.*` kinds) go to the **requester only** when an operation is prepared, approved, rejected, expired, committed, failed, or cancelled. No sensitive payloads; bell links to `/me/agent-approvals`.

## Approve (Raavi SPA)

- Route: **My account → Agent operation approvals** (`/me/agent-approvals`) — linked from the profile page; supports status filter and history (committed, failed, etc.).
- Only **RequestedByUserId** may approve/reject (interactive session + antiforgery). **PAT Bearer requests are rejected** (`agent.approval_requires_session`).
- Agents cannot approve via MCP tools.

## Commit

`POST /api/v1/agent-operations/{id}/commit` (PAT after approval):

1. Status `Approved`, not expired, hash unchanged.
2. Handler `CommitAsync` → existing Application services.
3. Idempotency by `operationId`.

## MCP tools (thin REST clients)

| Tool | Role |
|------|------|
| `prepare_agent_operation` | Generic prepare |
| `create_page` | Prepare `wiki.page.create` |
| `update_page` | Prepare `wiki.page.update` (revision bound at prepare) |
| `move_page` | Prepare `wiki.page.move` (revision + hierarchy validated at prepare) |
| `add_page_label` | Prepare `wiki.page.label.add` |
| `create_task` … `log_task_time` | Prepare matching `task.*` types (ProjectManager) |
| `create_knowledge_relation` … `update_page_governance` | Prepare `content.*` types (GovernanceAgent / KnowledgeEditor) |
| `link_jira_issue_to_page` … `create_jira_issue` | Prepare `jira.page.*` types (DeveloperAgent) |
| `get_agent_operation` | Read status |
| `commit_agent_operation` | Commit after UI approval |
| `cancel_agent_operation` | Cancel pending/approved |

## Persistence

Schema **`agent`**, table **`Operations`** — `Raavi.Agents` module (`ITenantOwned`).

## Distinction from page approvals (ADR-032)

Page approvals govern **publish/review** of existing content. Agent operations govern **autonomous mutation requests** from external actors.