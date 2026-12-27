# E4 — Task automation, bulk ops, SLA (Stage E)

## Delivered

### Workflow engine (`task.*` triggers)
- Triggers: `task.created`, `task.assigned`, `task.completed`, `task.reopened`, `task.archived`, `task.status.changed`.
- Task conditions: title, priority, lifecycle (Open/Done).
- Recipients: task watchers, task assignees, actor. **Notify** and **Add label** (linked page only) reuse safe ADR-031 actions.
- Run log stores `TaskId` on `WorkflowRuns` and shows task/page titles.

### Bulk operations
- `POST /spaces/{key}/tasks/bulk` — up to **32** tasks per call.
- Operations: `archive`, `restore`, `complete`, `reopen`, `transition`, `priority`.
- Space **Edit** required; unknown task ids → 404.

### SLA extension points
- `WorkTask.SlaResolveBy`, `SlaBreachedAt`; optional on `PUT /tasks/{id}` (`slaResolveBy`, `clearSlaResolveBy`).
- Hourly `TaskSlaSweepJob` (`system:task-sla`) emits `task.sla.breached` when resolve-by passes on open tasks.

### UI
- Space workflows designer: task triggers, fields, recipients.
- Task list: bulk select → archive / complete; SLA breached tag.

## Verification

- `TaskE4Tests` (workflow notify, bulk archive, SLA sweep)
- `dotnet build`, `npm run build`

## Migration

`TaskAutomationE4` — after `TaskTemplatesE3`.

## Stage E

E4 complete; next per roadmap: **Stage F** (AI) or release hardening (Stage G).