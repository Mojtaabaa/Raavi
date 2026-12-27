# ADR-057: Task status workflows (Stage C1)

**Status:** Accepted  
**Date:** 2026-11-13  
**Context:** Enterprise Task Management Stage C (see `docs/task-management/stage-c/`). Page workflow rules (ADR-031) must not be reused for native tasks.

## Decision

1. Each space owns a **default task workflow** (`content.TaskWorkflowDefinitions` + immutable published versions, statuses, transitions).
2. Every `WorkTask` pins `(WorkflowDefinitionId, WorkflowVersion, StatusId)` while retaining the **Open|Done** enum for filters and legacy clients (dual-write via `TaskTransitionService`).
3. **Status changes** go only through transitions (`POST /tasks/{id}/transitions`, plus `complete`/`reopen` aliases). `PUT /tasks/{id}` does not accept free status.
4. C1 ships the **open ↔ done** default graph; custom designer is C2.

## Consequences

- New RLS tables and nullable backfill on existing tasks (lazy `EnsureSpaceDefault` on create/complete/list-transitions).
- Kanban, timeline, and dependencies (C3–C6) build on the same transition service.
