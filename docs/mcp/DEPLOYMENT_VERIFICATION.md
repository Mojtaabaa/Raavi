# Deployment verification (Phase 1.1)

## Build artifacts

| Step | Command | 2026-11-28 (1.1) |
|------|---------|------------------|
| Compile | `cd mcp && npm ci && npm run build` | Pass |
| Unit/integration tests | `npm test` | **15 pass** |
| Protocol harness | `node scripts/phase1-verify.mjs` | **0 failed** (mock + local HTTP) |
| Backend | `dotnet build Raavi.slnx` | Pass |

## STDIO deployment

| Check | Result |
|-------|--------|
| Entry | `node mcp/dist/stdio.js` |
| Required env | `RAAVI_BASE_URL`, `RAAVI_PAT` |
| Logs | stderr only |
| stdout | MCP protocol only |

## HTTP deployment (inspected)

| Setting | Value |
|---------|--------|
| Bind address | **127.0.0.1** only (`mcp/src/http.ts`) |
| Port | `RAAVI_MCP_HTTP_PORT` (default **7823**) |
| Routes | `GET /health`, `POST /mcp` |
| Authentication | Per-request `Authorization: Bearer <PAT>`; optional fallback `RAAVI_PAT` in env (STDIO-style single-user). **Remote:** omit env PAT — verification requires Bearer |
| Reverse proxy | Operator terminates TLS; forward to loopback; **do not** expose unauthenticated `/mcp` |
| Forwarded headers | **Not implemented** in MCP host (Raavi API `baseUrl` is explicit config) |
| Request size | Express default body limits apply |
| Timeouts | No custom MCP idle timeout; relies on proxy/client |
| Rate limiting | **None** on MCP host |
| CORS | Not explicitly configured (same-origin typical for reverse-proxied `/mcp`) |
| Reachability | **Local-only** by default — not verified as production remote service |

### OAuth

**Phase 11a–11b:** RFC 9728 metadata + OpenIddict authorize/token (PKCE) when `Raavi:Mcp:OAuth:Enabled` is true (API restart required). Register clients via `POST /api/v1/admin/mcp/oauth-clients`. Consent UI and MCP gateway 401 passthrough: phases **11e–11f**.

## Release package

`mcp/` not yet in `New-ReleasePackage.ps1` — operator copies from repo (ADR-060).

## Live tenant checklist

1. Create PAT in Raavi UI.
2. `RAAVI_VERIFY_BASE_URL` + `RAAVI_VERIFY_PAT` (never commit).
3. `node scripts/phase1-verify.mjs` → `live_tenant` section.

**Live tenant status this run:** **Not Tested**.