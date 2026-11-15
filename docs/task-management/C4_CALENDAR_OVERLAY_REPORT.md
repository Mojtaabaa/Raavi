# Stage C4 — Calendar task overlay

**Status:** complete (MVP)  
**Date:** 2026-11-14  
**Design:** [C0_API_DESIGN.md](stage-c/C0_API_DESIGN.md) §6, [C0_IMPLEMENTATION_ROADMAP.md](stage-c/C0_IMPLEMENTATION_ROADMAP.md) C4

## Delivered

### Backend

- `TaskCalendarOverlay` (`ICalendarOverlaySource`, Kind **Task**): projects tasks with **start** and/or **due** into calendar occurrences (all-day span); View ACL on spaces; cap 200; workflow status **color**; `canEdit` when caller has Edit on the space.
- `CalendarOverlayOccurrence` extended with `spaceKey`, `spaceName`, `canEdit`, `color`; `FromOverlay` maps Task `externalId` → `eventId` for the UI.
- Space-scoped `/calendar/occurrences` hides tasks from other spaces; global feed includes all viewable tasks.
- Registered in `WikiModule` alongside Jira overlay (no CalendarEvent rows for tasks).

### Frontend

- Sidebar **Show tasks** toggle (client filter); source filter **Tasks**; task chips labelled; open → space tasks; **drag** day → `PUT /tasks/{id}` date shift with If-Match.
- `tasksApi.one()` for reschedule fetch.

### Docs & tests

- `WIKI_API.md` calendar occurrences note.
- `CalendarTests.Task_overlay_projects_due_and_start_dates_and_scopes_to_space`.

## Verification

```text
cd backend && dotnet build Raavi.slnx
dotnet test Raavi.slnx --filter "FullyQualifiedName~CalendarTests.Task_overlay"
cd frontend && npm run build
```

## Deferred

- Server-side `includeTasks=false` (today: sidebar toggle filters client-side).
- Assignee/lifecycle overlay query args (post-filter or future overlay context).
- Deep-link to a single task from the calendar chip.