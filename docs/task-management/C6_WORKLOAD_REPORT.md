# C6 — Workload & estimate allocation (complete)

**Date:** 2026-11-14

## Delivered

| Layer | Item |
|---|---|
| **DB** | `content.TaskEstimateAllocations` (unique per task/user, cascade on task delete, tenant RLS) |
| **Config** | `Raavi:Tasks:Workload` in `sandbox/config` + `sandbox-defaults/config` (`DailyCapacityMinutes`, `WorkingDays`, `Holidays`, `MaxWindowDays`) |
| **API** | `GET /spaces/{key}/workload`, `GET/PUT /tasks/{id}/allocations` |
| **Rules** | Sum allocations ≤ original estimate; observers excluded; unassign removes allocation rows; lowering estimate below sum rejected |
| **FE** | Space tasks **Workload** view (`?view=workload`); `TaskAllocationEditor` in task drawer |
| **Tests** | `TaskTests.Workload_allocations_enforce_sum_and_unassign_clears_rows` |

## Workload model

- **Allocated:** user's share spread evenly across working days in the task's start–due span (undated tasks do not contribute).
- **Actual:** summed `TaskTimeEntries` by `WorkDate`.
- **Capacity:** configured working days × daily minutes (holidays = zero capacity).

Overload when allocated minutes in a bucket exceed capacity (theme `var(--raavi-danger)` in UI).

## Deferred (C7 / later)

- Allocation change history table
- Personal calendars per user
- Cross-space workload rollup