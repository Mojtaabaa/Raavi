# Phase 9 — Read composites (5c+) and Prompt Hub helpers

**Date:** 2026-12-07  
**Scope:** MCP only — orchestrate existing REST; no backend changes.

## Delivered

| Tool | Profile(s) | REST slices |
|------|------------|-------------|
| `get_my_day_context` | KnowledgeReader, KnowledgeEditor, ProjectManager | `/me/captures`, `/notifications?unreadOnly=true`, `/me/recent-pages`, `/tasks/mine/inbox` |
| `get_page_ekos_context` | KnowledgeReader, KnowledgeEditor, DeveloperAgent, GovernanceAgent | page, custom-fields, relationships, graph, page jira-links; optional AI summary |
| `get_page_prompt_context` | same as EKOS page | page, custom-fields, `POST /prompts/{id}/render` (preview only) |

Partial errors follow Phase 5 `formatComposite` semantics.

## Tests

- `mcp npm test` (profile counts + composite registry)

## Deferred (Phase 10+)

- Composite write bundles (still atomic ADR-061 per operation)
- MCP OAuth; native `prompts/list`