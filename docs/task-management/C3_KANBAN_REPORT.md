# Stage C3 — Kanban board

**Status:** complete (MVP)  
**Date:** 2026-11-14  
**Design:** [C0_API_DESIGN.md](stage-c/C0_API_DESIGN.md) §4

## Delivered

### Backend

- `GET /spaces/{key}/tasks/board` — columns from the **latest published** workflow; tasks grouped by **status key** across all pinned workflow versions (up to 50 cards per column, `total`, optional `nextCursor`).
- Filters: `status`, `assignee`, `priority`, `dueBefore`, `dueAfter`, `q`, `archived` (same auth as task list — space View).
- `TaskTransitionService` maps `toStatusId` from **latest** column ids to the task’s pinned version via status **key** (Kanban drag-and-drop without migrate).

### Frontend

- Space tasks: **List | Board** toggle (`?view=board`), `TaskKanbanBoard.vue` — columns, cards, HTML5 drag → `POST /tasks/{id}/transitions` with If-Match.
- `tasksApi.board()` and `tasksApi.transition()`.

### Docs & tests

- `docs/api/WIKI_API.md` board row.
- `TaskTests.Board_columns_group_tasks_and_transition_accepts_latest_status_ids`.

## Verification

```text
cd backend && dotnet build Raavi.slnx
dotnet test Raavi.slnx --filter TaskTests   → 17 passed (2026-11-14)
cd frontend && npm run build && npm test -- tests/tasks.test.ts   → 5 passed
```

## Deferred (later C stages)

- Column pagination via `nextCursor`.
- `allowedTargetStatusIds` hints on cards.
- Swimlanes (assignee / priority) and WIP limits.
- Subtask column policy (today: all matching tasks, not roots-only).