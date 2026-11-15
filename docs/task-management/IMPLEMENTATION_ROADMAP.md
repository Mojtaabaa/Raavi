# Implementation Roadmap — Task Management

Based on repository findings (not generic SaaS templates). **Stage A complete → wait for PO approval before B.**

Relative complexity: **S** small · **M** medium · **L** large · **XL** extra large

## Stage A — Assessment ✅

Docs under `docs/task-management/`. No code.

## Stage B — Core foundation (L)

| Work | Complexity | Notes |
|------|------------|-------|
| Additive schema + assignees/roles + backfill | L | |
| Checklist + parent/child + cycle checks | M | |
| Detail API/UI expansion | M | Extend TasksView / drawer |
| Watchers + outbox `task.*` + activity | M | |
| Comments/attachments MVP | M | |
| Estimates + time entries MVP | M | |
| Archive vs hard delete | S | |
| Tests isolation/assignee/roles | M | |

**Exit:** Native tasks usable beyond Open/Done fields; multi-assignee; no Kanban required yet.

## Stage C — Workflow and views (XL)

| Work | Complexity | Status |
|------|------------|--------|
| **C0** Architecture assessment & design | M | Done — `stage-c/C0_*.md` |
| **C1** Configurable workflow foundation | L | [C1_WORKFLOW_FOUNDATION_REPORT.md](C1_WORKFLOW_FOUNDATION_REPORT.md) |
| **C2** Workflow designer & transition rules | L | [C2_WORKFLOW_DESIGNER_REPORT.md](C2_WORKFLOW_DESIGNER_REPORT.md) |
| **C3** Kanban (server transition only) | L | [C3_KANBAN_REPORT.md](C3_KANBAN_REPORT.md) |
| **C4** Calendar task overlays | M | [C4_CALENDAR_OVERLAY_REPORT.md](C4_CALENDAR_OVERLAY_REPORT.md) |
| **C5** Timeline / Gantt-lite + FS deps | L | [C5_TIMELINE_REPORT.md](C5_TIMELINE_REPORT.md) |
| **C6** Workload + estimate allocation | L | [C6_WORKLOAD_REPORT.md](C6_WORKLOAD_REPORT.md) |
| **C7** Integration, testing, stabilization | M–L | [C7_STABILIZATION_REPORT.md](C7_STABILIZATION_REPORT.md) — **Stage C exit** |

Detail, order, and acceptance: [`stage-c/C0_IMPLEMENTATION_ROADMAP.md`](stage-c/C0_IMPLEMENTATION_ROADMAP.md).

**Exit:** Five view families wired to one query spine + Transition Service; Open\|Done Lifecycle preserved.

## Stage D — Knowledge and integrations (L)

| Work | Complexity |
|------|------------|
| Page panel + editor create-task | M |
| Task↔content multi-links / KR ADR | M–L |
| Meeting action capture (manual) | M |
| Task↔Jira external links | L |
| Unified native+external list filters | M |

## Stage E — Advanced (L)

| Slice | Scope |
|-------|--------|
| **E1** | Due-date reminders (done — [E1_TASK_REMINDERS_REPORT.md](E1_TASK_REMINDERS_REPORT.md)) |
| **E2** | Recurrence + bounded materialization (done — [E2_TASK_RECURRENCE_REPORT.md](E2_TASK_RECURRENCE_REPORT.md)) |
| **E3** | Space task templates (done — [E3_TASK_TEMPLATES_REPORT.md](E3_TASK_TEMPLATES_REPORT.md)) |
| **E4** | Automation (`task.*`), bulk ops, SLA (done — [E4_TASK_AUTOMATION_REPORT.md](E4_TASK_AUTOMATION_REPORT.md)) |
| — | Dependencies largely covered in C5 (`TaskDependency`) |

Dependencies, recurrence, reminders, templates, automation (`task.*` triggers), bulk ops, SLA extension points only.

## Stage F — AI (L) ✅

Draft/extract/recommend/risk/assistant with confirm-to-apply; SQL task context with ACL. [F_TASK_AI_REPORT.md](F_TASK_AI_REPORT.md)

## Stage G — Analytics and harden (M–L) ✅

Space task overview dashboard, JSON analytics export, CSV columns, worker DI regression fix. [G_TASK_ANALYTICS_REPORT.md](G_TASK_ANALYTICS_REPORT.md)

## Suggested first vertical after approval

**B0 (S):** ADR for enterprise tasks extending ADR-026 (assignees, archive, outbox).  
**B1:** Schema compatibility (M0/M1) — done.  
**B2:** Multiple assignees hardening (history, one Responsible, FE roles) — done; see `B2_MULTIPLE_ASSIGNEES_REPORT.md`.  
**B3:** Subtasks + checklists — done; see `B3_SUBTASKS_CHECKLISTS_REPORT.md`.  
**B4:** Comments / attachments / watchers — complete (`B4_TASK_COLLABORATION_REPORT.md`).  
**B5:** Estimation + time tracking — complete (`B5_ESTIMATION_TIME_TRACKING_REPORT.md`).  
**B6:** Testing and stabilization — complete (`B6_STABILIZATION_REPORT.md`).  
**Stage B** approved by PO. **Stage C** complete (C0–C7). **Stage D** complete — D1–D5 ([D1](D1_PAGE_TASK_LINKS_REPORT.md)–[D5](D5_UNIFIED_INBOX_REPORT.md) reports). **Stage E** complete — E1–E4. **Stage F** — [F_TASK_AI_REPORT.md](F_TASK_AI_REPORT.md). **Stage G** — [G_TASK_ANALYTICS_REPORT.md](G_TASK_ANALYTICS_REPORT.md). **Task-management roadmap complete.**

## Deviation rule

Any reordering must update this file and FINAL_ASSESSMENT changelog.
