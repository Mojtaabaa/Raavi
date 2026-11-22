# Stage C5 — Timeline / Gantt-lite

**Status:** complete (MVP)  
**Date:** 2026-11-14  
**Design:** [C0_API_DESIGN.md](stage-c/C0_API_DESIGN.md) §7

## Delivered

### Data

- `content.TaskDependencies` — FS links (unique predecessor/successor per tenant); RLS via migration `TaskDependenciesC5`.

### Backend

- `GET /spaces/{key}/tasks/timeline` — hierarchical roots, `undated[]`, `dependencies[]` (window overlap + ancestor paths).
- `GET/POST /tasks/{id}/dependencies`, `DELETE /task-dependencies/{id}` — cycle detection (`task.dependency_cycle`).

### Frontend

- Space tasks **Timeline** view (`?view=timeline`), `TaskTimelineView.vue` — tree + bar chart, predecessor hints, drag bar to shift dates via task PUT.

### Docs & tests

- `WIKI_API.md`; `TaskTests.Timeline_tree_and_dependencies_reject_cycles`.

## Verification

```text
cd backend && dotnet build Raavi.slnx
dotnet test Raavi.slnx --filter TaskTests.Timeline
cd frontend && npm run build
```

## Deferred

- SVG dependency connectors between bars; day/week/month axis polish; `root=` filter in UI; separate dependency editor in task drawer.