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

## Phase 1 exit criteria

- [x] `mcp/` builds and `npm test` passes
- [x] KnowledgeReader tools callable via STDIO (`dist/stdio.js`)
- [x] HTTP Streamable transport serves same tools (`POST /mcp`)
- [x] Security test plan documented ([TEST_STRATEGY.md](TEST_STRATEGY.md); live PAT tests optional)
- [x] No write tools registered