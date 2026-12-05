# Implementation Backlog (Stage A)

Complexity: S / M / L / XL. Priority: P0–P2.

---

### EKOS-1.1 Page ownership  
**Objective:** Explicit knowledge ownership.  
**Story:** As a steward, I see and set the owner of a page.  
**Requirements:** `OwnerUserId` on Content (or meta table); API get/set; Edit or Manage required; default backfill CreatedBy; show on page header.  
**Accept:** Owner visible; unauthorized cannot change; isolation tests.  
**BE/FE/DB/API:** Wiki PageService + migration; PageView; WIKI_API.  
**Perms / tenant:** WikiAuthorizer; RLS.  
**Tests:** API + isolation.  
**Deps:** none. **Risk:** med (backfill). **Complexity:** M. **Priority:** P0.  
**Status:** Done — `ContentGovernance.OwnerUserId`, governance panel + API (ADR-054).

### EKOS-1.2 ReviewAt + review queue  
**Objective:** Scheduled review.  
**Story:** As owner, I get pages due for review.  
**Requirements:** ReviewAt; My Work / home list; workflow/stale integration optional.  
**Accept:** Due list permission-safe.  
**Complexity:** M. **Priority:** P0. **Deps:** 1.1.  
**Status:** Done — `GET /content/review-due`, home widget, smart-search filter, maintenance scanners.

### EKOS-1.3 KnowledgeRelationships CRUD  
**Objective:** Manual graph edges.  
**Story:** As editor, I relate page A to page B as References.  
**Requirements:** Table + controlled types; panel UI; View both ends to list.  
**Accept:** Cross-tenant impossible; no ghost nodes.  
**Complexity:** L. **Priority:** P0.  
**Status:** Done — `KnowledgeRelationships`, panel, graph neighborhood (P2.08).

### EKOS-1.4 Project existing links into edges  
**Objective:** Avoid dual mental models.  
**Story:** Jira links and labels appear as relationships.  
**Requirements:** Read model or sync job; provenance Integration/System.  
**Complexity:** M. **Priority:** P1. **Deps:** 1.3.  
**Status:** Done (2026-12-05) — Jira via `IKnowledgeRelationshipProjection` (Integration); labels → `TaggedWith`/`Label` (System) on assign/remove + `POST /admin/label-relationships/backfill`.

### EKOS-1.5 Saved searches  
**Objective:** Reusable discovery.  
**Story:** As user, I save a tag+space query.  
**Requirements:** User-owned rows; run reapplies ACL.  
**Complexity:** S. **Priority:** P1.  
**Status:** Done (2026-12-05) — `content.SavedSearches`, `GET/PUT/DELETE /me/saved-searches`, Smart Search UI.

### EKOS-1.6 Search UI filter bar  
**Objective:** Unified discovery.  
**Story:** Combine text + tags + space (extend SmartSearch).  
**Complexity:** M. **Priority:** P0. **Deps:** Labels search exists.  
**Status:** Done (2026-12-05) — Smart Search advanced filters, label-only search, saved searches, active filter chips.

### EKOS-2.1 Editor AI actions  
**Objective:** Writing help with control.  
**Story:** Summarize selection; apply only on confirm.  
**Requirements:** AiService; no auto-publish.  
**Complexity:** L. **Priority:** P1. **Deps:** AI enabled. **Risk:** provider.  
**Status:** Done — six actions on page edit selection bar + `EditorAiDialog` (consent → preview → apply draft only); APIs `POST /ai/pages/{id}/editor/*`; see `P2_EDITOR_AI_REPORT.md` + `IMPLEMENTATION_STATUS` Phase 11.

### EKOS-2.2 Stale/duplicate scanner  
**Objective:** Maintenance suggestions.  
**Story:** Admin sees near-duplicate candidates.  
**Requirements:** Job; suggestions only.  
**Complexity:** L. **Priority:** P1.  
**Status:** Done on-demand (EKOS-8, `P2_MAINTENANCE_SCANNERS_REPORT.md`); Hangfire job still optional later.

### EKOS-3.1 Decision record type  
**Objective:** ADR/decision knowledge.  
**Story:** Create decision with context/alternatives/outcome.  
**Requirements:** Entity or content type; template; relate to pages/Jira.  
**Complexity:** L. **Priority:** P1. **Deps:** 1.3 preferred.  
**Status:** Done (P2.09, 2026-12-05) — system templates, `RecordKind`, `/decisions` + `/incidents`, relationships/Jira via existing panels; see `P2_DECISION_RECORD_REPORT.md`, `KnowledgeRecordRegisterTests`, `frontend/tests/knowledge-records.test.ts`.

### EKOS-3.2 Incident knowledge  
**Objective:** Postmortem knowledge layer (not IM tool).  
**Complexity:** L. **Priority:** P2.  
**Status:** Done (with P2.09) — `incident-record` template + `/incidents` register (same pattern as decisions).

### EKOS-3.3 System catalog  
**Objective:** Service/API inventory.  
**Complexity:** L. **Priority:** P2.  
**Status:** Done (2026-12-05) — `system-catalog` template, `RecordKind=System`, `/systems` hub, backfill headings; see `P2_SYSTEM_CATALOG_REPORT.md`.

### EKOS-3.4 Graph visualization  
**Objective:** Navigate neighborhood.  
**Complexity:** L. **Priority:** P2. **Deps:** 1.3.  
**Status:** Done (P2.08 / EKOS-14, 2026-12-05).

### EKOS-3.5 Knowledge analytics  
**Objective:** Coverage/freshness/ownership metrics.  
**Complexity:** M. **Priority:** P1. **Deps:** 1.1–1.2.  
**Status:** Done (P2.07, 2026-12-05) — space analytics quality + daily trends + maintenance scanners + home review-due widget.

### EKOS-4.1 Meeting → knowledge  
**Objective:** Minutes/decisions from calendar.  
**Complexity:** M. **Priority:** P2. **Deps:** Calendar + 3.1.  
**Status:** Done (2026-12-05) — `meeting-minutes` template, calendar panel + auto link-page; see `P2_MEETING_KNOWLEDGE_REPORT.md`.

### EKOS-4.2 Jira real-host verification  
**Objective:** Production confidence.  
**Blocked:** external (needs customer Jira + PAT). **Priority:** P0 ops.  
**Runbook:** `docs/development/JIRA_LIVE_VERIFICATION.md` + `deployment/scripts/Verify-JiraConnector.ps1` (projects, issue types, createmeta).

### EKOS-5.x Connectors / agents / OpenSearch / S3  
Per ROADMAP Phase 5; each split when unblocked.

---

## PO approvals required before Stage B

1. Page meta: columns on `Content` vs side table  
2. Decision/Incident as ContentTypes vs separate tables  
3. Classification enum values for first tenants  
4. Whether P1 includes Saved Searches or only filter bar  
5. Legal hold/retention in scope of year-1 or later