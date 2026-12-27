# Wiki API (Phases 3–6)

Paths under `/api/v1`, **tenant host only**, signed-in members (`AuthenticatedUser`). Every unsafe request needs `X-XSRF-TOKEN` (cookie sessions). Anything the caller cannot see — other tenants, private spaces, restricted or trashed content — is `404`; `403 permission.denied` only when the resource is visible but the action is not allowed.

**Concurrency:** spaces, content and templates return `ETag: "r{revision}"`. Updates marked *If-Match* require that header: missing → `428 precondition.required`, stale → `412 precondition.failed`.

**Body format:** `{"schema":"raavi.doc","schemaVersion":2,"doc":{…Tiptap JSON…}}` validated against the extension registry (`schema/editor/extensions`); anything outside it → `400 content.body_invalid`. Max 5 MB, depth 48. Version 1 bodies are accepted and upgraded. The stored and returned body is a canonical re-serialization with attribute defaults applied.

## Spaces

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces?includeArchived=&scope=administration` | Viewable spaces; `scope=administration` lists all spaces for tenant administrators (recovery) |
| GET | `/spaces-capabilities` | `{canCreateSpaces}` |
| POST | `/spaces` | `{key, name, description, type: Team|Project|Documentation|Personal|KnowledgeBase, visibility: Open|Private}` → `201`; creates the home page and default grants. `409 space.key_taken`, `400 space.key_invalid`, `403` without the tenant Create grant |
| GET | `/spaces/{key}` | Space + `rights {canView, canCreate, canAdminister, canManageTemplates}`; visible to viewers and administrators |
| PUT/PATCH | `/spaces/{key}` *If-Match* | `{name, description, type, homePageId}` (administrators) |
| POST | `/spaces/{key}/archive`, `/restore` *If-Match* | Archived spaces are read-only (`409 space.archived`) |
| GET/PUT | `/spaces/{key}/permissions` | `{grants:[{subjectType: User|Group|AllMembers, subjectId, action, effect: Allow|Deny}]}` full replacement; actions View, Create, Edit, Move, Archive, Delete, Comment, ManageTemplates, ManagePermissions; subjects must belong to the tenant (`400 permission.subject_not_found`); at least one user/group administrator (`409 space.last_administrator`) |
| GET | `/spaces/{key}/tree?parentId=` | Visible current children `[{id, parentId, contentType, title, slug, position, hasChildren}]` |
| GET | `/spaces/{key}/recent`, `/spaces/{key}/activity` | |
| POST | `/spaces/{key}/content` | `{title, parentId?, contentType: page|folder, body?, templateId?}` → `201` |
| GET/POST | `/spaces/{key}/templates` | Space + global templates / create a space template (ManageTemplates) |
| GET/PUT | `/spaces/{key}/page-fields` | Page metadata schema (administrator *If-Match*); `fields[]` uses the same shape as database columns plus optional `required` (max 20 fields) |
| GET/PUT | `/content/{id}/custom-fields` | Per-page values *If-Match* (Edit on the page); `400 page_fields.required_missing` blocks publish when required fields are empty |

## Content

| Method | Path | Notes |
|---|---|---|
| GET | `/content/{id}` | Page with body, version, labels, breadcrumbs, `isRestricted`, `rights` |
| PUT | `/content/{id}` *If-Match* | `{title, body, changeSummary}`; a new version per change, identical saves are no-ops |
| POST | `/content/{id}/move` *If-Match* | `{spaceKey?, parentId?, position?}`; subtree follows; `400 content.move_into_descendant`; the home page cannot leave its space |
| POST | `/content/{id}/archive`, `/unarchive` *If-Match* | Applies to the subtree |
| DELETE | `/content/{id}` *If-Match* | Soft delete (trash) of the subtree; restore arrives in Phase 5 |
| GET | `/content/{id}/versions` | Version list (diff/restore: Phase 5) |
| GET/PUT | `/content/{id}/restrictions` | `{view:[{subjectType, subjectId}], edit:[…]}`; View is inherited by descendants, Edit applies to the node; editors must stay included (`400 restriction.excludes_self`); space administrators may manage restrictions of pages they cannot read (recovery) |
| POST | `/content/{id}/labels` | `{name}` → labels; `DELETE /content/{id}/labels/{name}` |
| GET | `/content/{id}/confluence?probe=&token=` | Confluence link for migrated pages (`sourceSystem` starts with `confluence:`). `{sourceContentId, sourceSystem, confluenceUrl, latestImportedVersion?, remoteVersion?, hasWorkspaceToken, canSync, hasRemoteUpdate, remoteProbeFailed}`; `probe=true` calls Confluence when the workspace connection has a stored token (tenant admin saves it under Migration). `canSync` = stored token + Edit on the page. Optional `token` query is for emergencies only. `404 confluence.not_linked` when not linked |
| POST | `/content/{id}/confluence/sync` | `{token?}` pulls the current Confluence version if newer than the latest imported source version (Edit on the page; workspace or request token). `{changed, versionsImported, remoteVersion, warnings[]}` |
| POST | `/confluence/resolve-page` | `{pageUrl, token?}` → `{contentId, spaceKey, title, canonicalUrl}` for a Confluence URL when a linked Raavi page exists; `404 confluence.page_not_migrated` otherwise |

## Comments, watching, notifications (Phase 7a, ADR-024)

| Method | Path | Notes |
|---|---|---|
| GET | `/content/{id}/comments?includeResolved=` | `{threads, canComment, watching, reactions}`; View on the page. Thread: `{id, kind: Page\|Inline, anchor{exact,prefix,suffix}, status, resolvedByName, canResolve, canReply, comments[]}` |
| POST | `/content/{id}/comments` | `{body (Raavi doc), kind, anchor}` → thread; `Comment` right on a current page; inline needs an anchor |
| POST | `/comments/{id}/replies` | `{body}` → comment (replies attach to the thread root) |
| PUT | `/comments/{id}` | `{body}`, **If-Match** `"r{n}"`; author only |
| DELETE | `/comments/{id}` | soft delete; author or space administrator |
| POST | `/comments/{id}/resolve` · `/reopen` | thread author, page editors, administrators |
| POST | `/comments/{id}/reactions` | `{emoji, on}` (allow-list) → reaction counts |
| GET/PUT/DELETE | `/content/{id}/watch` | `{watching}` |
| GET | `/notifications?unreadOnly=&before=` | `{items, unreadCount}` (own inbox; items about content the caller can no longer view are omitted) |
| GET | `/notifications/unread-count` | `{count}` (capped at 99) |
| POST | `/notifications/{id}/read` · `/notifications/read-all` | 204 |
| GET/PUT | `/notifications/preferences` | `{emailEnabled, emailAvailable}` |

Page DTO `rights` gained `canComment`, `canModerateComments`. Push: WebSocket `/hubs/events` (SignalR, tenant host, same-origin only); the server sends the content-free message `notifications`, clients then call the REST endpoints above.

## Tasks (Phase 9a + ADR-056; Stage C1 + ADR-057)

### Task workflows (Stage C1–C2)

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/task-workflows` | View. Space definitions (v1: single default) with draft + latest published |
| GET | `/spaces/{key}/task-workflows/default` | View. Default published graph for the space (lazy-created open/done v1) |
| GET | `/task-workflows/{id}` · PUT | View / **Administer**. PUT saves draft JSON (`statuses[]`, `transitions[]`) + **If-Match** |
| POST | `/task-workflows/{id}/publish` | **Administer** + **If-Match** → immutable version++ |
| POST | `/task-workflows/{id}/enable` · `/disable` | **Administer** + **If-Match** |
| POST | `/spaces/{key}/task-workflows/migrate-tasks` | **Administer** — rebind pinned tasks to latest version (match status keys) |
| GET | `/task-workflows/{id}/versions` · `…/versions/{n}` | View historical snapshots |
| GET | `/tasks/{id}/transitions` | View. `{ fromStatusId, allowed[{ toStatusId, key, name }] }` for caller |
| POST | `/tasks/{id}/transitions` | **If-Match**; body `{ transitionKey? \| toStatusId? }`. Only path for arbitrary status changes |

Errors: `task.transition_forbidden` (409), `task.transition_unknown` (400). Complete guards unchanged: `task.open_children`, `task.mandatory_incomplete`.

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/tasks?status=&assignee=&archived=&category=&limit=&after=` | View on the space; open first, then by priority/due (max 500). `category` = task category id (includes descendants). Plain **array** by default; with `limit` or `after` → `{ items, nextCursor, limit }`. `archived=true` includes soft-archived |
| GET | `/spaces/{key}/tasks/inbox?status=&sourceKind=Native\|Jira\|All&archived=` | Unified list rows `{ sourceKind, task?, external? }` (Jira from task links; default **Native** when omitted) |
| GET | `/tasks/mine/inbox?status=&sourceKind=` | Assigned tasks across viewable spaces + linked Jira |
| GET | `/spaces/{key}/tasks/board?status=&assignee=&priority=&dueBefore=&dueAfter=&q=&archived=&category=` | Kanban columns from the latest published workflow; tasks match by **status key** across pinned versions; `category` filters by primary category subtree; up to **50** cards per column + `total` + optional `nextCursor` |
| GET | `/spaces/{key}/tasks/timeline?from=&to=&status=&root=&archived=` | Gantt-lite tree for tasks overlapping the window (+ undated bucket); FS dependencies included; window ≤ **400** days |
| GET | `/spaces/{key}/workload?from=&to=&bucket=week\|day&userIds=&archived=` | Per-member capacity vs allocated estimate share vs actual time; window ≤ **90** days (`Raavi:Tasks:Workload`) |
| GET/PUT | `/tasks/{id}/allocations` | View / replace per-assignee minutes; PUT needs **If-Match** on the task. Errors: `task.allocation_exceeds_estimate`, `task.allocation_user_invalid`, `task.allocation_observer`, `task.allocation_no_estimate` |
| GET | `/tasks/{id}/dependencies` | View — edges where task is predecessor or successor |
| POST | `/tasks/{id}/dependencies` | Edit — body `{ predecessorTaskId }` (successor = task); `task.dependency_cycle` / `task.dependency_duplicate` |
| GET/PUT | `/tasks/{id}/reminders` | View / replace up to **5** due-date offsets `{ minutesBefore, inApp, email }`; PUT needs a due date (`task.reminder_no_due`). Worker fires relative to **09:00 UTC** on the due date; in-app notifications require a linked page on the task |
| GET/PUT/DELETE | `/tasks/{id}/recurrence` | Series repeat rule (calendar-frequency shape); materialized tasks via worker. Not on subtasks or materialized copies |
| GET | `/tasks/{id}/recurrence/instances` | Materialized occurrence tasks `{ taskId, occurrence, dueDate, status }` |
| GET/POST | `/spaces/{key}/task-templates` | List / create templates (Edit on space) |
| GET/PUT/DELETE | `/task-templates/{id}` | Template detail / update / remove |
| POST | `/tasks/{id}/save-as-template` | Snapshot task into a new template (Edit) |
| POST | `/tasks/{id}/push-microsoft-todo` | View on task; creates item in user's Microsoft To Do (Outlook calendar link with Tasks scope) |
| GET | `/integrations/microsoft/todo/tasks` | Signed-in user's open To Do items (Outlook link required) |
| GET | `/integrations/google/tasks` | Signed-in user's open Google Tasks (Google calendar link required) |
| POST | `/spaces/{key}/tasks/from-template/{templateId}` | Create task + apply payload (title, dates, assignee, optional `primaryCategoryId`/`visibility` overrides). Payload may include `primaryCategoryId`, `visibility`, checklists, reminders, estimates |
| POST | `/spaces/{key}/tasks/bulk` | Edit; `{operation, taskIds[]}` (≤32). `archive` \| `restore` \| `complete` \| `reopen` \| `transition` (with `toStatusId`/`transitionKey`) \| `priority` (with `priority`) |
| DELETE | `/task-dependencies/{id}` | Edit |
| POST | `/spaces/{key}/tasks` | `{title, notes?, assigneeId?, assignees?[{userId,role,isPrimary}], priority?, dueDate?, startDate?, parentTaskId?, estimates?, contentId?}`; Edit on an active space. Dual-write: `assigneeId` ↔ primary Responsible. Errors: `task.assignee_invalid`, `task.assignee_no_access`, `task.content_invalid`, `task.title_invalid`, `task.priority_invalid`, `task.parent_invalid`, `task.role_invalid` |
| GET | `/spaces/{key}/tasks/export` | CSV (UTF-8 BOM, formula-safe; workflow status, archived, SLA columns) |
| GET | `/spaces/{key}/tasks/analytics` | View; task overview counts and breakdowns; `?archived=true` includes archived in active totals |
| GET | `/spaces/{key}/tasks/analytics/export` | Same summary as JSON file download |
| GET | `/content/{id}/tasks?status=&archived=` | View on the page; tasks with primary `contentId` or a **TaskContentLink** to that page (excludes archived by default) |
| GET/POST | `/tasks/{id}/content-links` | View / add secondary page links (`relationshipType` = ADR-055 names). Edit to add; target page must be in the same space + View |
| POST | `/tasks/{id}/content-links/{linkId}/make-primary` | Edit; **If-Match** on task — sets `ContentId` and primary flag |
| DELETE | `/task-content-links/{id}` | Edit; removing primary clears `ContentId` |
| GET | `/tasks/mine?status=` | tasks where the caller is AssigneeId or an active TaskAssignee, in spaces they can still view (excludes archived) |
| GET/PUT | `/tasks/{id}` | PUT needs **If-Match** `"r{n}"` (Edit). Assignees: at most one Responsible; role change soft-removes prior row (history). Optional `slaResolveBy` / `clearSlaResolveBy` (extension point; worker emits `task.sla.breached`). `task.multiple_responsible`, `task.assignee_conflict`, `task.sla_invalid` |
| GET | `/tasks/{id}/assignees?history=` | View: active; `history=true` needs Edit (includes RemovedAt rows) |
| GET | `/tasks/{id}/children` | Direct non-archived children |
| POST | `/tasks/{id}/promote` | Clear parent (Edit); becomes independent root |
| GET/POST | `/tasks/{id}/checklists` | Task checklists (TipTap taskList unrelated) |
| PUT/DELETE | `/task-checklists/{id}` | Rename/sort/delete checklist |
| POST | `/task-checklists/{id}/items` · PUT/DELETE `/task-checklist-items/{id}` | Items; required items can block complete (`task.mandatory_incomplete`) |
| PUT | `/task-checklists/{id}/reorder` | Body: ordered item id array |
| GET/POST | `/tasks/{id}/comments?skip=&take=&sort=&includeDeleted=` | Paginated Raavi-doc comments; soft-deleted hidden unless `includeDeleted=true` (**Edit**). Mentions filtered to workspace members with View |
| PUT/DELETE | `/task-comments/{id}` | Author (Comment) or Edit; **If-Match** on PUT; soft-delete cascades comment-linked attachments |
| GET/POST | `/tasks/{id}/attachments` | List / multipart upload (sniff + size limit); View / Comment\|Edit |
| GET/DELETE | `/task-attachments/{id}` | Download bytes (View); images/PDF inline / soft-delete (owner or Edit); soft-deleted → 404 |
| GET | `/task-attachments/{id}/preview` | Inline preview (image, SVG sandbox iframe, PDF, audio, video, text/json/xml) with sandbox CSP (View) |
| GET | `/task-attachments/{id}/preview/office` | HTML preview for `.docx` / `.xlsx` / `.pptx` (≤25 MB; Excel: all sheets + worksheet drawings; Word/PPT: embedded raster images per slide; sanitized; View) |
| GET | `/attachments/{id}/preview/office` | Same for page attachments (View) |
| GET | `/tasks/{id}/watchers` · PUT `/tasks/{id}/watch` · POST `/tasks/{id}/watchers` | Watch state; add-watcher needs Edit + View on space for target |
| GET | `/tasks/{id}/activity?limit=` | Task-scoped activity feed (View) |
| GET/POST | `/tasks/{id}/time?userId=&from=&to=` | Time summary + entries; POST logs effort minutes. Summary includes `actualSpentMatchesEntries` (cache vs sum) |
| PUT/DELETE | `/task-time/{id}` | Own entry or Edit; opening-balance edit needs Edit; **If-Match** on PUT; soft-delete recomputes `ActualSpentMinutes` |
| POST | `/tasks/{id}/complete` · `/reopen` | Edit, or Responsible/Contributor assignee; executes workflow transitions `complete` / `reopen` |
| POST | `/tasks/{id}/archive` · `/restore` | Soft archive (Edit) |
| DELETE | `/tasks/{id}` | Edit; `task.has_children` when children remain |

Task DTO: `{…, status, workflowStatus:{id,key,name,category,color}|null, …}`. Top-level `status` remains **Open|Done** (lifecycle). `workflowStatus` is the pinned workflow node (backfilled lazily on list/get/transition). One active role per user; complete may return `task.open_children` / `task.mandatory_incomplete` (409). ActualSpent is denormalized sum of active time entries (incl. opening-balance rows); Remaining/Progress stay manual.

## Workspace export (Phase 12a, ADR-037)

| Method | Path | Notes |
|---|---|---|
| GET | `/tenant/export` | **Tenant administrator.** Streams a ZIP (`application/zip`, `no-store`, file name `raavi-export-{slug}-{yyyyMMdd-HHmm}.zip`) of everything the caller may view; `409 export.in_progress` while another export of the workspace runs |

Archive layout: `manifest.json` (format version, counts, omissions, scope text), `users.json`, `spaces/{key}/space.json`, `pages/{id}.json` (labels, body, comments, attachment list), `attachments/{pageId}/{id}-{name}`, `tasks.json`, `events.json`, `databases/{id}.json`, `slides/{id}.json`, `whiteboards/{id}.json|.svg`. Drafts, archive, trash, history, permissions and secrets are not included.

## Webhooks (Phase 11d, ADR-036)

Tenant administrators only (403 for members).

| Method | Path | Notes |
|---|---|---|
| GET | `/integrations/webhooks/catalog` | Subscribable events and whether the installation allows any host |
| GET/POST | `/integrations/webhooks` | POST `{name, url, events[], spaceId?}` → `{webhook, secret}` — the signing secret is returned **only here** (`Cache-Control: no-store`) |
| GET/PUT | `/integrations/webhooks/{id}` | PUT needs **If-Match**; `enabled: true` after an automatic switch-off resets the failure counter |
| POST | `/integrations/webhooks/{id}/rotate-secret` | New secret, returned once |
| POST | `/integrations/webhooks/{id}/test` | Sends a signed `ping` now: `{success, httpStatus, error, durationMs}` (no response body) |
| GET | `/integrations/webhooks/{id}/deliveries?take=` | Delivery log: event, status, HTTP status, attempts, error code |
| DELETE | `/integrations/webhooks/{id}` | Also deletes the log |

### Issue tracker connectors (Phase 13a, ADR-043)

| Method | Path | Notes |
|---|---|---|
| GET | `/integrations/connectors/catalog` | Admin. `{kinds, hostPolicyConfigured}` |
| GET/POST | `/integrations/connectors` | Admin. POST `{name, kind: GitHub|GitLab|Jira, baseUrl, token?}`; the token is write-only (responses carry `hasToken`) |
| GET/PUT/DELETE | `/integrations/connectors/{id}` | Admin. PUT needs **If-Match**; omit `token` to keep it, `""` removes it |
| GET | `/integrations/issues/connectors` | Any member: enabled connectors, `{id, name, kind}` only |
| GET | `/integrations/issues/lookup?connector=&reference=` | Any member: `{reference, title, status, url, type}`; references `owner/repo#1`, `group/project#1`, `KEY-1`; errors `issue.*` / `connector.*` |

### Jira page linking (extends ADR-043 for Jira write/link)

Raavi owns Page–Issue relationships; Jira owns issue fields. Requires an enabled Jira connector with a token (Create Issues + Link Issues). See `docs/integrations/`.

| Method | Path | Notes |
|---|---|---|
| GET | `/integrations/jira/connectors` | Enabled Jira connectors `{id, name}` |
| GET | `/integrations/jira/connectors/{id}/projects` | |
| GET | `/integrations/jira/connectors/{id}/issuetypes?project=` | |
| GET | `/integrations/jira/connectors/{id}/createmeta?project=&issuetype=` | Field metadata for create |
| GET | `/integrations/jira/connectors/{id}/search?q=` | Key, text, or `jql:…` |
| GET | `/pages/{contentId}/jira-links` | View on page |
| POST | `/pages/{contentId}/jira-links/create` | Edit; create issue + Remote Link + relationship |
| POST | `/pages/{contentId}/jira-links` | Edit; link existing `{connectorId, issueKeyOrId, quote?}` |
| POST | `/pages/{contentId}/jira-links/{linkId}/refresh` | Refresh cached issue fields |
| DELETE | `/pages/{contentId}/jira-links/{linkId}` | Soft unlink (does not delete the Jira issue) |
| GET | `/tasks/{taskId}/jira-links` | View task |
| POST | `/tasks/{taskId}/jira-links/create` | Edit task; create issue + Jira Remote Link to the task |
| POST | `/tasks/{taskId}/jira-links` | Edit; link existing `{connectorId, issueKeyOrId}` |
| POST | `/tasks/{taskId}/jira-links/{linkId}/refresh` | Refresh cached issue fields |
| DELETE | `/tasks/{taskId}/jira-links/{linkId}` | Soft unlink |
| GET | `/integrations/jira/issues/{connectorId}/{issueId}/pages` | Related pages the caller may View |
| GET | `/integrations/jira/migrated-pages/resolve?sourceSystem=&sourceContentId=` | Confluence migration id → `{contentId, spaceKey, title, canonicalUrl}` when the caller may **View** the page; `404` if unknown or invisible |
| GET | `/integrations/templar/migrated-pages/resolve` | Same map for Templar (`X-Templar-Api-Key`); no content ACL |
| GET | `/integrations/templar/migrated-pages/resolve-by-url?url=&sourceSystem=` | Parse Confluence URL → Raavi page (integration) |
| POST | `/integrations/templar/page-issue-links` | Templar: persist imported Jira link on a Raavi page after issue create (API key) |

Request to the receiver: `POST` JSON `{id, type, occurredAt, tenant, data}` with ids only; headers `X-Raavi-Event`, `X-Raavi-Delivery` (event id), `X-Raavi-Signature: t=<unix>,v1=<hex(HMAC-SHA256(secret, "<t>.<body>"))>`. 2xx = delivered; 5xx/408/429/timeouts are retried by the outbox; other 4xx are final; 20 consecutive failures switch the webhook off. Global configuration (`sandbox/config/integrations.json`): `AllowedWebhookHosts` (empty = webhooks off), `TimeoutSeconds`. Errors: `webhook.name_invalid|url_invalid|host_not_allowed|host_forbidden|events_invalid|not_found|too_many`.

## AI assistant (Phase 11a, ADR-034)

| Method | Path | Notes |
|---|---|---|
| GET | `/ai/status` | Any member: `{available}` (AI is switched on, a key is stored and the installation allows an AI host) |
| POST | `/ai/pages/{id}/summary` | Member who can read the page. `{text, model, promptTokens, completionTokens, truncated}` |
| POST | `/ai/pages/{id}/ask` | `{question}` (1–1000 characters); answers from that page only |
| POST | `/ai/pages/{id}/editor/summarize` | Edit + `confirmed`; client `selection` only |
| POST | `/ai/pages/{id}/editor/rewrite` | Edit + `confirmed`; `selection` + optional `instruction` |
| GET | `/ai/pages/{id}/label-suggestions` | View; catalog-constrained AI label picks (`label_suggest`) |
| POST | `/ai/tasks/draft` | `{spaceKey?, prompt}` (1–2000 chars); JSON task fields only (`task_draft`) |
| POST | `/ai/tasks/assist` | `{question, spaceKey?}` over tasks the caller can view (`task_assist`) |
| GET | `/ai/tasks/risks` | Optional `spaceKey`; factual overdue / no Responsible / SLA breached (no model) |
| GET | `/ai/tasks/{id}/recommend-assignees` | View task; workload-based candidates (no auto-assign) |
| POST | `/ai/pages/{id}/tasks/extract` | View page; `{selection?, spaceKey?, confirmed}` — `confirmed: true` creates the task (`task_from_page`) |
| POST | `/ai/meetings/{id}/tasks/extract` | View meeting; `{spaceKey?, confirmed}` from notes (+ linked page); confirm creates up to 10 (`task_meeting_extract`) |
| GET/PUT | `/ai/settings` | **Tenant administrator.** `{enabled, baseUrl, model, apiKey?, monthlyTokenCap, maxOutputTokens}`; the key is write-only (`hasApiKey` is returned), omit it to keep it, send `""` to remove it. The first save needs no `If-Match`; later saves do |
| GET | `/ai/usage` | Tenant administrator: tokens/requests/failures this month, by feature, top users |

Global configuration (`sandbox/config/ai.json`, `Raavi:Ai`): `AllowedHosts` (empty = AI off), `RequestTimeoutSeconds`, `MaxInputChars`, `MaxRequestsPerUserPerHour`. Errors: 404 `ai.page_not_found` (also for pages the caller cannot read), 409 `ai.not_configured`, 429 `ai.quota_exceeded` / `ai.rate_limited`, 503 `ai.provider_auth|rate_limited|not_found|unavailable|rejected|bad_response`, 400 `ai.url_invalid|host_not_allowed|host_forbidden|model_invalid|cap_invalid|output_invalid|key_required|key_invalid|question_invalid`, 400 `ai.page_empty`.

## Approvals (Phase 10b, ADR-032)

| Method | Path | Notes |
|---|---|---|
| POST | `/content/{id}/approvals` | Edit right on the page. **Flat (parallel):** `{note?, mode: All|Any, approverUserIds?, approverGroupIds?, dueAt?}` (1–10 approvers per step after group expansion). **Chain (sequential):** `{note?, steps: [{mode, userIds?, groupIds?}, …]}` with 1–5 steps (each `All|Any`, users and/or groups; requester cannot be an approver). Response includes `flowKind` (`Parallel`|`Sequential`), `currentStepIndex`, and per-assignment `stepIndex`. One pending request per page (409 `approval.already_pending`) |
| GET | `/content/{id}/approvals` | View; latest 50 requests of the page |
| GET | `/approvals?scope=inbox|requested` | Waiting for my decision (due date first) / requested by me |
| GET | `/approvals/{id}` | View of the page; `status`, `approvers[]` (decision, comment), `pageChanged`, `overdue`, `canDecide`, `canCancel` |
| POST | `/approvals/{id}/decision` | Assigned approvers only. `{decision: Approved|Rejected, comment}`; a rejection needs a comment; 409 once final |
| POST | `/approvals/{id}/cancel` | Requester or space administrator, while pending |

Errors: `approval.not_found`, `approval.not_approver`, `approval.self_approver`, `approval.approvers_invalid`, `approval.already_pending`, `approval.not_pending`, `approval.already_decided`, `approval.note_invalid`, `approval.mode_invalid`, `approval.due_invalid`, `approval.decision_invalid`, `approval.comment_required`, `approval.comment_invalid`, `approval.scope_invalid`. Notification kinds: `approval.requested|approved|rejected|cancelled|reminder|overdue`. With a `dueAt`, a reminder lead is configurable (`Raavi:Approvals:ReminderLeadDays`); overdue also notifies space permission administrators. Inbox lists only assignments on the request’s `currentStepIndex` with decision `Pending`.

## Workflows (Phase 10a, ADR-031)

Space administrators only (403 for other viewers of the space, 404 when the space is not visible).

| Method | Path | Notes |
|---|---|---|
| GET | `/workflows/catalog` | Supported triggers |
| GET | `/spaces/{key}/workflows` | Rules of the space |
| POST | `/spaces/{key}/workflows` | `{name, enabled?, trigger, staleDays? (only for content.stale, 1–3650), conditionsMatchAll?, conditions: [{field, operator, value}], elseActions: [{type, …}]?, actions: [{type, …}]}` — ≤ 10 conditions, 1–5 actions per branch. Action types: `AddLabel`, `Notify`, `SendWebhook`, `RequestApproval` (`approvalNote?`, `approvalMode?`, `approvalUserIds?`, `approvalGroupIds?`, `approvalSteps?` — same shape as page approval request; runs as workflow author) |
| GET/PUT | `/workflows/{id}` | PUT replaces the definition, needs **If-Match** `"r{n}"` |
| DELETE | `/workflows/{id}` | Also deletes the run history |
| GET | `/workflows/{id}/runs?take=` | Latest runs (≤ 100): `status` Succeeded/Skipped/Failed, `message`, `attempts` |

Triggers: `content.created|updated|moved|archived|trashed|published|publish_requested`, `approval.requested|approval.decided` (page in workflow space), and the time-based `content.stale` (a daily sweep runs the rule for current pages not updated for `staleDays` days, once per page update; run history shows `eventType: content.stale`). Extra error: `workflow.stale_days_invalid`. Errors: `workflow.name_invalid`, `workflow.trigger_invalid`, `workflow.too_many_conditions`, `workflow.actions_invalid`, `workflow.condition_invalid`, `workflow.action_invalid`, `label.invalid`, `workflow.not_found`.

## Whiteboards (Phase 9e+, ADR-030 / ADR-035)

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/whiteboards` | View; `?archived=true` includes archived. List is light (`elements` empty); includes `description`, `favorited`, `archivedAt`, `background`, `gridStyle` |
| POST | `/spaces/{key}/whiteboards` | Edit on an active space. `{title, description?, background?, gridStyle?, elements:[…]}` |
| POST | `/spaces/{key}/whiteboards/from-template/{templateId}` | Edit; create from a server template |
| GET | `/whiteboard-templates` | View; optional `?spaceKey=` |
| GET/PUT | `/whiteboards/{id}` | PUT replaces title/elements (and optional description/background/gridStyle), needs **If-Match** `"r{n}"` |
| PUT | `/whiteboards/{id}/title` | Edit; `{title}` — renames without touching elements or live sessions |
| PUT | `/whiteboards/{id}/meta` | Edit; `{description?, background?, gridStyle?}` |
| POST | `/whiteboards/{id}/duplicate` | Edit; copies title/elements (images dropped — attachments are not copied) |
| POST | `/whiteboards/{id}/archive` · `/restore` | Edit; soft archive |
| PUT/DELETE | `/whiteboards/{id}/favorite` | View; per-user favourite |
| DELETE | `/whiteboards/{id}` | Edit |
| GET | `/whiteboards/{id}/export` | View; SVG. PNG is client-side from the canvas |
| GET | `/whiteboards/{id}/export.json` | View; JSON schemaVersion 1 snapshot (no attachment bytes) |
| GET/POST | `/whiteboards/{id}/attachments` | View / Edit; board-scoped images (sniffed media type, size cap = `Raavi:Attachments:MaxBytes`) |
| GET | `/whiteboard-attachments/{id}` | View on owning board; `nosniff`, private cache |
| GET | `/whiteboards/{id}/revisions` · `…/{revisionId}` | View; last 50 REST-save snapshots |
| POST | `/whiteboards/{id}/revisions/{revisionId}/restore` | Edit; restores as a new revision (never destructive) |
| POST | `/whiteboards/{id}/template` | Edit; save board as a space template (images omitted) |
| GET/POST | `/whiteboards/{id}/comments` | View / Comment|Edit; threads with optional objectId or x/y |
| POST | `/whiteboards/{id}/comments/{id}/resolve` · `/reopen` | Edit |

Live editing (ADR-035): `POST /collaboration/tickets {contentId: <boardId>, kind: "board"}` returns a ticket for the Yjs document `{tenantId}:board:{boardId}:live` (Edit right required; 403 for readers, 404 otherwise). Awareness may carry peer cursors/selection. A whole-board PUT clears the live state and resets connected editors.

Element types: `Rect|RoundRect|Ellipse|Diamond|Triangle|Star|Text|Sticky|Arrow|Line|Pen|Image|Connector|Group|Table`. `Image` references `attachmentId` on the same board (never embeds bytes). Colours `#rrggbb`, ≤ 2 000 elements. Errors: `board.title_invalid`, `board.too_many`, `board.element_invalid`, `board.not_found`, `board.attachment_*`.

## Slides (Phase 9d, ADR-029)

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/slides` | View; decks with `slideCount` (the `slides` array is empty in lists) |
| POST | `/spaces/{key}/slides` | Edit on an active space. `{title, direction: Ltr|Rtl, slides: [{layout: Title|Bullets|Text, title, body, notes}]}` |
| GET/PUT | `/slides/{id}` | PUT replaces title, direction and the whole slide list, needs **If-Match** `"r{n}"`; a slide with an `id` keeps it (order = list order), without an id is new |
| DELETE | `/slides/{id}` | Edit |
| GET | `/slides/{id}/export` | View; PPTX (`application/vnd.openxmlformats-officedocument.presentationml.presentation`). PDF is produced by the browser from the `/slides/{id}/print` page |

Errors: `slides.title_invalid`, `slides.direction_invalid`, `slides.too_many` (100), `slides.slide_invalid`, `slides.not_found`.

## Databases (Phase 9c, ADR-028)

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/databases` | View; with column definitions and row counts |
| POST | `/spaces/{key}/databases` | Edit on an active space. `{name, description?, columns: [{name, type: Text|Number|Date|Checkbox|Select|Url, options?: [{label}]}]}` |
| GET/PUT | `/databases/{id}` | PUT needs **If-Match** `"r{n}"`; columns with an `id` keep it (type locked: `db.column_type_locked`), without an id are new |
| DELETE | `/databases/{id}` | Edit; deletes all rows |
| GET | `/databases/{id}/rows?q=&sort=<columnId>&dir=asc|desc&skip=&take=` | `{total, rows}`; take ≤ 500; empty cells sort last; `db.sort_invalid` |
| POST | `/databases/{id}/rows` | `{values: {columnId: value}}`; at most 5 000 rows (`db.row_limit`) |
| GET/PUT/DELETE | `/database-rows/{id}` | PUT needs **If-Match**; sends the whole row |
| GET | `/databases/{id}/export` | CSV (UTF-8 BOM, formula-safe) |

Errors: `db.name_invalid`, `db.column_invalid`, `db.too_many_columns`, `db.column_unknown`, `db.column_type_locked`, `db.value_invalid`, `db.not_found`, `db.row_not_found`.

## Calendar (Phase 9b, ADR-027)

| Method | Path | Notes |
|---|---|---|
| GET | `/calendars?spaceKey=&includeArchived=` | List calendars the caller may see (personal own + shared grants + org + viewable spaces). Archived hidden unless `includeArchived=true` |
| GET | `/spaces/{key}/calendars?includeArchived=` | Space calendars (View) |
| POST | `/calendars` | `{scope: Personal\|Space\|Organization, spaceKey?, name?, description?, color?, icon?}`. Org = tenant admin; Space = Edit on active space |
| PUT | `/calendars/{id}` | Manage: update name/description/color/icon |
| POST | `/calendars/{id}/archive` | Manage; default delete path (hides from normal lists, keeps events) |
| POST | `/calendars/{id}/restore` | Manage |
| POST | `/calendars/{id}/purge` | Manage; only when archived; body `{confirmName}` must equal calendar name; deletes that calendar’s Raavi-owned events only |
| GET/PUT | `/calendars/{id}/grants` | Manage; list or upsert `{subjectType: User\|Group, subjectId, grant: FreeBusy\|View\|Create\|EditOwn\|EditAll\|Manage}` |
| DELETE | `/calendars/{id}/grants/{grantId}` | Manage |
| GET/PUT | `/calendar/preferences` | Caller’s browser/TTS/quiet-hours prefs |
| GET | `/spaces/{key}/calendar/occurrences?from=&to=&calendarIds=&q=&type=&sourceKind=` | View; window ≤ 400 days; merges Raavi events + **Task** date overlay (start/due span, `sourceKind=Task`, `eventId`=task id) + Jira due-date overlay + Templar (empty until configured). Space feed excludes tasks from other spaces. FreeBusy strips titles; optional `q` / `type` / `sourceKind` filters |
| GET | `/calendar/occurrences?from=&to=&calendarIds=&q=&type=&sourceKind=` | Same across personal/org/space calendars the caller may access |
| POST | `/calendar/events/{id}/move` | Edit on source + Create on target; body `{targetCalendarId}` → moved event with ETag |
| POST | `/calendar/events/{id}/rsvp` | Attendee only; body `{response: Accepted\|Declined\|Tentative}` |
| GET | `/calendar/events/{id}/tasks` | View event; for `type=Meeting` returns tasks captured from this meeting (empty for other types) |
| POST | `/calendar/events/{id}/tasks` | Edit event; **Meeting** on a **space** calendar only; body `{title, notes?, dueDate?, assigneeId?}` → creates a space task + `TaskMeetingCaptures` row (appends meeting line to notes). Errors: `meeting.not_meeting`, `meeting.space_required`, `meeting.title_required`, `meeting.action_cap` |
| POST | `/calendar/events/{id}/link-page` | Edit event; body `{pageId}` sets `linkedPageId` when the caller can view the page (EKOS-4.1 meeting minutes). Idempotent when the same page is linked again; errors: `calendar.link_invalid`, `calendar.minutes_link_exists` |
| POST | `/calendars/{id}/import` | Create+; body `{ics}` (≤ 1 MB / 200 VEVENTs); returns `{imported, skipped, warnings[]}`; sanitized SUMMARY/DESCRIPTION/LOCATION/RRULE |
| POST | `/spaces/{key}/calendar/events` | Edit on an active space (default space calendar). Rich fields: `type`, `status`, `priority`, `color`, `onlineUrl`, `isPrivate`, `reminders[]` |
| POST | `/calendars/{id}/events` | Create on a writable calendar (Create+) |
| GET/PUT | `/calendar/events/{id}` | PUT needs **If-Match** `"r{n}"`; optional `editScope` (`EntireSeries` \| `ThisOccurrence` \| `ThisAndFollowing`) + `occurrenceDate` |
| POST | `/calendar/events/{id}/exclusions` | `{date}` cancels one occurrence |
| DELETE | `/calendar/events/{id}` | Edit |
| GET | `/spaces/{key}/calendar/export` | `text/calendar` (.ics); Persian monthly/yearly series become `RDATE` lists |

`recurrence`: `{frequency: None|Daily|Weekly|Monthly|Yearly, interval 1–99, weekDays [0=Sunday…6], calendar: Gregorian|Persian, until? (yyyy-MM-dd) | count? (1–1000), monthWeek? (0=day-of-month, 1–4=Nth weekday, −1/5=last)}` — never both `until` and `count`; a weekly rule must include the start's weekday. Event write also accepts `attendees[{userId,optional?}]`, `linkedPageId`, `linkedWhiteboardId`. Errors: `calendar.title_invalid`, `.time_invalid`, `.range_invalid`, `.range_too_long`, `.time_zone_invalid`, `.recurrence_invalid`, `.event_not_found`, `.rsvp_invalid`, `.link_invalid`, `.minutes_link_exists`.

Occurrence DTO: `{eventId, spaceKey, spaceName, title, location, allDay, startDate, startTime, endDate (inclusive), endTime, timeZone, startUtc, endUtc, isRecurring, occurrenceDate, canEdit}`.

## Real-time collaboration (Phase 6)

| Method | Path | Notes |
|---|---|---|
| GET | `/collaboration/config` | `{enabled}` |
| POST | `/collaboration/tickets` | `{contentId}` → `{ticket, documentName, url, permission, expiresAt}`; Edit on the page; bound to the caller's session; `Cache-Control: no-store`; `503 collaboration.unavailable` when not configured |
| PUT | `/content/{id}/draft/title` | `{title}` (live editors; the body is written by the collaboration server) |

`POST /content/{id}/publish` accepts `If-Match: *` (publish the latest shared draft). Internal service endpoints: COLLABORATION_ARCHITECTURE.md §7b.

## Drafts, publishing, history, trash (Phase 5)

| Method | Path | Notes |
|---|---|---|
| GET | `/content/{id}/draft` | Shared draft (or the published body with `exists:false`, ETag `"r0"`); Edit |
| PUT | `/content/{id}/draft` *If-Match* | Autosave `{title, body}`; `412` when another editor saved first |
| DELETE | `/content/{id}/draft` | Discard; for a never-published page this deletes the page |
| POST | `/content/{id}/publish` *If-Match (draft)* | `{changeSummary, publishAt?}` → `{outcome: Published|Scheduled|PendingApproval, page}`; needs `Publish` |
| DELETE | `/content/{id}/schedule` | Cancel a scheduled publication |
| GET | `/content/{id}/versions/{n}` | Version with body, type (`Published|Restore|Import`), contributors |
| GET | `/content/{id}/diff?from=n&to=m|draft` | Structural diff `{blocks:[{op, type, before, after, segments}]}` |
| POST | `/content/{id}/versions/{n}/restore` *If-Match (page)* | New `Restore` version, or `RestoredToDraft` in approval spaces |
| GET | `/spaces/{key}/publish-requests?pending=` | Space administrators |
| POST | `/publish-requests/{id}/approve`, `/reject` | `{comment}`; approval publishes the request snapshot; the requester may withdraw via reject |
| PUT | `/spaces/{key}/publishing` *If-Match (space)* | `{requireApproval}` |
| GET | `/spaces/{key}/trash` | Trashed roots (space administrators) |
| POST | `/content/{id}/restore-from-trash` | Restores the subtree deleted together |
| DELETE | `/content/{id}/purge` | Permanent deletion of trashed content (versions, drafts, files, labels) |
| GET | `/me/drafts` | Caller's unpublished pages and drafts they contributed to |

`POST /spaces/{key}/content` accepts `publish:false` (private draft page). Direct `PUT /content/{id}` still publishes immediately; it needs `Publish` and returns `409 content.approval_required` in approval spaces.

## Editor & attachments (Phase 4)

| Method | Path | Notes |
|---|---|---|
| GET | `/editor/schema` | `{schema, schemaVersion, maxBytes, extensions:[{id, name, version, kind, insertable}]}` — the SPA refuses to edit when its registry differs |
| GET | `/content/{id}/html` | `{html}` sanitized server rendering of the current version |
| GET | `/content/{id}/attachments` | Attachments of a page (View) |
| POST | `/content/{id}/attachments` | multipart `file` (Edit); media type sniffed from content; `400 attachment.too_large` / `attachment.empty` |
| GET | `/attachments/{id}` | Download (View on the owning page, else 404); images inline, everything else `attachment`; `nosniff`, CSP `sandbox` |

## Discovery, templates, administration

| Method | Path | Notes |
|---|---|---|
| GET | `/quick-find?q=&limit=` | Spaces and current content by title; **tasks** by title, notes, `TASK-{n}` or plain number (visibility-filtered). Task objects include `categoryPath`. Full-text page body: Phase 7 / smart search. |
| GET | `/search?q=&spaces=&page=&pageSize=&authorId=&updatedAfter=&updatedBefore=&contentType=&labels=&cf=&taskCategory=` | View-filtered full text (OpenSearch when configured and no facets). Repeat `cf={fieldId}:{value}` for AND filters on page custom fields (exact match; Select values are option ids). `taskCategory` filters the task hit list to the category subtree (`PrimaryCategoryId`). Empty `q` is allowed when facets, `cf`, or `taskCategory` are set. Task hits also match `TASK-{n}` or plain display numbers. |
| GET | `/labels?prefix=` | Labels used on at least one page the caller can view (legacy string list) |
| GET | `/labels/{slug}` | Label detail (displayName, children, related, usageCount, aliases) |
| GET | `/labels/search?tags=&tagMode=any\|all&includeDescendants=&spaceKey=&skip=&take=` | Multi-label page search → `{items,total}` (view-filtered) |
| GET | `/labels/{name}/content` | Single-label pages (legacy); with query params delegates to search |
| GET | `/content/{id}/label-suggestions` | Heuristic suggestions for editors → `[{slug,displayName,source:"heuristic"}]` |
| GET | `/ai/pages/{id}/label-suggestions` | AI suggestions (View); slugs only from the assignable catalog → `[{slug,displayName,source:"ai"}]` (409 if AI off) |
| GET/POST/PUT/DELETE | `/admin/labels…` | Tenant admin: list/create/update/archive/restore/delete/move/merge/analytics |
| GET | `/admin/knowledge-maintenance?take=` | Tenant admin: stale / review-due / near-duplicate suggestions (View-filtered) |
| GET | `/activity` | Activity across viewable spaces (projected from the outbox) |
| GET/POST | `/templates` | Global templates (create: tenant administrators) |
| GET/PUT/DELETE | `/templates/{id}` | PUT *If-Match*; body includes optional `category` (built-in or custom identifier, max 32) |
| GET | `/templates/{id}/revisions` | Template version history (ManageTemplates on space templates; viewable with template GET rights) → `[{revision,name,category,savedAt,savedBy,savedByName}]` |
| POST | `/templates/{id}/revisions/{revision}/restore` | Restore body/name/category/variables from a snapshot; *If-Match* on current template revision; `400 template.system_locked` for system templates |
| GET/PUT | `/tenant/permissions` | Tenant administrators: who may create spaces (`action: Create` grants only). Default: administrators only |
| GET | `/directory?q=` | Users and groups of the current tenant for pickers (Identity module) |

## Public documentation portal (ADR-058)

Two surfaces: **anonymous** routes under `/api/v1/public/docs` (`AllowAnonymous`, rate-limited, tenant host) and **administration** routes below (authenticated, space administrators).

### Administration (members)

Requires `rights.canAdminister` on the space (404 if not).

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces/{key}/public-portal` | Portal shell: `enabled`, branding fields, chrome toggles, `portalRevision`, `tenantFeatureEnabled` |
| PUT | `/spaces/{key}/public-portal` | Same body as GET fields (except revision timestamps) incl. `seoSiteName`, `defaultOgImageUrl`; enabling does **not** publish pages; `homePageContentId` must be an explicit public page when portal is on |
| GET | `/spaces/{key}/public-pages` | Matrix: wiki publish state, `isPublic`, `allowSearchIndexing`, `viewRestrictionsBlockPublic`, meta |
| GET | `/content/{id}/seo` | Per-page SEO (any wiki page; `canEdit`); `suggestedMetaDescription`, `defaultCanonicalPath`, quality hints (`titleLength`, `titleLong`, `descriptionLength`, `descriptionShort`, `descriptionLong`, `imagesMissingAlt`) |
| PUT | `/content/{id}/seo` | `{seoTitle, metaDescription, canonicalUrl, ogImageUrl, robotsNoArchive}` (absolute https URLs); does not toggle public access |
| GET | `/content/{id}/highlights` | Personal read highlights (text-quote selectors; not stored in page JSON) |
| PUT | `/content/{id}/highlights` | Replace `{items: [{id, color, exact, prefix, suffix, savedAtVersionId?, createdAt}]}`; requires view on page (draft or published) |
| POST | `/me/highlights/merge-guest` | After sign-in, merges rows keyed by `raavi_hl_guest` cookie into the member account (viewable pages only); `{pagesMerged, highlightsAdded}`; no cookie → zeros |
| PUT | `/content/{id}/public-settings` | `{isPublic, allowSearchIndexing, metaDescription, seoTitle?, canonicalUrl?, ogImageUrl?, robotsNoArchive?}`; `400 public_docs.wiki_not_published` without `CurrentVersionId`; `400 public_docs.restrictions_block` when view restrictions exist |
| POST | `/spaces/{key}/public-portal/preview-token` | `{contentId}` → `{token, expiresAt}` HMAC preview (same signing key as attachment tokens) |

Outbox: `wiki.public.portal_updated`, `wiki.public.page_published`, `wiki.public.page_unpublished`.

### Anonymous read

Prefix `/api/v1/public/docs`. No session. **404** for wrong tenant, disabled feature, disabled portal, non-public page, draft-only body, view restrictions (uniform; no enumeration).

| Method | Path | Notes |
|---|---|---|
| GET | `/spaces` | Spaces with portal enabled |
| GET | `/spaces/{spaceKey}` | Portal chrome + `portalRevision` (`ETag`) |
| GET | `/spaces/{spaceKey}/navigation` | Tree of explicitly public pages only |
| GET | `/spaces/{spaceKey}/pages/{slug}` | Title, Raavi JSON body (`CurrentVersionId`), breadcrumbs, `attachmentTokens`, `meta`, `seo` (resolved OG/canonical); optional `?previewToken=` (member preview; `isPreview: true`) |
| GET | `/spaces/{spaceKey}/pages/{slug}/html` | Full HTML document (SSR) for crawlers |
| GET/PUT | `/spaces/{spaceKey}/pages/{slug}/highlights` | Anonymous guest highlights (`raavi_hl_guest` cookie); same body as member highlights |
| HEAD | same | `ETag`: version + portal + settings revision |
| GET | `/attachments/{token}` | HMAC attachment stream; `?disposition=attachment` for download |
| GET | `/spaces/{spaceKey}/search?q=&limit=` | SQL search over public corpus only; `Cache-Control: private` |
| GET | `/robots.txt` | Plain text crawl policy (`Sitemap:` line, optional `Raavi:PublicDocumentation:RobotsDisallowPaths`) |
| GET | `/sitemap.xml` | Sitemap index (per-space sitemaps) |
| GET | `/spaces/{spaceKey}/sitemap.xml` | Space landing (when portal enabled) + public indexable pages |

SSR (document HTML): `GET|HEAD /docs/{spaceKey}/{slug}` and `GET|HEAD /p/{spaceKey}/{slug}` on the **tenant host** (IIS `web.config` and Vite dev forward these document navigations to the API; canonical URLs remain `/docs/...`). Also `GET /spaces/{spaceKey}/pages/{slug}/html`. SPA client routes: `/docs`, `/docs/{spaceKey}`, `/docs/{spaceKey}/{slug}` (`meta.bare`, no AppShell); `/p/...` redirects client-side to `public-docs-page` after first load.

Config: `Raavi:PublicDocumentation:*` in sandbox config; `AttachmentSigningKey` via env `RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey` (required for attachment + preview tokens).
