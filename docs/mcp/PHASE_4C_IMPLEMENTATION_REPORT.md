# Phase 4c — Task↔Jira agent operations (2026-11-29)

Mirrors Phase 4b.2 page Jira writes for **tasks** via ADR-061 (`TaskIssueLinkService`).

## Backend

| Operation type | Handler |
|----------------|---------|
| `jira.task.link` | `JiraTaskLinkAgentOperationHandler` |
| `jira.task.unlink` | `JiraTaskUnlinkAgentOperationHandler` |
| `jira.task.issue.create` | `JiraTaskIssueCreateAgentOperationHandler` |

Agent prepare methods on `TaskIssueLinkService`: `ValidateLinkExistingForAgentAsync`, `ValidateUnlinkForAgentAsync`, `ValidateCreateIssueForAgentAsync`.

## MCP

| Tool | Profile |
|------|---------|
| `link_jira_issue_to_task` | ProjectManager |
| `unlink_jira_issue_from_task` | ProjectManager |
| `create_jira_issue_for_task` | ProjectManager |

DeveloperAgent unchanged (page Jira only).

## UI

`AgentApprovalsView` Jira previews accept `taskTitle` or `pageTitle`.

## Tests

`Raavi.Tests.Agents.TaskJiraAgentOperationTests` — create / link / unlink round-trip with fake Jira HTTP.

## Live E2E

Still operator-driven after tenant + PAT bootstrap ([AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md), [LIVE_E2E_ENVIRONMENT_READINESS.md](LIVE_E2E_ENVIRONMENT_READINESS.md)).