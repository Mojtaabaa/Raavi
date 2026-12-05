# Test strategy

## Unit (`mcp/tests/`)

- Tool input schema validation (Zod)
- Profile filters (tool visibility)
- Error mapping to categories
- RaaviClient URL building (no tenant id in path injection)

## Integration

- **Mock fetch:** handlers return frozen JSON
- **Live (optional):** `RAAVI_TEST_BASE_URL` + `RAAVI_TEST_PAT` — skipped if unset; run in CI only when configured

## Security (mandatory scenarios)

| Case | Expected |
|------|----------|
| No PAT | `AUTHENTICATION_REQUIRED` |
| Invalid PAT | `ACCESS_DENIED` |
| Private page id | `RESOURCE_NOT_FOUND` (API 404) |
| Disabled tool profile | tool not in `list_tools` |
| Write tool | absent in Phase 1 |

Cross-tenant: use two PATs on two hosts in manual QA until `Raavi.Tests` MCP module exists (Phase 2).

## Client compatibility

Manual checklist: Cursor STDIO, remote HTTP with `mcp-remote` or compatible client — document results in release notes; do not claim untested clients.

## Pre-production requirements (MCP Phases 2–3)

Before general on-prem production rollout of agent write tools (tasks, calendar, wiki pages), complete:

| # | Requirement | Notes |
|---|-------------|--------|
| 1 | **Live MCP E2E** | `cd mcp && npm run e2e:agent-writes` with `RAAVI_E2E_BASE_URL` + `RAAVI_E2E_PAT` (+ `RAAVI_E2E_SPACE_KEY`); human approve step documented in [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md). **Recommended before Jira pilots:** one DeveloperAgent Jira write (link or create) against real Jira. |
| 2 | **`calendarId` create grant** | **Done:** `CalendarEventCreateAgentOperationHandler` calls `EnsureCanCreateOnCalendarAsync`; tests in `CalendarAgentOperationCalendarIdGrantTests` (6). |

Phase 4a read tools are mock-tested in `mcp npm test`; live smoke for GovernanceAgent/DeveloperAgent profiles is recommended before pilots that rely on connector search.