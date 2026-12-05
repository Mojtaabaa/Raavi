# Phase 4b.2 — Jira page agent operations (2026-11-28)

## Service mapping

| `operationType` | Handler | Commit service method | REST equivalent |
|-----------------|---------|----------------------|-----------------|
| `jira.page.link` | `JiraPageLinkAgentOperationHandler` | `PageIssueLinkService.LinkExistingAsync` | `POST /pages/{id}/jira-links` |
| `jira.page.unlink` | `JiraPageUnlinkAgentOperationHandler` | `PageIssueLinkService.UnlinkAsync` | `DELETE /pages/{id}/jira-links/{linkId}` |
| `jira.page.issue.create` | `JiraPageIssueCreateAgentOperationHandler` | `PageIssueLinkService.CreateIssueAsync` | `POST /pages/{id}/jira-links/create` |

**Preview (no Jira POST):** `ValidateLinkExistingForAgentAsync`, `ValidateUnlinkForAgentAsync`, `ValidateCreateIssueForAgentAsync` on `PageIssueLinkService` (read-only Jira `GetIssue` / `IssueTypesAsync` where needed).

## MCP tools (`DeveloperAgent` only)

| MCP tool | `operationType` |
|----------|-----------------|
| `link_jira_issue_to_page` | `jira.page.link` |
| `unlink_jira_issue_from_page` | `jira.page.unlink` |
| `create_jira_issue` | `jira.page.issue.create` |

`GovernanceAgent` does **not** receive Jira writes (reads only, unchanged).

## Authorization

- All operations: **page Edit** via `IPermissionEvaluator` (`PageIssueLinkService`).
- Connector must be enabled **Jira** (`LoadJiraAsync`).
- Link: issue must exist in Jira (prepare calls `GetIssueAsync`); duplicate active link → `jira_link.duplicate` at prepare (stricter than REST idempotent re-link).
- Create prepare: validates `projectKey`, `issueTypeId`, summary; `IssueTypesAsync` confirms type (read-only).

## Partial failure / recovery (issue create)

**Not atomic across Jira and Raavi SQL** (same as direct REST `CreateIssueAsync`):

1. Commit calls `JiraIssueClient.CreateIssueAsync` then `PersistLinkAsync`.
2. If Jira succeeds and Raavi persist fails, the operation is marked **Failed**; the Jira issue may exist without a Raavi link (operator can **link existing** manually).
3. **Agent commit idempotency:** successful commit stores `result`; repeat `commit` does not call Jira again.
4. Failed commit does not auto-retry create — user must open a new prepare after fixing the cause.

No new durable cross-system transaction was added in 4b.2.

## Tests

| Suite | Result | Notes |
|-------|--------|-------|
| `Raavi.Tests.Agents` | **77/77** | 7 new Jira agent tests |
| `PageIssueLinkTests` | **2/2** | unchanged |
| `mcp npm test` | **23/23** | mock HTTP; profile sizing |
| `frontend npm run build` | pass | Approval previews en/fa |

**Jira integration:** fake `HttpMessageHandler` (`SqlServerFixture.Tracker`) only — **no live Jira/DC**.

## Pre-production

Live MCP E2E (task + calendar + optional Jira) remains mandatory per [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md) before production agent rollout.

## Phase 4b status

**4b.1 + 4b.2 complete** for planned wiki + Jira page writes. Closure: [PHASE_4B_CLOSURE.md](PHASE_4B_CLOSURE.md).