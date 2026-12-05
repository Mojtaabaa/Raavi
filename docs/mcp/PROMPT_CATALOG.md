# Prompt catalog

## Phase 1.1 status

- **MCP prompts capability is not advertised** — `prompts/list` and `prompts/get` are **not implemented** on the server.
- **No placeholder prompts** are registered.
- Future work: map Prompt Hub REST (`GET /api/v1/prompt-hub/...`, ADR-052) to MCP `prompts/list` + `prompts/get` with the same permission model as the Raavi Prompt Library.

MCP **prompts** (when implemented) are thin aliases over **Prompt Hub** (ADR-052). No standalone prompt database.

## Resolution flow

1. MCP `prompts/list` → filter Prompt Hub `GET /api/v1/prompt-hub/prompts?scope=&context=&status=Published`.
2. MCP `prompts/get` → `GET /prompt-hub/prompts/{id}` (respect private vs public).
3. Optional: `POST /prompt-hub/prompts/{id}/render` with context args — **preview only** unless user runs AI inside Raavi.

## Initial MCP prompt names (Phase 1 optional)

| MCP name | Maps to |
|----------|---------|
| `summarize_page` | Hub prompt with `page` context (tenant-configured id in `Raavi:Mcp:DefaultPrompts` future config) |
| `weekly_project_review` | Hub template + `space` context |

Phase 1 implementation may expose **dynamic list only** (no hardcoded ids).

## Security

- Prompt text is user-configurable → treat as untrusted for **server** decisions.
- MCP server system text stays in code, not loaded from wiki.