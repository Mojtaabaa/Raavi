# ADR-060 — MCP agent integration gateway

**Status:** Accepted (2026-11-28) · **Phase:** MCP Phase 0–1

## Context

External AI clients (Claude, ChatGPT, custom agents) need a standard, secure way to use Raavi knowledge and operations without duplicating business logic or bypassing tenant isolation, `IPermissionEvaluator`, or the published-version rules (ADR-012, ADR-019, ADR-049).

Raavi already exposes a rich `/api/v1` surface, PAT Bearer auth on the tenant host, Prompt Hub (ADR-052), and an out-of-process integration pattern for untrusted plugins (ADR-015).

## Decision

1. **First-party MCP gateway** in repository root `mcp/` (Node ≥ 22.18, same baseline as `collaboration/`). It is **not** a feature module inside `Raavi.Wiki` and **must not** reference EF, DbContext, or Application Services directly.

2. **Integration boundary:** MCP tools call existing REST endpoints on the tenant host with the authenticated user’s **Personal Access Token** (PAT). Tenant comes from the request **Host** / configured `baseUrl`, never from tool arguments.

3. **Shared core:** One TypeScript core (tool registry, resource registry, prompt registry, error mapping, profiles) used by:
   - **Local STDIO** host (`node mcp/dist/stdio.js`) for IDE agents.
   - **Remote Streamable HTTP** host (`node mcp/dist/http.js`) for remote clients; production exposes it at `https://{tenant-domain}/mcp` via **reverse proxy** to the local HTTP listener (same pattern as collaboration), not by re-implementing MCP inside Kestrel in Phase 1.

4. **Authentication (Phase 1):** PAT in `Authorization: Bearer` (HTTP) or env/config (STDIO). **OAuth for MCP clients** (MCP authorization spec) is **deferred** to a follow-up Identity slice; PAT is sufficient for on-prem Phase 1 and matches `API_CONVENTIONS.md` automation auth.

5. **Write operations (Phase 2+):** Server-enforced Prepare → user approval in Raavi UI → Commit via **ADR-061** (`Raavi.Agents`, schema `agent`). MCP tools call `/api/v1/agent-operations/*`; not a separate MCP-only approval store.

6. **Scopes:** Logical MCP scopes (`raavi.knowledge.read`, etc.) are **documentation and profile labels** in Phase 1; enforcement is **Raavi permissions via existing APIs** (404/403). Optional PAT scopes are a future additive Identity change.

7. **Prompts:** MCP prompts **resolve through Prompt Hub** (`GET /api/v1/prompt-hub/prompts`, `POST …/render`) — no parallel prompt store.

8. **Observability:** Correlation via `X-Correlation-ID`; no logging of tokens or full page bodies (ADR-034 usage discipline).

## Alternatives considered

- **MCP inside `Raavi.Api` (C#)** — rejected for Phase 1: no mature in-process MCP stack; would couple protocol churn to API releases. Revisit if a supported .NET SDK is adopted and HTTP-only hosting is required in-process.
- **Direct SQL/EF from MCP tools** — rejected (security, duplication).
- **Client-only write approval** — rejected; Phase 2 server approval is mandatory.

## Consequences

- Operators deploy `mcp` HTTP host beside API (new port + IIS/ARR rule to `/mcp`).
- Phase 1 delivers read-only knowledge tools; tasks/calendar/governance tools follow Phases 3–4.
- `EndpointAuthorizationTests` and tenant isolation tests for MCP-specific routes apply when `Raavi.Mcp` API lands (Phase 2+).

## Addendum — MCP OAuth for remote clients (Phase 11, 2026-12-07)

**Status:** Accepted (design) · **Supersedes** ADR-060 §4 “OAuth deferred” for **remote HTTP MCP only**. STDIO and operator PAT workflows remain unchanged.

### Context

Remote MCP clients (browser-hosted agents, ChatGPT-style connectors) cannot safely distribute long-lived PATs. The [MCP authorization specification](https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization) requires OAuth 2.1, PKCE for public clients, and OAuth 2.0 Protected Resource Metadata ([RFC 9728](https://datatracker.ietf.org/doc/html/rfc9728)) on the MCP resource server.

Raavi is otherwise a relying party (ADR-006 cookie sessions). MCP Phase 11 makes each **tenant host** a limited **authorization server** for the `raavi-mcp` audience only — not a general IdP replacement.

### Decision

1. **Scope of OAuth:** Tenant HTTP MCP endpoint only (`/mcp` → Node gateway). The gateway forwards `Authorization: Bearer` to `/api/v1` unchanged. **STDIO** continues to use `RAAVI_PAT` in environment; no OAuth in STDIO.

2. **Token issuance:** **OpenIddict** (Apache-2.0, see `docs/architecture/DEPENDENCY_AND_LICENSING.md`) hosted in **`Raavi.Identity`** on the tenant host. Grants: **authorization code + PKCE** (public clients). Optional **refresh token** with rotation. **No** client credentials grant for user-delegated MCP.

3. **Protected resource metadata:** Tenant host serves RFC 9728 metadata and returns `401` + `WWW-Authenticate` with `resource_metadata` when the MCP HTTP host calls Raavi without a valid bearer. Implementation detail: metadata may be served from **Kestrel** (`Raavi.Api`) even though JSON-RPC MCP stays in Node.

4. **Effective principal:** Access tokens minted for MCP resolve to the **same claims** as PAT auth (`NameIdentifier`, `raavi:pat_id` **absent**; new claim `raavi:mcp_oauth_client_id` for audit). **`IPermissionEvaluator` and membership rules unchanged.** Agent **approve/reject** remains **interactive session only** (ADR-061 / `AgentOperationAuth`); OAuth bearer may **prepare** and **commit** approved ops, not approve.

5. **Logical MCP scopes:** Token `scope` values (e.g. `raavi.mcp.profile.knowledge_editor`) are **additive documentation labels** mapped to existing MCP **profiles** at the gateway; effective permission is still REST 403/404. PAT scope enforcement remains a future optional Identity change.

6. **Client registration:**
   - **Default:** Tenant administrator registers OAuth clients in admin UI (redirect URIs allow-listed, PKCE required).
   - **Optional:** `Raavi:Mcp:OAuth:AllowDynamicClientRegistration` enables RFC 7591 DCR; registrations are **pending** until admin approves (on-prem safety).

7. **User consent:** First authorize per `(user, client, tenant)` shows a consent screen (i18n fa + en). Re-consent when client redirect URIs or requested scopes change.

8. **Configuration** (both `sandbox/config` and `sandbox-defaults/config`, no secrets):
   - `Raavi:Mcp:OAuth:Enabled` (default `false`)
   - `Raavi:Mcp:OAuth:AllowDynamicClientRegistration`
   - `Raavi:Mcp:OAuth:AccessTokenLifetimeMinutes` (default 60)
   - `Raavi:Mcp:OAuth:RefreshTokenLifetimeDays` (default 30)

9. **Security:** HTTPS only in production; redirect URI exact match; block implicit flow; rate-limit `/connect/*` at proxy; never log tokens; generic errors on authorize (no account enumeration). **Origin** allowlist on MCP HTTP host unchanged.

10. **Backward compatibility:** When `OAuth:Enabled` is false, behavior is identical to pre–Phase 11 (PAT only). When enabled, PAT **and** MCP access tokens are accepted on API and MCP HTTP.

### Alternatives considered

- **PAT-only forever** — rejected for remote MCP product fit; documented risk since Phase 1.
- **Duende IdentityServer** — rejected (commercial).
- **Token exchange without AS** (browser session → opaque MCP token API) — rejected; does not satisfy MCP client discovery / third-party client libraries expecting RFC 8414.
- **OAuth inside Node MCP host** — rejected; duplicates Identity, weak audit, violates REST-only boundary.

### Consequences

- New Identity persistence (OpenIddict entities + tenant-owned client registry), migrator work, `EndpointAuthorizationTests` entries, admin UI, consent page, MCP gateway 401 passthrough, Phase 11 test plan in [PHASE_11_IMPLEMENTATION_PLAN.md](../../mcp/PHASE_11_IMPLEMENTATION_PLAN.md).
- Operators enable OAuth per tenant; default off.
- Implementation slices **11a–11f**; no single “big bang” release requirement.