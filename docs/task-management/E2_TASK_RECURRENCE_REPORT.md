# E2 — Task recurrence (Stage E)

## Delivered

- `content.TaskRecurrences` (+ RLS) and `RecurrenceSeriesId` / `RecurrenceOccurrence` on `content.Tasks`.
- `GET/PUT/DELETE /api/v1/tasks/{id}/recurrence` and `GET .../recurrence/instances`.
- `TaskRecurrenceMaterializeJob` (hourly fan-out `system:task-recurrence`, horizon **120** days, ≤**32** instances per series per run).
- Task editor **Repeat** panel (`TaskRecurrencePanel.vue`).
- Reuses calendar `RecurrenceRule` validation via `CalendarEvent.NormaliseRecurrence`.

## Behavior

- The **series task** is the template; materialized copies are separate open tasks (assignees copied).
- The occurrence matching the template due/start date is not duplicated.
- Archiving the series task deactivates recurrence.

## Verification

- `TaskRecurrenceTests.Daily_series_materializes_idempotent_instances`
- `TaskRecurrenceTests.Recurrence_rejects_materialized_copy`

## Stage E

E2 complete; next: templates (E3), workflow `task.*` automation, bulk ops, SLA hooks.