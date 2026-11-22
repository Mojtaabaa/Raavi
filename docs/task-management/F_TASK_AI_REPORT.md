# F — Task AI (Stage F)

## Delivered

### Backend (`Raavi.AI` + `Raavi.Wiki` ports)
- **NL draft** — `POST /ai/tasks/draft` → `task_draft` (JSON fields only; no persist).
- **Page → task** — `POST /ai/pages/{id}/tasks/extract` → `task_from_page`; `confirmed: true` creates via `TaskService` + page link.
- **Meeting → tasks** — `POST /ai/meetings/{id}/tasks/extract` → `task_meeting_extract` (notes + linked page text); confirm-to-apply.
- **Assistant** — `POST /ai/tasks/assist` over ACL-filtered task list (`task_assist`).
- **Risks** — `GET /ai/tasks/risks` factual: overdue, no Responsible, SLA breached (no model).
- **Assignee recommend** — `GET /ai/tasks/{id}/recommend-assignees` workload + explainable reasons (no auto-assign).

Abstractions: `ITaskAiContextReader`, `ITaskAiWriter`, `ICalendarEventNotesReader` in `Raavi.Application`.

### UI
- Space task list: `TaskAiPanel` (risks, draft, assist, recommend when editing a task).
- Page quick-create dialog: **Suggest with AI** (preview extract).
- Meeting **Action items**: **Extract action items with AI** (confirmed create).

### i18n
- `tasks.ai.*` and `calendar.meetingActions.extractAi` in **en** + **fa**.

## Verification

- `TaskAiTests` (risks without provider, draft JSON, page extract confirm, assist, recommend).
- `dotnet build` / `dotnet test`; `npm run build`.

## Stage F

Stage F complete; next: **Stage G** (analytics/harden) per roadmap.