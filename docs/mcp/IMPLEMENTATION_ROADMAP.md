# Implementation roadmap

Aligned with the implementation prompt; status as of 2026-11-28.

| Phase | Scope | Status |
|-------|-------|--------|
| **0** | Assessment + docs + ADR-060 | **Done** |
| **1** | Core, STDIO+HTTP, knowledge read tools, resources, PAT, tests | **Done** (2026-11-28) |
| **2** | `Raavi.Agents` (ADR-061), Approval Center UI, MCP write tools, wiki page ops | **Done** (2026-11-28) |
| **3** | Task + calendar tools | **Done** (2026-11-28) — [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md); pre-production checklist for live E2E + `calendarId` grant |
| **4** | Governance + issue connectors | **4a** reads; **4b** page Jira; **4c** task Jira ([PHASE_4C_IMPLEMENTATION_REPORT.md](PHASE_4C_IMPLEMENTATION_REPORT.md)); live MCP E2E pre-production |
| **5** | Composite workflows | **5a–5b done** — [PHASE_5_IMPLEMENTATION_REPORT.md](PHASE_5_IMPLEMENTATION_REPORT.md) (read + knowledge quality) |
| **6** | MCP admin UI, analytics | **Done** (2026-11-29) — [PHASE_6_IMPLEMENTATION_REPORT.md](PHASE_6_IMPLEMENTATION_REPORT.md) |
| **6.5** | Operator runbook, pre-production checklist | **Done** (2026-12-06) — [PHASE_6_5_CLOSURE.md](PHASE_6_5_CLOSURE.md) |
| **7a** | Prompt Hub MCP tools | **Done** (2026-12-06) |
| **7b** | EKOS read tools | **Done** (2026-12-06) |
| **7c** | Captures, notifications, recent pages | **Done** (2026-12-06) |
| **8** | Wiki custom fields + comment + append agent ops | **Done** (2026-12-06) |
| **9** | Read composites (My Day, EKOS page, prompt render bundle) | **Done** (2026-12-07) — [PHASE_9_IMPLEMENTATION_REPORT.md](PHASE_9_IMPLEMENTATION_REPORT.md) |
| **10** | Publish + page restrictions agent ops | **Done** (2026-12-07) — [PHASE_10_IMPLEMENTATION_REPORT.md](PHASE_10_IMPLEMENTATION_REPORT.md) |
| **11** | MCP OAuth (remote HTTP) | **11a–11b done** — [PHASE_11A_IMPLEMENTATION_REPORT.md](PHASE_11A_IMPLEMENTATION_REPORT.md), [PHASE_11B_IMPLEMENTATION_REPORT.md](PHASE_11B_IMPLEMENTATION_REPORT.md); **11c–11f** in [PHASE_11_IMPLEMENTATION_PLAN.md](PHASE_11_IMPLEMENTATION_PLAN.md) |

## Backlog (not scheduled)

| Phase | Scope |
|-------|--------|
| — | Native MCP `prompts/list`; `get_inbox_states`; task checklist agent writes |

## Phase 1 exit criteria

- [x] `mcp/` builds and `npm test` passes
- [x] KnowledgeReader tools callable via STDIO (`dist/stdio.js`)
- [x] HTTP Streamable transport serves same tools (`POST /mcp`)
- [x] Security test plan documented ([TEST_STRATEGY.md](TEST_STRATEGY.md); live PAT tests optional)
- [x] No write tools registered