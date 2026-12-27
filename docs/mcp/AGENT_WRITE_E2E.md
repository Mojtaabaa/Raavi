# Agent write — live E2E (pre-production)

Approvals **cannot** be automated with PAT (ADR-061). This harness automates **prepare** and **commit** only; a human approves in the SPA.

## Prerequisites

- Running Raavi API (+ SPA for approval UI)
- PAT for a user with permissions for the chosen scenario (task create, calendar create, page edit for labels)
- Tasks and calendar modules enabled on the workspace

## Run

```bash
cd mcp
set RAAVI_E2E_BASE_URL=http://localhost:5180
set RAAVI_E2E_APP_URL=http://localhost:5173
set RAAVI_E2E_PAT=<pat>
set RAAVI_E2E_SPACE_KEY=DEMO
node scripts/agent-write-e2e.mjs
```

PowerShell (Windows; set `RAAVI_E2E_PAT` in the session first — do not commit it):

```powershell
$env:RAAVI_E2E_PAT = '<pat>'
.\mcp\scripts\run-agent-write-e2e.ps1 -BaseUrl http://localhost:5180 -AppUrl http://localhost:5173 -SpaceKey DEMO
```

Record a successful live run in `docs/mcp/TENANT_E2E_RECORD.md` (copy per tenant) when closing **P0.02**.

Scenarios:

| `RAAVI_E2E_SCENARIO` | Extra env | `operationType` |
|----------------------|-----------|-----------------|
| `task` (default) | `RAAVI_E2E_SPACE_KEY` | `task.create` |
| `calendar` | `RAAVI_E2E_SPACE_KEY` | `calendar.event.create` |
| `wiki-label` | `RAAVI_E2E_PAGE_ID` | `wiki.page.label.add` |
| `all` | both space + page | runs all above |

When the script pauses, sign in **as the same user who owns the PAT**, open `/me/agent-approvals`, approve the pending operation, then wait — the script polls and **commit**s automatically.

Output: `mcp/agent-write-e2e-results.json` (no secrets).

## Jira (DeveloperAgent)

No scripted Jira E2E yet — use MCP `create_jira_issue` or `link_jira_issue_to_page` manually with the same prepare → approve → commit flow after this harness succeeds for task/calendar.

## Closure status

| Checklist item | Status |
|----------------|--------|
| Harness script | **Done** (`mcp/scripts/agent-write-e2e.mjs`) |
| In-process mirror (PAT → session approve → PAT commit) | **Done** (`Raavi.Tests/Agents/AgentWriteE2EHarnessTests.cs`) — task, calendar, `wiki.page.create`, `wiki.page.label.add` |
| Executed on a live tenant | Operator responsibility (record date in tenant runbook) |
| Jira pilot write | Manual MCP flow |

See [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md), [PHASE_4B_CLOSURE.md](PHASE_4B_CLOSURE.md).