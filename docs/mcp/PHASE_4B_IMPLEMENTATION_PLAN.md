# Phase 4b — Implementation plan (2026-11-28)

**Status:** Phase **4b** implementation complete (4b.1 + 4b.2, 2026-11-28) — [PHASE_4B_1_IMPLEMENTATION_REPORT.md](PHASE_4B_1_IMPLEMENTATION_REPORT.md), [PHASE_4B_2_IMPLEMENTATION_REPORT.md](PHASE_4B_2_IMPLEMENTATION_REPORT.md). Pilot / live MCP E2E still required before production.  
**Prerequisites:** Phase 4a read tools shipped (`PHASE_4A_IMPLEMENTATION_REPORT.md`).  
**Platform contract:** All writes via **ADR-061** (`prepare` → session approve → `commit`); handlers call existing Application services only.

---

## 1. Current-state findings

| Area | Finding |
|------|---------|
| MCP 4a | Governance + Jira **read** tools on `GovernanceAgent` / `DeveloperAgent` (mock-tested, 23/23 in `mcp npm test`). |
| Agent ops | Types today: `wiki.page.*`, `task.*`, `calendar.event.*` — no content-governance or Jira link types yet. |
| Knowledge edges | `KnowledgeRelationshipService` — list/create/remove **content→content** manual links only (`POST/DELETE /content/{id}/relationships`). Integration edges (Jira) project via `IKnowledgeRelationshipProjection`, not user POST. |
| Governance metadata | `PageService.UpdateGovernanceAsync` + `PUT /content/{id}/governance` (owner, review owner, review dates, classification, lifecycle, mark reviewed). Requires **page Edit**. |
| Maintenance scanner | `KnowledgeMaintenanceService` (`GET /admin/knowledge-maintenance`, tenant admin) — suggestions only; no mutation API. |
| Jira read | `IssueLookupService`, `JiraIssueClient.SearchAsync` / `GetIssueAsync`, `PageIssueLinkService.ListForPageAsync`, `PagesForIssueAsync`. |
| Jira write (REST) | `POST /pages/{id}/jira-links` (link existing), `POST …/create` (create issue + link), `DELETE …/{linkId}`, `POST …/refresh`. **Task** parity: `/tasks/{id}/jira-links/*`. |
| Jira issue update in upstream | **No** Raavi API to edit Jira fields after create (only refresh metadata from Jira). |
| GitHub / GitLab | Connector POST create issue/comment — **no** page↔issue link table equivalent in MCP scope. |
| Templar | Server-to-server only (`X-Templar-Api-Key`): resolve migrated page, import issue link — **not PAT/MCP**. |

**Calendar pre-production (Task 1 closure):** `calendarId` agent create preview now calls `CalendarService.EnsureCanCreateOnCalendarAsync` (shared with commit). **Live MCP E2E** remains open (`PHASE_3_CLOSURE.md` #1).

---

## 2. Candidate operations — capability matrix

### A. Governance / knowledge

| Candidate | Domain exists? | Service / API | Permission (effective) | Agent handler? | Approval | Preview (read-only) | Existing tests |
|-----------|----------------|---------------|------------------------|----------------|----------|---------------------|----------------|
| **Create knowledge relationship** (content→content) | Yes | `KnowledgeRelationshipService.CreateAsync` | Source **Edit**; target **View** (404 if not viewable) | Yes `content.relationship.create` | Yes | Source/target titles, type, directions | `KnowledgeRelationshipTests` |
| **Remove knowledge relationship** | Yes | `RemoveAsync` | Source **Edit**; manual origin only | Yes `content.relationship.remove` | Yes | Relationship type, target title, relationshipId | same |
| **Update/remove relationship metadata** | No | — | — | **No** | — | Types are immutable on edge; only delete+recreate | — |
| **Update governance** (owner, review, classification, lifecycle) | Yes | `PageService.UpdateGovernanceAsync` | **Edit** on page | Yes `content.governance.update` | Yes | Field-level diff vs current governance DTO | Extend `PageService` / agent tests |
| **Set review date only** | Yes (subset) | Same PUT | **Edit** | Same op / args partial | Yes | `reviewAt`, owners | — |
| **Mark reviewed** | Yes | `MarkReviewed` in request | **Edit** | Same op | Yes | Shows prior `reviewAt` / `lastReviewedAt` | — |
| **Create other governance entities** | No new entity | — | — | **Defer** | — | — | — |
| **Link external knowledge (manual ExternalIssue)** | No public API | Projection from Jira links only | — | **Do not invent** | — | — | — |

### B. Jira / issue connectors

| Capability | Implemented? | API / service | MCP 4a | Agent op (proposed) |
|------------|--------------|---------------|--------|---------------------|
| Search issues | Yes | `GET …/jira/connectors/{id}/search` | `search_jira_issues` | Read only (done) |
| Lookup issue | Yes | `GET …/issues/lookup` | `lookup_external_issue` | Read only |
| Issue detail | Yes | Via lookup / GetIssue | partial in lookup | Optional read: `get_jira_issue` (4b.1, thin wrapper) |
| Issue history / changelog | **No** | — | — | **Unsupported** until API exists |
| Link issue to page | Yes | `POST /pages/{id}/jira-links` | — | `jira.page.link` |
| Unlink | Yes | `DELETE …/{linkId}` | — | `jira.page.unlink` |
| Create issue from page | Yes | `POST …/jira-links/create` | — | `jira.page.issue.create` |
| Refresh link metadata | Yes | `POST …/refresh` | — | **Defer** (low agent value; read on get links) |
| Create/update Jira issue without page context | Partial | Create always ties to page/task | — | **Out of scope** (no floating issue API) |
| Task↔Jira link | Yes | `/tasks/{id}/jira-links/*` | — | **Phase 4c** or 4b.2 (`TaskIssueLinkService` mirror) |
| GitHub/GitLab issue create | Yes (REST) | GH/GL POST | — | **Deferred** (no Raavi link model; ADR-043 read-only stance for MCP) |
| Templar | Yes (S2S) | `/integrations/templar/*` | — | **Not for MCP** (API key, not user PAT) |

---

## 3. Proposed MCP tools and profiles

| MCP write tool | `operationType` | Primary profile | Notes |
|----------------|-----------------|-----------------|-------|
| `create_knowledge_relation` | `content.relationship.create` | `GovernanceAgent`, `KnowledgeEditor` | Maps to relationship POST |
| `remove_knowledge_relation` | `content.relationship.remove` | Same | DELETE by relationshipId on source |
| `update_page_governance` | `content.governance.update` | `GovernanceAgent`, `KnowledgeEditor` | Partial body; If-Match revision at prepare |
| `link_jira_issue_to_page` | `jira.page.link` | `DeveloperAgent` | Implemented 4b.2 — `pageId`, `connectorId`, `issueKeyOrId` |
| `unlink_jira_issue_from_page` | `jira.page.unlink` | `DeveloperAgent` | Implemented 4b.2 — `pageId`, `linkId` |
| `create_jira_issue` | `jira.page.issue.create` | `DeveloperAgent` | Implemented 4b.2 — existing create DTO fields |

**Profile sizing (order of magnitude):** GovernanceAgent +3 relationship +1 governance writes; DeveloperAgent +3 Jira writes. Reuse existing `prepare_agent_operation` quartet on profiles that already have wiki/task writes or add core ops only to agents that need writes.

Optional **4b.1 reads:** `get_jira_issue` (connector + key), `get_pages_for_jira_issue` — wrap existing GETs; no approval.

---

## 4. Agent operation types (new constants)

Add to `AgentOperationTypes`:

- `content.relationship.create`
- `content.relationship.remove`
- `content.governance.update`
- `jira.page.link`
- `jira.page.unlink`
- `jira.page.issue.create`

Handlers live in **`Raavi.Wiki`** (relationship, governance) and **`Raavi.Integrations`** (Jira links) — register in respective modules; **no** cross-module references (Integrations handler may use abstractions `IPageTextReader`, `IPermissionEvaluator` already used by `PageIssueLinkService`).

---

## 5. Permission and approval matrix

| Operation | Prepare gate | Commit revalidation | Failure shape |
|-----------|--------------|---------------------|---------------|
| relationship.create | `CreateAsync` preview path (load both pages) | Full `CreateAsync` | 404 content, 403 forbidden, 409 duplicate |
| relationship.remove | `ListAsync` + resolve edge | `RemoveAsync` | 404/403; integration edges blocked |
| governance.update | Load page + gov DTO diff | `UpdateGovernanceAsync` | 403; validation codes from domain |
| jira.page.link | `RequirePageAsync` View+Edit check + `GetIssue` dry | `LinkExistingAsync` | `jira_link.*`, upstream errors |
| jira.page.unlink | Load link + edit on page | `UnlinkAsync` | Same |
| jira.page.issue.create | Validate connector + fields; optional **no** upstream create at preview | `CreateIssueAsync` | Upstream failure → `Failed` status |

**Approval:** Session-only approve (unchanged). PAT may prepare/commit, not approve.

**Risk:** Jira create at commit calls external Jira — preview must **not** create issues; show project, type, summary, quote snippet only.

---

## 6. Preview design

| Op | Preview JSON (representative) |
|----|-------------------------------|
| relationship.create | `{ sourceContentId, sourceTitle, targetContentId, targetTitle, relationshipType, spaceKeys }` |
| relationship.remove | `{ sourceContentId, relationshipId, relationshipType, targetTitle }` |
| governance.update | `{ pageId, title, changes: { owner?, reviewAt?, classification?, lifecycleStatus?, markReviewed? } }` |
| jira.page.link | `{ pageId, pageTitle, connectorName, issueKey, issueSummary, quote? }` |
| jira.page.unlink | `{ pageId, linkId, issueKey, issueSummary }` |
| jira.page.issue.create | `{ pageId, connectorId, projectKey, issueTypeId, summary, appendSourceTemplate }` |

Normalize arguments in handlers (Zod mirrors in `mcp/src/governance/agent-write-tools.ts`, `mcp/src/integrations/agent-write-tools.ts`).

---

## 7. Test matrix

| Layer | Tests |
|-------|-------|
| Handler unit/integration | `Agents/*Relationship*`, `*Governance*`, `*JiraLink*` — mirror `CalendarAgentOperationCalendarIdGrantTests` patterns: viewer blocked, cross-tenant 404, revoke edit between prepare/commit, duplicate link |
| Existing regression | `KnowledgeRelationshipTests`, `PageIssueLinkTests` unchanged |
| MCP | Zod + profile includes write tools; mock HTTP prepare/commit |
| Frontend | `AgentApprovalsView` previews + i18n fa/en |
| **Not in 4b** | Live Jira instance (still fake/client tests); Templar |

---

## 8. Implementation order

1. **Contracts + handlers (Wiki):** `content.relationship.*`, `content.governance.update` + Approval UI previews.  
2. **Contracts + handlers (Integrations):** Jira link/create handlers delegating to `PageIssueLinkService`.  
3. **MCP write tools** + profile wiring (`GovernanceAgent`, `DeveloperAgent`).  
4. **Docs:** `TOOL_CATALOG.md`, `IMPLEMENTATION_STATUS.md`, Phase 4b report.  
5. **Optional 4b.1:** Extra read tools (`get_jira_issue`, pages-for-issue).  
6. **4b.2 / 4c (later):** Task Jira links; composite workflows (below).

---

## 9. Composite workflows (design only — not implemented in 4b)

| Workflow | Building blocks |
|----------|-----------------|
| Analyze project context | `get_space_info`, `get_page_tree`, `search_tasks`, `get_calendar_events` |
| Review knowledge quality | `get_knowledge_maintenance`, `get_content_review_due`, `get_page_governance` |
| Missing knowledge links | `get_related_pages`, `get_knowledge_maintenance` (near duplicates), agent `create_knowledge_relation` after approval |
| Project status report | `search_tasks`, `get_task_workload`, `get_page_jira_links`, `get_page_summary` (compose in client prompt) |
| Doc vs Jira coverage | `get_page_jira_links`, `search_jira_issues`, compare keys in agent session |

Phase **5** may add explicit composite MCP tools; 4b stays **atomic** operations only.

---

## 10. Explicitly deferred or unsupported

- Live MCP E2E harness (pre-production #1).  
- Manual **ExternalIssue** knowledge edges via agent.  
- Jira issue **field update** / workflow transitions from Raavi.  
- Issue **changelog/history** MCP tool.  
- GitHub/GitLab MCP writes.  
- Templar / inbound integration keys on MCP.  
- Task-level Jira agent ops (unless scheduled as 4b.2).  
- `get_templar_analytics` (stub provider).  
- Delegated approvers, OAuth MCP (roadmap).

---

## Roadmap linkage

| Phase | Scope | Status after this doc |
|-------|--------|------------------------|
| 4a | Governance + integration reads | **Done** |
| **4b** | This plan | **Planned** |
| 4c / 5 | Task Jira ops, composites | Planned |

Do **not** mark 4b complete until handlers, MCP tools, UI previews, and `Raavi.Tests.Agents` coverage land.