# Phase 1 report (2026-11-28)

## Implemented

- Repository `mcp/` package (Node ≥ 22.18): shared core, **9 read-only knowledge tools**, 2 resource templates, profile gating (`KnowledgeReader` default).
- **STDIO** host: `node mcp/dist/stdio.js` (logs on stderr).
- **HTTP** host: `node mcp/dist/http.js` → `GET /health`, `POST /mcp` (Streamable HTTP, bind `127.0.0.1`).
- PAT authentication via `RAAVI_PAT` or `Authorization: Bearer` on HTTP.
- Phase 0 documentation under `docs/mcp/` + **ADR-060**.

## Reused (no new business logic)

| Tool | API |
|------|-----|
| search_pages | `GET /api/v1/ai/search` |
| ask_raavi | `POST /api/v1/ai/ask` |
| get_page | `GET /api/v1/content/{id}` |
| get_page_summary | `POST /api/v1/ai/pages/{id}/summary` |
| get_space_info | `GET /api/v1/spaces/{key}` |
| get_page_tree | `GET /api/v1/spaces/{key}/tree` |
| get_related_pages | `GET /api/v1/content/{id}/relationships` |
| get_page_history | `GET /api/v1/content/{id}/versions` |
| compare_page_versions | `GET /api/v1/content/{id}/diff` |

## New files (summary)

- `docs/mcp/*`, `docs/architecture/adr/ADR-060-mcp-agent-gateway.md`
- `mcp/package.json`, `mcp/src/**`, `mcp/README.md`

## Migrations

None.

## Security

- No DB access from MCP; tenant from `RAAVI_BASE_URL` host only.
- No write tools; approval deferred to Phase 2 (`Raavi.Mcp` module).
- OAuth for remote ChatGPT clients **not** implemented (documented gap).

## Tests

```
cd mcp && npm test  → 2 pass (profiles, doc-text)
```

Live integration: requires `RAAVI_TEST_BASE_URL` + `RAAVI_TEST_PAT` (manual; see TEST_STRATEGY).

## Build

```
cd mcp && npm run build  → OK
```

Backend: unchanged; no regression build required for Phase 1.

## Known limitations

- No MCP OAuth; PAT only.
- `ProjectManager` profile was empty in Phase 1; Phase 3a adds task/calendar read tools (`PHASE_3_IMPLEMENTATION_REPORT.md`).
- Prompt Hub not wired to MCP prompts in Phase 1 (documented in PROMPT_CATALOG).
- HTTP host listens localhost only; operator proxies to tenant `/mcp`.
- Composite / admin / write tools not registered.

## Recommended next phase

**Phase 2:** `Raavi.Mcp` persistence, Approval Center UI, prepare/commit tools, wiki write tools with server approval.