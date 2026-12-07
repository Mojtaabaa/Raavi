# MCP Phase 11 — OAuth for remote HTTP clients

**Status:** Planned (design accepted in ADR-060 addendum, 2026-12-07)  
**Depends on:** Phases 1–10 shipped; PAT + ADR-061 approval path stable

## Goal

Enable **remote MCP HTTP clients** to authenticate via **OAuth 2.1 authorization code + PKCE** against the tenant host, while **STDIO** and **PAT** continue to work unchanged.

## Non-goals (Phase 11)

- Replacing SPA cookie login (ADR-006).
- System-host OAuth or cross-tenant authorization servers.
- OAuth for collaboration WebSocket or internal `/internal/*` routes.
- Client-credentials “service user” tokens (use PAT with operator discipline instead).
- Delegated agent approvers (see [APPROVAL_POLICY.md](APPROVAL_POLICY.md)).

## Architecture (summary)

```mermaid
sequenceDiagram
  participant C as MCP client
  participant M as MCP HTTP (Node)
  participant A as Raavi.Api
  participant I as Identity (OpenIddict)
  participant U as Browser (session)

  C->>M: POST /mcp (no token)
  M->>A: API call without bearer
  A-->>M: 401 WWW-Authenticate resource_metadata
  M-->>C: 401 + metadata (passthrough)
  C->>I: Discover AS + authorize (PKCE)
  U->>I: Consent (session cookie)
  I-->>C: code
  C->>I: /connect/token
  I-->>C: access_token
  C->>M: POST /mcp Authorization Bearer access_token
  M->>A: Bearer access_token
  A-->>M: 200 JSON
```

## Implementation slices

| Slice | Deliverable | Module / host |
|-------|-------------|---------------|
| **11a** | RFC 9728 protected resource metadata + 401 shape for unauthenticated MCP-related probes; config `Raavi:Mcp:OAuth:Enabled` (default false) | `Raavi.Api`, docs |
| **11b** | OpenIddict in `Raavi.Identity`: authorize + token endpoints, PKCE, JWT access tokens, refresh optional; tenant-scoped client store | Identity + Migrator |
| **11c** | `McpOAuthAccessTokenAuthenticationHandler` (or OpenIddict validation middleware): map token → user principal; **no** `raavi:pat_id`; audit `raavi:mcp_oauth_client_id` | Identity |
| **11d** | Admin UI: register/edit/disable OAuth clients; optional DCR queue when enabled | Frontend + Identity API |
| **11e** | User consent page (fa/en); consent persistence per user/client | Identity + Frontend |
| **11f** | MCP `http.ts`: forward `WWW-Authenticate` on upstream 401; docs + operator runbook; integration tests with fake AS | `mcp/` |

## API surface (tenant host)

| Endpoint | Auth | Notes |
|----------|------|-------|
| `GET /.well-known/oauth-protected-resource` | Anonymous | Points to tenant AS; `resource` = MCP base URL |
| `GET /.well-known/openid-configuration` or OAuth AS metadata | Anonymous | OpenIddict standard |
| `GET /connect/authorize` | Session | Redirect to consent if needed |
| `POST /connect/token` | Client auth / PKCE | Public clients |
| `GET/POST /api/v1/admin/mcp/oauth-clients` | Tenant admin | CRUD redirect URIs, profiles/scopes |

Exact paths follow OpenIddict conventions; add to `EndpointAuthorizationTests` reviewed list when implemented.

## MCP gateway rules

- Continue: one `baseUrl` per process; bearer forwarded verbatim to Raavi.
- Add: when Raavi returns `401` with `WWW-Authenticate`, MCP HTTP **must not** strip `resource_metadata` (required for remote client discovery).
- Profiles: if token includes scope `raavi.mcp.profile.*`, gateway may restrict tool registry; if absent, fall back to env `RAAVI_PROFILE` (operator) or reject when OAuth-only mode is configured later.

## Data model (high level)

- **`identity.McpOAuthClients`** (tenant-owned): client_id, display name, redirect URIs JSON, allowed profiles/scopes, DCR flag, disabled.
- **OpenIddict** standard tables (applications, authorizations, tokens) with tenant isolation on client registrations tied to `ITenantOwned`.

Migrations: IdentityDbContext via `AddRaaviDbContext`; each tenant table `AddTenantIsolation`.

## Configuration (sandbox)

Add to **both** `sandbox/config` and `sandbox-defaults/config` (no secrets):

```json
"Mcp": {
  "OAuth": {
    "Enabled": false,
    "AllowDynamicClientRegistration": false,
    "AccessTokenLifetimeMinutes": 60,
    "RefreshTokenLifetimeDays": 30
  }
}
```

## Testing strategy

| Layer | Tests |
|-------|--------|
| Identity | PKCE authorize/token fakes; invalid redirect; expired token; inactive member |
| API | Protected resource metadata JSON shape; 401 headers |
| Agents | OAuth principal can prepare/commit; **cannot** approve (same as PAT) |
| MCP | HTTP integration: mock Raavi 401 → client sees metadata |
| Security | `EndpointAuthorizationTests`; no token in logs (grep CI) |

## Documentation deliverables

- [x] ADR-060 addendum
- [x] This plan
- [ ] `PHASE_11_IMPLEMENTATION_REPORT.md` (at closure)
- [ ] Update [SECURITY_MODEL.md](SECURITY_MODEL.md), [MCP_INSTALL_UPGRADE_fa.md](../deployment/MCP_INSTALL_UPGRADE_fa.md), Persian user guide (consent strings only when UI ships)

## Exit criteria (Phase 11 done)

1. Remote MCP client can complete OAuth + call a read tool over HTTP without PAT.
2. OAuth disabled → zero regression for PAT/STDIO.
3. `dotnet test` + `mcp npm test` green; new routes in authorization guard test.
4. Operator runbook: enable OAuth, register client, smoke `list_prompts` or `search_pages`.

## Backlog after 11

- Native MCP `prompts/list` wired to Prompt Hub
- PAT optional scope claims
- `get_inbox_states` composite