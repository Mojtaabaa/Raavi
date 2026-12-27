# Phase 4a — Governance & integration read tools (2026-11-28)

## Scope

Read-only MCP adapters for knowledge governance scanners and issue connectors. **No** new backend APIs; **no** agent-operation writes in 4a.

## Tools

| Tool | Profile(s) | API |
|------|------------|-----|
| `get_knowledge_maintenance` | GovernanceAgent | `GET /admin/knowledge-maintenance` |
| `get_content_review_due` | GovernanceAgent | `GET /content/review-due` |
| `get_page_governance` | GovernanceAgent | `GET /content/{id}` (governance slice) |
| `list_issue_connectors` | GovernanceAgent, DeveloperAgent | `GET /integrations/issues/connectors` |
| `lookup_external_issue` | GovernanceAgent, DeveloperAgent | `GET /integrations/issues/lookup` |
| `search_jira_issues` | GovernanceAgent, DeveloperAgent | `GET /integrations/jira/connectors/{id}/search` |
| `get_page_jira_links` | GovernanceAgent, DeveloperAgent | `GET /pages/{pageId}/jira-links` |

## Code

- `mcp/src/governance/tools.ts`
- `mcp/src/integrations/tools.ts`
- `mcp/src/profiles.ts` — `GovernanceAgent`, `DeveloperAgent` expanded

## Tests

| Suite | Result |
|-------|--------|
| `mcp npm test` | **23/23** (mock HTTP + profile tests) |
| `phase4-profiles.test.ts` | profile wiring |

Live connector/Jira calls: **not run** (requires real connector + PAT).

## Deferred (Phase 4b+)

- `create_knowledge_relation` agent operation
- Issue link/create via approval pipeline
- `search_decisions` / knowledge gaps entities