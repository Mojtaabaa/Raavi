# Deployment guide

**On-prem operators (Persian):** [MCP_INSTALL_UPGRADE_fa.md](../deployment/MCP_INSTALL_UPGRADE_fa.md) — first install, IIS proxy, NSSM, upgrade, smoke.

## Prerequisites

- Raavi tenant host reachable over HTTPS (on-prem).
- **Personal access token** from account settings (`POST /api/v1/account/tokens/`).
- Node **≥ 22.18** on the machine running MCP (same as collaboration).

## Local STDIO (Cursor / Claude Desktop)

```powershell
cd C:\Projects\Raavi\mcp
npm ci
npm run build
```

Environment:

- `RAAVI_BASE_URL` — e.g. `https://wiki.contoso.local`
- `RAAVI_PAT` — Bearer token
- `RAAVI_MCP_PROFILE` — default `KnowledgeReader`
- Optional `RAAVI_MCP_CORRELATION_PREFIX`

Cursor `mcp.json` example:

```json
{
  "mcpServers": {
    "raavi": {
      "command": "node",
      "args": ["C:\\Projects\\Raavi\\mcp\\dist\\stdio.js"],
      "env": {
        "RAAVI_BASE_URL": "https://wiki.example.com",
        "RAAVI_PAT": "…"
      }
    }
  }
}
```

## Remote HTTP

```powershell
$env:RAAVI_BASE_URL="https://wiki.example.com"
$env:RAAVI_PAT="…"
$env:RAAVI_MCP_HTTP_PORT="7823"
node mcp/dist/http.js
```

IIS: add a URL Rewrite rule **before** the SPA fallback — `^mcp(/.*)?$` → `http://127.0.0.1:7823{R:1}`. See `MCP_INSTALL_UPGRADE_fa.md` for a full XML snippet. Preserve `X-Forwarded-Host` / `X-Forwarded-Proto` like the stock `deployment/iis/web.config` API rule.

**Do not** set `RAAVI_PAT` on the HTTP host in production (multi-user); clients send `Authorization: Bearer` per request. STDIO on a developer PC may use env `RAAVI_PAT`.

## Health

HTTP host exposes `GET /health` on the listener port (liveness). Raavi itself: `/health/ready`.

## Release package

Since **0.30.11.12**, `New-ReleasePackage.ps1` ships `mcp/` (src, scripts, optional `dist`, lockfile). On the server:

```powershell
cd <install>\mcp
npm ci --omit=dev
npm run build   # if dist missing or version jump
```

Upgrade: stop NSSM service → replace `mcp\` from new zip → `npm ci` → `npm run build` → start service. Details: `MCP_INSTALL_UPGRADE_fa.md` §4.

## Profiles

`RAAVI_MCP_PROFILE` — one profile per Node process (`KnowledgeReader`, `KnowledgeEditor`, `ProjectManager`, `GovernanceAgent`, `DeveloperAgent`, `AdminAgent`). See [TOOL_CATALOG.md](TOOL_CATALOG.md).

## Smoke

```powershell
npm run smoke:governance   # needs RAAVI_VERIFY_BASE_URL + RAAVI_VERIFY_PAT
```

## Secrets

Never commit PAT. Use `sandbox/secrets` or OS env vars only.