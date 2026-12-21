# MCP Phase 11a — protected resource metadata

**Date:** 2026-12-07

## Delivered

| Item | Detail |
|------|--------|
| Config | `Raavi:Mcp:OAuth:*` in `sandbox/config` + `sandbox-defaults/config` (default `Enabled: false`) |
| RFC 9728 | `GET /.well-known/oauth-protected-resource` and `/mcp` (tenant host) |
| API mirror | `GET /api/v1/mcp/oauth/protected-resource` |
| Challenge probe | `GET /api/v1/mcp/oauth/challenge` → `401` + `WWW-Authenticate` with `resource_metadata` |
| Tests | `McpOAuthMetadataTests`; `EndpointAuthorizationTests` allow-list |

## Operator notes

- Enable with `Raavi:Mcp:OAuth:Enabled` **true** after Phase **11b** (OpenIddict) is deployed; until then metadata points `authorization_servers` at the tenant canonical URL only.
- MCP HTTP gateway should call `/api/v1/mcp/oauth/challenge` (or any API without bearer) to obtain the challenge header for remote clients (Phase **11f** passthrough).

## Next

- **11b:** OpenIddict authorize/token on tenant host.