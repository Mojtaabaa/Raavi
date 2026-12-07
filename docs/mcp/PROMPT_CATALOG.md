# Prompt catalog

## Phase 7a status (2026-12-06)

- **MCP tools** `list_prompts`, `get_prompt`, `render_prompt` call Prompt Hub REST (`/api/v1/prompts`, ADR-052). `render_prompt` returns template text only; it does **not** call AI or record a use.
- Native MCP `prompts/list` + `prompts/get` (protocol prompts) remain optional follow-up — tools are the supported path for agents today.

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