# Phase 1.1 stabilization report

**Date:** 2026-11-28  
**Scope:** Fix Phase 1 verification gaps only — **no Phase 2**, no write tools, no OAuth, no new backend APIs.

## Verification modes (this run)

| Mode | Status |
|------|--------|
| Mock-tested (in-memory mock Raavi + STDIO) | **Pass** — `mcp/scripts/phase1-verify.mjs`, `mcp/verification-results.json` |
| Locally integration-tested (mock + HTTP host on `127.0.0.1`) | **Pass** — health poll + Streamable HTTP, 9 tools |
| Live tenant-tested | **Not tested** — `RAAVI_VERIFY_BASE_URL` / `RAAVI_VERIFY_PAT` not set |
| Backend regression | **Pass** — `dotnet build Raavi.slnx` |

## Changes made

### 1. Resource templates

- `raavi://spaces/{spaceKey}` and `raavi://pages/{pageId}/text` registered via SDK `ResourceTemplate` (not literal URIs).
- `resources/list` returns **0** static resources; `resources/templates/list` returns **2** templates.
- URI parameters validated (`Space` key rules, UUID page id) before REST calls.
- 404/403/auth failures surfaced as generic **Resource not found** on read (no existence leak).

### 2. Empty tool profiles

- `createMcpServer` advertises `capabilities.tools` at construct time so `tools/list` returns `[]` for `ProjectManager` (no JSON-RPC method-not-found).
- Unregistered tools still rejected at `tools/call`.

### 3. Prompts

- Prompt Hub **not** implemented; **no** `prompts` capability advertised.
- `prompts/list` → method not found (expected until Prompt Hub integration maps Raavi Prompt Library to MCP prompts).

### 4. Verification harness

- Health polling with bounded startup/shutdown; dynamic HTTP port; child cleanup on failure.
- Distinguishes mock vs live in `verificationModes`.
- HTTP auth check: host started with **no** env PAT → `POST /mcp` without Bearer → **401**.

### 5. HTTP host

- `assertConfigReady(..., { requirePat: false })` for HTTP only — STDIO still requires `RAAVI_PAT`. Remote deployments should omit server-side PAT and require Bearer per request.

### 6. Tests added

- `uri-validation.test.ts`, expanded `profiles.test.ts`, `mcp-protocol.integration.test.ts` (resources, profiles, PAT, prompts).

## Test results (executed)

| Command | Result |
|---------|--------|
| `cd mcp && npm run build && npm test` | **15/15 pass** |
| `node mcp/scripts/phase1-verify.mjs` | **0 failed** |
| `cd backend && dotnet build Raavi.slnx` | **Pass** |

## Live tenant

**Not tested** in CI or this workspace run. Operator: set `RAAVI_VERIFY_BASE_URL` and `RAAVI_VERIFY_PAT` (never commit PAT), re-run `phase1-verify.mjs`; section `live_tenant` exercises nine tools + invalid PAT.

## Remaining limitations

- Only two resource templates implemented (per Phase 1 catalog subset); `tree` / bare `pages/{id}` JSON resources remain roadmap items.
- Prompt Hub deferred (ADR-052 / `docs/mcp/PROMPT_CATALOG.md`).
- HTTP host binds **127.0.0.1** — not production-remote until reverse proxy + TLS + Bearer-only PAT policy verified in your environment.
- No MCP-layer rate limiting (Raavi API quotas apply).
- Live multi-tenant matrix requires second tenant credentials — **not tested**.

## Blockers / decisions (Phase 2)

None for stabilization. **Do not start Phase 2** until explicit approval after review of this report.

## Definition of done

| Criterion | Met |
|-----------|-----|
| Resource templates registered and readable | Yes |
| Empty profiles → valid empty tool list | Yes |
| Prompt capabilities reflect implementation | Yes |
| Verification script reliable | Yes |
| Nine tools still work | Yes |
| No authorization regression (REST-only, PAT, profiles) | Yes |
| Builds/tests pass | Yes |
| Live status honest | Yes — Not tested |