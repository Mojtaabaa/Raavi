# Jira instance QA checklist

Use an administrator account and a connector with a PAT scoped for issue read/write.

1. **Connector** — Save base URL and token; run issue lookup from the connectors admin (e.g. `PROJ-1`).
2. **Create from page** — Open a wiki page → Jira panel → Create; pick project/type, optional extra fields, publish link + remote link.
3. **Link existing** — Search by key or summary; link with optional text quote; use “Show selected text”.
4. **Task panel** — Same create/link flow on a task.
5. **Cloud vs DC** — Cloud hosts should hit `/rest/api/3/*`; DC should stay on `/rest/api/2/*` (network tab).
6. **Failure cases** — Revoked token → generic error; wrong project → validation message from Jira.

Record connector id, project key, and one issue key per environment when signing off.