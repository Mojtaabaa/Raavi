# D4 — Task↔Jira external links (Stage D)

## Delivered

- Table `integrations.TaskIssueLinks` (mirror of page links; no KnowledgeRelationships projection).
- `ITaskJiraLinkScope` (Wiki) + `TaskIssueLinkService` (Integrations) — same Jira client as pages; Remote Link targets the task URL.
- API: `GET/POST/DELETE /api/v1/tasks/{id}/jira-links` (+ create/refresh).
- **TaskLinkedJiraPanel** in the task editor.

## Verification

- `TaskIssueLinkTests.Create_and_link_jira_issue_from_task`