# Phase 2 — Editor AI actions (EKOS-2.1 / EKOS-7)

**Date:** 2026-11-12 (extended 2026-12-05)  
**Status:** Complete — six selection actions with confirm-to-apply on draft only

## Scope

- `POST /ai/pages/{id}/editor/{summarize,rewrite,expand,simplify,fix-grammar,continue}`
- Body: `{ selection, instruction?, confirmed }` — selection from the client only (no draft/published body load for the prompt)
- **Edit** required via `IPageEditGate` (opaque 404 like View misses)
- `confirmed: true` required (`ai.confirm_required`)
- Features accounted per action (`editor_summarize`, `editor_rewrite`, etc.)
- FE: selection bar on page edit + `EditorAiDialog` (consent → generate → apply/insert in draft)
  - Replace selection: summarize, rewrite, expand, simplify, fix-grammar
  - Insert after selection: continue

## Out of scope (later)

- Streaming responses
- Translate presets
- Prompt Hub templates bound to editor actions

## Verification

- Backend: `AiTests.Editor_actions_require_edit_consent_and_send_only_the_selection`
- Frontend: `frontend/tests/editor-ai.test.ts`