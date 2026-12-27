# Phase 3 — Closure (2026-11-28)

Phase 3 delivered task and calendar capabilities for MCP through **ADR-061** agent operations (reads: 3a; task writes: 3b + 3b.1 hardening; calendar writes: 3c + 3c.1 hardening).

## Deliverables

| Sub-phase | Scope | Report |
|-----------|--------|--------|
| 3a | Task + calendar **read** tools, ProjectManager profile foundation | [PHASE_3_IMPLEMENTATION_REPORT.md](PHASE_3_IMPLEMENTATION_REPORT.md) |
| 3b | Six `task.*` agent operations + MCP writes + Approval Center | [PHASE_3B_IMPLEMENTATION_REPORT.md](PHASE_3B_IMPLEMENTATION_REPORT.md) |
| 3b.1 | Task security & business-rule hardening | [PHASE_3B1_HARDENING_REPORT.md](PHASE_3B1_HARDENING_REPORT.md) |
| 3c | Three `calendar.event.*` operations + MCP + Approval Center | [PHASE_3C_IMPLEMENTATION_REPORT.md](PHASE_3C_IMPLEMENTATION_REPORT.md) |
| 3c.1 | Calendar hardening | [PHASE_3C1_HARDENING_REPORT.md](PHASE_3C1_HARDENING_REPORT.md) |

## Verification at close

| Suite | Result |
|-------|--------|
| `Raavi.Tests.Agents` | **57/57** (LocalDB API; includes `CalendarAgentOperationCalendarIdGrantTests`) |
| `mcp npm test` | **23/23** (mock HTTP) |
| `CalendarTests` / `TaskTests` | unchanged (direct REST) |

## Phase 3 acceptance status

**Accepted for development and on-prem pilots.** Production agent rollout must complete the pre-production checklist below.

---

## Pre-production requirements (mandatory before production MCP agent rollout)

| # | Requirement | Status |
|---|-------------|--------|
| 1 | **Live MCP E2E**: PAT → prepare → Approval Center approve → commit for **task** + **calendar** (+ wiki label optional) | Harness: [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md), `npm run e2e:agent-writes` — **run on pilot tenant still required** |
| 2 | **`calendarId` create path**: **Create grant** at preview via `CalendarService.EnsureCanCreateOnCalendarAsync` (same gate as `CreateOnCalendarAsync`) | **Done** (2026-11-28) |
| 3 | Documented operator runbook for approval expiry, failed commits, and rollback expectations | Partial ([APPROVAL_POLICY.md](APPROVAL_POLICY.md)) |
| 4 | Tenant backup / restore drill unaffected by `agent.Operations` schema | Covered by ADR-061 migrations |

Items 1–2 are **blocking for production**; items 3–4 are operational hygiene.

Details and E2E notes: [TEST_STRATEGY.md](TEST_STRATEGY.md) § Pre-production requirements.

---

## Handoff to Phase 4

Phase **4** (governance + issue connectors via MCP) starts from [IMPLEMENTATION_ROADMAP.md](IMPLEMENTATION_ROADMAP.md). No further Phase 3 feature work unless pre-production gaps are scheduled as maintenance tasks.