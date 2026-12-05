# EKOS-4.1 — Meeting → knowledge (P2)

**Date:** 2026-12-05  
**Status:** Complete

## Approach

Calendar **Meeting** events get a wiki minutes flow without a separate entity table: global **`meeting-minutes`** system template (structured sections), UI on the event editor, and `POST /api/v1/calendar/events/{id}/link-page` to attach the page after create.

## Template sections

Meeting details, Agenda, Discussion, Decisions, Action items, Related Content.

## UI

- `MeetingKnowledgePanel` on space calendar event edit (when Wiki is on and `type === Meeting`)
- **Create minutes page** → `page-create?systemTemplate=meeting-minutes&captureTitle=…&calendarEventId=…`
- **Open minutes** when `linkedPageId` is set
- After first save, `PageEditView` calls `linkMeetingPage` and strips `calendarEventId` from the URL

## API

- `LinkPageAsync` — edit permission on the event; page must be viewable; `calendar.minutes_link_exists` if a different page is already linked

## Tests

- `CalendarTests.Meeting_events_link_minutes_pages_via_link_page_endpoint`
- `frontend/tests/meeting-knowledge.test.ts`