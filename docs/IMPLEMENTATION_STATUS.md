# Implementation Status

**Last updated:** 2026-12-27 (structural cleanup after release 0.30.11.32)

### 2026-12-27 — Structural cleanup (migration discovery, module boundaries, release traceability)
- Wiki/AI repair migrations with discoverable Designer files: `20261227055311_WikiOrphanColumnRepair` (`CalendarEvents.SourceUid`, nullable `Notifications.ContentId`, public SEO columns, `ContentPagePersonalHighlights` + RLS) and `20261227060016_TaskSearchIndexRepair` (`ai.Chunks.TaskId` + index, `ai.IndexedTasks` + RLS). Removed three orphan hand-written migrations without Designer. Added `MigrationDiscoveryTests` so a migration class without `[Migration]` Designer fails the build tests.
- Backend boundaries: removed the `Raavi.Search` project reference from `Raavi.Wiki`; `DependencyRulesTests` and `TenantIsolationModelTests` pass.
- Frontend boundaries: added `index.ts` barrels for module roots and routed cross-module imports through module barrels.
- Release traceability: README and package versions aligned to `0.30.11.32`; `New-ReleasePackage.ps1` passes `-Version` to `dotnet publish`; `.gitignore` covers `*all_keys.txt`.
- Tests: backend solution builds; targeted architecture/RLS/migration-discovery tests pass (13/13); frontend `npm run build` passes; `npm test` 66 files / 349 tests pass (fixed brittle POST assertion selectors and missing `ConfirmationService` in five tests); release package self-test passes (17/17 checks).

### 2026-12-21 — Release 0.30.11.32 (task complete comment + history tab)
- Remove grid complete checkbox; mandatory completion comment API; assignees panel; History tab (activity/time).
- Package `artifacts/raavi-0.30.11.32.zip`.

### 2026-12-21 — Release 0.30.11.31 (task modal UX + attachment count)
- Task number badge in detail/grid; attachmentCount excludes soft-deleted; «تکمیل وظیفه»; modal footer layout.
- Package `artifacts/raavi-0.30.11.31.zip`.

### 2026-12-21 — Release 0.30.11.30 (task attachments tab)
- Dedicated attachments tab in task detail/edit; preview by type; download-only for non-previewable files.
- Package `artifacts/raavi-0.30.11.30.zip`.

### 2026-12-21 — Release 0.30.11.29 (tasks KPI polish)
- Clear list filters; open/done split on KPI bar; grid loading state; attachment KPI jumps to More tab in detail modal.
- Package `artifacts/raavi-0.30.11.29.zip`.

### 2026-12-21 — Release 0.30.11.28 (tasks polish + EF warning)
- Attachment column/KPI; TaskWorkflowPanel; grid count; `WorkTask.Visibility` HasSentinel.
- Package `artifacts/raavi-0.30.11.28.zip`.

### 2026-12-21 — Release 0.30.11.27 (tasks dashboard + grid)
- Unified `TaskListGrid` (sort, paginate, space columns); richer `TaskInboxKpiBar`; metrics single-pass; debounced search; detail cache; async detail dialog.
- Package `artifacts/raavi-0.30.11.27.zip`.

### 2026-12-20 — Release 0.30.11.26 (task detail modal + KPI)
- `TaskDetailDialog` read-only tabs; edit only via button; `TaskInboxKpiBar` on list views; lazy More tab.
- Package `artifacts/raavi-0.30.11.26.zip`.

### 2026-12-20 — Release 0.30.11.25 (font + inbox grid)
- Vazirmatn/Inter via npm font-face (Vite `/assets/` URLs; fixes browser sanitizer + broken `/node_modules/` path).
- `/tasks` inbox: DataTable grid, quick search, title click opens task (checkbox separate).
- User guide `#u-tasks`; package `artifacts/raavi-0.30.11.25.zip`.

### 2026-12-20 — Release 0.30.11.24 (tasks UX + frontend perf)
- Task wizard create, tabbed edit, inbox copy, board move, assignee-only complete, tooltips; reminder `dueDate` body; text attachment sniff.
- Vite: vendor code splitting, gzip sidecars; docs user + technical fa updated.
- Package: `artifacts/raavi-0.30.11.24.zip` (build via `New-ReleasePackage.ps1`).

### 2026-12-20 — Release 0.30.11.23 (UI tasks)
- Bulk category tree import; principal picker avatars; `/tasks` create + advanced query; `attachmentCount` on task list API.
- Guide `docs/user-guide/fa/index.html` (index path `/admin/ai`, task create paths).
- Package: `artifacts/raavi-0.30.11.23.zip` (~134.5 MB, 1360 files, commit `40d5f8c`, built 2026-12-20 UTC).

### 2026-12-20 — Release 0.30.11.21 (shippable)

- Hotfix: EF migration `20261220052508_TaskExternalTodoLinks` + Wiki snapshot (fixes Migrator `PendingModelChangesWarning` on upgrade).
- Guides: `RELEASE_0.30.11.21_UPGRADE_fa.md`, `RELEASE_NOTES_fa.md`; TM2 doc points to 0.30.11.21.
- Package: `artifacts/raavi-0.30.11.21.zip` (~135 MB, 1357 files).

### 2026-12-20 — Release 0.30.11.20 (superseded)

- First 0.30.11.20 zip lacked Wiki snapshot sync; use **0.30.11.21** for production.

### 2026-12-19 — Office preview: Excel drawings + PPT images

### 2026-12-19 — Office preview: Excel drawings + PPT images

- Worksheet drawing parts (floating pictures on xlsx); all embedded blips per PowerPoint slide (multi-image gallery); tests for xlsx drawing + pptx dual image.

### 2026-12-19 — Office preview enhancements

- Excel: all workbook sheets; Word: embedded raster images as sandboxed `data:` URIs; CSP `img-src data:`.

### 2026-12-19 — Office attachment preview

- `OfficeAttachmentPreview` (Open XML → sanitized HTML): Word paragraphs/tables, PowerPoint slide text.
- `GET …/preview/office` on page and task attachments; `AttachmentInlinePreview` iframe for `.docx`/`.xlsx`/`.pptx`.
- Tests: `OfficeAttachmentPreviewTests`, task collaboration docx path.

### 2026-12-19 — Rich attachment previews

- `Attachment.ResolveMediaType` + `GetPreviewServeType` / `SupportsInlineBrowserDisplay` (magic bytes, extensions, UTF-8 text) shared by page + task attachment download/preview.
- Frontend `AttachmentInlinePreview.vue` + `attachmentPreview.ts` (image, SVG iframe, PDF, audio, video, text with truncation).
- Task collaboration panel uses shared preview component; vitest `attachmentPreview.test.ts`.

### 2026-12-19 — Task attachment UX

- `GET /api/v1/task-attachments/{id}/preview` (sandbox CSP); multi-file upload in collaboration panel.

### 2026-12-19 — Task management priority backlog (P16)

- `docs/deployment/RELEASE_TM2_PREVIEW_UPGRADE_fa.md` — operator checklist for branch deploy (migrations, smoke, package build); linked from `RELEASE_NOTES_fa.md`.
- Task categories admin: info banner + link to `/help/technical/fa/#tm2`.

### 2026-12-19 — Task management priority backlog (P15)

- Smart search ↔ wiki search cross-links preserve `q`, space (`space`/`spaces`), and `taskCategory` (+ `scope=tasks` on wiki → smart when category set).

### 2026-12-19 — Confluence / integration backlog (P14)

- `docs/technical/fa/index.html`: Confluence delta/ops + TM2 migrator section; links to `CONFLUENCE_OPERATIONS_fa.md` / `TM2_DATABASE_UPGRADE_fa.md`.
- Migration admin: link to technical help; refresh `lastDeltaSyncAt` when a `DeltaExecute` job completes; `migration.test.ts` connection mock.

### 2026-12-19 — Confluence / integration backlog (P13)

- Operator doc `docs/deployment/CONFLUENCE_OPERATIONS_fa.md`; `CONFLUENCE_MIGRATION.md` §8 link; Jira/Templar resolve APIs in `WIKI_API.md`.
- `CONFLUENCE_MIGRATED_JIRA_LINKS.md` gaps 2/4 aligned with shipped APIs.
- Confluence panel UI: attachment version limitation note (en/fa); `ConfluencePageSyncTests` covers `GET …/jira/migrated-pages/resolve`.

### 2026-12-19 — Task management priority backlog (P12)

- Operator doc: `docs/deployment/TM2_DATABASE_UPGRADE_fa.md` (Wiki/AI/Identity migrations, Workers, index smoke).
- Task list + analytics: deep link to **`/wiki/search`** with `taskCategory` (+ space) beside smart search.

### 2026-12-19 — Task management priority backlog (P11)

- Quick find task hits: match **notes**; DTO **`categoryPath`**; palette shows `displayNumber` + category breadcrumb.
- Tests: `TaskQuickFindTests.Quick_find_matches_notes_and_returns_category_path`.

### 2026-12-19 — Task management priority backlog (P10)

- Classic wiki search `GET /api/v1/search` accepts `taskCategory` (subtree on `PrimaryCategoryId`); task hits match titles/notes and `TASK-{n}` / display numbers.
- `/wiki/search` facet panel: task category picker + shareable `taskCategory` query; `TaskCategoryFilterTests.Wiki_search_task_hits_respect_category_subtree`.

### 2026-12-19 — Task management priority backlog (P9)

- Analytics and task list link to smart search with `scope=tasks` + `taskCategory` (+ space); category names in analytics chart are clickable.
- Smart search applies `taskCategory` / `scope` from URL on load and when the route changes.

### 2026-12-19 — Task management priority backlog (P8)

- Smart search: `taskCategory` query + UI picker; subtree filter on live + indexed task hits (`IViewableTaskFilter.FilterByCategorySubtreeAsync`).
- Task CSV export adds **Category** and **Visibility** columns (tests updated).

### 2026-12-19 — Task management priority backlog (P7)

- `GET /ai/search?scope=all|pages|tasks` controls page vs task hits; `scope=tasks` still returns tasks when page discovery facets are set.
- Smart search UI scope toggles + saved-search `scope`; i18n en/fa.

### 2026-12-19 — Task management priority backlog (P6)

- MCP `get_indexing_status` description + `TOOL_CATALOG` documents task index fields; ADR-049 updated.
- Frontend `ai.test.ts` covers AI settings index panel (task stats + index run).

### 2026-12-19 — Task management priority backlog (P5)

- `GET /ai/index` reports task index counts (`tasks`, `tasksToIndex`, `taskChunks`, …); rebuild clears `IndexedTasks` + task chunks.
- `RagService` caches one query embedding per HTTP request (search/ask no longer double-call the embed API).
- AI settings UI shows task index stats when present.

### 2026-12-19 — Task management priority backlog (P4)

- Smart search merges keyword + vector (RRF) on indexed task chunks; Ask wiki includes permitted task passages as numbered sources (`taskId` in API).
- External todo links removed when Graph/Google returns 404/410 (push, complete, inbound poll).

### 2026-12-19 — Task management priority backlog (P3)

- Smart search indexes active tasks into `ai.Chunks` (`TaskId`, `IndexedTasks`) with embeddings when configured; hits merged with live SQL task search.
- Inbound sync reopens Raavi when Microsoft/Google un-complete; `WikiActor.ActAs` for background transitions.
- Hangfire `system:task-external-todo-sync` every 30 minutes per tenant.

### 2026-12-19 — Task management priority backlog (P2)

- Inbound external todo sync (`SyncInboundCompletionsAsync`); `POST /tasks/sync-external-todos`; runs before mine To Do panels.
- Smart search returns `tasks` via `ITaskSmartSearchSource` (keyword, RBAC); SPA + full-text search parity.
- Kanban `GET .../tasks/board/columns/{statusId}?cursor=` + Load more per lane.

### 2026-12-19 — Task management priority backlog (P1 continue)

- External todo links (`TaskExternalTodoLink`); push upsert + complete-on-done (Graph / Google PATCH).
- Wiki full-text search returns task hits (RBAC + visibility); category admin tree drag-drop + `move` API client.
- `/tasks/mine` includes scoped `task.view`; analytics `?category=` + `byCategory` breakdown.
- Migration `20261219103000_TaskExternalTodoLinks`; tests `TaskMineScopedViewTests`.

### 2026-12-19 — Task management priority backlog (P0–P2 slice)

- Roadmap Phase 0 discovery table aligned with TM2 delivery.
- RBAC: `task.assign` assign-only updates; transitions use scoped `task.edit`; bulk per-item edit; archive scoped.
- Quick find: tasks by title / `TASK-n` / number; Command palette uses API hits.
- Google Tasks push (`POST /tasks/{id}/push-google-tasks`); tests `TaskQuickFindTests`.

### 2026-12-19 — Task Management 2.0 (Phase 5)

### 2026-12-19 — Task Management 2.0 (Phase 5)

- `IPermissionEvaluator` for `TaskCategory` + `TaskPrincipalGrantsResolver` (breaks WikiAuthorizer cycle).
- Task create/edit honor scoped `task.create` / `task.edit`; MCP create supports `primaryCategoryId`.
- Microsoft Graph To Do: list panel + push from task; Outlook OAuth `Tasks.ReadWrite`.
- SPA: Microsoft To Do panel on `/tasks`, push button in task editor.

### 2026-12-19 — Task Management 2.0 (Phase 4 templates)

### 2026-12-19 — Task Management 2.0 (Phase 4 templates)

- Task template JSON payload stores `primaryCategoryId` + `visibility`; create-from-template wires `TaskRequest` (category assignee/workflow inheritance).
- List summaries include `primaryCategoryId`; SPA filters templates when category filter is active.
- Tests: extended `TaskTemplateTests`.

### 2026-12-19 — Task Management 2.0 (Phase 3+)

- `TaskDto`: `primaryCategoryId`, `categoryPath`; list/board query `?category=` (subtree).
- Category default workflow applied on create via `TaskCategoryAssignmentService` + `TaskWorkflowService`.
- Analytics/timeline/workload honor confidential visibility; analytics export gated on `task.export`.
- SPA: category filter + kanban; i18n `tasks.categories.clearFilter`.
- Tests: `TaskCategoryFilterTests`; analytics outsider case in `TaskVisibilityTests`.

### 2026-12-19 — Task Management 2.0 (Phase 3)

- `WorkTaskVisibility`, confidential participant-only view (`TaskVisibilityService`), list/get 404 for outsiders.
- Tenant-scoped `TASK-{n}` via `TaskNumberSequence`; DTO `number` / `displayNumber`; CSV column; SPA picker + list key.
- Tests: `TaskVisibilityTests`.

### 2026-12-19 — Task Management 2.0 (Phase 1 RBAC)

- `TaskPermissions` catalog, custom roles + scoped assignments (`TaskCustomRoles`, `TaskPrincipalRoleAssignments`, RLS).
- `TaskPermissionService` wired to category admin, task delete/export, DTO `rights.canDelete`.
- API `/api/v1/task-security/*`; admin SPA `/admin/task-security`; tests `TaskSecurityTests`.
- Roadmap: Phase 2 categories + assignment + admin UI marked complete in `TASK_MANAGEMENT_2.0_MASTER_ROADMAP.md`.

### 2026-12-14 — Task Management 2.0 (Phase 2.1 started)

- Master roadmap: `docs/task-management/TASK_MANAGEMENT_2.0_MASTER_ROADMAP.md`
- Tenant `TaskCategories` table + CRUD/tree API (`/api/v1/task-categories/*`); tests `TaskCategoryTests`

### 2026-12-14 — Release 0.30.11.19

- Templar S2S `migrated-pages/resolve-by-url`; `AbsoluteTimeoutHours` default 168; knowledge graph label layout.
- Package: `artifacts/raavi-0.30.11.19.zip`; upgrade `docs/deployment/RELEASE_0.30.11.19_UPGRADE_fa.md`. Templar **0.30.7** paired.

### 2026-12-13 — Release 0.30.11.18

- Administration menu + system nav link to `/help/technical/fa/` (static HTML shipped in `web/help/technical/fa/` each release).
- Mobile CSS pass: AppShell, Tasks, Calendar, PageView, global SelectButton/dialog max-width, safe-area already in tokens.
- Package: `artifacts/raavi-0.30.11.18.zip`; upgrade notes `docs/deployment/RELEASE_0.30.11.18_UPGRADE_fa.md`.

### 2026-12-13 — Tasks UX, Google sync (partial), technical guide

- **Tasks:** smart list filters (My day / Planned / Important) on `/tasks` mine view; Google Tasks read-only panel + `GET /api/v1/integrations/google/tasks`.
- **Calendar:** OAuth scopes `calendar` + `tasks`; `GoogleCalendarPushService` pushes non-recurring personal events to Google `primary` (create/update/cancel/delete best-effort); reconnect hint in profile UI.
- **Docs:** Persian technical guide `docs/technical/fa/index.html` shipped to `web/help/technical/fa/` in release scripts; user guide cross-link + task/calendar notes.
- **Config:** `Raavi:Calendar:Google` / Outlook placeholders in `sandbox-defaults/config/calendar.json` (both sandbox trees).
- **Still partial:** full two-way Google for recurring series; Google Tasks write/sync into `WorkTask`; comprehensive automated tests for Google push.

### P2.03 — Page custom fields (2026-12-06)

- `SpacePageFieldSchema` + `ContentPageCustomFields`; shared `DbColumnSchema` with databases; migration `PageCustomFields`.
- API: `GET/PUT /spaces/{key}/page-fields`, `GET/PUT /content/{id}/custom-fields` (If-Match).
- UI: space settings tab, page view (read) + draft editor (edit).
- **P2.03b:** `required` on schema fields; publish gate; `GET /search?cf=` filters; wiki search facets. Report: `P2_CUSTOM_FIELDS_REPORT.md`; `PageCustomFieldTests`.
- **P2.03c:** Wiki search space facet UI + shareable query; workflow `PageCustomField` conditions. Report: `P2_03C_REPORT.md`.
- **P3.04:** Workflow designer UX — canvas preview, action catalog, run/save diagnostics, ErrorHelp. Report: `P3_04_WORKFLOW_DESIGNER_REPORT.md`.

### P2.02 — Template library (2026-12-05)

- Template `category` + `TemplateRevisions` (migration `TemplateLibraryCategoryRevisions`).
- API: list/restore template revisions; UI in space settings + grouped new-page picker.
- Report: `docs/enterprise-knowledge-operating-system/P2_TEMPLATE_LIBRARY_REPORT.md`.

### P2.01 — Knowledge lifecycle (2026-12-05)

Governance lifecycle synced with publish approval (`InReview` → `Current` / decline); stewardship tag on page view; governance quick actions; report `P2_KNOWLEDGE_LIFECYCLE_REPORT.md`; `PublishingTests` lifecycle assertions.

### EKOS-4.1 — Meeting → knowledge (2026-12-05)

Global `meeting-minutes` template; `MeetingKnowledgePanel` + `POST /calendar/events/{id}/link-page`; page create auto-links via `calendarEventId` query; report `P2_MEETING_KNOWLEDGE_REPORT.md`; `CalendarTests.Meeting_events_link_minutes_pages_via_link_page_endpoint`, `frontend/tests/meeting-knowledge.test.ts`.

### EKOS-3.3 — System catalog (2026-12-05)

Global `system-catalog` template, `RecordKind=System`, `/systems` hub + nav/palette; backfill `systemTagged`; report `P2_SYSTEM_CATALOG_REPORT.md`; `KnowledgeRecordHeadingMatcherTests`.

**Last updated (prior):** 2026-12-05 (simple public pages, P3.01 server presets)

### Simple public pages (2026-12-05)

`Raavi:PublicDocumentation:SimplePublicPages` (default true): public flag + publish only; short URL `/p/{space}/{slug}`; page-level toggle via «Public link» dialog; no portal/restriction gates for anonymous read.

### P3.01 — Task saved filter presets v1 (2026-12-05)

Per-user, per-space task view presets in `taskFilterPresetsStorage.ts` (status, source, layout, archived); save/load/delete on space `TasksView`.

### P3.01 — Server task filter presets (2026-12-05)

`UserTaskFilterPresets` + `GET|PUT|DELETE /me/task-filter-presets`, `PUT /me/task-filter-presets/merge`; `taskFilterPresetSync.ts` migrates localStorage once per user.

### P2.09 — RecordKind backfill + navigation (2026-12-05)

`KnowledgeRecordHeadingMatcher` + `POST /api/v1/admin/knowledge-records/backfill` (tenant admin); button on Knowledge maintenance admin page. Palette «Decision register», `g`+`d`, home quick link.

### EKOS-3.1 — Decision record closure (2026-12-05)

Backlog/docs aligned with P2.09: `P2_DECISION_RECORD_REPORT.md`, `frontend/tests/knowledge-records.test.ts`.

### P2.09 — Decision / ADR hub (2026-12-05)

`content.ContentGovernance.RecordKind` (migration `ContentGovernanceRecordKind`) set when creating pages from decision/incident system templates; initial stewardship lifecycle **Draft**. `GET /api/v1/knowledge-records?kind=Decision|Incident` (ACL-filtered). UI: `/decisions`, `/incidents`, nav «Decisions», create flow via `?systemTemplate=` on page create. Tests: `KnowledgeRecordRegisterTests`.

### P2.08 — Knowledge graph visualization (EKOS-14, 2026-12-05)

`GET /api/v1/content/{id}/graph?depth=1..3` returns ACL-filtered nodes/edges (max 60 nodes). UI: `KnowledgeGraphView` at `/spaces/{key}/pages/{id}/graph`, link from relationships panel and page «More actions»; fa/en i18n + fa user guide. Tests: `KnowledgeRelationshipTests.Graph_neighborhood_respects_view_permissions_and_depth`.

### P1.06 — Navigation chords g+s / g+t (2026-12-05)

`AppShell`: after `g`, `s` → smart search, `t` → tasks; shortcuts dialog + fa user guide.

### P1.01 — Home quick nav (2026-12-05)

Home header links to smart search, knowledge queue, collections; captures widget opens knowledge queue when Wiki is on.

### P0.02 — MCP harness wiki.page.create (2026-12-05)

`AgentWriteE2EHarnessTests` adds PAT → session → PAT round-trip for `wiki.page.create`.

### P1.05 — Collection sharing v1 (2026-12-05)

`UserNamedListShares` + `GET/PUT /me/collections/{id}/shares`; grantees see shared lists read-only (`canEdit`); items filtered by view permission; `CollectionsView` share picker.

### P1.06 — Mobile + navigation polish (2026-12-05)

Whiteboard toolbar/tools horizontal scroll and shorter canvas on ≤640px; header hides button captions only when an icon is present; `g` then `c` → collections (Wiki); shortcuts dialog + fa user guide.

### P1.01 — AI daily briefing (2026-12-05)

`POST /ai/daily-briefing` + `DailyBriefingContextReader` (tasks, meetings, approvals, counts); home widget `aiBriefing` (session cache per day).

### P1.05 — Named collections v1 (2026-12-04)

`UserNamedLists` / `UserNamedListItems` + `/me/collections` CRUD; `/me/collections/{id}/items`; `CollectionsView`; add-from-page on `PageView`.

### P1.02 — Inbox filter/archived prefs server sync (2026-12-04)

`InboxViewPreferences` + `GET/PUT /me/inbox-ui`; `inboxUiSync.ts` on `/inbox`.

### P1.06 — Navigation chord shortcuts (2026-12-04)

`g` then `h` / `i` / `f` / `c` / `q` → home, inbox, favorites, collections, knowledge queue (`AppShell.vue`); documented in shortcuts dialog.

### P1.04 — Quick capture web → queue (2026-12-05)

After saving a web URL capture, toast + navigate to `/knowledge-queue`.

### P1.04 — Quick capture space picker (2026-12-05)

`QuickCaptureDialog` space selector (optional; default recent space) for note/task/web captures.

### P1.04 — Quick capture polish (2026-12-05)

Space picker for **link** captures; save success toast; shortcut hint in dialog; `frontend/tests/quick-capture.test.ts`. Roadmap P1.04 → completed.

### Editor AI — compact selection menu (2026-12-05)

Page edit selection bar: six inline AI actions on wide viewports; «AI actions» popup menu below 48rem. i18n `editor.ai.menu`; user guide fa updated.

### P2.10 — Hybrid search UI polish (2026-12-05)

Smart search: collapsible filters, space facet chips, cross-link to classic wiki search; wiki search links to smart/hybrid search.

### P2.10 — Persian title/query folding (2026-12-05)

`SearchText.TitleQueryVariants` for quick find, SQL wiki search, and public space search; smart-search query embeddings use normalized Persian/Arabic forms; fa user guide aligned.

### P1.05 — Collection group sharing (2026-12-05)

`UserNamedListGroupShares` + `groupIds` on `PUT /me/collections/{id}/shares`; members of shared groups see read-only collections.

### P3.06–P3.07 — Space playbook library (2026-12-07)

- `SpaceRequestPlaybooks` (max 30/space) + `GET/POST/PUT/DELETE /spaces/{key}/request-playbooks`.
- Request form links `RequestFormPlaybookId` or inline steps; migration `SpaceRequestPlaybooks`.
- Space settings UI: library manager + mode (none / library / custom).

### P3.06 / P3.05b / P3.04b / P2.03b (2026-12-06)

- **P3.05b:** optional approval or publish-request after page submit; `PageRequestFollowUpService`.
- **P3.06:** playbook lines → linked task + checklist.
- **P3.04b:** workflow trigger `schedule.cron` (UTC) + `CronSweepJob` every 15m (webhooks only).
- **P2.03b:** custom field values appended to smart-search index text in `ContentIndexSource`.

### P3.05 — Page request forms on custom fields (2026-12-06)

Space settings → Page fields: mark fields **on request form**, enable submissions. Members use **Submit request** in the space menu; `POST /spaces/{key}/page-requests` creates a **draft** page with validated custom values. Migration `PageRequestForm` on `SpacePageFieldSchemas`.

### P2.06 — Knowledge queue polish (2026-12-06)

`/knowledge-queue`: kind filter, text search, manual sync with offline hint; `knowledgeQueueFilters` unit test.

### P2.06 — Knowledge queue all capture kinds (2026-12-05)

`/knowledge-queue` shows note/link/task/web; actions: web import (link+web), create page from note, create task; `PageEditView` prefill from capture query; inbox capture rows use same handlers.

### P2.06 — Knowledge queue mobile (2026-12-05)

`KnowledgeQueueView` stacks toolbar and row actions on ≤640px.

### P2.06 — Server quick-capture queue (2026-12-04)

`UserQuickCaptures` + `/me/captures` CRUD/merge; `captureSync.ts`; dedup URL server-side.

### P1.01 — Server recent page visits (2026-12-04)

`UserRecentPageVisits` + `GET /me/recent-pages`, `POST /content/{id}/recent-visit`, merge; `pageRecentSync.ts`.

### P1.01 — Server home widget layout (2026-12-04)

`HomeUserPreferences` + `/me/home-layout` PUT/merge; `homeLayoutSync.ts` on home customize.

### P1.05 — Aggregated favorites API (2026-12-04)

`GET /me/favorites` (pages + whiteboards); `FavoritesView` one request via `loadMeFavorites` (feature-gated boards).

### P1.05 — Server-synced page favorites (2026-12-03)

`ContentPageFavorites` + `/me/favorite-pages`, `PUT/DELETE /content/{id}/favorite`, merge from localStorage once; hub + home use `pageFavoriteSync.ts`.

### P1.02 — Inbox snooze/archive server sync (2026-12-03)

`InboxRowDispositions` + `/me/inbox-states`; frontend merge from localStorage once per user/device.

### P2.07 — Space quality trends (2026-12-05)

`SpaceQualityDailySnapshots` + `GET /spaces/{key}/quality/trends`; snapshot on admin quality refresh; stacked chart in **Analytics** (`SpaceQualityTrendChart.vue`).

### P2.07 — Nightly quality snapshot job (2026-12-05)

Workers `system:space-quality-snapshot` (`TenantFanOut` daily 03:15): `SpaceQualitySnapshotSweep` counts per space and upserts daily KPIs without opening Analytics.

### P0.02 — MCP agent write harness (in-process) (2026-12-05)

`AgentWriteE2EHarnessTests`: PAT prepare → session approve → PAT commit for `task.create`, `calendar.event.create`, `wiki.page.label.add` (mirrors `mcp/scripts/agent-write-e2e.mjs`). Live tenant run still operator-owned.

### P2.07 — Space knowledge quality dashboard (2026-12-03)

`GET /spaces/{key}/quality` + **Analytics** space view: KPIs, maintenance table (review/stale/duplicate), create task; popular pages unchanged.

### P2.06 — Knowledge queue UI + URL dedup (2026-12-03)

Route `/knowledge-queue` (web captures only); nav More + palette; client `normalizeCaptureUrl` merge on save — extends P1.04 storage.

### P1.05 — Favorites hub (2026-12-03)

`/me/favorites`: server-synced starred pages + favorited whiteboards per accessible space (no single cross-entity list API yet).

### P1.04 — Quick capture v1 (2026-12-03)

Note/link/task/web queue in localStorage; inbox + home widget; Ctrl+Shift+K — `docs/product/P1_04_QUICK_CAPTURE_REPORT.md`.

### Prior 2026-12-03

Inbox snooze/archive, home layout, palette quick-create.

### P1.02 — Inbox snooze / archive / dedup v1.1 (2026-12-03)

Client-side row archive, 1d/7d snooze, notification dedup on `/inbox`.

### P1.01 — Home widget layout (2026-12-03)

Per-user home section toggles (`homeLayoutStorage.ts`).

### P1.03 — Command palette v1 (2026-12-02)

Ctrl/⌘+K palette: navigation commands, task title search, directory people, issue-key lookup — `docs/product/P1_03_COMMAND_PALETTE_REPORT.md`.

### P1.01 — Recent & favorite pages (2026-12-02)

Client-side recent visits + favorites on home; star on page view (`pagePinsStorage.ts`).

### P1.02 — Unified Inbox v1 (2026-11-30)

Aggregate **Inbox** at `/inbox` (notifications + approvals + pending agent ops + task mine inbox); header nav + bell link (`P1_02_UNIFIED_INBOX_REPORT.md`).

### P1.01 — My Day widgets on home (2026-11-30)

Home **روز من / My day**: overdue & due-today tasks, upcoming tasks, 7-day meetings, approval inbox, pending agent operations, unread notification count — see `docs/product/P1_01_MY_DAY_REPORT.md`. Master roadmap: `docs/product/MASTER_ROADMAP_EKOS.md`.

### UX — drafts in tree, Markdown import, workflow errors, MCP status (2026-11-30)

- **Space page tree** includes the signed-in author’s **unpublished draft pages** (`IsUnpublished`); click opens page edit; label «منتشرنشده».
- **Create page:** client-side **Markdown (.md)** import with per-block `dir` for mixed fa/en (`markdownToDoc.ts`); file picker accepts `.md`.
- **Errors:** API `detail` surfaced when present; i18n for `feature.disabled`, `task.workflow.not_found`; **ErrorHelp** on task workflow tab.
- **MCP:** `GET /api/v1/admin/mcp/gateway-status` probes `Raavi:Mcp:GatewayHealthUrl` (sandbox default `http://127.0.0.1:7823/health`); **MCP admin** UI section.
- User guide (fa) + sandbox config synced.

### MCP Phase 9 (2026-12-07)

- Composite read tools `get_my_day_context`, `get_page_ekos_context`, `get_page_prompt_context` — [PHASE_9_IMPLEMENTATION_REPORT.md](mcp/PHASE_9_IMPLEMENTATION_REPORT.md).

### MCP Phase 10 (2026-12-07)

- Agent ops `wiki.page.publish`, `wiki.page.restrictions.set`; MCP `publish_page`, `set_page_restrictions`; Approval Center previews — [PHASE_10_IMPLEMENTATION_REPORT.md](mcp/PHASE_10_IMPLEMENTATION_REPORT.md).

### MCP Phase 11 — OAuth (2026-12-07)

- **Design:** ADR-060 addendum; [PHASE_11_IMPLEMENTATION_PLAN.md](mcp/PHASE_11_IMPLEMENTATION_PLAN.md).
- **11a:** RFC 9728 `/.well-known/oauth-protected-resource` + `/api/v1/mcp/oauth/challenge` — [PHASE_11A_IMPLEMENTATION_REPORT.md](mcp/PHASE_11A_IMPLEMENTATION_REPORT.md).
- **11b:** OpenIddict authorize/token (PKCE), `identity.McpOAuthClients`, admin CRUD, JWT bearer on API — [PHASE_11B_IMPLEMENTATION_REPORT.md](mcp/PHASE_11B_IMPLEMENTATION_REPORT.md).

### MCP Phases 6.5–8 (2026-12-06)

- **6.5:** [PHASE_6_5_OPERATOR_RUNBOOK.md](mcp/PHASE_6_5_OPERATOR_RUNBOOK.md), [PHASE_6_5_CLOSURE.md](mcp/PHASE_6_5_CLOSURE.md).
- **7a:** MCP tools `list_prompts`, `get_prompt`, `render_prompt` → Prompt Hub REST.
- **7b:** `list_knowledge_records`, `get_knowledge_graph`, `get_page_custom_fields`, `list_saved_searches`.
- **7c:** `get_my_captures`, `list_notifications`, `get_recent_pages`.
- **8:** Agent ops `wiki.page.custom_fields.set`, `wiki.page.comment.add`, `wiki.page.append` + MCP tools; `RaaviDocument.AppendPlainText`; Approval Center previews.

### Release 0.30.11.16 — package (2026-12-09)

Includes **0.30.11.15**. **Per-page SEO** API + dialog + portal sitemap/robots; **SSR HTML** for public `/docs` and `/p` (IIS `web.config` proxy rule). **Personal read highlights** (member + guest cookie), list panel, merge on login. Wiki migrations: `PagePublicSeo`, `ContentPagePersonalHighlights`. Operator: `docs/deployment/RELEASE_0.30.11.16_UPGRADE_fa.md`; user guide footer **0.30.11.16**. Package built **2026-12-09**: `artifacts\raavi-0.30.11.16.zip` (~134 MB, 1332 files; `release.json` commit `40d5f8c`). Backend: `dotnet build` Release OK. Frontend: `npm run build` OK.

**Last updated:** 2026-12-09 (release **0.30.11.16** — public SEO + personal highlights)

### Release 0.30.11.15 — package (2026-12-07)

Includes **0.30.11.14**. MCP Phase **11a** (RFC 9728 protected resource metadata) + **11b** (OpenIddict authorize/token, PKCE, `identity.McpOAuthClients`, admin API, JWT bearer). Identity migration `McpOAuthOpenIddict`. Operator: `docs/deployment/RELEASE_0.30.11.15_UPGRADE_fa.md`; user guide footer **0.30.11.15**. Package built **2026-12-07**: `artifacts\raavi-0.30.11.15.zip` (~134 MB, 1328 files; `release.json` commit `40d5f8c`). Backend: `dotnet build` Release OK; `McpOAuth*` tests green.

### Release 0.30.11.14 — package (2026-12-06)

Includes **0.30.11.13**. EKOS stage: **page custom fields**, **page request form** + **follow-up** (publish request, approval, playbook tasks), **workflow `schedule.cron`** (15‑minute sweep, webhook-only), **smart-search index** includes custom field text, knowledge-queue filters/sync, template library revisions, systems knowledge hub. Wiki migrations: `TemplateLibraryCategoryRevisions`, `PageCustomFields`, `PageRequestForm`, `PageRequestFollowUpAndWorkflowCron`, `PageRequestFollowUpSync`. Operator: `docs/deployment/RELEASE_0.30.11.14_UPGRADE_fa.md`; user guide footer **0.30.11.14**. Package rebuilt **2026-12-07**: `artifacts\raavi-0.30.11.14.zip` (~128 MB, 1215 files; `release.json` commit `9d87b8b` — MCP phases 6.5–10, space playbook library, migration `SpaceRequestPlaybooks`). Backend: `dotnet build` OK; targeted PageRequest + Workflow domain tests green. Frontend: `npm run build` OK; Vitest 331+ passed (workflows + knowledge-records harness fix).

### Release 0.30.11.13 — package (2026-12-05)

Includes **0.30.11.12**. EKOS slices (knowledge graph, label/Jira graph projection EKOS-1.4, Smart Search filter bar EKOS-1.6, saved searches EKOS-1.5, decision/incident register, queue/web import, quality snapshots, Persian search folding, server task filter presets), **SimplePublicPages** + `/p/{space}/{slug}`, Wiki migrations through `UserTaskFilterPresets`. Module-boundary fix: wiki web-import AI via `IAiTextCompletionService`; legacy AI-prompt migration orchestrated in API host; page tree lists **folder** nodes again. Operator: `docs/deployment/RELEASE_0.30.11.13_UPGRADE_fa.md`; user guide footer **0.30.11.13**. Package built **2026-12-05**: `artifacts\raavi-0.30.11.13.zip` (~127 MB, 1198 files; tree commit at build `6e090fa` — **rebuild zip** after post-build fixes: `isSafeHref` aligned with server, read-only selection quoting + jsdom-safe selection bar, Vitest harness). Backend: `dotnet build` OK; architecture + web-import HTML tests green; full `dotnet test` still has unrelated integration failures on this machine (auth challenge ordering, migration fakes). Frontend: `npm run build` + **318/318 Vitest** OK (2026-12-05).

**Last updated:** 2026-12-05 (release **0.30.11.13** — EKOS + simple public pages)

### Release 0.30.11.12 — MCP gateway package (2026-11-29)

### MCP agent gateway (2026-11-28)

Phase **0** (`docs/mcp/`, **ADR-060**): repository assessment, security/approval design, tool catalog. Phase **1** (`mcp/` Node package): read-only knowledge tools over existing `/api/v1` with **PAT**; STDIO + Streamable HTTP hosts; no DB migrations. Phase **1.1 stabilization:** complete (`PHASE_1_1_STABILIZATION_REPORT.md`). Phase **2 (2026-11-28):** **ADR-061** — `Raavi.Agents`, wiki page agent operations, Approval Center (`PHASE_2_FINAL_VERIFICATION_REPORT.md`, `PHASE_2B_IMPLEMENTATION_REPORT.md`, `PHASE_2C_IMPLEMENTATION_REPORT.md`, [APPROVAL_POLICY.md](./mcp/APPROVAL_POLICY.md)). Phase **3a (2026-11-28):** read-only task + calendar MCP tools (`PHASE_3_IMPLEMENTATION_REPORT.md`). Phase **3b (2026-11-28):** task writes via ADR-061 handlers + MCP + Approval Center previews (`PHASE_3B_IMPLEMENTATION_REPORT.md`). Phase **3b.1 (2026-11-28):** architecture review + hardening tests (`PHASE_3B1_HARDENING_REPORT.md`; Agents **36/36**). Phase **3c.1 (2026-11-28):** calendar hardening (`PHASE_3C1_HARDENING_REPORT.md`). **Phase 3 closed** (`docs/mcp/PHASE_3_CLOSURE.md`). **Pre-production (blocking):** live MCP E2E only (`calendarId` Create grant closed — `EnsureCanCreateOnCalendarAsync` + 6 grant tests). Phase **4a (2026-11-28):** governance + integration **read** MCP tools (`PHASE_4A_IMPLEMENTATION_REPORT.md`). Phase **4b (2026-11-28):** wiki governance/relationship + Jira page agent writes — closure [PHASE_4B_CLOSURE.md](./mcp/PHASE_4B_CLOSURE.md). Phase **4c (2026-11-29):** task↔Jira agent writes (`jira.task.*`, ProjectManager MCP tools) — [PHASE_4C_IMPLEMENTATION_REPORT.md](./mcp/PHASE_4C_IMPLEMENTATION_REPORT.md). Phase **5a–5b (2026-11-29):** composite MCP tools incl. knowledge quality (`missing_knowledge_links`, `page_knowledge_quality`, `batch_review_due_knowledge_quality`); production read smoke `npm run smoke:governance` — [PHASE_5_IMPLEMENTATION_REPORT.md](./mcp/PHASE_5_IMPLEMENTATION_REPORT.md). Phase **6 (2026-11-29):** `AdminAgent` MCP tools + `/admin/mcp` analytics UI — [PHASE_6_IMPLEMENTATION_REPORT.md](./mcp/PHASE_6_IMPLEMENTATION_REPORT.md). **Pre-production:** system admin bootstrap on E2E DB verified in browser; live MCP E2E still pending tenant PAT + scenarios ([LIVE_E2E_ENVIRONMENT_READINESS.md](./mcp/LIVE_E2E_ENVIRONMENT_READINESS.md), [AGENT_WRITE_E2E.md](./mcp/AGENT_WRITE_E2E.md)). **Deferred:** OAuth, delegated approvers, Prompt Hub MCP.

**Last updated:** 2026-11-24 (AI Handoff module)

### AI Handoff — client-side external AI transfer (2026-11-24)

Clipboard + new-tab workflow (no provider APIs): installation `Raavi:Handoff:DefaultProviders`, tenant admin CRUD (`ai.HandoffProviders`, `ai.HandoffUserPreferences`), API `/api/v1/handoff/*`, SPA module `frontend/src/modules/handoff` on page view/edit (incl. **block** at cursor + Prompt Hub `section` context), profile preferences, comments, tasks, smart search, **whiteboards** (incl. untexted shape markers), **databases** (visible rows), **calendar** (single event + visible range), **blog posts**, and Prompt Hub render for instructions. Wiki migration `PendingModelSyncHandoff` widens `TenantPathLinkRewrites.Prefix` to varchar(200) (no data loss). Tests: `AiHandoffTests` (11), Vitest `handoff-*`. API: `docs/api/HANDOFF_API.md`; admin merged `GET /admin/providers`, bulk `PUT /admin/providers/reorder`. Admin UX: drag reorder + confirm delete. User guide: `docs/user-guide/fa/index.html` (#u-handoff). Docs: `docs/architecture/AI_HANDOFF.md`. **Still deferred:** Playwright E2E, minor module surfaces.

**Last updated:** 2026-11-27 (PDF/Word file import on page create)

### Page create — PDF / Word import (2026-11-27)

`POST /api/v1/spaces/{key}/file-import` (multipart `file`, ≤25 MB, `.pdf` / `.docx`) converts text into a validated `raavi.doc` for the create-draft flow; UI on **Create content** (`wiki.draft.fileImport`). Package **PdfPig** (MIT). **`PdfExtractedTextNormalizer`** fixes reversed Persian/Arabic glyph order from many PDFs. Not preserved: images, tables, rich layout; legacy `.doc` not supported. Tests: `FilePageImportTests` (2), `PdfExtractedTextNormalizerTests`.

**Last updated:** 2026-11-27 (release 0.30.11.9: delta sync + ADR-012 + page share/grants UI)

### Release 0.30.11.17 — Confluence per-page refresh (2026-12-13)

Migrated pages: panel on view/edit (`GET /content/{id}/confluence`, `POST …/sync`), quick-find (`POST /confluence/resolve-page`); workspace token from `migration.ConfluenceConnections` only (no PAT in member UI). Package `artifacts/raavi-0.30.11.17.zip`; `RELEASE_0.30.11.17_UPGRADE_fa.md`; `WIKI_API.md` + `CONFLUENCE_MIGRATION.md` §6c; `/help/fa/`; `ConfluencePageSyncTests`.

### Confluence incremental sync (2026-11-26)

REST delta sync (`MigrationMode.DeltaExecute`, CQL `lastmodified`), workspace connection fields `LastDeltaSyncAt` / sync space map, API `POST …/sync` + `PUT …/sync-settings`, admin UI **هم‌اکنون همگام‌سازی کن** with migration-style report/events. Docs: `CONFLUENCE_MIGRATION.md` §6b.

**Last updated:** 2026-11-24 (Phase 8: XML comments + migration report UI)

### Confluence comment import fix (2026-11-24)

Inline comment quotes longer than 500 characters are truncated at import (Confluence allows longer selections); avoids `comment.anchor_invalid` skipping every comment on real corpora.

### Jira remote-link migration fix (2026-11-24)

Confluence `ImportFromMigrationAsync` used `IPageTextReader` (needs interactive user) → background job linked 0 Jira issues despite remote-link matches. Fixed via `IPageIssueMigrationPageLookup`; imported links defer inline Jira remote upsert to Hangfire.

### Release 0.30.10 — package (2026-11-24)

AI Handoff (API + SPA + admin reorder/merge + DB migrations `AiHandoff`, `PendingModelSyncHandoff`). Operator: `docs/deployment/RELEASE_0.30.10_UPGRADE_fa.md`; `artifacts\raavi-0.30.10.zip`.

### Release 0.30.9 — package (2026-11-24)

Jira remote-link migration fix + 0.30.8 feature set. Operator: `docs/deployment/RELEASE_0.30.9_UPGRADE_fa.md`; `artifacts\raavi-0.30.9.zip`.

### Release 0.30.8 — package (2026-11-24)

Operator doc: `docs/deployment/RELEASE_0.30.8_UPGRADE_fa.md`; build: `New-ReleasePackage.ps1 -Version 0.30.8` → `artifacts\raavi-0.30.8.zip` (includes Prompt Hub wave 2 + Phase 8 migration report/XML comments).

### Phase 8 — XML comments + report UI (2026-11-24)

`SiteXmlBackupSource.ListCommentsAsync` parses `Comment` + `BodyContent` from `entities.xml` (replies via `parent`, inline metadata when present). Migration report panel shows `comments` totals (fa/en). Docs: `CONFLUENCE_MIGRATION.md` §5.1–5.2.

### Prompt Hub wave 2 + 0.30.8 (2026-11-24)

Legacy wiki AI prompts: admin status panel on Prompt Hub (`GET|POST /admin/legacy-wiki-ai-prompts/*`), integration test. Stream run: final SSE metadata, stop (`AbortSignal`), fallback to `execute`. `invalidatePromptListCache` on publish/share and hub mutations. Page edit: flush pending draft on tab hide. Confluence: `manualMacroPages` in report UI; optional `spacePermissionsXmlArchivePath` on jobs. Upgrade: `docs/deployment/RELEASE_0.30.8_UPGRADE_fa.md`.

### Editor UX + Prompt Hub on edit (2026-11-24)

`PageEditView` uses Prompt Hub only; legacy wiki `ai-prompts` admin API/UI removed. Prompt run dialog streams via `execute-stream`; copy-only prompts offer insert on page. Smart draft autosave, prompt list cache on page picker, Markdown insert via `markdownToDoc`. `PageTextReader` prefers draft body for editors. Confluence migration wizard (5 steps) + key-map suggestions from dry-run report.

### Release 0.30.7 — Confluence migration admin, tenant path link rewrites (2026-11-23)

### Release 0.30.7 — Confluence migration admin, tenant path link rewrites (2026-11-23)

Migration jobs: PATCH/DELETE when not running; report lists failed pages with Confluence/Raavi links. Per-tenant `TenantPathLinkRewrites` + admin **نگاشت پیوندها** (merged with installation `Raavi:Links:PathRewrites` for HTML render, editor and export). Checklist: `docs/development/FEATURE_SHIPPING.md`. Upgrade: `docs/deployment/RELEASE_0.30.7_UPGRADE_fa.md`.

### Confluence migration — Jira page–issue links (2026-11-22, complete for Raavi; Templar sync in sibling repo)

Confluence job imports `PageIssueLink` from in-page `jira` macros and optional Jira remote-link scan (`JiraRemoteLinkScanMaxIssues`, optional `JiraRemoteLinkProjectKeys` in job UI). `GET /integrations/jira/migrated-pages/resolve` and Templar inbound `GET|POST /integrations/templar/*` (`TemplarInboundApiKey`). User guide (fa) updated. Release **0.30.6**. Docs: `CONFLUENCE_MIGRATED_JIRA_LINKS.md`.

### Phase 7b — S3 object storage + attachments (2026-11-17, complete)

`IObjectStorage` → `S3ObjectStorage` (AWS SDK) / `LocalObjectStorage` fallback; `Attachment.StorageKey`; migration `AttachmentsS3`; `AttachmentService` persists to object storage. Frontend: attachment quota display, `attachmentQuota()` API.

### Phase 7c — Full-text search (2026-11-17, complete)

`IFullTextIndex` wired into `PublishingService` (index on publish, remove on trash/purge, re-index on restore); `WikiSearchService` routes to OpenSearch / EF LIKE fallback with ACL post-filter; `SearchView.vue` at `/wiki/search`; `CommandPalette.vue` full-text entry. API: `GET /search`.

### Phase 7b — Browser Web Push notifications (2026-11-17, complete)

VAPID (RFC 8292) + aes128gcm message encryption (RFC 8291) using native .NET 10 crypto (no external NuGet). `PushSubscription` entity + migration `PushSubscriptions`; `NotificationFanOut` sends push after in-app fan-out; `GET /notifications/push/key`, `POST/DELETE /notifications/push/subscribe`; service worker `public/sw.js`; `webPush.ts`; profile page browser-push toggle. Configure: `Raavi:Notifications:WebPush:VapidSubject/PublicKey/PrivateKey`.

### Tenant page presentation + media embeds (2026-11-15, complete)

Per-tenant `system.TenantWebPresentation` (direction, extra class/CSS, GA4 measurement id); `GET/PUT /api/v1/tenant/presentation`; public field on `GET /host/context`. Editor `raavi.embed` (YouTube, Vimeo, OSM, Google Maps embed URL), schema v6, admin **صفحات و جاسازی** (`/admin/presentation`). Installation secrets template: `sandbox-defaults/installation.env.example` (includes `RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey`). Tests: `PresentationSettingsTests`, `EmbedMediaTests`, editor fixture suite.

### Jira linking + Confluence migration UX (2026-11-15, complete)

Jira Cloud REST v3 auto-detect (`JiraRestApi`), create-meta extra fields in page/task Jira dialogs, `SpaceLayout` router remount removed, migration report “copy author suggestions” + REST space view grants import (when API readable). Docs: `JIRA_CLOUD_REST.md`, `JIRA_INSTANCE_QA.md`.

### Workspace feature toggles (2026-11-15, complete)

Installation caps in `sandbox/config/feature-flags.json`; per-workspace disable list in `system.TenantFeatureFlags`; effective flags on `GET /host/context` and admin `GET/PUT /tenant/features`; module route groups return 404 `feature.disabled` when off. Frontend: `/admin/features`, router/nav guards. Tests: `TenantFeatureTests`. Docs: `TENANCY_API.md`, user guide (fa).

### Enterprise Task Management — G analytics / harden (2026-11-15, complete)

`GET /spaces/{key}/tasks/analytics` + JSON export, **Overview** task view, CSV columns extended, worker `HostCompositionTests` fix. Report: [G_TASK_ANALYTICS_REPORT.md](task-management/G_TASK_ANALYTICS_REPORT.md). Tests: `TaskGTests`. **Stages B–G complete.**

### Enterprise Task Management — F task AI (2026-11-15, complete)

Task draft, page/meeting extract (confirm-to-apply), assist, factual risks, assignee recommendations; `TaskAiService` + wiki ports; Tasks `TaskAiPanel`, page/meeting UI. Report: [F_TASK_AI_REPORT.md](task-management/F_TASK_AI_REPORT.md). Tests: `TaskAiTests`.

### Enterprise Task Management — E4 automation / bulk / SLA (2026-11-14, complete)

`task.*` workflow triggers, `POST /spaces/{key}/tasks/bulk`, `SlaResolveBy` + `TaskSlaSweepJob`, UI bulk + workflow designer. Report: [E4_TASK_AUTOMATION_REPORT.md](task-management/E4_TASK_AUTOMATION_REPORT.md). Tests: `TaskE4Tests`.

### Enterprise Task Management — E3 task templates (2026-11-14, complete)

`TaskTemplates`, template API, save-from-task / create-from-template, Tasks UI. Report: [E3_TASK_TEMPLATES_REPORT.md](task-management/E3_TASK_TEMPLATES_REPORT.md). Test: `TaskTemplateTests`.

### Enterprise Task Management — E2 task recurrence (2026-11-14, complete)

`TaskRecurrences`, materialized instances, recurrence API/job, task editor **Repeat** panel. Report: [E2_TASK_RECURRENCE_REPORT.md](task-management/E2_TASK_RECURRENCE_REPORT.md). Tests: `TaskRecurrenceTests`.

### Enterprise Task Management — E1 task due reminders (2026-11-14, complete)

`TaskReminders`, `GET/PUT /tasks/{id}/reminders`, `TaskReminderJob`, task editor reminders panel. Report: [E1_TASK_REMINDERS_REPORT.md](task-management/E1_TASK_REMINDERS_REPORT.md). Tests: `TaskReminderTests`.

### Enterprise Task Management — D5 unified inbox (2026-11-14, complete)

`tasks/inbox` with `sourceKind`; list **Source** filter. Report: [D5_UNIFIED_INBOX_REPORT.md](task-management/D5_UNIFIED_INBOX_REPORT.md). Test: `TaskInboxTests.Inbox_merges_native_tasks_and_linked_jira_issues`. **Stage D complete.**

### Enterprise Task Management — D4 task Jira links (2026-11-14, complete)

`TaskIssueLinks`, task editor Jira panel, `/tasks/{id}/jira-links`. Report: [D4_TASK_JIRA_LINKS_REPORT.md](task-management/D4_TASK_JIRA_LINKS_REPORT.md). Test: `TaskIssueLinkTests.Create_and_link_jira_issue_from_task`.

### Enterprise Task Management — D3 meeting actions (2026-11-14, complete)

`TaskMeetingCaptures`, calendar **Action items** panel, `GET/POST /calendar/events/{id}/tasks`. Report: [D3_MEETING_ACTIONS_REPORT.md](task-management/D3_MEETING_ACTIONS_REPORT.md). Test: `CalendarTests.Meeting_events_capture_manual_action_items_as_tasks`.

### Enterprise Task Management — D2 task↔content links (2026-11-14, complete)

`TaskContentLinks`, ADR-059, API + task editor **Related pages**; page task list includes secondary links. Report: [D2_TASK_CONTENT_LINKS_REPORT.md](task-management/D2_TASK_CONTENT_LINKS_REPORT.md). Test: `TaskTests.Task_content_links_support_secondary_pages_and_primary_sync`.

### Enterprise Task Management — D1 page task links (2026-11-14, complete)

`GET /content/{id}/tasks`, page **Related tasks** panel, create from selection (read + edit), `?task=` deep link. Report: [D1_PAGE_TASK_LINKS_REPORT.md](task-management/D1_PAGE_TASK_LINKS_REPORT.md). Test: `TaskTests.Content_tasks_list_requires_page_view_and_returns_linked_tasks_only`.

### Enterprise Task Management — C7 stabilization (2026-11-14, complete)

List cursor (opt-in), `task.status.changed` activity, task date index, cross-view regression. Report: [C7_STABILIZATION_REPORT.md](task-management/C7_STABILIZATION_REPORT.md). **Stage C complete.**

### Enterprise Task Management — C6 workload & allocation (2026-11-14, complete)

`TaskEstimateAllocations`, workload API, tenant default capacity, space **Workload** view + allocation editor. Report: [C6_WORKLOAD_REPORT.md](task-management/C6_WORKLOAD_REPORT.md). Test: `TaskTests.Workload_allocations_enforce_sum_and_unassign_clears_rows`.

### Enterprise Task Management — C5 timeline / Gantt-lite (2026-11-14, complete)

`TaskDependencies` + timeline API; space tasks **Timeline** view with bars and FS deps (cycle-safe). Report: [C5_TIMELINE_REPORT.md](task-management/C5_TIMELINE_REPORT.md). Test: `TaskTests.Timeline_tree_and_dependencies_reject_cycles`.

### Enterprise Task Management — C4 calendar overlay (2026-11-14, complete)

Tasks with start/due dates on `/calendar/occurrences` as `sourceKind=Task` overlay (`TaskCalendarOverlay`); calendar UI toggle, filter, drag-reschedule via task PUT. Report: [C4_CALENDAR_OVERLAY_REPORT.md](task-management/C4_CALENDAR_OVERLAY_REPORT.md). Test: `CalendarTests.Task_overlay_*`.

### Enterprise Task Management — C3 Kanban board (2026-11-14, complete)

`GET /spaces/{key}/tasks/board` (columns by workflow status key, cap 50/column); transition `toStatusId` resolves across pinned versions; space tasks **List | Board** UI with drag-and-drop. Report: [C3_KANBAN_REPORT.md](task-management/C3_KANBAN_REPORT.md). Tests: `TaskTests` **17**; `tasks.test.ts` **5**.

### Enterprise Task Management — C2 workflow designer (2026-11-14, complete)

Draft/publish, transition matrix UI, enable/disable, migrate-tasks-to-latest, version list. Report: [C2_WORKFLOW_DESIGNER_REPORT.md](task-management/C2_WORKFLOW_DESIGNER_REPORT.md). Tests: `TaskTests` **16**; `dotnet test` **598** (with C1/C2 suite).

### Enterprise Task Management — C1 workflow foundation (2026-11-14)

ADR-057 Accepted. Default open/done workflow per space; transitions-only status changes; lazy + list/get backfill for legacy tasks. Report: [C1_WORKFLOW_FOUNDATION_REPORT.md](task-management/C1_WORKFLOW_FOUNDATION_REPORT.md). Tests: `TaskTests` 13; `dotnet test` **595**; `tasks.test.ts` 4.

### Public documentation portal — Phases B–F complete (2026-11-13)

**2026-12-09 — Personal read highlights:** per-user SQL (`ContentPagePersonalHighlights`) + anonymous guest cookie (`raavi_hl_guest`) on public pages; text-quote decorations on view, draft edit, and `/docs`/`/p`; list panel (jump, clear, orphan prune), click-to-remove, active highlight, `POST /me/highlights/merge-guest` on login. API: `GET/PUT /content/{id}/highlights`, `GET/PUT /api/v1/public/docs/spaces/{key}/pages/{slug}/highlights`. Migration: `20261209143000_ContentPagePersonalHighlights`. Tests: `PageHighlightTests` (incl. guest merge).

ADR-058 Accepted. Anonymous portal (`/docs/**`, `/api/v1/public/docs/*`), admin (`SpacePublicDocsPanel`, wiki admin API), HMAC attachments + SQL search, preview tokens. **2026-12-08 — Public page SEO (layers 1–4):** per-page SEO fields (`GET/PUT /api/v1/content/{id}/seo`) with quality hints (`titleLength`, `imagesMissingAlt`, …), portal defaults (site name, default OG image), JSON/API meta + OG/Twitter/JSON-LD on public pages, sitemap index + space home in sitemap, configurable `RobotsDisallowPaths`, **SSR** at `GET /docs/{spaceKey}/{slug}` and `GET /p/{spaceKey}/{slug}` (+ `/api/v1/public/docs/spaces/{spaceKey}/pages/{slug}/html`; Vite dev proxies `/docs` and `/p` document navigations to the API). UI: `PageSeoDialog` (SERP/social preview, length meters, alt warning). Migration: `20261208123000_PagePublicSeo`. Docs: [WIKI_API.md](api/WIKI_API.md), user guide fa `#a-seo`, [PHASE_F_STABILIZATION.md](public-documentation/PHASE_F_STABILIZATION.md). Regression: `PublicDocumentationTests` (SSR `/docs` + `/p`, page SEO, images missing alt), `PublicPageSeoHelperTests`. IIS SPA `deployment/iis/web.config` proxies public page GET/HEAD to API.

### Enterprise Task Management — C0 Stage C architecture (2026-11-12)

Design-only package under `docs/task-management/stage-c/` (assessment, target architecture, data/API/UI, C1–C7 roadmap, risks). No code/schema/API changes. Awaiting PO for C1 (+ proposed ADR-057).

### Enterprise Task Management — B6 testing & stabilization (2026-11-12)

Regression suite hardening (cycle/ETag, soft-delete attachment 404, includeDeleted Edit gate, ActualSpent reconcile flag, active time index). Security/API/docs pass for B1–B5. Report: `docs/task-management/B6_STABILIZATION_REPORT.md`. Awaiting PO for Stage C.

### Enterprise Task Management — B5 estimation & time tracking (2026-11-12)

`TaskTimeEntries` + ActualSpent recompute (opening-balance seed for legacy ActualSpentMinutes). Manual Remaining/Progress policies. FE time panel + estimate fields. Report: `docs/task-management/B5_ESTIMATION_TIME_TRACKING_REPORT.md`.

### Enterprise Task Management — B4 task collaboration (2026-11-12)

TaskComments / TaskAttachments / TaskWatchers + Activity.TaskId; reuse RaaviDocument mentions, sniff/limits, outbox; in-app notify only with linked page (ADR-056). FE collaboration panel. Report: `docs/task-management/B4_TASK_COLLABORATION_REPORT.md`. Awaiting PO for B5.

### Enterprise Task Management — B3 subtasks & checklists (2026-11-12)

Parent/child (depth ≤8, promote, delete guard), task checklists (mandatory items block complete), FE tree + checklist UI. Report: `docs/task-management/B3_SUBTASKS_CHECKLISTS_REPORT.md`.

### Enterprise Task Management — B2 multiple assignees (2026-11-12)

Hardening: one Responsible max, role-change history (soft-remove+insert), primary unique index, assignees history API, FE role select, concurrency/conflict mapping. Report: `docs/task-management/B2_MULTIPLE_ASSIGNEES_REPORT.md`. Awaiting PO for B3.

### Enterprise Task Management — B1 data model (2026-11-12)

Approved plan `docs/task-management/B1_DATA_MODEL_AND_MIGRATION_PLAN.md`. M1: `ActualSpentMinutes`, `ProgressPercent`, `BlockCompleteWhenOpenChildren`; assignee unique tightened to one user/task; parent-complete policy; docs/ADR-056 updated.

### EKOS Phase 2 — Ask citations UX (EKOS-10) (2026-11-12)

`CitationRefs` strips invalid `[n]` from Ask answers; sources carry `cited`. Smart-search links only valid cites, highlights on jump, Cited/Not cited badges. Report: `P2_ASK_CITATIONS_REPORT.md`.

### EKOS Phase 2 — Maintenance scanners (EKOS-8) (2026-11-12)

On-demand `GET /admin/knowledge-maintenance` (tenant admin): review-due, stale pages (`Raavi:KnowledgeMaintenance`), near-duplicate titles. UI can create space tasks; no auto-edit. Report: `P2_MAINTENANCE_SCANNERS_REPORT.md`.

### EKOS Phase 2 — Label suggestions (EKOS-9) (2026-11-12)

Heuristic `GET /content/{id}/label-suggestions` via `ILabelSuggestionProvider` / `ILabelCatalog`. AI `GET /ai/pages/{id}/label-suggestions` picks only catalog slugs (`label_suggest`). Page view merges both; AI badge on AI picks. Report: `docs/enterprise-knowledge-operating-system/P2_LABEL_SUGGESTIONS_REPORT.md`.

### EKOS Phase 2 — Editor AI actions (EKOS-2.1) (2026-11-12; doc/test refresh 2026-12-05)

Confirm-to-apply editor selection actions: summarize, rewrite, expand, simplify, fix-grammar, continue (`POST /ai/pages/{id}/editor/*`). Edit via `IPageEditGate`; selection client-only (no draft body to the model). `EditorAiDialog` on page edit; continue inserts after the range, others replace it in the draft only. Report: `docs/enterprise-knowledge-operating-system/P2_EDITOR_AI_REPORT.md`. FE: `frontend/tests/editor-ai.test.ts`.

### Editor — Persian / RTL polish (2026-11-12)

Tri-state paragraph direction (Auto / LTR / RTL), list markers via `:dir()`, fa UI skips English Typography, ZWNJ via toolbar + `/نیم‌فاصله` + Ctrl+Shift+Space, list indent/outdent, justify align, localized direction labels, slash suggestion positioning with `inset-inline-start`.

### Phase 8 — `raavi.include` (2026-11-12)

Editor schema v5: full-page include node (Confluence `include` macro). Converter + import link pass (`pageId`); view loads published body via existing `GET /content/{id}` (View → unavailable); nesting/cycle depth ≤ 3; slash command; fa/en. Excerpt-include/roadmap still unsupported.

### EKOS C1/C2 — Decision/Incident templates + Jira graph edges (2026-11-11)

Global Decision/Incident page templates (structured sections, no entities). Jira PageIssueLinks project to `KnowledgeRelationships` (Origin=Integration). See `docs/enterprise-knowledge-operating-system/C1_C2_REPORT.md`.

### EKOS Stage B4–B5 (2026-11-11)

Outbox coverage for governance/relationship events (`B4_REPORT.md`). Regression: governance, relationships, Rag, SpacePage, LabelTaxonomy, EndpointAuthorization, Calendar — all green in filtered runs (`B5_REPORT.md`).

### EKOS Stage B3 — Unified Discovery Filters (2026-11-11)

`IDiscoveryContentFilter` + `/ai/search` facets (owner, review owner, classification, lifecycle, reviewDue, relationshipType, contentType, updated range). Smart-search UI + URL state for classification/lifecycle/relationship/reviewDue; tags remain AND with LabelService. No new migration. See `B3_REPORT.md`.

### EKOS Stage B2 — Knowledge Relationships (2026-11-11)

Table `content.KnowledgeRelationships` (ADR-055, migration `KnowledgeRelationships`). Content↔Content edges: RelatedTo, References, DependsOn, Documents, Implements, Supersedes; Origin Manual/SystemGenerated/Integration; external target columns reserved. APIs list/create/delete; UI panel on page; outbox `content.relationship_created|removed`. Manual-only delete; View both ends. Tests: `KnowledgeRelationshipTests`.

### EKOS Stage B1 — Knowledge Governance Foundation (2026-11-11)

Additive `content.ContentGovernance` (ADR-054, migration `ContentGovernance`). Page DTO + `PUT /content/{id}/governance` + `GET /content/review-due`; outbox `content.owner_changed|review_scheduled|reviewed|classification_changed|governance_updated`. UI: page governance panel + home “pages needing review”. Restricted classification gated from Ask/RAG model context. Retention/Legal Hold not implemented. Tests: `ContentGovernanceTests`.

### EKOS Stage A — assessment only (2026-11-11)

Product vision and target architecture for Raavi as an Enterprise Knowledge Operating System. Docs under `docs/enterprise-knowledge-operating-system/` (vision, capability matrix, domain/graph/search/AI/governance/integration, roadmap, backlog, risks, final assessment). Stage B implementation started with B1.

### Enterprise Labels / Tags (2026-11-11)

Evolved `content.Labels` + `ContentLabels` (no parallel Tags module). Migration `LabelTaxonomy`: DisplayName, NormalizedName, Slug, hierarchy, archive, `LabelAliases` + RLS. `LabelService` + admin APIs; multi-label AND/OR + descendants search; page suggestions; smart-search tag filter; admin UI `/admin/labels`; outbox `label.*` / `content.label_added|removed`. Docs: `docs/tags/*`. Tests: `dotnet test --filter Label` → **17 passed**.

### Jira ↔ Wiki page linking (2026-11-11)

### Jira ↔ Wiki page linking (2026-11-11)

Bidirectional Page–Issue relationships (Raavi owns links; Jira owns issue fields). Docs: `docs/integrations/JIRA_WIKI_LINKING_*.md`, `TEMPLAR_PAGE_ISSUE_EVENTS.md`. **Backend:** `PageIssueLinks` / `PageIssueLinkContexts` + integrations outbox (migration `PageIssueLinks`, RLS); `JiraIssueClient` (projects/createmeta/create/search/remotelink on DC API v2); `PageIssueLinkService` (create/link/unlink/refresh, Remote Link retry job, authz via `IPermissionEvaluator`); endpoints under `/pages/{id}/jira-links` and `/integrations/jira/*`. **Frontend:** selection-bar create/link, `LinkedJiraPanel` on page view, i18n en/fa. Templar: event contract + outbox types only (no fake Templar host). Tests: `dotnet test --filter "PageIssueLink|IssueConnector|IssueReference"` → **24 passed**; `npx vitest run tests/locales.test.ts` → **6 passed**. **Known limits:** createmeta-driven custom fields partial; TextQuote locate is toast/hint (full ProseMirror re-anchor later); Jira Cloud API v3 not targeted; write needs connector PAT with Create + Link Issues.

### Calendar V1 — Stage A foundation (2026-11-11)

Calendar V1 core P0 + overlays (`docs/calendar/`): grants FreeBusy/Full, rich events, personal/org create, recurrence scopes, reminders job + prefs/TTS UI, Day/Week/Agenda + picker, Templar disabled shell (`Raavi:Calendar:Templar`), Jira read-only due overlay. Migrations `CalendarBoards` + `CalendarV1Core`.

### Calendar V1 — continued (2026-11-11)

Year view; recurrence presets (standup/weekdays/biweekly); grants UI + archive/restore/purge; ICS import (`POST /calendars/{id}/import`, max 1 MB / 200 events) + occurrence `q` search; offline last-view cache and edit block.

### Calendar V1 — tranche 3 (2026-11-11)

Timeline view + now line; drag-drop move (ThisOccurrence for series); context menu (open/duplicate/cancel/delete); create/edit calendar + favourites; type/source filters; `POST /calendar/events/{id}/move`; quiet-hours prefs UI. Tests: `dotnet test --filter Calendar` → **21 passed**; `vitest calendar + locales` → **15**.

### Calendar V1 — tranche 4 (2026-11-11)

Attendees + RSVP (`CalendarEventAttendees`, `POST /calendar/events/{id}/rsvp`); linked page/whiteboard ids (validated via view rights); monthly Nth-weekday recurrence (`RecurMonthWeek` / `monthWeek`); migration `CalendarMeetings` + RLS. In-app invite/reminder notifications only when a linked page exists (Notification Content FK). Tests: `dotnet test --filter Calendar` → **25 passed**; `vitest calendar + locales` → **15**. **Still out:** Google/Outlook/CalDAV/OAuth, sync conflict UI, scheduling assistant, resize, content-less calendar notifications.

### Whiteboard roadmap (Phases 1–5)

Extended existing Konva + Yjs boards (no rewrite). **Backend:** `Description`/`ArchivedAt`/`Background`/`GridStyle`/`UpdatedBy`; favorites; board attachments + `Image`; `RoundRect`/`Star`/`Connector`/`Group`/`Table`; duplicate/archive/restore; revisions (cap 50); server templates; comments; JSON export; schema `raavi.whiteboard` embed (editor schema v4); migration `WhiteboardPhase1` with RLS. **Frontend:** list meta/favorites/archive/templates; autosave + viewport prefs; new tools; align/group/clipboard; live cursors; embed card. Tests: whiteboard domain + API (duplicate/archive/favorite/attachment isolation) and vitest whiteboards/locales. **Out of scope kept:** S3/7b, TipTap Pro, Redis multi-node, AI diagram gen.

### Whiteboard frontend phases 1–3 (2026-11-11)

List: description, favourite, archive/restore, duplicate, archived filter, create dialog with a client template. Board: debounced autosave (800 ms) when not live, manual save kept, viewport remembered per board, fit-selection, rounded rectangle, star, image upload, highlighter, eraser, connector, table, background and grid style, sync status, marquee multi-select, group/align, live cursors and selection. `cd frontend && npx vitest run tests/whiteboards.test.ts tests/liveBoard.test.ts tests/whiteboardLive.test.ts tests/locales.test.ts` → 4 files, 27 tests passed. **Not verified in the browser** (no running API in this session).

Statuses: Not Started · Planned · In Progress · Implemented · Tested · Blocked · Deferred. "Tested" requires executed test evidence (listed).

### Editor TipTap extensions (2026-11-11)

Schema **v3**: `textStyle` gains `backgroundColor`, `fontFamily`, `fontSize`, `lineHeight`; new marks `subscript` / `superscript`. Toolbar: text and background colour swatches, font/size selects, sub/sup. Open TipTap packages wired: BackgroundColor, FontFamily, FontSize, LineHeight, Typography, CharacterCount, Focus, Selection, TrailingNode (Dropcursor/Gapcursor already via StarterKit). Pro/paid TipTap extensions are not used. HTML renderer emits combined textStyle CSS and `sub`/`sup`.

### Editor / login polish (2026-11-10)

LTR login: password reveal icon moves to the inline-start so typed text does not cover it. Editor link dialog: pick a page via space + page tree (cross-space) or type a URL; stored as `/spaces/{key}/pages/{id}`. Configurable `Raavi:Links:PathRewrites` (sandbox + defaults) and tenant **نگاشت پیوندها** rewrite path-prefix hrefs (`vianna/UI/…`) and absolute Jira browse URLs (`jira.…/browse/KEY` → Templar base); bare prefix words without `/` are never rewritten. Jira panel `issueUrl` uses the same rules. Optional `Raavi:Integrations:Jira:SkipRemoteLinkSync` suppresses Remote Link upsert (import/Templar read-only). Deep nested bullet lists: hide Confluence-style empty leading paragraphs in `content.css`. Resolved inline comments keep quote anchors when "show resolved" is on so quote clicks still jump to the passage. Persian empty search: «موردی یافت نشد». RTL bullet lists: list-item paragraphs inherit direction and CSS flips markers via `:has(> p[dir=rtl|ltr])`.

## Phase 12 — Enterprise readiness (split: 12a workspace export and 12b backup/restore scripts and 12c performance baseline done; deletion/purge, scheduling, HA, large-scale/k6 load tests, hardening pending)

### 13c — Browser walk-through of the running app (2026-11-08)

Dev API + workers + Vite started; signed in as the dev workspace admin in the built-in browser. **Covered:** 15 global/admin routes (home, spaces, tasks, calendar, approvals, profile, members, groups, sign-in methods, AI, connectors, webhooks, export, permissions, Confluence migration) and 9 routes of a space (home, workflows, whiteboards, slides, databases, calendar, tasks, settings, create) loaded with correct headings and **no console errors**; a whiteboard was created, a rectangle drawn and saved ("saved" toast); the page editor opened an existing page with panel/math/Mermaid content, the new **/issue** command was offered, inserted the node and showed the "no tracker connected" state; the test draft was discarded afterwards.

**Defect found and fixed:** the top navigation listed nine admin links next to the five main ones, overflowed an 800 px-wide window (horizontal scroll, wrapped labels). The admin links are now one "Administration" menu (aria-expanded, closes on Escape / navigation / outside click; test added). **Correction:** the "vue-tsc clean" statements for 13a/13b were not backed by a completed run (the compiler ran out of memory silently); a real run with a larger heap found a type error in `tests/issue-link.test.ts` (fixed). Now: `NODE_OPTIONS=--max-old-space-size=4096 npx vue-tsc --noEmit` clean, vitest 25 files / 161 tests. `whiteboards.test.ts` failed once in a loaded parallel run and passed alone and on re-run (timing, not reproduced).

**Not covered:** creating/using slides, databases, workflows, approvals, tasks, calendar events; live co-editing between two browsers; AI, webhooks and connectors with real hosts (dev config allows none); PNG/SVG/PPTX/PDF downloads; mobile widths, dark mode, keyboard-only use, screen readers; English UI. Test data left in the dev DB: whiteboard "Browser check board" in space ENGINEERIN.

### 21 — Comment quotes, e-mail settings, time zone and calendar (ADR-053)

Quote cut + "show more" + jump to the passage; system "E-mail settings" page (SMTP / pickup, protected password, test message, applied to API and Workers live); Administration → Display (time zone, calendar, default language) applied to every displayed time; calendar-aware date and date-time fields. Tests: 2 backend, 5 frontend. **Not verified:** a real SMTP server, the Persian picker on real devices, time display on every single screen (formatters were unified in the screens that used ad-hoc ones).

### 20 — Prompt Hub (ADR-052)

Library (personal/public, categories tree with drag & drop, search/filter/sort), editor on the existing Tiptap editor with variable chips and insertion menu, typed input variables, draft/published versions with diff and restore, context providers (page, selection, section, pages, space, Jira issue, generic), preview / manual copy / automatic execution through the shared `AiService.CompleteAsync`, ratings and feedback, usage events and statistics, fork, administrator analytics, "AI prompts" button on pages (save as draft page / add to page draft with confirmation). Tests: 6 + 8 + 3 backend (PromptHubTests, PromptRunTests, PromptTemplateTests), 11 frontend. **Not done / not verified:** Templar and Jira-project context (unavailable), user/group sharing, per-permission category rights, retention job, real AI provider and a real Jira (fakes only), visual RTL check, load/perf measurement of the analytics queries.

### 19 — Accounts report, space export/import, worker status (ADR-051)

System "Accounts" page (workspace count per account, filter, delete selected / all without a workspace — only accounts with no membership and no system role), space export (settings) and import (spaces list; pages, tree, labels, attachments, comments, links rewritten), worker indicator in the header (Hangfire heartbeat, administrators only). Tests: 3 backend (accounts, space round trip with link/attachment rewrite, worker status), 5 frontend. **Not verified:** the heartbeat against a really installed `RaaviWorkers` service (tests have no worker: Running was not observed), large archives through IIS, import of tasks/databases/slides/whiteboards/permissions/history (not implemented).

### 18 — Workspace deletion and the "More" menu (ADR-050)

Delete request (code typed, access stops, 14-day grace by `Raavi:Tenants:DeletionGraceDays`), cancel, purge now / daily `TenantPurgeJob` (generic `TenantId` scan inside the tenant scope, audit kept, tombstone keeps code and slug), system UI with dialogs; header: calendar and approvals moved behind a "More" dropdown (`NavDropdown`, also used by Administration). Tests: 3 backend (request/cancel, purge isolation, daily job), 3 frontend. **Not verified:** purge of a large real tenant (timing, log growth) and of data from every module (only a wiki space was seeded); four-eyes approval and orphaned-user cleanup are not built.

### 17 — Persian search folding and application-shell improvements

Folding (ADR-049 addendum), 213 frontend tests, backend suite re-run; UI: Menu button for narrow screens, "page does not exist" page (was a silent redirect), shortcut list on ?, / opens smart search, quick-find offers a text search, back-to-top button. **2026-11-25 editor:** full keyboard shortcut set in the editor (link, headings, lists, strike, code, ZWNJ); **Ctrl+/** opens the shortcut list while editing; toolbar chart insert; **Ctrl+K** in the editor opens the page link dialog (quick find stays **Ctrl+K** outside text fields). **Not verified:** folding on real Persian wikis (only constructed examples), phone layout on a real device.

### 18 — Integrations write, messaging connectors, Redis cache (Phase 13b)

```
dotnet build backend/Raavi.Integrations → clean (pre-existing WebPushSender error in Raavi.Infrastructure unrelated)
vue-tsc → not re-run (no frontend changes)
```

**GitHub/GitLab write:** `GitHubIssueClient` (create issue, add comment — PAT auth, `X-GitHub-Api-Version: 2022-11-28`); `GitLabIssueClient` (create issue, add note — `PRIVATE-TOKEN` header, project path URL-encoded). Endpoints: `POST /integrations/github/{connectorId}/issues`, `POST /integrations/github/{connectorId}/issues/{owner}/{repo}/{number}/comments`, and GitLab equivalents. **Jira write was already done in 13a** (`JiraIssueClient.CreateIssueAsync`, `UpsertRemoteLinkAsync`). **Messaging connectors (Teams + Google Chat):** `MessagingConnector` entity (name, kind, encrypted webhook URL), `MessagingConnectorService` (admin CRUD + member send); Teams payload: Adaptive Card v1.4; Google Chat: `{text}`. Migration `MessagingConnectors` with RLS + FK to `system.Tenants`. Endpoints: `GET/POST /integrations/messaging` (admin), `PUT/DELETE /integrations/messaging/{id}` (admin), `POST /integrations/messaging/{id}/send` (member). **Redis / HybridCache:** `IssueConnectorService.ListAsync` now uses `ITenantCache` (HybridCache → Redis L2 when configured) with 30 s TTL and explicit invalidation on Create/Update/Delete; `IssueLookupService` already migrated to `ITenantCache` in 13a. **Not done:** Outlook (requires OAuth/Graph — planned); per-node messaging rate limit; connector-level send audit log; Adaptive Card rich formatting (images, buttons).

### 17 — AI writing help, related pages, Ask Wiki panel (Phase 11b extension)

```
dotnet build backend/Raavi.AI → clean (no test run; new endpoints only extend existing AiService + RagService)
vue-tsc → clean; EditorAiDialog.vue, RelatedPagesPanel.vue, WikiAskPanel.vue, PageView.vue, PageEditView.vue, api/ai.ts updated
```

Writing help: 4 new editor actions (expand, simplify, fix grammar, continue) added to `AiService.EditorActionAsync` with per-action prompts; endpoints `POST /ai/pages/{id}/editor/{expand,simplify,fix-grammar,continue}`; `EditorAiDialog` extended to handle all 6 actions (continue inserts after selection instead of replacing). AI label suggestions: already complete since Phase 11a — no new backend work. Related pages: `RagService.RelatedAsync` uses the page title + first 300 chars as query, hybrid retrieval with ACL filtering, excludes the source page; endpoint `GET /ai/pages/{id}/related`; `RelatedPagesPanel` in `PageView` loads automatically and shows up to 5 hits. Ask Wiki panel (Phase 11b): `WikiAskPanel` added to `PageView` as a collapsible panel calling the existing `/ai/ask` endpoint. **Not verified:** writing help output quality on real Persian text; related page ranking on a production corpus; Ask Wiki streaming.

### 16 — Smart search and "ask the wiki" (ADR-049, Phase 11b)

```
dotnet test Raavi.Tests → 515 passed (7 new: chunker, vectors, scoring/snippets, keyword search without AI, permission leakage incl. prompt and no-call-when-nothing-readable, hybrid with embeddings + failing provider + model change); vitest + smart-search page tests
live (dev stack, Workers + API): "Index now" → 150 pages / 557 passages indexed in one run from the imported Confluence tenant (785 pages pending, finished by following runs); RAG job registered in Hangfire
```

Index in SQL Server (`ai.Chunks`, `ai.IndexedPages`, migration `SmartSearchIndex`, RLS), hybrid retrieval (keywords + cosine, reciprocal rank fusion), query-time permission filtering, `AiIndexJob` every 15 minutes, `/ai/search`, `/ai/ask`, index administration, embedding model setting, "Smart search" page. **Not verified:** any real provider (OpenAI-compatible embeddings/chat were exercised against the in-process fake only); search quality on real Persian text (no normalisation of Arabic/Persian letter variants yet); brute-force vector search beyond tens of thousands of passages. **Not done:** ANN store, reranking, indexing of comments/attachments/database rows.

### 15 — Operations: status page, logs, activity chart, compression, navigation (ADR-048)

```
dotnet test Raavi.Tests → 508 passed (13 new: request metrics, status endpoint content/privacy/switch, gzip bodies in a varbinary column, client error reporting + search/group/purge/authorization, activity log search by every field, activity stats, security-event search, nightly maintenance); vitest 30 files / 205 tests (11 new); vue-tsc clean
browser (dev stack): /status healthy-with-problems view, then API killed → "cannot reach the server" with the gateway cause; error log row opened with its stack; activity chart on the home page; breadcrumbs on 9 routes; Material theme applied; crop dialog (found and fixed an infinite render loop of the first version)
dev database: content.PageVersions 114.7 MB -> 10.4 MB after the CompressPageVersions migration
```

Status page + `/health/status`, connection banner, error log (`system.ErrorLog`, browser reporter), activity log/chart, security-event search, compressed page bodies, nightly maintenance (`Raavi:Maintenance`), API response compression, breadcrumbs, Material themes, new crop dialog, whiteboard templates/copy-paste/layers/Tab. **Not verified:** a real IIS installation (proxy classification of 502/504/non-API answers was exercised only against the Vite dev proxy); the compression migration on a large database (only 5 000 rows; it switches the RLS policy off inside its transaction); response compression through IIS/ARR; Workers on a real server for the nightly job (tested against the test database only). **Not done:** alerting, metrics shared between API processes, logging of row-level changes of databases/slides/boards.

### 14 — Experience polish (ADR-047)

```
dotnet test Raavi.Tests → 495 passed (8 new: two-step setting, administrator password/picture, shared accounts, theme, workspace logo, database filters/totals, board shapes ×2); vitest 29 files / 194 tests (11 new); vue-tsc clean
browser (dev stack, Persian UI): themes chocolate/ocean applied and the choice read back from /auth/me; member password dialog shows the guided error for a short password; system sign-in without a code (setting off); address column + logo upload (shown top right, then removed); mobile emulation 360 px: no horizontal page overflow on 18 routes after the fix; board with diamond/triangle/line/sticky + grid + inspector; database board view, card move, filter chip, Σ row; page tree connector rules present (computed styles)
```

Fixed: password/icon fields (text no longer under the reveal icon, both text directions); user guide linked from sign-in pages and the header; "Address" column (clickable) in the workspace list; administrators set a member's password and picture (only for accounts that belong to no other workspace); square workspace logo with a crop dialog (system administrators; shown in header, sign-in and invitation pages); `SystemMfaRequired` setting; horizontal space menu; page tree with connector lines; sticky editor toolbar (it was hidden under the title bar and the wrapped header); error guidance (steps + guide link); nine colour themes (tokens, PrimeVue palettes, icon colour) saved in `Users.Theme`; responsive fixes (header wrap on phones, grid pages `minmax(0, 1fr)`, tables scroll in their own box); whiteboard: diamond/triangle/line, grid + snap, numeric geometry, key shortcuts, nudging; databases: column filters, number totals, column visibility, board view, duplicate row, CSV import, column reordering; guide updated. Migrations `UserTheme` (identity) and `TenantLogo` (tenancy, RLS) applied to RaaviDev. **Not verified:** a real IIS installation; the logo/theme/admin-password paths with real users; Safari/Firefox; a screen reader on the crop dialog; the page tree lines in a deep (5+ levels) tree and in LTR.

### 13h — Brand assets and profile pictures (ADR-046)

```
dotnet test Raavi.Tests → 487 passed (6 new avatar tests); vitest 28 files / 183 tests (5 new); vue-tsc clean
browser (dev stack): logo + favicon links load; a 640×400 picture uploaded through the profile page became 256×256 WebP (3.4 KB), shown in the header, profile, members list, page header and comments; removed again
```

Brand package in `docs/branding` and `frontend/public` (favicons, manifest, logos), `BrandLogo` on the header and sign-in pages, guide header/favicon. Profile pictures: table `identity.UserAvatars` (migration applied to RaaviDev), content-sniffed PNG/JPEG/WebP only, ≤ 512 KB and ≤ 1024 px, served only to active members of the same workspace, versioned immutable URLs, batched lookups, `UserAvatar` component. **Not done:** pictures where the API gives only a name (activity feed, history, creators of databases/slides/boards/events, mentions), server-side re-encoding, tenant export of pictures, real IIS verification.

### 13g — Path addressing and a default workspace (ADR-045)

```
dotnet test Raavi.Tests → 481 passed (22 new: prefix parsing, option validation, real-pipeline requests); vitest 27 files / 178 tests (14 new); vue-tsc clean
browser (dev stack, Addressing=Both then DefaultTenantCode=ACME): /t/acme/ login + 11 pages without errors; /system/login with /system/api calls; root = default workspace
```

`Raavi:Hosting:{Addressing,PathPrefix,DefaultTenantCode}`; workspaces at `system-host/t/<slug>/`, default workspace at the root, administration at `/system`. **Not verified:** a real IIS installation, OIDC/Jira sign-in and real-time editing under a path prefix; `Location` headers carry no prefix. Risk: one browser origin for all workspaces (ADR-045).

### 13f — Bootstrap system administrator (ADR-044)

```
dotnet test Raavi.Tests → 459 passed (3 new bootstrap tests); vitest 26 files / 164 tests (3 new); vue-tsc clean (NODE_OPTIONS=--max-old-space-size=4096)
```

Settings `Raavi:Authentication:Bootstrap:SystemAdministrator` (empty by default) create the first system administrator at API start when none exists; its temporary password opens only `/auth/system/first-login` → setup page (new password per policy + TOTP). Migration `BootstrapAdministrator` adds `Users.MustChangePassword`. **Not verified:** on a real server; the migration was not applied to RaaviDev yet. Also fixed: a flaky wait in `whiteboards.test.ts`.

### 13e — IIS hosting of the API, Persian install guide (ADR-041 addendum)

`deployment/iis/web.config` (shipped in `web/`), `ConfigSync.ps1` (sandbox sync + migrator only; operators copy folders and stop/start services), `INSTALL_WINDOWS_IIS.md` / `_fa.md`. **Not verified:** a real IIS/ARR/URL Rewrite/NSSM installation, the per-site ARR variant, WebSocket (`/hubs`) through ARR.

### 13d — Browser walk-through, second round (2026-11-08)

Same dev stack and browser as 13c; only the two console errors of the signed-out start-up (`/auth/me` 401) appeared during the whole session. **Verified end to end in the real UI:** slide deck (create, add slide, presentation mode); database (create, add rows, edit a cell, value persisted after reload); workflow (create → publish a new page → the run log shows "label 'newpage' added" and the page carries the label); page (create draft, task list, publish with the publish dialog); workspace task (create); calendar event (create, shown on the Persian-calendar grid with accessible day buttons); whiteboard and editor from 13c. No application defect found in this round.

**Observed, not defects:** inline task lists in pages are not linked to the tasks store (documented in 9a); "My tasks" lists only tasks assigned to the user. A doubled line in my test page came from my own repeated typing, confirmed in the saved document.

**Still not covered:** approvals (needs a second user), live co-editing between two browsers, AI/webhook/connector calls with real hosts, PPTX/PDF/PNG/SVG/CSV downloads (downloads need explicit permission), mobile widths, dark mode, keyboard-only and screen-reader use, English UI. **Test data left in the dev DB (space ENGINEERIN):** whiteboard "Browser check board", deck "Browser check deck", database "Browser check db", workflow "Browser check rule", page "Browser check page", task "Browser check task", event "Browser check event".

### 13a — Issue tracker connectors: GitHub, GitLab, Jira (ADR-043)

```
dotnet test Raavi.Tests → 455 passed (23 new: reference parsing incl. hostile input, host policy, admin CRUD/token handling, lookups for the three trackers, error mapping, cache, disabled connector, tenant isolation)
npx vitest run (frontend) → 24 files / 154 tests passed (4 new); vue-tsc clean
```

Per-tenant read-only connectors (title, status, link) with a write-only encrypted token, installation allow-list `AllowedConnectorHosts`, SSRF-guarded client, strict reference patterns, 256 KB cap, 60 s cache, 300 lookups/user/hour. Admin page `/admin/connectors` with a "check a reference" panel; member API `GET /integrations/issues/lookup`. **Not verified:** any real GitHub/GitLab/Jira (fakes only), Jira Cloud, OAuth/App tokens, MRs. **Not done:** Teams, Outlook, Google, per-cluster rate limit. Migration `IssueConnectors` applied to RaaviDev. Editor node `raavi.issue` ("Issue link" slash command; shared manifest + fixture, so backend/frontend/collaboration parity tests cover it; 5 view tests): backend 455 / frontend 159 / collaboration 14 passed.

### 12f — Backup scheduling, status and failure alerts (ADR-042)

```
powershell deployment/scripts/backup/Test-BackupSchedule.ps1 -ServerInstance '(localdb)\MSSQLLocalDB'   → 21 checks passed, 0 failed
```

`Invoke-ScheduledBackup.ps1` (status + log + alerts on failure/recovery), `Test-BackupFreshness.ps1` (monitoring exit codes), `Register-RaaviBackupTasks.ps1` (Task Scheduler, -WhatIf/-Replace/-Unregister). **Not done / not verified:** webhook, SMTP and Event Log alerts against real endpoints (only the script hook was exercised), tasks under SYSTEM/service accounts, Linux cron/SQL Agent registration, off-site copy, scheduled restore drills.

### 12e — Security review notes and endpoint authorization guard

```
dotnet list package --vulnerable --include-transitive → none; npm audit --omit=dev (frontend) → 0
dotnet test Raavi.Tests                                → all passed (new: EndpointAuthorizationTests, 228 routes, 24 reviewed anonymous routes)
```

`docs/architecture/SECURITY_REVIEW.md` records what was verified and, explicitly, what was not. **Not done:** penetration test, DAST, full ASVS L2 walk-through, log-scrubbing test, collaboration/SPA re-review.

### 12d — Release package and upgrade script (ADR-041)

```
powershell deployment/scripts/release/Test-ReleaseScripts.ps1   → 22 checks passed, 0 failed (real dotnet publish of api/workers/migrator, first install + upgrade in a temp folder)
```

`New-ReleasePackage.ps1` (folder + zip + release.json with SHA-256, refuses sandbox/secrets/local files), `ConfigSync.ps1` (sandbox init/sync + migrator; `-SkipMigrator`, `-WhatIf`). **Not done / not verified:** automatic folder replace/rollback (operator-owned), package signing, PowerShell 7/Linux, a real server install.

### Sandbox as home of instance files + upgrade sync (ADR-040)

Key ring (`sandbox/data/keys`), mail pickup (`sandbox/data`), collaboration signing key and `collaboration.env` (`sandbox/secrets`) now live in the sandbox; relative paths resolve against the sandbox root. `sandbox-defaults/config` ships the version's settings; `Raavi.Migrator sandbox check|sync` adds new settings/files without touching existing values (originals to `sandbox/backups`); shipped scalar defaults are the lowest configuration layer; API/Workers warn on drift. `sandbox/README.md` lists what to keep. Tests: 6 new (sync, defaults layer, path resolution, repo drift guard). **Not done:** release packaging script, automatic migration of renamed keys, a hosted-environment (Linux/Docker) run of the sync, moving an old profile key ring automatically.

### 12c — Performance baseline (ADR-039)

```
dotnet test Raavi.Tests                                  → 425 passed (load tests inert without RAAVI_LOAD=1)
RAAVI_LOAD=1 … --filter Category=Load                    → 1 000 pages/40 users: 152 req/s, 0 errors; 4 000 pages/80 users: 198 req/s, 0 errors, p99 ≤ 1.1 s
```

Hot reads issue 1–13 SQL statements, not growing with item count (no N+1). No code optimisation was needed. Details: `docs/development/PERFORMANCE_BASELINE.md`.

**Not done / not proven:** 500 users, 100k pages, attachments, WebSocket load, OpenSearch; k6 scripts; closed-loop, client and server share one i5-3470, LocalDB — not a capacity statement.

### 12b — Backup, restore and restore drill for SQL Server (ADR-038)

```
powershell deployment/scripts/backup/Test-BackupScripts.ps1 -ServerInstance '(localdb)\MSSQLLocalDB'   → 16 checks passed, 0 failed (3 consecutive runs)
powershell deployment/scripts/backup/Test-RestoreDrill.ps1 -SourceDatabase RaaviDev                     → PASSED: 66 tables, 5 530 rows, 1 row-level-security policy; backup 4.9 s (131 MB), restore 5.1 s, CHECKDB 1.9 s
```

`Backup-Raavi.ps1` (full/differential/log, CHECKSUM, verify, optional encryption/compression/copy-only, manifest with SHA-256, safe retention), `Restore-Raavi.ps1` (hash check first, chain validation, side-database restore, point in time, overwrite only with `-Replace` + the exact name), `Test-RestoreDrill.ps1` (restore into a new throw-away database, CHECKDB, row counts and structure incl. RLS policies, cleanup, report, exit code). The self-test found and fixed three defects (colliding file names that overwrote a backup, STOPAT compared in server-local time, a drill backup that would have replaced the differential base). The dev drill ran against a copy of the real development database; nothing of it was changed or kept.

**Not done / not verified:** encrypted backups (LocalDB cannot create them — code path untested), scheduling and alerting, off-site copy, secrets / Data Protection key ring backup, a drill that starts the API/workers/collaboration server on the restored copy, other SQL Server versions or editions, object storage / OpenSearch / Redis (not in use).

### 12a — Workspace data export (ADR-037)

```
cd backend && dotnet test Raavi.Tests    → Passed: 423, Failed: 0   (new: ExportUnitTests 1, ExportTests 2 API: contents, permission filtering, tenant isolation, concurrency)
cd frontend && npm run build && npm test → ok; 23 files, 150 tests (new: export.test.ts 2); npm audit (production) 0
```

Tenant administrators download a ZIP built on demand in a temporary file (nothing stored): spaces, current pages with labels, comments and attachments, tasks, events, databases with rows, slide decks, whiteboards (JSON, SVG for boards), manifest and user names. Scope is **what the exporting administrator may view** — restricted pages, private spaces of others and other tenants are absent from files and counts (tests assert the hidden text appears nowhere in any file); hostile attachment names cannot escape their folder; one export per workspace at a time; attachments capped at 1 GB. UI: admin "Data export" page stating exactly what is and is not included. **Not tested:** a large workspace (time and memory), the browser download itself, opening the archive on another OS. No dedicated audit-log entry (the manifest records the exporter).

**Not in 12a:** tenant deletion with retention and purge, complete dump by the installation administrator, job/link delivery (needs 7b), import, history export, backup/restore automation, HA, load tests, hardening review.

## Phase 11 — AI & integrations (split: 11a AI assistant done; RAG, integrations, webhooks pending)

### 11d — Outbound webhooks (ADR-036)

```
cd backend && dotnet test Raavi.Tests    → Passed: 420, Failed: 0   (new: WebhookUnitTests 4 pure, WebhookTests 3 API/outbox against an in-process receiver)
EF: has-pending-model-changes (Integrations) → none; new module context IntegrationsDbContext, migration Initial (RLS)
cd frontend && npm run build && npm test → ok; 22 files, 148 tests (new: webhooks.test.ts 3); npm audit (production) 0
```

Tenant administrators define webhooks (URL, events, optional space); Raavi POSTs signed JSON (ids only, no titles or text) through the outbox: idempotent per (webhook, event), retried with back-off on 5xx/timeouts/unreachable, final on other 4xx, automatic switch-off after 20 failures in a row, delivery log without bodies, secret shown once and stored protected, installation-wide host allow-list with connect-time address checks. UI: admin "Webhooks" page (create/edit with event groups and space, test ping, secret rotation, delivery log). **Never run against a real receiver or in a real browser**: the receiver is an in-process fake and the real SSRF connect callback (DNS resolution) is not exercised by tests; the signature scheme was verified by recomputing it on the receiver side in the tests.

**Not in 11d:** payload templates, replay of failed deliveries, inbound webhooks, per-receiver rate limits, secret rotation overlap, named integrations (Jira/GitHub/GitLab/Teams/Outlook/Google), RAG (11b).

### 11c — Live whiteboards with Yjs (ADR-035)

```
cd backend && dotnet test Raavi.Tests    → Passed: 413, Failed: 0   (new: BoardAddressTests 1, BoardCollaborationTests 3 API: tickets, signed state/updates, validation, checks)
cd collaboration && npm test             → 14 tests, all passing in 6 consecutive runs (new: 4 board tests on a real Hocuspocus server + 1 fixture contract test)
EF: has-pending-model-changes (Wiki)     → none; new migration WhiteboardLiveState
cd frontend && npm run build && npm test → ok; 21 files, 145 tests (new: liveBoard.test.ts 8, whiteboardLive.test.ts 3); npm audit (production) 0
```

Boards become a second document kind on the collaboration server: editors get a board ticket, edit through Yjs (per-element field maps + order array, so concurrent changes to different fields of one element both survive), see who else is on the board, and undo only their own changes. The server persists the **full** Yjs state with the converted element list on the board row; the API validates it like a REST save. A whole-board save clears the live state and resets editors. Readers, and everyone when the collaboration server is off or unreachable, keep the ordinary whole-board editing. A frontend-generated fixture is decoded by the server tests so the two Yjs implementations cannot drift.

**Verified:** convergence, persistence and restart of a real Hocuspocus server with real Yjs clients; API validation, tickets, tenant isolation, rights re-checks; the binding logic; the view's live/fallback/reset behaviour with an in-memory session. **Not verified:** the full chain API ⇄ collaboration server ⇄ browser (no signed-in browser session, so never run end to end), the Konva canvas under live remote updates, multi-user latency, and multi-node operation. The 'reset drops the live state' test of the collaboration server was already timing-sensitive (about 1 run in 4 failed on the previous code too); it now tolerates an in-flight store, and the underlying narrow race is documented in the ADR.

**Not in 11c:** live view for readers, live cursors, offline cache, Redis multi-node, board history.

### 11a — AI assistant on pages (ADR-034)

```
cd backend && dotnet test Raavi.Tests    → Passed: 409, Failed: 0   (new: AiClientTests 3 pure, AiTests 5 API against an in-process OpenAI-compatible fake)
EF: has-pending-model-changes (Wiki, AI) → none; new module context AiDbContext, migration Initial (RLS)
cd frontend && npm run build && npm test → ok; 19 files, 134 tests (new: ai.test.ts 3); npm audit (production) 0
```

Per-tenant OpenAI-compatible provider (base URL, model, write-only key protected with a tenant-bound Data Protection purpose), summarise a page / ask about one page, usage accounting (token counts only), monthly token cap, per-user hourly limit, installation-wide host allow-list with connect-time address checks (SSRF). Leakage tests: a user without View, another tenant (with AI on) and an unknown id all get the same 404 and the fake provider records **zero** calls. Prompt: the page is delimited untrusted data; long pages are cut and the model told; answers are plain text. UI: admin "AI assistant" page (settings, usage), assistant panel on pages when AI is on. **Never run against a real model or in a real browser** — the provider is an in-process fake and the UI was tested with components only. Prompt-injection robustness of real models is not tested.

**Not in 11a:** embeddings/RAG over spaces (no vector store: SQL Server 2016 compat 130, OpenSearch deferred), editor writing help, streaming, retry/fallback/multiple providers, non-OpenAI protocols, Jira/GitHub/GitLab/Teams/Outlook/Google integrations, webhooks.

## Phase 10 — Workflows & automation (split: 10a–10c done; designer branching + CallWebhook added 2026-11-25; per-workflow cron, parallel steps, approval-as-action still pending)

### 10c — Scheduling, reminders, flow view (ADR-033)

```
cd backend && dotnet test Raavi.Tests    → Passed: 401, Failed: 0   (new: SchedulingTests 3 API/job, StaleTriggerDomainTests 1; jobs run directly in the tenant scope)
EF: has-pending-model-changes (Wiki)     → none; new migration WorkflowStaleDays
cd frontend && npm run build && npm test → ok; 18 files, 131 tests (workflows.test.ts now 3); npm audit (production) 0
```

Approvals with a due date get a reminder (one day before) and an overdue notice (at the due date) as per-request tenant jobs that re-check the request when they run. New workflow trigger `content.stale` (N days without an update): daily system job `TenantFanOut<StaleSweepJob,…>` enqueues a per-tenant sweep through the new `ITenantJobScheduler.EnqueueForTenant`; a page is handled once per update, within the workflow's hourly run budget. UI: stale-day field, read-only flow view (list toggle + live preview in the editor), two new notification kinds. **Not verified:** the Hangfire recurring registration and real execution by a running worker (tests call the job code directly; the fan-out was tested with a recording scheduler); UI not exercised in a real browser. Not covered: the "failed sweep run" path.

**Not in 10c (still):** per-workflow cron schedules, reminders for tasks/calendar, run retention, parallel workflow branches. *(Approval reminder lead time is now `Raavi:Approvals:ReminderLeadDays`; overdue escalation to space administrators who hold `ManagePermissions` on the space.)*

### 10b+ — Approval chains, groups & workflow link (2026-11-25) · release **0.30.11**

Operator doc: `docs/deployment/RELEASE_0.30.11_UPGRADE_fa.md`; user guide footer **0.30.11**.

### Release 0.30.11.12 — package (2026-11-29)

Includes **0.30.11.11**. **MCP agent gateway** (`mcp/` in release zip), `Raavi.Agents` + Approval Center UI, admin **MCP agents** analytics (`GET /admin/agent-operations/summary`), MCP Phases 5–6 composite/admin tools. **DB migration:** `AgentOperationsInitial` (`agent` schema) if not already applied. Operator: `docs/deployment/RELEASE_0.30.11.12_UPGRADE_fa.md`; user guide footer **0.30.11.12**. Package: `artifacts\raavi-0.30.11.12.zip` (commit `6e090fa`, ~1365 files, ~126 MB, incl. `mcp/` + `docs/mcp/`).

### Release 0.30.11.11 — package (2026-11-27)

Includes **0.30.11.10**. PDF import: **`PdfExtractedTextNormalizer`** reorders reversed Persian/Arabic glyphs from common PDFs; warning `pdf.rtl_reordered`. No DB migration. Operator: `docs/deployment/RELEASE_0.30.11.11_UPGRADE_fa.md`; `artifacts\raavi-0.30.11.11.zip` (commit `6e090fa`, 1239 files, ~126 MB).

### Release 0.30.11.10 — package (2026-11-27)

Includes **0.30.11.9**. PDF/Word (`.docx`) file import on page create (`file-import` API + create-form UI). No DB migration. Operator: `docs/deployment/RELEASE_0.30.11.10_UPGRADE_fa.md`; `artifacts\raavi-0.30.11.10.zip`.

### Release 0.30.11.9 — package (2026-11-27)

Confluence delta sync, ADR-012 MVP (nested groups, content grants, share links, messaging/integrations hub), page UI for grants + share (`/share/:token`). DB migrations: `ConfluenceConnectionDeltaSync`, `Adr012NestedGroups`, `Adr012AclAndShareSettings`, `Adr012ContentGrantsAndShareLinks`. Operator: `docs/deployment/RELEASE_0.30.11.9_UPGRADE_fa.md`; `artifacts\raavi-0.30.11.9.zip` (commit `6e090fa`, 1214 files, ~121 MB).

### Patch 0.30.11.8 (2026-11-26) — path rewrites on API page body (no DB migration)

`DocumentDisplayEnricher` on published page GET: plain-text linkify + absolute `href` in memory so mapping works without relying on `/editor/link-rewrites` on the client.

### Patch 0.30.11.7 (2026-11-26) — read-view stability + related-page links (no DB migration)

Fix blank read view: skip double list-prune on API bodies, safe `setContent` fallbacks, linkify only in inline containers. Related pages / wiki-ask use correct route params (`key`/`id`). Path-prefix hrefs clickable via `looksLikePathPrefixHref`.

### Patch 0.30.11.6 (2026-11-26) — plain-text path linkify (no DB migration)

`PathPrefixPlainTextLinkify`: same `PathRewrites` rules linkify plain `vianna/…` and matching `http(s)` (Jira→Templar) in read view + HTML export; storage unchanged. Confluence migration accepts path-prefix `href`s.

### Patch 0.30.11.5 (2026-11-26) — fix blank page after list prune (no DB migration)

Do not strip the leading empty paragraph before a nested list (`listItem` requires `paragraph` first); drop empty `bulletList`/`orderedList` after ghost prune; safe `setContent` fallback. Operator: `RELEASE_0.30.11.5_UPGRADE_fa.md`. **Required if 0.30.11.4 leaves page body empty.**

### Patch 0.30.11.4 (2026-11-25) — Confluence list wrapper hoist + AI Handoff copy (no DB migration)

Hoists `listItem` rows that only contain empty paragraph(s) + one nested list (common Confluence depth wrapper); strips leading empty paragraphs before nested lists; frontend `pruneListGhosts` on read view; CSS uses adjacent-sibling selectors (Chromium mis-matches `:has(> p:not(:where(…)))`). AI Handoff: copy via `execCommand` **before** `window.open`; modal **کپی متن** / **Copy text** button; empty-content warning; footer layout; page handoff prefers editor plain text. Operator: `docs/deployment/RELEASE_0.30.11.4_UPGRADE_fa.md`; user guide **0.30.11.4**. Package: `artifacts/raavi-0.30.11.4.zip`.

### Patch 0.30.11.2 (2026-11-25) — nested list ghosts + Jira remote-link permission (no DB migration)

`ListGhostPruner` on `RaaviDocument.Parse`; Confluence converter + `content.css` for spacer/wrapper list items; `PageIssueLinkRemoteSync` treats `issue.upstream_denied`/`forbidden` as synced when issue metadata exists; reconcile on page jira-links list. Operator: `docs/deployment/RELEASE_0.30.11.2_UPGRADE_fa.md`; user guide **0.30.11.2**.

### Patch 0.30.11.3 (2026-11-25) — AI Handoff UX (no DB migration)

Handoff dialog title (`handoff.dialogTitle`), clipboard reliability (`tryExecCommandCopy` + config preload), page-view text fallback (`DocumentBody.getPlainText()`), Prompt Hub filter (`handoffPromptFilter`: page/selection/section/space/generic). Operator: `docs/deployment/RELEASE_0.30.11.3_UPGRADE_fa.md`; user guide **0.30.11.3**. Vitest `handoff-prompt-filter`.

Wiki migration `ApprovalChains` (`FlowKind`, `CurrentStepIndex`, `StepsJson`, assignment `StepIndex`, PK includes step). Sequential chains (≤5 steps, each with All/Any, users + groups expanded via `IPrincipalDirectory.GetActiveGroupMemberUserIdsAsync`); step advance on `DecideAsync` expands only the new step (avoids self-approver on prior steps); overdue escalation to space permission administrators; `Raavi:Approvals:ReminderLeadDays` in both sandbox config files. Workflows: trigger `approval.requested` / `approval.decided`, action `RequestApproval` (runs as workflow author via `WikiActor`). UI: chain request on page, `RequestApproval` in workflow designer. Editor v8 fixtures (`raavi.tabs`/`tab`/`pageProps`/`countdown`) + HTML render smoke. Tests: `ApprovalTests` (incl. sequential chain), `WorkflowTests` (`RequestApproval`), `RaaviDocumentTests` fixtures, `workflows.test.ts` (shortcuts stub).

### 10a+ — Designer branching & webhooks (2026-11-25)

Wiki migration `WorkflowBranching` (`ConditionsMatchAll`, `ElseActionsJson`). Rules: AND/OR conditions, else actions when conditions fail, action `CallWebhook` (explicit webhook id, event type `workflow.invoked` via `IWorkflowWebhookInvoker`). UI: reorder conditions/actions/else actions (HTML5 drag-and-drop), webhook picker, flow preview shows OR/else branch. Tests: `WorkflowTests` +2 (OR/else, webhook), Vitest `workflows.test.ts` updated for new API fields.

### 10b — Approvals (ADR-032)

```
cd backend && dotnet test Raavi.Tests    → Passed: 397, Failed: 0   (new: ApprovalDomainTests 2 pure, ApprovalTests 3 API through the real outbox dispatcher)
EF: has-pending-model-changes (Wiki)     → none; new migration Approvals (RLS, composite FKs)
cd frontend && npm run build && npm test → ok; 18 files, 130 tests (new: approvals.test.ts 4); npm audit (production) 0
```

A page can have one pending approval request with 1–10 named approvers (mode All or Any; any rejection ends it and needs a comment; due date optional). Editors request, assigned approvers decide, requester/space admin cancel; approvers must be able to read the page when asked and when deciding; users who cannot read the page get 404. Revision-token concurrency between simultaneous decisions; "page changed since the request" flag. Notifications through the outbox (requested → approvers, outcome → requester, cancel → pending approvers) with a fresh View check. UI: approvals panel on every page (history, approve/reject/cancel, request dialog with user picker), personal "Approvals" page (waiting for me / requested by me) in the main navigation, four new notification kinds. **Not exercised in a real browser** (component tests only). The simultaneous-decision race (412 + retry) rests on the EF concurrency token and was not tested concurrently.

**Not in 10b (original scope):** delegation, e-mail, approval-before-publish, retention. *(Chains, groups, configurable reminder lead, overdue escalation, and workflow action/trigger landed in 10b+ above.)*

### 10a — Workflows (ADR-031)

```
cd backend && dotnet test Raavi.Tests    → Passed: 392, Failed: 0   (new: WorkflowDomainTests 2 pure, WorkflowTests 3 API through the real outbox dispatcher)
EF: has-pending-model-changes (Wiki)     → none; new migration Workflows (RLS + composite FKs, unique run key)
cd frontend && npm run build && npm test → ok; 17 files, 126 tests (new: workflows.test.ts 2); npm audit (production) 0
```

Rules per space (administrators only): trigger = page event, conditions (title / content type / label, AND), actions `AddLabel` and `Notify` (watchers or the actor; recipients' View right re-checked). Engine = outbox handler: one `WorkflowRun` per (workflow, event) (idempotent), failed runs retried by the outbox with back-off, skipped runs for unmet conditions / missing page / rate limit (100 executed runs per workflow per hour), no action emits page events so rules cannot loop. UI: per-space "Workflows" page (admins), form editor, on/off, run history; new "workflow" notification kind. **Not exercised in a real browser.** Not covered by tests: the Failed→retry path and the hourly rate limit (both rely on code paths that need fault injection / 100 events); the watcher View-right re-check is code-shared with comment notifications and not re-tested here.

**Not in 10a (original scope):** approvals, e-mail/edit-content actions, explicit-user recipients, run retention, tenant-wide rules. *(Branching, else branch, CallWebhook, and drag-and-drop designer landed in 10a+ above; task triggers reuse the same engine.)*

## Phase 9 — Advanced content types (split: 9a tasks, 9b calendar, 9c databases, 9d slides and 9e whiteboards done; live board co-editing and advanced macros pending)

### 9e — Whiteboards (ADR-030)

```
cd backend && dotnet test Raavi.Tests    → Passed: 387, Failed: 0   (new: WhiteboardDomainTests 2 pure, WhiteboardTests 3 API incl. SVG well-formedness/escaping)
EF: has-pending-model-changes (Wiki)     → none; new migration Whiteboards (RLS + composite FK)
cd frontend && npm run build && npm test → ok; 16 files, 124 tests (new: whiteboards.test.ts 7); npm audit (production) 0
```

Konva chosen over Fabric after measuring (62 KB vs 90 KB gzip for a comparable editor; ADR-030). Boards per space: rect, ellipse, text, sticky note, arrow, pen; select/move/resize/rotate (transformer), pan/zoom/fit, colours, line width, duplicate, stacking order, undo/redo, element list + inspector as the accessible path, unsaved-changes guard, whole-board ETag saves, permissions from the space, PNG export (canvas) and SVG export (server). The Konva canvas was **driven in a real browser through a throw-away harness page** (select, drag-move, creation of rect/pen/arrow/text, anchor resize 160×90 → 220×150, PNG export 2× opaque, stage restored); the signed-in editor page (toolbar, inspector, save) was only exercised through component tests with a stand-in canvas, because no signed-in browser session was available. One timing-sensitive frontend test (`databases`) failed once while the backend suite ran concurrently and passed on an unloaded rerun.

**Not in 9e:** live co-editing (Yjs — needs a "board" kind in the collaboration server, ADR-030), images, attached connectors, re-shaping arrows/strokes, grouping, snapping, board history, PDF export.

### 9d — Slides (ADR-029)

```
cd backend && dotnet test Raavi.Tests    → Passed: 382, Failed: 0   (new: SlideDomainTests 2 pure, SlideTests 3 API incl. OpenXmlValidator 0 errors)
EF: has-pending-model-changes (Wiki)     → none; new migration Slides (RLS + composite FK)
cd frontend && npm run build && npm test → ok; 15 files, 117 tests (new: slides.test.ts 5); npm audit (production) 0; NuGet vulnerable: none
```

Slide decks per space: ordered text slides (Title / Bullets / Text layouts) with speaker notes, Ltr/Rtl direction, stable slide ids, whole-deck ETag saves, permissions from the space. UI: per-space "Slides" list, editor with slide strip (add, reorder, delete), live preview, presenter mode (keyboard, notes, mirrored arrows for RTL), unsaved-changes guard. Export: PPTX on the server (Open XML SDK, schema-validated with OpenXmlValidator, speaker notes, RTL) and PDF through a shell-less print page (browser "Save as PDF"). **PPTX was not opened in PowerPoint; UI not exercised in a real browser.**

**Not in 9d:** images, shapes, tables, charts, transitions, themes, PPTX import, slide embedding in pages, co-editing/comments, deck history, server-side PDF.

### 9c — Databases (ADR-028)

```
cd backend && dotnet test Raavi.Tests    → Passed: 377, Failed: 0   (new: DatabaseDomainTests 2 pure, DatabaseTests 3 API)
EF: has-pending-model-changes (Wiki)     → none; new migration Databases (RLS + composite FKs)
cd frontend && npm run build && npm test → ok; 14 files, 112 tests (new: databases.test.ts 3); npm audit (production) 0
```

Metadata-driven tables per space: columns (Text, Number, Date, Checkbox, Select, Url) stored as data with stable ids, rows as validated JSON, no runtime DDL. Server-side free-text filter, one-column sort (empty last), paging, CSV export (BOM, formula-safe), ETag concurrency for schema and rows, permissions from the space, type of existing columns locked. UI: per-space "Databases" list, table with in-place cell editing, sortable headers, search, column editor dialog, read-only rendering without Edit. Verified through unit/API/component tests; **not exercised in a real browser**.

**Not in 9c:** relations/rollups/formulas, multi-select/user/file columns, saved views, filters per column, board/gallery layouts, CSV import, embedding in pages, row-level permissions, row history, search indexing.

### 9b — Calendar (ADR-027)

```
cd backend && dotnet test Raavi.Tests    → Passed: 372, Failed: 0   (new: CalendarRecurrenceTests 10 pure, CalendarTests 4 API; isolation model test covers content.CalendarEvents)
EF: has-pending-model-changes (Wiki)     → none; new migration Calendar (RLS + composite FK)
cd frontend && npm run build && npm test → ok; 13 files, 109 tests (new: calendar.test.ts 6); vue-tsc clean
```

Space calendars with all-day and timed events (stored as wall-clock + IANA zone), daily/weekly/monthly/yearly recurrence with interval, weekdays, end date or count, evaluated in the Gregorian or the Persian calendar for monthly/yearly rules; cancelling single occurrences; ETag concurrency; permissions from the space; cross-space feed (`/calendar`) limited to viewable spaces; iCalendar export (Persian month/year series as explicit RDATE lists). UI: nav "Calendar" and a per-space link, month grid in Jalali or Gregorian (toggle, tenant default), RTL-aware navigation, create/edit dialog with the date shown in the active calendar next to the native date input. Verified through unit/API/component tests; **not exercised in a real browser** (no dev session this step).

**Not in 9b:** editing one occurrence separately, attendees/reminders, iCalendar import/subscription, browser-side time-zone conversion, a Jalali date picker (the native `<input type=date>` is Gregorian; the Jalali date is shown beside it), search indexing.

### 9a — Tasks (ADR-026)

```
cd backend && dotnet test Raavi.Tests    → Passed: 358, Failed: 0   (new: TaskTests 4; isolation model test covers content.Tasks)
EF: has-pending-model-changes (Wiki)     → none; new migration Tasks (RLS + composite FK)
cd frontend && npm run build && npm test → ok; 12 files, 103 tests (new: tasks.test.ts 3); npm audit (production) 0
```

Space tasks with assignee, due date, notes and optional page link; permissions from the space (Edit to write, the assignee may complete/reopen their own task, assignees must be able to view the space, a task of an invisible space does not exist); "My tasks" across spaces; ETag concurrency; CSV export (UTF-8 BOM, formula-safe). UI: nav "Tasks" (`/tasks`) and a "Tasks" link per space (`/spaces/:key/tasks`) with create/edit dialog, open/done filter, overdue tag, dates in the active calendar. Verified through API/unit tests; **not exercised in a real browser** (no dev session).

**Not in 9a:** assignment notifications, recurring tasks and calendar views (9b), search indexing, linking inline editor task lists to this store, labels. Each of 9b–9e is a separate step.

## Phase 8 — Confluence migration (IN PROGRESS; source chosen: REST first, XML later)

### 8a-1 — REST source adapter and storage-format converter (done)

```
cd backend && dotnet build Raavi.slnx            → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.Tests            → Passed: 328, Failed: 0   (new: StorageFormatConverterTests 11, ConfluenceRestSourceTests 14 incl. 8 host-policy cases)
live (RAAVI_CONFLUENCE_TEST_URL/TOKEN set)       → Confluence 10.2.13 build 23551: 11 spaces, 327 versions (first 12 pages of each space, all versions) fetched via REST, converted and validated by the real editor schema: 0 failures
```

Live findings on the customer's test server (Data Center 10.2.13; resolves Q2 for this build): `/rest/api/content/{id}/version` returns 404, the **experimental** endpoint lists all versions (number, author, time, message) and `?status=historical&version=N` returns historical bodies; version/build come from `/rest/applinks/1.0/manifest` (`/rest/api/settings/systemInfo` is 404); `/rest/api/search/user` is 404; `type=attachment` listing returns nothing (attachments must be read per page). Dataset: 782 current pages, 1668 versions, 4 distinct authors, depth ≤ 5, 24 labels, no blog posts, comments or restrictions seen. Unsupported macros in this data (kept as escaped text, counted): `ac:macro` (old-style, 40), `contentbylabel`, `roadmap`, `children`.

| Component | Status | Notes |
|---|---|---|
| `StorageFormatConverter` (XML parse, DTD prohibited, no resolver; fixed entity table) | Tested + live | headings, lists (loose text/nesting), tables with spans, code/noformat, panels (info/note/warning/tip/panel), expand, status, toc, task lists, layouts flattened, inline-comment markers, images lifted to blocks, links (page → `raavi:confluence-page?space=&title=` placeholder for the link pass, unsafe hrefs dropped), unknown macros → `unsupported` node with escaped source + counted + warning, unparseable bodies kept escaped |
| `ConfluenceRestSource` (read-only GET, bearer PAT, throttling, 429/5xx back-off, runtime version-endpoint probe) | Tested + live | token never in errors/logs |
| `SourceHostPolicy` (allow-list, loopback/link-local/metadata always refused, re-checked at connect time) | Tested | `Raavi:Migration:AllowedSourceHosts` (empty = deny all) — **not yet wired to configuration** |

### 8a-2 — Importer, job machinery and administration API (done; no UI yet)

```
cd backend && dotnet build Raavi.slnx            → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.Tests            → Passed: 341, Failed: 0 (twice in a row)   new: ConfluenceMigrationTests 11, Hangfire serialization regression 1, fan-out regression 1; push test made race-proof
EF: has-pending-model-changes (Wiki, Migration)  → none; new migrations Wiki `ImportProvenance` (additive columns + filtered unique indexes), Migration `InitialMigration` (schema migration, RLS)
live, real stack (API + Workers + Hangfire + LocalDB) against Confluence 10.2.13, via the HTTP API as the dev tenant admin:
  dry run   → 11 spaces, 782 pages, 1668 versions read and converted, 0 failures
  execution → 782 pages, 1669 versions imported, 261 links resolved / 9 unresolved, validation 0 issues
  re-run    → imported exactly 1 new version (a page edited in Confluence meanwhile), nothing duplicated
  database  → 782 unique pages, 1670 imported versions, no numbering gaps, current version = newest everywhere, no leftover link placeholders, no tokens left on finished jobs
```

**Acceptance (roadmap):** *spaces, pages, all versions, authors, timestamps, links migrated; re-run creates no duplicates* — met for spaces, pages, versions (original time, comment, source author kept as source identity), hierarchy (parents before children), labels, home pages and links; authors are kept as *source identities*, not mapped to Raavi users (see below). Attachments were **not** imported (51 references seen; images are imported as image nodes without a file).

**Defects found and fixed while running it end to end:**
- *Tenant jobs never executed on a real Hangfire server (since Phase 3):* `TenantJobRunner.RunAsync<TJob,TArgs>` is a generic method and Hangfire does not store method type arguments, so jobs could be enqueued but never deserialized ("does not contain a method with signature"). This also affected Phase 5 scheduled publishing, whose test only used a recording fake. Fixed by making the runner a generic class; the regression test round-trips a scheduled job through Hangfire's real serializer.
- *Notification fan-out (Phase 7a)* added an auto-watch row before checking that the page still exists → a `content.created` event for a purged page failed on a foreign key and retried forever. Fixed (+ test).
- *Push race (Phase 7a):* a notification created between a client connecting and the push service's first look at that user became the silent baseline and was never pushed. The service now also signals a user it sees for the first time; the test now asserts the client's real behaviour (re-reading its unread count on every signal).
- The generated migration base class `Migration` clashes with the `Raavi.Migration` namespace; the generated Migration-module migration declares its base type fully qualified (do the same for future ones).

| Component | Status | Notes |
|---|---|---|
| `IContentImporter` / `ContentImporter` (Wiki) | Tested + live | page-atomic, schema-validated, idempotent by unique source keys; no wiki events emitted; link pass |
| `MigrationDbContext` (Jobs, Events), RLS | Tested | token stored only protected, erased when the job ends |
| `ConfluenceMigrationJob` (Hangfire tenant job): dry run, execute, pause/cancel/resume, per-page failure isolation, space-key conflicts, report | Tested + live | owner must still be a tenant administrator when it runs |
| Admin API `/api/v1/migrations/confluence` (docs/api/MIGRATION_API.md) | Tested + live | tenant administrators only; allow-listed hosts only |

### 8a-3 — Migration administration UI (done; browser check pending)

```
cd frontend && npm run build   → vue-tsc + vite build succeeded
cd frontend && npm test        → 10 files, 96 tests passed (new: migration.test.ts 6)
```

`/admin/migrations/confluence` (tenant administrators; nav item "Migration"): job list, "New migration" dialog (address, token in a password field with `autocomplete=off`, dry run **by default** or import, optional space list and key mapping), job detail with progress bar and counters (polled every 3 s while a job is active), pause / cancel (confirmed) / start / resume / run again — a new token is requested only when the stored one was erased (finished, cancelled or failed jobs) — and the report: totals, per-space table, key conflicts, unsupported macros, localized warnings, unmapped authors, link-pass result, validation, and the event log. Source/migration error codes have fa/en messages (raw server text is never shown). The token is never rendered or kept after the dialog closes (tested). Tests: parsing of the space list and key map, list → detail with report, dry-run creation payload (token only in the request body), start of a ready job and the active-state controls, localized host-not-allowed error, administrator-only route.

Browser check (2026-11-07, Persian UI, dev stack, the real jobs of the earlier live import): the page lists the four jobs, the detail shows progress 100 %, counters (11/11 spaces, 782/782 pages, 1669 versions, 0 failed, 36 warnings), the "token needed again" prompt for a finished job, and the full report (validation passed, unsupported macros, localized warnings, unmapped authors, 261 links resolved); the create dialog opens at 576 px with the token in a password field (autocomplete off), dry run preselected and the submit disabled until address and token are filled. Not exercised in the browser: submitting a new job and live polling of a running job (covered by unit tests; the live run was driven through the API earlier). One job from before the Hangfire fix is still shown as Queued (its Hangfire job can never run); cancelling it only sets a flag a worker would honour, so it stays Queued.

### 8c — Comments (done; verified with fakes, the real server has none)

```
cd backend && dotnet test Raavi.Tests   → 354 passed, 0 failed (new: comment import 1)
cd frontend && npm run build && npm test → ok, 100 tests
EF: has-pending-model-changes (Wiki)    → none; new migration ImportedComments (AuthorId nullable, SourceAuthorName, source id + filtered unique index)
```

Page and inline comments with replies flattened into threads, quoted text as inline anchor, resolved state, original times, source author names for people who are not members (no invented users), no notifications, idempotent re-runs (ADR-025 §15). The REST adapter reads `child/comment?depth=all` with body, history, inline properties, resolution and ancestors. **Not verified against real comments**: the test server has none, so only the request shape/empty result was checked live; field names (`extensions.location`, `inlineProperties.originalSelection`, `resolution.status`, `history.createdDate`) follow Confluence's documented REST shape.

### 8b — Attachments, people and restrictions, dynamic lists (done; see limits)

```
cd backend && dotnet test Raavi.Tests   → 353 passed, 0 failed (new: attachments 3, people/restrictions 2, macros 3, ids 1, live byte-exact download 1 [gated])
cd frontend && npm run build && npm test → build ok; 100 tests (new: dynamic-lists 2; migration page extended)
live on the real server (Confluence 10.2.13), dry run → 61 files (2.7 MB), 0 restricted pages, authors listed with e-mail suggestions (none matched the dev workspace)
live import with attachments + re-convert → all 61 files stored (0 duplicates), images point at their files (17 current versions), children ×1 and contentByLabel ×20 converted, unsupported macros down from 4 kinds to 2 (`ac:macro` 40 old-style, `roadmap` 1), 0 failures
```

New editor nodes (shared manifests + fixtures, backend renderer, frontend views, slash commands, fa/en): `raavi.children`, `raavi.contentByLabel` (ADR-025 §14). Defects found and fixed on the way: attachment ids collided across workspaces (tenant now part of the hash; found by tests); the real `contentbylabel` macro names the page's own space by key and carries `type=page` — the first converter rejected both (found by comparing with real data); four JPEGs were imported at twice their size although the adapter now downloads every file byte-exactly (live test) — the source reports inconsistent sizes for them; import now flags size disagreements and re-convert replaces changed bytes.

| Feature | Status | Notes |
|---|---|---|
| Attachments (latest version) with deterministic ids, size limit, failure isolation, refresh | Tested + live | bytes in SQL until S3 exists; images link to their file |
| Authors and restriction subjects → members (explicit map / verified e-mail on opt-in, suggestions in the dry run); groups by name | Tested | live data has no restrictions and e-mails of another domain, so only the suggestion path ran live |
| Page restrictions (narrowing only, importer always included, never overwritten) | Tested | not exercised on real data (the test server has none) |
| `children` / `contentbylabel` as dynamic lists | Tested + live conversion | browser rendering of the lists: see below |
| `include` → `raavi.include` (full page) | Tested (converter + UI) | published body only; View → unavailable; cycle/depth ≤ 3; link pass sets `pageId`; schema v5 |
| Space permissions | **Not imported** | REST does not expose them on this server; needs the XML reader |

### Phase 8 — Confluence migration **complete** (2026-11-24, acceptance scope)

REST: pages + **blogpost** → `blog` content; macros **excerpt**, **excerpt-include**, **roadmap**, **recently-updated**, legacy **`ac:macro`**; cross-page **images** copy attachment bytes; space **VIEWSPACE** (REST + `spacePermissionsXmlArchivePath` XML); comments REST/XML; post-import **`AiIndexJob`** (`ScheduleSearchReindex`, report `searchReindexScheduled`); validation **hierarchy** (broken parent ids in source tree). Tests: `ConfluenceMigrationTests` + converters **57** passed.

**Deferred / needs customer env:** full permission parity without XML export, attachment **version history**, S3 bytes (7b), auto user/group **creation**, spot content-hash on all pages, Confluence Cloud adapter. Unsupported vendor macros (draw.io, old `ac:macro` without name) remain `unsupported` nodes.

## Phase 7a — Comments, watching, notifications (Phase 7 is split: 7b media/S3 and 7c OpenSearch follow)

### Test evidence (executed 2026-11-07, end of Phase 7a)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.Tests          → Passed: 304, Failed: 0   (new: CommentTests 4, NotificationEmailTests 4; RaaviDocumentTests extended)
cd backend && dotnet ef migrations has-pending-model-changes (Wiki) → none (new migration Comments)
cd frontend && npm run build                   → vue-tsc + vite build succeeded
cd frontend && npm test                        → 9 files, 90 tests passed (new: comments.test.ts 6)
npm audit --omit=dev (frontend)                → 0 vulnerabilities
```

**Acceptance.** *Comments respect view/comment rights*: API tests (reader may read but not write; outsider gets 404 for page and comments; edit needs the author and If-Match; reactions limited to the allow-list). *Notifications never reveal content the recipient cannot view*: after a page is restricted a new mention of a now-excluded user creates no notification or e-mail, and the user's older notifications about it disappear from the inbox. *Delivery*: mention/participant/watcher fan-out (actor excluded, muted watchers excluded, mentions always reach), e-mail only to verified addresses of members who did not opt out, replays do not duplicate, publishing notifies watchers, and the SignalR hub signals inbox changes (WebSocket test against the in-process server) and closes cross-origin connections.

Browser check (2026-11-07, dev: API + Workers + Vite, LocalDB, Persian UI, accounts sara/ali): Ali (API) commented mentioning Sara → Sara's bell badge went to 1 **without reload** (outbox → fan-out → push → refresh), the inbox showed the Persian text, excerpt and Jalali date, clicking opened the page with the thread focused (also when already on that page), the badge cleared, and a Persian e-mail (RFC 2047-encoded subject, `Auto-Submitted`) was written to the pickup folder. Inline comment creation from a text selection (selection bar → quote → composer) was verified up to submit; the dev session had expired by then, so the submit itself was covered only by the unit/API tests, not in the browser.

Defects found and fixed: the wiki-schema v1→v2 migration rejected empty v1 documents (Phase 3 space home pages were unreadable since Phase 4 — `block+`) → empty documents become one empty paragraph (regression test); `CommentReactions` lacked a TenantId-leading index (caught by the isolation model test; migration regenerated before any deployment); long-polling/SSE replace the connection's request scope (no tenant), so the hub is WebSocket-only; the page DTO did not expose `canComment`; a notification link to the page already open only changed the hash (panel now reloads); the compact comment editor inherited the 20 rem page-editor height.

| Feature | Status | Notes |
|---|---|---|
| Page and inline comments, flat threads, edit/delete (soft), resolve/reopen | Tested | ADR-024; bodies are schema-validated Raavi documents |
| Inline anchors as text-quote selectors with ProseMirror decorations; orphaned threads | Tested | deviates from "Yjs relative positions" (ADR-024 §1); no automatic re-anchoring |
| Reactions (allow-list), mentions (members only) | Tested | |
| Watching (auto-watch, explicit mute) | Tested + browser | |
| Notification fan-out with fresh View check, inbox, read/read-all, unread badge | Tested + browser | outbox handler in Workers |
| Push via SignalR `/hubs/events` | Tested + browser | WebSocket-only, same-origin, periodic revalidation; no Redis backplane needed |
| E-mail (MailKit SMTP / pickup / disabled), per-user opt-out, fa/en templates | Tested + pickup file inspected | **no real SMTP relay was tried**; `sandbox/config/notifications.json` |
| Bell, comments panel, selection bar, profile e-mail preference | Tested + browser | |

Limitations: SMTP delivery is untested against a real server; push latency ≈ 2–4 s; one e-mail per notification (no digest); comments are not yet part of search (7c) and not yet covered by retention/export; orphaned inline threads are not re-anchored; `Redis` is not needed but a per-event push (instead of the 2 s comparison) would require it.

## Phase 6 — Real-time collaboration

### Test evidence (executed 2026-11-07, end of Phase 6)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 296, Failed: 0   (new: CollaborationTests 5)
cd backend && dotnet ef migrations has-pending-model-changes (Wiki) → none (new migration Collaboration)
cd collaboration && npm run typecheck           → no errors
cd collaboration && npm test                    → 9 passed (unit 3: all 36 fixtures JSON→Yjs→JSON, tickets, signatures; integration 6 with real WebSocket clients)
cd collaboration && npm run load -- 100 20      → 100 editors, 2000 concurrent edits: connected 721 ms, converged 3448 ms, all clients identical, persisted state complete
cd frontend && npx vue-tsc --noEmit             → no errors
cd frontend && npm run build                   → succeeded
cd frontend && npm test                        → 8 files, 84 tests passed, exit code 0 (new: collaboration.test.ts 2)
npm audit --omit=dev (frontend, collaboration) → 0 vulnerabilities
```

**Acceptance.** *Concurrent editing without losing acknowledged changes*: integration and load tests check that every client converges to the same document containing every edit, and that the persisted state (snapshot + updates written through the API) reproduces it; a server restart reloads from storage. *Revocation closes sessions*: integration test (server closes the revoked user's connection with `raavi:revoked`, other editors continue, later updates from the revoked client are not applied) and API test of the re-check (session revoked / member removed → `none`, edit restriction → `view`).

The load test runs the real collaboration server, Yjs clients over loopback WebSockets and the real persistence/conversion path against an in-process mock of the internal API; a full-stack load test (API + SQL Server) has not been run.

Browser check (2026-11-07, dev: API + collaboration server + Vite, LocalDB, Persian UI, two tabs): editor joined live mode (document seeded server-side from the published version), the second tab showed the first as a peer, text typed in one tab appeared in the other with a remote caret, the shared draft was persisted through the API within the debounce (readers unchanged), publishing from live mode (`If-Match: *`, API flushes the server first) produced version 4 with the live edits, and discarding the draft while a tab was editing reset that tab to the published content.

Defects found and fixed: endpoint filters run after model binding, so POST signatures were verified against an empty body → verification moved to a middleware before routing; discard while editing re-synced the discarded text because the remounted editor reloaded it from IndexedDB before the cache was cleared → cache cleared before the reset is signalled; the editor toolbar assumed local undo/redo commands; unreachable collaboration-server URLs slowed API tests (Windows connect timeout) → tests run without a server URL; server switched from `y-prosemirror` to `@tiptap/y-tiptap` (the library the editor uses).

| Feature | Status | Notes |
|---|---|---|
| `collaboration/` Hocuspocus 4 server (Node 24, TypeScript via type stripping) | Tested | schema from the shared manifests; no database access |
| ES256 tickets (≤ 60 s, single-use jti, bound to user, session, tenant, document) | Tested | public key via signed internal JWKS; Development uses an ephemeral key |
| Internal persistence API (state, updates, snapshot + compaction, check), HMAC service signatures | Tested | `/internal/collaboration/*` bypasses host-based tenant resolution; tenant from the document address |
| Shared draft kept in step with the live document; publish flushes first | Tested + browser | API validates every stored body against the editor registry |
| Presence and remote carets | Browser | CollaborationCaret + awareness |
| Revocation: periodic re-check + immediate re-check on member suspension/removal, group removal, space permission/restriction changes, archive/trash | Tested | logout and tenant suspension are caught by the periodic re-check (≤ 60 s) |
| Reset on discard/restore (local cache cleared) | Tested + browser | |
| Offline cache (y-indexeddb), cleared on sign-out | Implemented | offline editing and merge not exercised in the browser |
| Undo/redo of own changes (Yjs) | Implemented | not separately tested |
| Load test (100 editors) | Tested | in CI as well |

### Still open after Phase 6
- Multi-node: Hocuspocus Redis extension is installed but not wired/tested; deploy one collaboration node.
- Snapshots are stored in SQL Server (`varbinary`); large snapshots move to object storage with Phase 7.
- Draft activity view (collaboration history) and retention job for compacted state — not implemented.
- A client that pushes content outside the editor registry (bypassing the UI) causes a reset of that live document (its content is refused by the API).

## Phase 5 — Versioning & publishing

### Test evidence (executed 2026-11-07, end of Phase 5)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 291, Failed: 0   (new: PublishingTests 7)
cd backend && dotnet ef migrations has-pending-model-changes (Wiki) → none (new migrations Publishing, ContributorIndex)
cd frontend && npx vue-tsc --noEmit             → no errors
cd frontend && npm run build                   → succeeded
cd frontend && npm test                        → 7 files, 82 tests passed, exit code 0
```

**Acceptance (published versions remain distinct and recoverable):** every publish, approval and restore adds an immutable version; restore creates a new `Restore` version and leaves older versions readable (tested); drafts never change what readers see (tested); purge is the only destructive operation and is limited to space administrators on trashed content.

Browser check (2026-11-07, dev, LocalDB, Persian UI): migration backfill verified (Publish grants created next to Edit grants, PublishedAt and contributors filled); draft autosave while readers kept the published version; publish dialog with change summary → version 3; history page with word-level diff; approval toggle saved with If-Match; trash list, restore (tree refreshed) and purge of a test page.

Defects found and fixed during Phase 5: background jobs used the 30 s membership cache of the worker process, so a removed member's scheduled publish could still run → jobs acting for a user read membership fresh; a missing TenantId-leading index on PageVersionContributors (caught by the isolation model test); diff lines inherited the direction of a Persian screen-reader label (dir moved to the text); settings tabs loaded their lists before the tab was opened (now loaded on open).

| Feature | Status | Notes |
|---|---|---|
| Shared draft per page, autosave with If-Match on the draft revision | Tested + browser | `PageDrafts`; contributors tracked |
| Private unpublished pages (Status `Draft`, creator only), "My drafts" | Tested | discarding removes the page |
| Publish (immutable version + contributors), separate `Publish` right | Tested + browser | migration grants Publish wherever Edit was granted |
| Preview of the draft | Browser | read-only editor |
| Scheduled publishing (tenant job, re-checks the scheduler's rights at run time, cancellable) | Tested | Hangfire delayed job via `ITenantJobScheduler.Schedule` |
| Approval foundation (space setting, snapshot requests, approve/reject/supersede) | Tested + browser (setting) | full workflows: Phase 10 |
| History, version view, structural + word-level diff (also against the draft) | Tested + browser | `DocumentDiff` (LCS over blocks, then words) |
| Restore as a new version (to the draft in approval spaces) | Tested | |
| Trash: list roots, restore subtree (top level when the parent is gone), purge | Tested + browser | |

### Still open after Phase 5
- Review/expiry dates and reminders (ADR-019) — not implemented.
- Trash retention job (automatic purge after N days) — not implemented; purge is manual.
- Version compression — not implemented; decide with real data (ADR-019 consequence).
- Named draft checkpoints (`VersionType.Draft`) — reserved, not used.
- Live co-editing of the shared draft arrives with Phase 6; until then concurrent editors get a 412 and reload.

## Phase 4 — Editor & extension registry

### Test evidence (executed 2026-11-07, end of Phase 4)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 284, Failed: 0   (new: 68 — RaaviDocument/registry 84 incl. 36 fixture round trips (replacing 19 Phase 3 cases), EditorApi 3)
cd backend && dotnet list ... --vulnerable      → no vulnerable packages
cd backend && dotnet ef migrations has-pending-model-changes (Wiki) → none (new migration EditorAttachments)
cd frontend && npx vue-tsc --noEmit             → no errors
cd frontend && npm run build                   → succeeded (Mermaid, KaTeX and cytoscape in lazy chunks)
cd frontend && npm test                        → 7 files, 81 tests passed, exit code 0 (new: editor.test.ts 41 incl. 36 fixture round trips)
cd frontend && npm audit --omit=dev            → 0 vulnerabilities (dev-only: js-beautify/glob/minimatch advisories via @vue/test-utils)
```

**Acceptance (round trip per extension):** every manifest has a shared fixture in `schema/editor/fixtures`. The backend validates + canonicalizes each fixture to an identical document and renders it; the frontend loads each fixture into a real Tiptap editor and gets the identical JSON back; an API test saves a document containing all 36 fixtures and reopens it unchanged.

Browser check (2026-11-07, dev, LocalDB, Persian UI): opened the Phase 3 page in the editor (v1 body upgraded on read), inserted a warning panel via the Persian slash search (`/کادر`), a KaTeX formula block and a Mermaid diagram (rendered in a sandboxed iframe), saved (version 2) and checked the read view and `GET /content/{id}/html` (all text escaped). Image/file upload was verified by API tests only (the browser automation cannot drive the file chooser).

Defects found and fixed: vue-i18n parses `@` as linked-message syntax (editor placeholder escaped); the global security-header middleware overwrote endpoint CSPs (endpoints may now set a stricter policy); ETag construction on downloads; Mermaid 12 pulls in `elkjs` (EPL-2.0/GPL-3.0) → pinned Mermaid 11.17.2 with KaTeX overridden to 0.19.1 (fixes GHSA-238p-pmpm-9mq7 in Mermaid's nested KaTeX).

| Feature | Status | Notes |
|---|---|---|
| Shared extension manifests (`schema/editor/extensions`, 36) + registry info (schemaVersion 2) | Tested | embedded in `Raavi.Wiki`, imported by the SPA via `@schema` |
| Server registry: content expressions, strict attributes, defaults, marks, link allow-list, size/depth limits | Tested | `EditorSchema`; authoritative on every save |
| Lazy schema migration (v1 → v2) | Tested | versions stay immutable; upgraded on read, persisted on next save |
| Whitelist HTML renderer + HtmlSanitizer | Tested | `GET /content/{id}/html`; mention names resolved per viewer; TOC anchors |
| Plain-text extraction per extension | Tested | used by the search provider (Phase 7) |
| Frontend registry (duplicate/missing checks, server version check) | Tested | editing refused when the registry differs from `/editor/schema` |
| Core formatting: headings, lists, task lists, quote, code block, rule, links, colour, highlight, alignment (logical), per-paragraph `dir` | Tested | Tiptap 3.33 open-source extensions |
| Raavi nodes: table, panel, expand, status, TOC, Mermaid, inline/block math, mention, image, attachment, unsupported | Tested (round trip) + browser check (panel, math, Mermaid) | Mermaid `securityLevel: 'sandbox'`; KaTeX `trust: false` |
| Slash commands (fa/en keywords), @mentions (tenant directory), toolbar, table tools, link dialog | Tested (component) + browser check | |
| Attachments-lite (SQL storage, magic-byte sniffing, View-checked download, size limit) | Tested | `content.Attachments`; moves to object storage in Phase 7 |

### Still open after Phase 4
- `raavi.include`, `raavi.excerpt`, `raavi.smartLink`, `raavi.jira`, `raavi.chart`, emoji and Monaco code editing are not implemented (see FEATURE_MATRIX).
- No HTML render cache table yet (rendering is on demand); no background re-migration job (versions are immutable; lazy migration is sufficient until a destructive schema change).
- Production CSP for the SPA must allow `frame-src data:` for Mermaid's sandboxed iframes (DEPLOYMENT_GUIDE).
- Editor bundle ≈ 0.5 MB (Tiptap + ProseMirror); split further if page-view performance requires.

## Phase 3 — Spaces & wiki core

### Test evidence (executed 2026-11-07, end of Phase 3)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 216, Failed: 0   (new: 39 — RaaviDocument 19, SpacePage 8, Permission 7, WikiIsolation 4, DependencyRules +1 for Raavi.Wiki)
cd backend && dotnet list ... --vulnerable      → no vulnerable packages
cd backend && dotnet ef migrations has-pending-model-changes (Wiki) → none
cd frontend && npm run build                   → vue-tsc + vite build succeeded
cd frontend && npm test                        → 6 files, 40 tests passed, exit code 0 (new: wiki.test.ts 8)
cd frontend && npm audit --omit=dev            → 0 vulnerabilities
```

TenantIsolationModelTests now covers three modules (20+ tenant-owned entities, each with query filter, TenantId-leading index and an enabled RLS predicate set). HostCompositionTests validates the worker graph with Identity core + Wiki + the outbox poller.

Browser check (2026-11-07, dev over http, LocalDB): signed in as the dev tenant admin, created a space (key suggested from the name), created a Persian page (rendered RTL per paragraph; `<script>` text shown literally), added a label, quick find (Ctrl+K) in the Persian UI with Jalali dates, space settings permission matrix. The activity feed stayed empty in that run because the Workers host (outbox poller) was not started — activity projection itself is covered by tests. Found and fixed: link-styled buttons were underlined (global style for `a.p-button`). Vite's first-run dependency optimisation reloaded the page twice (dev-only).

| Feature | Status | Notes |
|---|---|---|
| Spaces (types, unique per-tenant keys, home page, archive/restore, settings) | Tested | New module `Raavi.Wiki` (ADR-023) |
| Space creation rights (tenant-scope grants; admins only by default) | Tested | `GET/PUT /tenant/permissions`, admin page "Global permissions" |
| Content node + closure table, content provider registry (page, folder) | Tested | unknown types rejected |
| Page CRUD with versions (each save = `PageVersion`, no-op saves skipped) | Tested | Phase 3 body = Raavi Document schema v1 (paragraphs, text, hard breaks), validated and canonicalized server-side |
| Tree navigation, breadcrumbs, move (incl. cross-space subtree), reorder, cycle prevention | Tested | set-based closure re-linking inside a transaction |
| Archive / unarchive / trash (subtree) | Tested | trash restore & purge: Phase 5 |
| ETag / If-Match (spaces, content, templates) | Tested | 428 without If-Match, 412 on stale revision; sibling renumbering does not change revisions |
| PermissionEvaluator v1 | Tested | space grants allow/deny (deny wins), inherited View restrictions, node-only Edit restrictions, groups take effect on the next request, tenant-admin recovery without View bypass, "not found" for anything invisible |
| Labels (normalized), label pages, permission-filtered suggestions | Tested | |
| Templates (space + global) | Tested | |
| Quick find by title (spaces + pages, permission-filtered) | Tested | full-text search: Phase 7 |
| Transactional outbox + dispatcher + activity projection | Tested | global `content.Outbox`, claim with UPDLOCK/READPAST, per-tenant scope, deferral for inactive tenants, back-off retries |
| Principal directory (`IPrincipalDirectory`, `GET /directory`) | Tested | tenant-scoped users and groups only |
| App shell: spaces nav, space sidebar with lazy page tree, breadcrumbs, command palette, page view/edit, move/restriction dialogs, settings | Tested (component) + browser check | page body editing is a plain-text placeholder until the Phase 4 editor |

### Still open after Phase 3
- Rich editor (Phase 4); version diff/restore, drafts and trash restore (Phase 5).
- **ADR-012 MVP (2026-11-27):** nested groups (`ParentGroupId`, cycle checks, ancestor expansion in `PrincipalDirectory`), `TenantSettings.AclRevision` + `IAclRevisionService`, content-scoped `PermissionGrant` + `GET/PUT /content/{id}/grants`, share links (`ContentShareLink`, admin CRUD, anonymous `GET /share/{token}`), `AllowShareLinks`, messaging admin UI. **Page UI (2026-11-27):** `ContentGrantsDialog`, `ShareLinksDialog` from page **More** (when `canRestrict`; share requires published page), public route `/share/:token` (`SharePageView`). Deferred: `EffectiveViewAcl` materialization, anonymous principal in evaluator, share-link passwords, collaboration revocation bus, tenant UI for `AllowShareLinks`, anonymous comment via share link.
- Blog posts and shortcuts (feature matrix) were not part of this phase's delivered scope; only `page` and `folder` providers exist.
- Activity requires the Workers host (outbox poller) to be running in deployments.

## Phase 2b — External identity providers

### Test evidence (executed 2026-11-06, end of Phase 2b)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 177, Failed: 0   (new: ExternalLogin 11, ProviderConfiguration 22)
cd backend && dotnet list ... --vulnerable      → no vulnerable packages
cd backend && dotnet ef migrations has-pending-model-changes (Identity) → none
cd frontend && npm run build                   → succeeded
cd frontend && npm test                        → 5 files, 32 tests passed, exit code 0
cd frontend && npm audit --omit=dev            → 0 vulnerabilities
```

External systems in tests are in-process fakes: an OpenID Provider (discovery, JWKS, RS256 id_tokens), a Jira Data Center (OAuth 2.0 token endpoint, `/myself`, `/user?expand=groups`, `/serverInfo`) — both enforcing client credentials, redirect URI and PKCE — and an LDAP directory. **No real IdP, Jira or Active Directory was available**; real-instance verification remains open (Q1).

Browser check (dev, http): migrator backfilled the membership index on the existing dev database with RLS re-enabled afterwards; "Sign-in methods" admin page, "My account" page and guest-only redirect of `/login` for a signed-in user verified. Redirect providers were not exercised in the browser (none configured in dev).

Defects found and fixed during Phase 2b verification: tenant provider policy `PUT` left omitted providers enabled (now a full replacement); Vitest exited 1 on an unhandled `matchMedia` rejection from PrimeVue Select under jsdom (polyfilled in `tests/setup.ts`); test environment inherited the dev public port.

| Feature | Status | Notes |
|---|---|---|
| Redirect flow (state, PKCE S256, nonce, browser binding, single-use, tenant re-check) | Tested | `ExternalLoginFlow`, `PendingLoginStore`; forged/misbound/replayed callbacks rejected |
| System-host relay with one-time hand-off | Tested | Jira default; hand-off single-use, browser-bound |
| OIDC provider | Tested (fake IdP) | wrong nonce / foreign signing key / wrong PKCE verifier rejected |
| Jira Data Center OAuth 2.0 provider + connection test | Tested (fake Jira) | subject = key; e-mail untrusted; version gate 8.22 |
| LDAP / Active Directory provider | Tested (fake directory) | filter escaping, empty-password guard; real LDAP connection untested |
| Identity mapping, provisioning modes, e-mail collision refusal | Tested | |
| Domain and group gates, external group mirroring + sync | Tested | |
| Account linking / unlinking | Tested | identity-in-use and last-method protections |
| Workspace switching (membership index + backfill) | Tested | |
| Provider policy admin UI, profile UI, provider buttons, workspace switcher | Tested (component) + browser check | |

### Still open after Phase 2b
- Verify against the customer's Jira (Q1) and Active Directory; adjust ADR-007 with the findings.
- Pending-login and hand-off storage uses the distributed cache: with several API nodes a Redis-protocol L2 (`ConnectionStrings:Redis`) is required (in-memory works only for single-node).

## Phase 2a — Identity core

### Test evidence (executed 2026-11-06, end of Phase 2a)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 144, Failed: 0   (SQL tests on LocalDB 2016, compat 130)
cd backend && dotnet list ... --vulnerable      → no vulnerable packages
cd backend && dotnet ef migrations has-pending-model-changes (Tenancy, Identity) → none
cd frontend && npm run build                   → vue-tsc + vite build succeeded
cd frontend && npm test                        → 4 files, 27 tests passed
cd frontend && npm audit --omit=dev            → 0 vulnerabilities; licence scan 81 prod packages, all permissive
```

New backend test classes: TenantAuthentication 11 · SystemAdministrator 4 · IdentityConfiguration 15 · DatabaseRoles 1 (TenantIsolationModel now covers both modules: 10 tenant-owned entities).

Browser smoke test (2026-11-06, dev mode over http): tenant admin accepted an invitation on `acme.raavi.localhost` (token stripped from the URL, signed in, members page, session/antiforgery cookies not readable by JavaScript); system administrator enrolled TOTP via a locally rendered QR code on `admin.raavi.localhost`, signed out, signed in again with password + fresh TOTP code, saw the workspace list (Persian, Jalali dates).

Defects found and fixed during Phase 2a verification: identity RLS registration missing (generated migration used CRLF and a scripted edit silently missed — caught by `TenantIsolationModelTests`); double authentication challenge crashing multi-scheme policies; antiforgery 500 on plain-http dev servers (→ dev-only insecure mode with production guard); password-strength overlay covering the submit button; OTP boxes without accessible names; new accounts not recording their first sign-in.

| Feature | Status | Backend | Frontend | DB | Tenant isolation | Tests | Known issues / deps |
|---|---|---|---|---|---|---|---|
| Global users, e-mail validation, password policy + PBKDF2 hashing | Tested | `Raavi.Identity/Domain/User.cs`, `PasswordService` | — | `[identity].Users` | global, never listed cross-tenant | IdentityConfiguration | — |
| Local sign-in, lockout, timing equalization, generic errors | Tested | `LocalAuthenticationProvider`, `AuthService` | LoginView | — | membership required | TenantAuthentication | — |
| Server-side sessions (host-only cookie, idle/absolute, stamp, revocation, fixation) | Tested | `SessionService`, `RaaviSessionAuthenticationHandler` | auth store | AuthenticationSessions | session bound to one tenant/system host | TenantAuthentication, IdentityConfiguration | cache convergence ≤ 15 s across nodes |
| Antiforgery (incl. login CSRF) | Tested | `AntiforgeryProtection` | http client auto-token | — | — | TenantAuthentication, SystemAdministrator, frontend http tests | — |
| Memberships, TenantAdministrator role, last-admin protection | Tested | `TenantIdentityAdminService`, `MembershipService` | MembersView | TenantMembers, TenantRoleAssignments (RLS) | yes | TenantAuthentication | — |
| Invitations (hashed token, fragment link, single use, new/existing account) | Tested | `AuthService`, `TenantIdentityAdminService` | AcceptInvitationView, MembersView | TenantInvitations (RLS) | yes | TenantAuthentication | Admin-visible link until e-mail delivery (Phase 7) |
| Groups | Tested | same | GroupsView | TenantGroups, TenantGroupMembers (RLS + composite FK) | yes | TenantAuthentication | external group sync → 2b |
| Tenant provider policies | Tested | `TenantProviderPolicyService` | — (API only) | TenantAuthenticationProviders (RLS) | yes | TenantAuthentication | admin UI → 2b |
| Provider registry (fail-fast) | Tested | `AuthenticationProviderRegistry` | — | — | — | IdentityConfiguration | only Local type in this build |
| System administrators: invitation, TOTP enrollment, MFA sign-in, replay protection | Tested | `SystemIdentityService`, `TotpService` | SystemSetupView, SystemLoginView | SystemInvitations, SystemRoleAssignments | system host only | SystemAdministrator (incl. RFC 6238 vector) | — |
| System workspace admin UI | Implemented | existing tenancy API | SystemTenantsView, DiscoveryView | — | — | browser smoke test | no component tests yet |
| Security events (tenant + system) | Tested | `SecurityEventWriter` | — (API only) | TenantSecurityEvents (RLS), SystemSecurityEvents | yes | TenantAuthentication (no secrets in details) | — |
| Router guards (host kind, roles, safe redirects), fragment-token handling | Tested | — | `router/index.ts` | — | — | frontend identity tests | — |
| SQL runtime role / login scripts | Tested (roles) / Implemented (logins) | — | — | `deployment/scripts/sql` | runtime role cannot alter RLS | DatabaseRoles | `02-logins.sql` not executed (LocalDB, no SQL logins) |
| Dev-only insecure-http cookie mode with production guard | Tested | `RaaviAuthenticationOptions` | — | — | — | IdentityConfiguration | — |

### Deferred to Phase 2b
OIDC, LDAP/AD, Jira (spike + provider), external identity linking, provisioning for external users, group sync, system-host callback relay, tenant switching (membership index), provider policy admin UI.

## Phase 1 test evidence (executed 2026-11-06)

```
cd backend && dotnet build Raavi.slnx          → Build succeeded (warnings as errors)
cd backend && dotnet test Raavi.slnx           → Passed: 113, Failed: 0   (SQL tests on LocalDB = SQL Server 2016 13.0)
cd backend && dotnet list ... --vulnerable      → no vulnerable packages
cd backend && dotnet ef migrations has-pending-model-changes → none
cd frontend && npm run build                   → vue-tsc + vite build succeeded
cd frontend && npm test                        → 3 files, 16 tests passed
cd frontend && npm audit --omit=dev            → 0 vulnerabilities
```

Manual smoke tests (2026-11-06): migrator applied twice (idempotent) to a fresh LocalDB database; API started and served `/health/ready` 200, system-host context, 401 for system API without key, tenant creation with key, tenant-host context, 404 for unknown tenant; Workers started Hangfire server and registered `system:domain-verification`; SPA verified in a browser on `acme.raavi.localhost` (RTL Persian, English LTR switch, tenant brand color, welcome message, Jalali date) and `ghost.raavi.localhost` (workspace-not-found page).

Backend test classes: DependencyRules 9 · SandboxConfiguration 6 · TenantHost 33 · PersianTextNormalizer 12 · HttpFoundation 5 · RowLevelSecurity 7 · TenantIsolationModel 1 · TenantScopedServices 5 · TenancyApi 9 · TenantResolver 12 · TenantDomainModel 13 · HostComposition 1.

**Not executed:** CI workflow (no remote), Docker Compose (Docker not installed), SQL Server 2022 run of the DB tests (CI service container configured; local runs used 2016 LocalDB with compatibility level 130).

## Phase 1 — System foundation & multi-tenancy

| Feature | Status | Backend | Frontend | DB | API | AuthZ | Tenant isolation | Tests | Known issues / deps |
|---|---|---|---|---|---|---|---|---|---|
| Tenant model (code, slug, names, status, lifecycle) | Tested | `Raavi.Tenancy/Domain/Tenant.cs` | — | `system.Tenants` | `/system/tenants*` | system API key | system-level | TenantDomainModel, TenancyApi | — |
| Tenant provisioning (idempotent, tenant-scoped seeding) | Tested | `TenantAdministrationService` | — | Settings + Branding | POST create / provision | system | writes via explicit tenant scope | TenancyApi, RLS tests | — |
| Suspend / activate / deactivate | Tested | same | — | — | POST suspend/activate/deactivate | system | cache invalidated on change | TenancyApi | Cross-node propagation ≤ L1 TTL (15 s) — not load-tested |
| Subdomain resolution | Tested | `TenantResolver`, `TenantResolutionMiddleware` | host bootstrap | — | all | — | host-only | TenantResolver, TenancyApi | — |
| Custom domains + DNS TXT verification + quarantine | Tested | `TenantDomainService`, `DomainVerificationJob` | — | `system.TenantDomains` | `/domains*` | system | unique live host | TenancyApi (fake DNS), model tests | Real DNS lookups not exercised in tests (DnsClient) |
| Tenant hint header conflict rejection | Tested | middleware | — | — | all | — | yes | TenancyApi | — |
| Login discovery by tenant code | Tested | endpoint | — | — | `/discovery/tenants/{code}` | anonymous, rate-limited | system host only | TenancyApi | — |
| Immutable tenant context / tenant scopes | Tested | `TenantContextHolder`, `TenantScopeFactory` | — | — | — | — | yes | TenantScopedServices | — |
| EF tenant filter + TenantId stamping/immutability | Tested | `RaaviDbContextBase`, `TenantStampingInterceptor` | — | — | — | — | yes | RowLevelSecurity, model test | — |
| SQL Server RLS + read-only SESSION_CONTEXT (pool-safe) | Tested | interceptor + migration helpers | — | `security.TenantIsolation` | — | — | yes | RowLevelSecurity (7) | Separate DB logins (app/migrator) not yet scripted → Phase 2 installer |
| Tenant-aware cache (HybridCache + optional Redis L2) | Tested | `TenantCache`, `CacheKeys` | — | — | — | — | `t:{id}:` prefix | TenantScopedServices | Redis L2 path not exercised (no Redis locally) |
| Tenant-aware background jobs | Tested | `TenantJobRunner`, `HangfireTenantJobScheduler` | — | `hangfire` schema | — | — | envelope + scope | TenantScopedServices, HostComposition | No production tenant job exists yet |
| Tenant settings & branding (DB-stored, validated) | Tested | `TenantConfigurationService` | branding applied (palette), tenant locale default | Settings, Branding (RLS) | `/settings`, `/branding`, `/host/context` | system | RLS | TenancyApi, frontend tests | Logo/favicon need attachments → Phase 7 |
| System + tenant audit (same transaction) | Implemented | `TenancyAudit` | — | `system.SystemAuditLogs`, `audit.TenantAuditLogs` (RLS) | — | — | yes | indirectly (RLS tests insert audit rows) | No audit query API yet |
| System administrator access (API keys, hashed) | Tested | `Raavi.Identity/SystemAccess` | — | — | Bearer on system host | policy `raavi.system-admin` | ignored on tenant hosts | TenancyApi | Bootstrap only; Phase 2 adds MFA sign-in |
| Host-kind enforcement before auth (404 on wrong host) | Tested | `UseRaaviHostKindEnforcement` | — | — | — | — | — | TenancyApi | — |
| Global config loader / tenant config in DB | Tested | Phase 0 loader + DB settings | — | — | — | — | — | Sandbox + API tests | — |
| Migrator (EF migrations + Hangfire schema) | Implemented | `Raavi.Migrator` | — | — | — | — | — | manual smoke (idempotent) | — |
| OpenTelemetry traces/metrics (OTLP optional) | Implemented | `ObservabilityExtensions` | — | — | — | — | tenant id tag | — | Exporter not tested against a collector |
| Readiness checks SQL | Tested | `TenancyDatabaseHealthCheck` | — | — | `/health/ready` | — | — | HttpFoundation | Redis/OpenSearch/S3 checks added with those modules |
| SPA tenant bootstrap, not-found page, system badge | Tested | — | `stores/host`, `App.vue`, `WorkspaceNotFound` | — | uses `/host/context` | — | never sends tenant ids | Vitest (8 new) + browser check | — |
| CI with SQL Server 2022 service | Implemented | — | — | — | — | — | — | not executed | Q5 |

### Deferred from Phase 1 (documented in the roadmap)

| Item | Moved to | Reason |
|---|---|---|
| System administration UI screens | Phase 2 | Needs administrator sign-in (API keys must not live in a browser) |
| Transactional outbox | Phase 3 | First producer/consumer (content events → search/notifications) arrives there |
| Storage quota enforcement, logo/favicon | Phase 7 | Needs attachments/object storage |
| Tenant export, retention-aware deletion/purge | Phase 12 | Needs all tenant-owned modules to exist to export/purge in dependency order |
| `ETag`/`If-Match` on tenant aggregates | Phase 3 | RowVersion columns exist; conditional requests added with the shared API conventions work |

## Phase 0 — Repository Assessment and Architecture Foundation

Complete; see git history / previous status. All Phase 0 rows remain Tested/Implemented; the PrimeVue licensing entry was corrected in Phase 1 (`DEPENDENCY_AND_LICENSING.md`).

## Later phases

Phases 2–12: **Planned** (`docs/product/IMPLEMENTATION_ROADMAP.md`).
