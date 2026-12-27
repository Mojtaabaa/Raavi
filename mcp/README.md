# raavi-mcp

Model Context Protocol gateway for [Raavi](../README.md). Knowledge, task, and calendar tools over existing `/api/v1` with Personal Access Token auth (see `docs/mcp/` for phases).

Documentation: [`docs/mcp/`](../docs/mcp/README.md).

## Build

```powershell
cd mcp
npm ci
npm run build
npm test
```

## STDIO

```powershell
$env:RAAVI_BASE_URL="https://your-tenant"
$env:RAAVI_PAT="…"
node dist/stdio.js
```

## HTTP

```powershell
$env:RAAVI_MCP_HTTP_PORT="7823"
node dist/http.js
```

`POST http://127.0.0.1:7823/mcp` with optional `Authorization: Bearer` (overrides `RAAVI_PAT`).

## Profiles

`RAAVI_MCP_PROFILE` — default `KnowledgeReader` (knowledge read tools). `KnowledgeEditor` adds wiki write/approval tools. `ProjectManager` exposes task + calendar read tools (requires tenant Tasks/Calendar features). `GovernanceAgent` adds maintenance, review-due composites, and governance writes (ADR-061).

## Governance smoke (live / production)

Read-only checks for `GovernanceAgent` (no writes):

```powershell
$env:RAAVI_VERIFY_BASE_URL="https://your-tenant"
$env:RAAVI_VERIFY_PAT="…"
npm run smoke:governance
```

Optional `RAAVI_VERIFY_PAGE_ID` for `page_knowledge_quality`. Results: `governance-smoke-results.json` (no secrets).