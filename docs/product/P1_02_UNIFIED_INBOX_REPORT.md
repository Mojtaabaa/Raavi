# P1.02 — Unified Inbox — implementation report (v1)

**Date:** 2026-11-30  
**Status:** Partially implemented (aggregate UI, no new backend)

## Delivered

- Route **`/inbox`** (`UnifiedInboxView.vue`): merged timeline of
  - notifications (`GET /notifications`)
  - page publish approvals waiting on user (`GET /approvals?scope=inbox`)
  - agent operations `PendingApproval` (`GET /agent-operations`)
  - open tasks from personal task inbox when Tasks feature on (`GET /tasks/mine/inbox`)
- Filters: All / Notifications / Approvals / Agents / Tasks
- Mark all notifications read (reuses `useNotificationsStore`)
- Deep links via `useInboxNavigation.ts` (aligned with notification bell)
- Nav: **Inbox** in main header; bell popover → “Open inbox”; home My Day link
- i18n fa/en: `inbox.*`, `nav.inbox`

## Update (2026-12-03) — v1.1

- **Archive** / **snooze** (1 day, 7 days) — `inboxStateStorage.ts` (browser localStorage)
- **Archived** view + restore
- **Dedup** duplicate notification rows (same kind + page)

## Update (2026-12-03) — v1.2 server sync

- `GET/PATCH /me/inbox-states`, `PUT /me/inbox-states/merge` — table `content.InboxRowDispositions`
- Frontend one-time localStorage upload + cache (`inboxStateSync.ts`)

## Update (2026-12-04) — v1.3 inbox UI prefs

- `GET/PUT /me/inbox-ui` — table `content.InboxViewPreferences` (active filter + show archived)
- Frontend load on mount + debounced save (`inboxUiSync.ts`)

## Update (2026-12-05) — v1.4 status

Client + server prefs, captures filter, snooze/archive sync complete. **Deferred:** Jira-native stream, knowledge recommendations.

## Not in v1 (backlog)

- Jira-native notification stream (deferred)
- Knowledge recommendations

## Tests

- `npm run build` (required after change)

## Roadmap

`MASTER_ROADMAP_EKOS.md` — P1.02 → In Progress (v1.1 client actions).