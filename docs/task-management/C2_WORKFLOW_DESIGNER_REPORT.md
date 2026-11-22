# C2 — Workflow designer report

**Date:** 2026-11-14  
**ADR:** [ADR-057](../architecture/adr/ADR-057-task-status-workflows.md)

## Delivered (MVP)

| Area | Detail |
|------|--------|
| Draft | `TaskWorkflowDefinitions.DraftJson`; PUT validates graph; publish materializes immutable version |
| Validator | Initial/terminal/unique keys, `complete`→guarded terminal, `reopen`→initial |
| API | `GET …/task-workflows`, `PUT/POST publish …/task-workflows/{id}`, version history |
| Admin UI | Space settings tab **Task workflow** (`SpaceTaskWorkflowPanel`) — edit names, add in-progress step, publish |
| Pinning | Existing tasks stay on published version; new tasks use latest |

## Regression

`TaskTests` 14 (incl. `Publish_v2_keeps_existing_task_on_v1`); `dotnet test` **596**; `npm run build` OK.

## Completed (2026-11-14 follow-up)

- Transition matrix editor (statuses + transitions tables, initial/guards/color)
- Enable/disable workflow + **migrate tasks to latest**
- Version history list in admin UI
- Tests: draft validation, migrate by status key

## Still deferred

Conditions/actions JSON on transitions (use status **Complete guards** for v2); full graph designer canvas.
)