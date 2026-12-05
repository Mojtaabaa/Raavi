# Phase 6 — MCP administration

**Date:** 2026-11-29  
**Status:** Implemented (admin API, MCP tools, tenant admin UI)

## Scope delivered

| Area | Deliverable |
|------|-------------|
| Backend | `GET /api/v1/admin/agent-operations/summary?days=` (tenant administrator, RLS) |
| MCP | `AdminAgent` profile tools: `get_indexing_status`, `get_platform_health`, `get_agent_operations_summary` |
| SPA | `/admin/mcp` — aggregates, index snapshot, deployment hints |
| Tests | `AgentOperationAnalyticsTests`, `mcp/src/phase6-profiles.test.ts` |

## MCP AdminAgent tools

| Tool | REST |
|------|------|
| `get_indexing_status` | `GET /api/v1/ai/index` |
| `get_platform_health` | `GET /health/status` (sanitized client-side) |
| `get_agent_operations_summary` | `GET /api/v1/admin/agent-operations/summary` |

Enable with `RAAVI_MCP_PROFILE=AdminAgent`. Effective permission still comes from Raavi (403 for non-admins).

## Operator UI

**Administration → MCP agents** (`McpAdminView.vue`):

- Status / channel / operation-type tables (default 30 days)
- Link to AI settings for index maintenance
- Static deployment notes (profiles, PAT)

## Deferred (unchanged)

- MCP OAuth / remote registration
- PAT logical scopes column
- In-app MCP HTTP listener management (operator deploys `mcp/dist/http.js` + reverse proxy)
- Prompt Hub MCP prompts

## Verification

```powershell
cd backend && dotnet test Raavi.slnx --filter "FullyQualifiedName~AgentOperationAnalyticsTests"
cd mcp && npm test
cd frontend && npm run build && npm test
```