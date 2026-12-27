# G — Task analytics and harden (Stage G)

## Delivered

### Analytics API
- `GET /spaces/{key}/tasks/analytics` — aggregate counts (open/done/archived, overdue, SLA, due in 7 days, completed last 30 days, unassigned open), breakdowns by priority, workflow status, top assignees. Optional `?archived=true` includes archived rows in active counts.
- `GET /spaces/{key}/tasks/analytics/export` — same payload as downloadable JSON (View on space).

`TaskAnalyticsService` — SQL aggregates only; no cross-tenant data.

### CSV export (harden)
- Added columns: Workflow status, Archived, SLA breached.

### UI
- Space tasks **Overview** view (`TaskAnalyticsView.vue`) via layout picker; JSON export link.

### Hardening
- `HostCompositionTests`: Workers host registers `IntegrationsModule` so `TaskInboxService` resolves (full DI validate-on-build).

## Verification

- `TaskGTests` (summary counts, JSON export ACL, CSV columns)
- `HostCompositionTests.Worker_service_graph_is_valid`
- `dotnet build` / `dotnet test`; `npm run build`

## Stage G

Complete — task-management roadmap **B–G** done. Product-wide search indexing for tasks remains deferred (OpenSearch).