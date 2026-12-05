# P1.03 — Global command palette — implementation report

**Date:** 2026-12-02  
**Status:** v1 delivered (frontend only)

## Scope delivered

- Extended `CommandPalette.vue` (Ctrl/⌘+K):
  - **Commands** when the query is empty or matches labels (home, inbox, smart search, spaces, tasks, calendar, agent approvals, admin members).
  - **Tasks** — title filter over `GET /tasks/mine?status=Open` (Tasks feature).
  - **People** — `GET /directory?q=` (tenant directory).
  - **Issue keys** — pattern `PROJ-123` triggers lookup via enabled issue connectors; opens external URL or falls back to admin connectors.
  - Existing quick-find (spaces/pages) and smart/full-text search rows unchanged.

## Update (2026-12-05)

- Navigation command **My collections** when Wiki is on.

## Update (2026-12-03)

- **Quick create** commands: new page / new task in the last visited space (`pagePinsStorage`); falls back to spaces or `/tasks`.
- `TasksView` honors `?new=1` in a space to open the create dialog.

## Not in this slice

- Server-side palette index, space picker wizard, Jira full-text search in palette, permission-aware command ACL beyond existing routes.

## Tests

- `cd frontend && npm run build` — passed.

## Roadmap

See `docs/product/MASTER_ROADMAP_EKOS.md` — **P1.03** → **Implemented (v1)**.