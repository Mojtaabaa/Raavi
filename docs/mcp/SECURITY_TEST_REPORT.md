# Security test report (Phase 1.1)

**Scope:** MCP gateway behaviour + delegation to Raavi API. **No** write tools. Tests: mock Raavi HTTP + `mcp/scripts/phase1-verify.mjs` + `npm test` integration (2026-11-28).

## Threat model (Phase 1)

- Attacker has MCP client access (STDIO or HTTP).
- Attacker may supply malicious tool arguments or resource URIs.
- Attacker must **not** obtain cross-tenant data, escalate beyond PAT user, or extract secrets from logs.

## Executed scenarios (mock / local)

| ID | Scenario | Expected | Result |
|----|-----------|----------|--------|
| S1 | Invalid PAT | Tool error, no data | **Pass** |
| S2 | Expired PAT (mock) | 401 | **Pass** |
| S3 | Revoked PAT (mock) | 401 | **Pass** |
| S4 | Private page UUID | 404 | **Pass** |
| S5 | Cross-tenant page UUID | 404 | **Pass** |
| S6 | Private space resource read | Rejected | **Pass** |
| S7 | Malformed resource URI | Rejected | **Pass** |
| S8 | PAT in stderr | Absent | **Pass** |
| S9 | HTTP POST /mcp without Bearer (no env PAT) | 401 | **Pass** |
| S10 | Disabled profile (0 tools) | Empty `tools/list` | **Pass** |
| S11 | Profile tool bypass | Tool not found | **Pass** |
| S12 | Tenant id in URI/query | Ignored for authz | **Pass** (design — `baseUrl` + PAT only) |

## Not executed (requires live multi-tenant)

| ID | Scenario | Status |
|----|-----------|--------|
| L1 | Real tenant PAT + nine tools | **Not Tested** — set `RAAVI_VERIFY_*` |
| L2 | Two tenant hosts, isolation | **Not Tested** |
| L3 | Revoked PAT in SQL | **Not Tested** (mock only in automation) |

## Prompts

Prompt Hub is **not** exposed. Clients must not treat `prompts/list` as available.

## Recommendations (unchanged for Phase 2 planning)

1. MCP host rate limit (config + reverse proxy).
2. OAuth for untrusted remote networks.
3. Optional CI job with guarded `RAAVI_VERIFY_*` secrets for live regression.