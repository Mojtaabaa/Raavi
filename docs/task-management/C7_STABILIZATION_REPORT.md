# C7 — Integration, testing, stabilization (Stage C exit)

**Date:** 2026-11-14  
**Scope:** No new business views; harden C1–C6 spine.

## Delivered

| Area | Change |
|---|---|
| **List spine** | Opt-in cursor: `?limit=&after=` returns `{ items, nextCursor, limit }`; default response remains a plain array for backward compatibility |
| **Activity** | `task.status.changed` outbox on workflow transitions (lifecycle still emits `task.completed` / `task.reopened`) |
| **Perf** | Filtered index `IX_Tasks_TenantId_SpaceId_StartDate_DueDate` (non-archived) for timeline/workload date scans |
| **Tests** | `TaskTests.List_cursor_pages_and_transition_reflects_across_views` (+ existing C1–C6 facts → **20** `TaskTests`) |
| **Docs** | `WIKI_API.md`, Persian user guide (views + workload), this report |

## Stage C exit criteria (roadmap)

| # | Criterion | Status |
|---|-----------|--------|
| 1 | Configurable statuses / version pin | ✅ C1–C2 |
| 2 | Kanban uses server transitions | ✅ C3 |
| 3 | Calendar task overlays | ✅ C4 |
| 4 | Timeline + FS deps (lite) | ✅ C5 |
| 5 | Workload via allocations | ✅ C6 |
| 6 | Open \| Done clients via Lifecycle | ✅ dual-read |
| 7 | Security / RLS / tests at B6 bar+ | ✅ C7 regression |

## Known gaps (documented, not C7 scope)

- In-app notifications for tasks without linked `ContentId` (ADR-056) — unchanged from B6.
- Kanban per-column `nextCursor` “load more” API — cursor id present; dedicated column fetch deferred.
- `task.*` workflow automation triggers — Stage E default.
- Orphan consistency job (allocation ∉ assignees, StatusId pin mismatch) — manual SQL / future worker.

## Regression

| Suite | Result (C7) |
|---|---|
| `TaskTests` | 20 passed |
| `dotnet build Raavi.slnx` | 0 warnings |
| `npm run build` | OK |

**Stage C complete** — PO gate for Stage D.