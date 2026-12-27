# Phase 6.5 — MCP operator runbook (pre-production closure)

**Status:** 2026-12-06 — required before broad agent rollout on production tenants.

## Approval lifecycle (quick reference)

| State | Meaning | Operator action |
|-------|---------|-------------------|
| `PendingApproval` | Prepared, waiting for user | Requester opens **Me → Agent approvals**, approves or rejects |
| `Approved` | Human approved | MCP client calls `commit_agent_operation` with same PAT as prepare |
| `Expired` | Past `expiresAt` | Re-prepare; no commit |
| `Rejected` / `Cancelled` | Closed | No commit |
| `Committed` / `Failed` | Terminal | Inspect `errorCode` on failure |

**Rules (ADR-061):** PAT cannot approve/reject. Commit runs as **requester** with fresh permission checks. Approval does not grant new rights.

## Failed commit

1. Read API `detail` / `errorCode` on commit response.
2. `agent.expired` → prepare again.
3. `etag` / revision mismatch → page or custom fields changed; refresh args and prepare.
4. `content.not_found` / `403` → PAT user lost access; fix grants or use another identity.
5. Jira partial failure: see [PHASE_4B_2_IMPLEMENTATION_REPORT.md](PHASE_4B_2_IMPLEMENTATION_REPORT.md) — issue may exist in Jira without Raavi link; reconcile manually.

## Jira create from agent

- Preview shows project, type, summary. After commit, verify **page/task Jira links** in UI.
- If commit failed after upstream create, do not blindly retry create — lookup issue in Jira first.

## Expiry and housekeeping

- Default expiry is configured server-side; users see countdown in Approval Center.
- Workers are not required for agent operations (API + SQL only).

## Live verification checklist

Run on **one pilot tenant** with real PAT and IIS/proxy to MCP HTTP if used:

| # | Step | Pass |
|---|------|------|
| 1 | `dotnet test --filter AgentWriteE2EHarnessTests` | In-process prepare/approve/commit |
| 2 | `cd mcp && npm run e2e:agent-writes` (API + SPA up) | Human approve when prompted |
| 3 | `npm run smoke:governance` | GovernanceAgent composite reads |
| 4 | `/admin/mcp` shows gateway + analytics | Tenant admin |
| 5 | Revoked PAT → MCP tools return auth error | No data leak |

Document pass/fail in [TENANT_E2E_RECORD.md](TENANT_E2E_RECORD.md).

## Deployment reminders

- MCP HTTP: `node mcp/dist/http.js` behind reverse proxy to `/mcp`; same tenant host as API.
- Profile: `RAAVI_MCP_PROFILE` (default `KnowledgeReader`).
- Never log PAT or full page bodies ([SECURITY_MODEL.md](SECURITY_MODEL.md)).