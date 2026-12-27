# MCP Phase 11b — OpenIddict token issuance

**Date:** 2026-12-07

## Delivered

| Item | Detail |
|------|--------|
| Packages | OpenIddict **7.10.1** (`OpenIddict.AspNetCore`, `OpenIddict.EntityFrameworkCore`); `System.Security.Cryptography.Pkcs` pin **10.0.15** |
| Persistence | `identity.McpOAuthClients` (RLS) + OpenIddict EF tables; migration `20261207130103_McpOAuthOpenIddict` |
| Connect | `GET/POST /connect/authorize` (session + implicit consent), OpenIddict `POST /connect/token` (auth code + PKCE + refresh) |
| Discovery | `GET /.well-known/openid-configuration` (tenant issuer via canonical URL) |
| Admin API | `GET/POST/PUT/DELETE /api/v1/admin/mcp/oauth-clients` (tenant admin) |
| API auth (11c minimal) | `McpOAuthAccessToken` bearer scheme; claim `raavi:mcp_oauth_client_id` (no `raavi:pat_id`) |
| Config | Shared `McpOAuthOptions` / `McpOAuthScopes` in `Raavi.Application.Configuration` |
| Tests | `McpOAuthOpenIddictTests` (PKCE + discovery); existing 11a metadata tests; `EndpointAuthorizationTests` allow-list |

## Operator notes

1. Set `Raavi:Mcp:OAuth:Enabled` **true** in sandbox config (both trees) and **restart** the API (OpenIddict server registers at startup).
2. Register a public client via admin API: redirect URIs (https, or http on loopback only), profile scopes `raavi.mcp.profile.*`.
3. Authorize URL requires an existing **Raavi session** on the tenant host; interactive consent UI is **Phase 11e** (auto-approve when session is present).
4. Production signing: non-Production uses dev certificates; Production currently uses ephemeral keys — plan persistent keys before multi-node OAuth.

## Deferred (11c–11f)

- Full 11c hardening docs, admin UI (11d), consent page (11e), MCP gateway 401 passthrough (11f).