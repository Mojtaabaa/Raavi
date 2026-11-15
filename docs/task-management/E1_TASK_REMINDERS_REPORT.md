# E1 — Task due reminders (Stage E)

## Delivered

- `content.TaskReminders` (+ RLS), `TaskReminder` domain, `TaskReminderService`.
- `GET/PUT /api/v1/tasks/{id}/reminders`.
- `TaskReminderJob` + Workers fan-out every 5 minutes (`system:task-reminders`).
- Task editor **Reminders** panel (`TaskRemindersPanel.vue`).
- Delivery kind `task.due_soon` for assignees; idempotent per reminder row + due date.

## Behavior

- Reminders anchor at **09:00 UTC** on the task due date minus `minutesBefore`.
- In-app notifications follow the calendar rule: the task must have a **linked page** (`ContentId`).
- Changing the due date clears `LastDeliveredForDueDate` on existing reminder rows.

## Verification

- `TaskReminderTests.Due_reminder_creates_in_app_notification_for_assignee_with_linked_page`
- `TaskReminderTests.Reminders_require_a_due_date`

## Stage E

E1 complete; next slices: recurrence, templates, workflow `task.*` automation, bulk ops, SLA hooks (per roadmap).