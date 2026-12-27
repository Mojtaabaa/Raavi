# Phase 5 — Composite MCP tools (2026-11-29)

**Scope (5a):** read-only composite tools in `mcp/src/composite/` — no new backend endpoints, no writes, no approval store.

## Tools

| Tool | REST slices |
|------|-------------|
| `analyze_project_context` | `GET /spaces/{key}`, tree, tasks board, calendar occurrences |
| `review_knowledge_quality` | `GET /admin/knowledge-maintenance`, `GET /content/review-due` |
| `project_status_report` | tasks board, workload, optional `GET pages/{id}/jira-links`, `POST ai/pages/{id}/summary` |
| `doc_vs_jira_coverage` | page Jira links + Jira connector search + key-set diff |

## Behaviour

- Each slice uses existing `RaaviClient` + PAT permissions.
- Failures on one slice become `partialErrors`; other slices still return (unless the handler itself throws).
- Optional flags skip tasks/calendar in `analyze_project_context`; optional `pageId` on status report.

## Profiles

| Profile | Composites |
|---------|------------|
| ProjectManager | `analyze_project_context`, `project_status_report` |
| GovernanceAgent | `review_knowledge_quality`, `doc_vs_jira_coverage` |
| DeveloperAgent | `doc_vs_jira_coverage` |

## Tests

- `mcp/src/composite/tools.test.ts` — `formatComposite`
- `mcp/src/phase5-profiles.test.ts` — profile wiring
- Existing MCP integration tests updated for ProjectManager tool count (+2).

## Phase 5b — knowledge quality (2026-11-29)

| Tool | Purpose |
|------|---------|
| `missing_knowledge_links` | Maintenance scan + per-page `GET …/relationships`; emit `linkGaps` where near-duplicates lack `RelatedTo` |
| `page_knowledge_quality` | One page: governance + relationships |
| `batch_review_due_knowledge_quality` | `GET /content/review-due` then governance + relationships per page (default detail cap 25) |

### Production smoke (GovernanceAgent)

```powershell
cd mcp
npm run build
$env:RAAVI_VERIFY_BASE_URL="https://<tenant-host>"
$env:RAAVI_VERIFY_PAT="<PAT>"
npm run smoke:governance
```

Artifacts: `mcp/governance-smoke-results.json` (no secrets). See `mcp/scripts/governance-smoke.mjs`.

Writes still use atomic `create_knowledge_relation` + Approval Center (ADR-061).

## Deferred (5c+)
- Composite **write** bundles (still require atomic prepare → approve → commit per ADR-061)
- Prompt Hub MCP composites