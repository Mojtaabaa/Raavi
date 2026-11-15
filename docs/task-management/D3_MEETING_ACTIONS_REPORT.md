# D3 — Meeting action capture (manual) (Stage D)

## Delivered

- Table `content.TaskMeetingCaptures` (one capture row per task; max 100 per meeting).
- Migration `TaskMeetingCapturesD3` + RLS.
- `MeetingActionService`: list + capture via `TaskService.CreateAsync` (honours `linkedPageId` on the event).
- API: `GET/POST /api/v1/calendar/events/{id}/tasks` (see `WIKI_API.md`).
- **MeetingActionsPanel** in the calendar event dialog when `type=Meeting`.

## Verification

- `CalendarTests.Meeting_events_capture_manual_action_items_as_tasks`