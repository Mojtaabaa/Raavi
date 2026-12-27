# Jira connector live verification

Use this checklist after deploying Raavi against a real Jira Cloud or Data Center instance. In-process fakes in CI do not substitute for these steps.

## Prerequisites

- A Jira issue connector configured under **Administration → Integrations → Issue connectors** with a PAT or API token that can browse projects and create issues.
- A Raavi workspace member account (not only the administrator).

## Steps

1. **List projects** — `GET /api/v1/integrations/jira/connectors/{id}/projects` returns at least one project.
2. **Create meta** — `GET .../createmeta?project=KEY&issuetype=...` returns required fields for a task/story type.
3. **Create issue** — from a wiki page or task panel, create a linked Jira issue; confirm it appears in Jira.
4. **Refresh link** — use **Refresh** on the link; status/summary updates in Raavi.
5. **Remote link** — optional: verify `UpsertRemoteLinkAsync` from automation if enabled.

## Automation

Run `deployment/scripts/Verify-JiraConnector.ps1` on a machine that can reach both Raavi and Jira. Set `-RaaviBaseUrl`, `-TenantSlug`, `-ConnectorId`, `-BearerToken`, and optionally `-JiraBaseUrl` as documented in the script header. The script covers checklist steps 1–2 (projects, createmeta via the first project and issue type). Steps 3–5 remain manual UI checks (create issue, refresh link, remote link).

Record failures with HTTP status, correlation id from Raavi logs, and Jira response body (redact tokens).