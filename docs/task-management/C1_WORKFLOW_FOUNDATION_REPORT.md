# C1 — Workflow foundation report

**Date:** 2026-11-14  
**ADR:** [ADR-057](../architecture/adr/ADR-057-task-status-workflows.md) (Accepted)

## Delivered

| Area | Detail |
|------|--------|
| Schema | `TaskWorkflowDefinitions`, `TaskWorkflowVersions`, `TaskWorkflowStatuses`, `TaskWorkflowTransitions`; `Tasks.WorkflowDefinitionId`, `WorkflowVersion`, `StatusId` |
| Migration | `20261113154045_TaskWorkflowFoundationC1` + RLS |
| Services | `TaskWorkflowService`, `TaskTransitionService`, `TaskCompletionGuards` |
| API | `GET …/task-workflows/default`, `GET|POST …/transitions`; `complete`/`reopen` via transitions |
| FE | `workflowStatus` on task DTO; badge in `TasksView.vue` |
| Docs | `WIKI_API.md` § Task workflows |

## Regression

| Suite | Result |
|-------|--------|
| `TaskTests` | 13 passed (incl. `Workflow_default_is_created…`) |
| `dotnet test` | **595** passed |
| `tasks.test.ts` | 4 passed |

## Deferred to C2+

- Workflow designer, publish v2+, custom statuses beyond open/done
- Kanban board (C3)
- SQL migration bulk backfill (lazy list/get/transition backfill ships in C1)

## Next

**C2** — draft edit, validate, publish versions, admin UI (`TaskWorkflowSettings`).