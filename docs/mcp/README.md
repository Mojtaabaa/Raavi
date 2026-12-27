# Raavi MCP — Agent Integration Gateway

This folder documents the **Model Context Protocol (MCP)** gateway for Raavi: a standard interface for external AI clients and custom agents without duplicating wiki, task, or permission logic.

## Documents

| File | Purpose |
|------|---------|
| [CURRENT_STATE_ASSESSMENT.md](CURRENT_STATE_ASSESSMENT.md) | Phase 0 repository mapping (reuse vs gaps) |
| [TARGET_ARCHITECTURE.md](TARGET_ARCHITECTURE.md) | Shared core, hosts, adapters |
| [SECURITY_MODEL.md](SECURITY_MODEL.md) | Auth, ACL, injection, secrets |
| [APPROVAL_POLICY.md](APPROVAL_POLICY.md) | Requester vs approver vs executor (current + future) |
| [TOOL_CATALOG.md](TOOL_CATALOG.md) | Tools by phase and API mapping |
| [RESOURCE_CATALOG.md](RESOURCE_CATALOG.md) | MCP resources and templates |
| [PROMPT_CATALOG.md](PROMPT_CATALOG.md) | Prompt Hub integration |
| [APPROVAL_MODEL.md](APPROVAL_MODEL.md) | Prepare / Approve / Commit (Phase 2+) |
| [DEPLOYMENT_GUIDE.md](DEPLOYMENT_GUIDE.md) | STDIO, HTTP, reverse proxy, PAT |
| [../deployment/MCP_INSTALL_UPGRADE_fa.md](../deployment/MCP_INSTALL_UPGRADE_fa.md) | **نصب/ارتقای سرور (فارسی)** — NSSM، IIS، smoke |
| [IMPLEMENTATION_ROADMAP.md](IMPLEMENTATION_ROADMAP.md) | Phases 0–8 (+ backlog) |
| [TEST_STRATEGY.md](TEST_STRATEGY.md) | Unit, integration, security tests |
| [RISKS_AND_DECISIONS.md](RISKS_AND_DECISIONS.md) | OAuth gap, scope creep, limits |

## Code

Implementation lives in repository root [`mcp/`](../../mcp/) (Node ≥ 22.18).

Architecture decision: [ADR-060](../architecture/adr/ADR-060-mcp-agent-gateway.md).

## Phase status (2026-11-29)

Shipped with Raavi **0.30.11.12** release package (`mcp/` folder + `docs/mcp/` in zip).

- **Phase 0:** Complete (this documentation set).
- **Phase 1:** Complete — [PHASE_1_REPORT.md](PHASE_1_REPORT.md).
- **Phase 3:** Complete — [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md) (`calendarId` Create grant closed; live MCP E2E still open).
- **Phase 4:** Complete (4a–4c) — governance, Jira page/task agent writes.
- **Phase 5:** Composite + knowledge quality — [PHASE_5_IMPLEMENTATION_REPORT.md](PHASE_5_IMPLEMENTATION_REPORT.md).
- **Phase 6:** Admin tools + UI — [PHASE_6_IMPLEMENTATION_REPORT.md](PHASE_6_IMPLEMENTATION_REPORT.md).
- **Phase 6.5:** Operator runbook — [PHASE_6_5_CLOSURE.md](PHASE_6_5_CLOSURE.md).
- **Phase 7a–7c:** Prompt Hub, EKOS reads, inbox/captures/recent pages — [TOOL_CATALOG.md](TOOL_CATALOG.md).
- **Phase 8:** `set_page_custom_fields`, `add_page_comment`, `append_to_page` (ADR-061 + `RaaviDocument.AppendPlainText`).
- **Phase 1 verification (2026-11-28):** [PHASE_1_VERIFICATION_REPORT.md](PHASE_1_VERIFICATION_REPORT.md), [SECURITY_TEST_REPORT.md](SECURITY_TEST_REPORT.md), [CLIENT_COMPATIBILITY_MATRIX.md](CLIENT_COMPATIBILITY_MATRIX.md), [DEPLOYMENT_VERIFICATION.md](DEPLOYMENT_VERIFICATION.md). Harness: `mcp/scripts/phase1-verify.mjs`.
- **Agent write E2E (pre-production):** [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md) — `npm run e2e:agent-writes`; [LIVE_E2E_ENVIRONMENT_READINESS.md](LIVE_E2E_ENVIRONMENT_READINESS.md); initial live run **blocked** — [LIVE_E2E_INITIAL_VERIFICATION_REPORT.md](LIVE_E2E_INITIAL_VERIFICATION_REPORT.md).