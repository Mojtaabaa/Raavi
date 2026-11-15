# D1 — Page task links (Stage D)

## Delivered

- **API** `GET /api/v1/content/{id}/tasks` — page view auth via `PageService.LoadAsync`; lists tasks where `ContentId` matches (non-archived by default; optional `status`, `archived=true`).
- **Page view** — Related tasks panel; create task with `contentId` preset; selection bar action (read mode).
- **Page edit** — Create task from editor selection (selection bar).
- **Tasks hub** — `?task={id}` opens the task editor (deep link from page panel).

## Out of scope (later Stage D)

- Multi-link task↔content / KnowledgeRelationships ADR
- Jira unified list, meeting actions, comment→task

## Verification

- `TaskTests.Content_tasks_list_requires_page_view_and_returns_linked_tasks_only`
- Backend build + `TaskTests`; frontend `npm run build`