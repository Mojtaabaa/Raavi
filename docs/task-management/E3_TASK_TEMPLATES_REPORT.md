# E3 — Task templates (Stage E)

## Delivered

- `content.TaskTemplates` (+ RLS), JSON payload (title, notes, priority, estimates, flags, checklists, reminders).
- Space-scoped API: list/create/update/delete, `POST /tasks/{id}/save-as-template`, `POST /spaces/{key}/tasks/from-template/{templateId}`.
- Task list UI: pick template + **From template**; task editor **Save as template**.

## Behavior

- Templates are per space (unique name); max **100** per space.
- Save-from-task copies checklists (items reset as incomplete) and reminder offsets; not assignees or recurrence.
- Apply creates a task, then checklists and reminders (when a due date exists or `dueOffsetDays` in payload).

## Verification

- `TaskTemplateTests.Save_and_create_from_template_applies_checklists`

## Stage E

E3 complete; next: workflow `task.*` automation, bulk ops, SLA hooks.