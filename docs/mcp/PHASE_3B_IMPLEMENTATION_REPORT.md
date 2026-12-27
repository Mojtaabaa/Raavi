# Phase 3b — Implementation report (2026-11-28)

## Summary

Task **mutations** from MCP use the shared **ADR-061** agent-operation pipeline (`Prepare → Approve → Commit`). Six Wiki-module handlers delegate to existing `TaskService`, `TaskTransitionService`, `TaskCollaborationService`, and `TaskTimeService`. **ProjectManager** profile adds agent-operation core tools plus six task write MCP tools. Calendar writes remain deferred (Phase 3c).

**Live MCP E2E:** not executed.

---

## Operation types and MCP tools

| Operation type | MCP tool | Service |
|----------------|----------|---------|
| `task.create` | `create_task` | `TaskService.CreateAsync` |
| `task.update` | `update_task` | `TaskService.UpdateAsync` (revision-bound) |
| `task.assign` | `assign_task` | `TaskService.UpdateAsync` (assignees) |
| `task.transition` | `change_task_status` | `TaskService.TransitionAsync` |
| `task.comment.add` | `add_task_comment` | `TaskCollaborationService.CreateCommentAsync` |
| `task.time.log` | `log_task_time` | `TaskTimeService.CreateAsync` |

---

## Authorization

- Prepare/commit via PAT; approve/reject **session only** (unchanged).
- Handlers revalidate space/task rights at prepare and commit.
- Stale task revision → `precondition.failed` on commit.

---

## Tests (automated)

| Suite | Result |
|-------|--------|
| `TaskAgentOperationTests` | **6/6** |
| `mcp npm test` | **21/21** |
| `dotnet test --filter FullyQualifiedName~Raavi.Tests.Agents` | **23/23** |
| Live tenant E2E | **Pending** |

---

## Unsupported in 3b

- Task delete, bulk, dependencies, allocations, calendar writes, new workflow design.

---

## Phase 3c recommendation

Calendar event create/update/cancel via the same agent-operation pattern when product prioritizes it.