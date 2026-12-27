# Raavi Task Management 2.0 — Master Roadmap

**Program:** Enterprise Task & Work Management (extends Stages B–G, does not replace them).  
**Last updated:** 2026-12-19  
**Prior baseline:** `IMPLEMENTATION_ROADMAP.md` (Stages B–G marked complete), ADR-056/057, Phase 9a–9e calendar/tasks.

## Phase 0 — Discovery summary (2026-12-14)

| Area | Status | Evidence |
|------|--------|----------|
| WorkTask core (title, dates, priority, archive, ETag) | **Already Implemented** | `Raavi.Wiki/Domain/Tasks.cs`, `TaskService` |
| Multiple assignees + roles + history | **Already Implemented** | `TaskAssignees`, B2 report |
| Subtasks, checklists, deps | **Already Implemented** | B3, `TaskDependencyService` |
| Comments, attachments, watchers, time | **Already Implemented** | B4–B5, collaboration services |
| Workflows (designer, transitions, SLA hooks) | **Already Implemented** | C1–C2, `TaskWorkflow*` |
| Views (list, kanban, calendar, timeline, workload) | **Already Implemented** | C3–C6, `TasksView.vue` |
| Page/task links, Jira links, inbox | **Already Implemented** | D1–D5 |
| Recurrence, reminders, templates, automation | **Already Implemented** | E1–E4 |
| Task AI, analytics | **Partially Implemented** | F, G reports; room for SLA/org dashboards |
| **Tenant category tree + routing** | **Implemented** | Phases 2–4 |
| **Task-specific granular RBAC / scopes** | **Implemented** | Phase 1 + 5; list still needs space View |
| **Organizational task (non-space-primary)** | **Partially Implemented** | Tasks remain **space-owned**; category routes reporting |
| **Task number (TASK-1024)** | **Implemented** | Phase 3 |
| **Confidential task level** | **Implemented** | Phase 3 |
| **Microsoft To Do / Google Tasks** | **Implemented** | Graph + Google list + push (one-way) |
| **Category-scoped managers** | **Implemented** | `category_manager` + custom roles |

**Decision:** Keep `WorkTask` space-scoped for ACL compatibility. Add **optional** `TaskCategoryId` (tenant tree) for routing, reporting, and future scoped roles—category does not replace `SpaceId`.

## Gap matrix (2.0 vs prompt §5–7)

| Feature ID | Name | Priority | Phase | Status |
|------------|------|----------|-------|--------|
| TM2-CAT-01 | Task category adjacency model + RLS | P1 | 2 | **Implemented** |
| TM2-CAT-02 | Category admin API + tree CRUD | P1 | 2 | **Implemented** |
| TM2-CAT-03 | Category UI (tree admin) | P1 | 2 | **Implemented** (tree admin + drag-drop `move`) |
| TM2-CAT-04 | Policy inheritance (assignee, workflow) | P1 | 2 | **Implemented** (assignee + default workflow on create; preview fields) |
| TM2-ASG-01 | Hierarchical assignee resolver | P1 | 2 | **Implemented** |
| TM2-ASG-02 | Assignment preview API | P1 | 2 | **Implemented** |
| TM2-SEC-01 | Task permission catalog + custom roles | P0 | 1 | **Implemented** |
| TM2-SEC-02 | Scoped role assignment (category subtree) | P0 | 1 | **Implemented** |
| TM2-CORE-01 | TaskCategoryId on WorkTask | P1 | 2 | **Implemented** (`PrimaryCategoryId`) |
| TM2-CORE-02 | Task visibility / confidential | P1 | 3 | **Implemented** |
| TM2-NUM-01 | Display task numbers | P2 | 3 | **Implemented** |

## Dependency map

```mermaid
flowchart LR
  CAT[Category tree] --> POL[Category policies]
  POL --> ASG[Assignment resolver]
  ASG --> API[Task create/update]
  RBAC[Task RBAC] --> CAT
  RBAC --> ASG
  RBAC --> API
  CAT --> UI[Category selector UI]
```

## Execution order (aligned with prompt §39)

1. **Phase 0** — This document + baseline tests (`TaskTests`). ✅  
2. **Phase 2.1** — Category model + API (tenant admin CRUD, member read tree). ✅  
3. **Phase 2.2** — Policy fields + `resolve-assignment` + `PrimaryCategoryId` on tasks. ✅ (category picker + assignment preview in task dialog)  
4. **Phase 2.3** — Category admin SPA (`/admin/task-categories`). ✅  
4. **Phase 1** — Granular task permissions (extend `IPermissionEvaluator` patterns, no parallel authz). ✅  
5. **Phase 3** — Confidential visibility + `TASK-n` display numbers. ✅  
6. **Phase 3+ (hardening)** — Category path/filter, workflow inherit on create, analytics/timeline/workload visibility. ✅  
7. **Phase 4 (templates)** — Category + visibility in task template payload; apply on create; SPA filters templates by category filter. ✅  
8. **Phase 5** — `IPermissionEvaluator` for `TaskCategory`, scoped task RBAC on create/edit + MCP/agent, Microsoft To Do (Graph). ✅

## Sub-phase 2.1 — Implementation report

### Existing implementation reused

- `ITenantOwned`, RLS (`AddTenantIsolation`), `WikiAuthorizer` / `IsTenantAdministrator` for admin mutations.
- Task workflow foreign keys for future default workflow on category.

### Delivered in 2.1 (code)

- `TaskCategory` entity, `TaskCategories` table, `TaskCategoryService`, REST under `/api/v1/task-categories/*`.
- Tests: `TaskCategoryTests` (cycle, sibling name, tenant admin gate).

### Next step (2.2)

- `POST /api/v1/task-categories/resolve-assignment`
- `PrimaryCategoryId` on `WorkTask` (nullable, migration)
- Wire create-task preview in SPA

### Known limitations

- Category managers use `TaskPrincipalRoleAssignments` (built-in `category_manager` or custom roles).
- No drag-drop UI; API-only move/reorder.
- Space-level View/Edit still gate task list access; scoped grants add delete/export/category-manage without full space Edit.
- `PermissionScope.TaskCategory` wired on `IPermissionEvaluator` (Phase 5); task entity checks use `TaskPermissionService`.
- Tasks appear in **quick find** (`/quick-find`, notes + `categoryPath` in palette) and in **smart-search / RAG** (`ai.Chunks`, P3–P5).
- **Next backlog:** Confluence engineering deferred (§8: Cloud adapter, attachment version history, S3); ops: `CONFLUENCE_OPERATIONS_fa.md` + TM2: `TM2_DATABASE_UPGRADE_fa.md`.

## Sub-phase 1 — Implementation report (2026-12-19)

### Delivered

- `TaskPermissions` catalog, `TaskCustomRole`, `TaskPrincipalRoleAssignment` (RLS), `TaskPermissionService`.
- REST: `/api/v1/task-security/*`; category CRUD respects subtree managers.
- Task delete/export honor `task.delete` / `task.export` scoped grants (space Edit/Delete still allow legacy paths).
- SPA: `/admin/task-security` (tenant admin).
- Tests: `TaskSecurityTests` (3).

## Sub-phase 3 — Implementation report (2026-12-19)

### Delivered

- `WorkTaskVisibility` (`Organizational` | `Confidential`), `TaskVisibilityService` (participant-only; no tenant-admin read bypass).
- Tenant monotonic `Number` + `TASK-{n}` DTO fields; `TaskNumberSequence` allocator; legacy tasks backfilled in migration.
- SPA visibility selector; list shows `displayNumber`; CSV includes number column.
- Tests: `TaskVisibilityTests` (3).

## Sub-phase 3+ — Hardening (2026-12-19)

- `PrimaryCategoryId` + `categoryPath` on `TaskDto`; list/board `?category=` subtree filter.
- Category **default workflow** applied on task create when defined on category chain (same space).
- Analytics/timeline/workload respect confidential visibility; analytics JSON export requires `task.export` (or space edit).
- Tests: `TaskCategoryFilterTests`, analytics exclusion in `TaskVisibilityTests`.

## Sub-phase 4 — Task template linkage (2026-12-19)

- `TaskTemplatePayload`: `primaryCategoryId`, `visibility`; list DTO exposes category; save-from-task captures; create-from-template applies category policies (assignee/workflow).
- SPA: template picker respects category subtree filter.
- Tests: `TaskTemplateTests.Template_captures_category_and_applies_on_create`.

## Sub-phase 5 — Authz + Microsoft To Do (2026-12-19)

- `PermissionScope.TaskCategory` on `WikiAuthorizer` via `ITaskCategoryAuthorization` (no DI cycle: `TaskPrincipalGrantsResolver`).
- Scoped `task.create` / `task.edit` on tasks, DTO `rights.canEdit`, agent create accepts `primaryCategoryId`.
- Outlook OAuth scopes include `Tasks.ReadWrite`; `MicrosoftTodoService` list + `POST /tasks/{id}/push-microsoft-todo`.
- Tests: `TaskCategoryPermissionEvaluatorTests`, scoped agent create, confidential agent update block.