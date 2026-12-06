# Master Roadmap — Enterprise Knowledge Operating System (EKOS)

**Last updated:** 2026-12-05  
**Columns:** Knowledge · Work · Intelligence  
**Source of truth for execution order:** this file + `docs/IMPLEMENTATION_STATUS.md` + area roadmaps (`docs/product/IMPLEMENTATION_ROADMAP.md`, `docs/mcp/IMPLEMENTATION_ROADMAP.md`, `docs/task-management/*`).

**Status legend:** `Already Exists` · `Partially Implemented` · `In Progress` · `Not Started` · `Blocked` · `Deferred` · `Completed`

| ID | Feature | P | Status | Existing implementation | Gap / next step |
|----|---------|---|--------|-------------------------|-----------------|
| **P0.01** | Production readiness | P0 | In Progress | Phases 0–16 baseline, backup, export, health/status | Hardening checks, operator runbooks, fix reported UX (draft tree, MD import, workflow errors — **2026-11-30**) |
| **P0.02** | MCP & Agent E2E | P0 | Partially Implemented | Unit/fake tests, `mcp/` package, Approval Center UI, in-process harness, `run-agent-write-e2e.ps1` (2026-12-05) | Live PAT run + tenant runbook date; Jira real instance |
| **P0.03** | Enterprise foundation | P0 | Mostly complete | Notifications, Hangfire, feature flags, audit outbox, i18n, permissions | Unified user prefs consolidation; notification digests optional |
| **P1.01** | My Day / personal workspace | P1 | Mostly complete | Home widgets, server sync, AI briefing, quick nav links (2026-12-05) | Further personalization |
| **P1.02** | Unified Inbox | P1 | Mostly complete | `/inbox`, snooze/archive + UI prefs on server (2026-12-04) | Jira stream (deferred) |
| **P1.03** | Global command palette | P1 | Implemented (v1.1) | `CommandPalette.vue` | Quick-create page/task (last visited space); see `P1_03_*` report |
| **P1.04** | Quick capture | P1 | Completed | `QuickCaptureDialog` + space picker (incl. links), server `/me/captures`, save toast + `quick-capture.test.ts` (2026-12-05) | — |
| **P1.05** | Favorites & collections | P1 | Mostly complete | Collections v1 + member + group read-only share (2026-12-05) | Public share deferred |
| **P1.06** | UX polish | P1 | Mostly complete | Themes, ErrorHelp, breadcrumbs, RTL, `g` chords (h/i/f/c/q/s/t), home/inbox/whiteboard mobile (2026-12-05) | Minor shortcuts |
| **P2.01** | Knowledge lifecycle | P2 | Completed | Stewardship states + publish sync + page meta + governance quick actions (2026-12-05) | Retention/legal hold (PO) |
| **P2.02** | Template library | P2 | **Done** | Categories, revision history, grouped picker UI | — |
| **P2.03** | Custom fields / content types | P2 | **Done** (core) | Schema, values, required, wiki `/search?cf=`, space facet UI, workflow conditions (2026-12-06) | Smart-search index; content-type variants |
| **P2.04** | Smart databases | P2 | Already Exists | Phase 9c databases module | Formula/rollup advanced views deferred |
| **P2.05** | Live content blocks | P2 | Partially Implemented | Includes, Jira macros, task lists | Expanded embed catalog |
| **P2.06** | Knowledge inbox & web import | P2 | **Done** | Web Import V1, server queue, filters/search/sync UX on `/knowledge-queue` (2026-12-06) | — |
| **P2.07** | Knowledge quality dashboard | P2 | Completed | Tenant admin scan + space Analytics quality + daily trends + nightly Workers sweep (2026-12-05) | — |
| **P2.08** | Knowledge graph | P2 | Completed | Relationship edges, panels, neighborhood API + graph view (EKOS-14, 2026-12-05) | — |
| **P2.09** | Decision / ADR hub | P2 | Completed | Register + backfill heuristic (`POST /admin/knowledge-records/backfill`, 2026-12-05) | — |
| **P2.10** | Hybrid search | P2 | Completed | OpenSearch + RAG ACL, UI polish, `TitleQueryVariants` + embed normalize (2026-12-05) | — |
| **P3.01** | Task management stage C | P3 | Mostly complete | Kanban, timeline, analytics, server saved filters (2026-12-05) | Minor polish |
| **P3.02** | Calendar & meetings | P3 | Mostly complete | Phase 9b, recurrence, ICS, meeting tasks + minutes (`EKOS-4.1`, 2026-12-05) | External calendar OAuth + Jira live verify (ops) |
| **P3.03** | Collaboration | P3 | Mostly complete | Comments, mentions, notifications | Polls/surveys deferred |
| **P3.04** | Workflow automation | P3 | **Done** (designer UX) | Engine 10a; canvas preview, action catalog, run/save diagnostics (2026-12-06) | Cron schedules; new action types (backlog) |
| **P3.05** | Page request forms | P3 | **Done (v1)** | Custom-field request form per space, `POST /page-requests`, draft page + values (2026-12-06) | Tie-in to approvals playbook |
| **P3.06–P3.07** | Playbooks / requests | P3 | Not Started / Partial | Approvals, checklists on tasks | — |
| **P4–P8** | Platform & governance | P4–P8 | Mixed | See `IMPLEMENTATION_ROADMAP.md` phases 7–16 | Track when P1–P2 daily use is solid |

## Execution queue (after 2026-11-30)

1. **P1.01** — extend home into My Day (widgets, deep links, feature-aware).
2. **P1.02** — snooze/archive + dedup on `/inbox` (backend only if needed).
3. **P0.02** — when tenant PAT available: run `docs/mcp/AGENT_WRITE_E2E.md` checklist.
4. **P2.06** — knowledge inbox queue atop Web Import V1.

## Dependencies (hard)

- **P1.02** depends on stable notification + approval APIs (exist).
- **P2.05** embeds depend on permission evaluator on each resolve (pattern exists).
- **P6.x** AI features depend on tenant AI config + `IViewableContentFilter` (mandatory).
- **P7.x** agents depend on **ADR-060/061** — no direct SQL from MCP.

## Security cross-cutting (all features)

Tenant isolation, `IPermissionEvaluator`, RLS migrations, no PAT approve, SSRF on imports, RAG filtered at query time — non-negotiable per `CLAUDE.md`.

## Reports

| Report | Path |
|--------|------|
| My Day P1.01 | `docs/product/P1_01_MY_DAY_REPORT.md` |
| Web Import V1 | `docs/web-import/WEB_IMPORT_V1_IMPLEMENTATION_REPORT.md` |
| MCP phase 6 | `docs/mcp/PHASE_6_IMPLEMENTATION_REPORT.md` |