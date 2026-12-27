# Phase 3c — Calendar write agent operations (2026-11-28)

## Summary

Calendar mutations flow through the shared ADR-061 Prepare → Approve → Commit pipeline. Handlers live in `Raavi.Wiki/Application/AgentOperations/` and delegate to `CalendarService` (no duplicated business rules).

| Operation type | Handler | Commit action |
|----------------|---------|---------------|
| `calendar.event.create` | `CalendarEventCreateAgentOperationHandler` | `CreateAsync` (space) or `CreateOnCalendarAsync` (calendar id) |
| `calendar.event.update` | `CalendarEventUpdateAgentOperationHandler` | `UpdateAsync` (revision-bound at prepare) |
| `calendar.event.cancel` | `CalendarEventCancelAgentOperationHandler` | `ExcludeAsync` (single occurrence) or `DeleteAsync` (entire event) |

## Meetings

No separate meeting operation types. **Meeting** events use `type: "Meeting"` on create/update; attendees use the existing `attendees` array on `CalendarEventRequest`. Not exposed via agent path in this phase: RSVP (`RsvpAsync`), meeting action capture (`MeetingActionService`), minutes on linked pages.

## MCP

| Tool | Operation |
|------|-----------|
| `create_calendar_event` | `calendar.event.create` |
| `update_calendar_event` | `calendar.event.update` |
| `cancel_calendar_event` | `calendar.event.cancel` |

**ProjectManager** profile: **24** tools (7 task read + 4 calendar read + 4 agent core + 6 task write + 3 calendar write).

## UI

`AgentApprovalsView.vue` — preview blocks for calendar create / update / cancel (`en.json` / `fa.json`).

## Tests

| Suite | Result |
|-------|--------|
| `Raavi.Tests.Agents` | **39/39** at 3c ship; **51/51** after 3c.1 hardening (`PHASE_3C1_HARDENING_REPORT.md`) |
| `mcp npm test` | **21/21** |

Live MCP E2E: **not run**.

## Deferred / risks

- Create on `calendarId` preview checks list membership, not Create grant depth (commit re-checks).
- Recurrence scope edits (`editScope` / `occurrenceDate`) supported on update args but not heavily tested via agent suite.
- Status-only cancel (`Cancelled` without delete/exclude) not implemented — product uses delete or exclusion APIs.