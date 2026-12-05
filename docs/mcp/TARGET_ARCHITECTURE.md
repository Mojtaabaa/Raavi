# Target architecture

## Layers

```
┌─────────────────────────────────────────┐
│  MCP clients (Claude, ChatGPT, agents)  │
└───────────────┬─────────────────────────┘
                │ MCP (stdio or Streamable HTTP)
┌───────────────▼─────────────────────────┐
│  mcp/ hosts                             │
│  · stdio.js · http.js                   │
├─────────────────────────────────────────┤
│  MCP Core (TypeScript)                  │
│  Registry · Context · Profiles          │
│  RaaviClient · Errors · Audit hooks     │
├─────────────────────────────────────────┤
│  Feature adapters (Phase 1: knowledge)  │
└───────────────┬─────────────────────────┘
                │ HTTPS + Bearer PAT
┌───────────────▼─────────────────────────┐
│  Raavi.Api  /api/v1/*                   │
│  Application services · WikiAuthorizer  │
└─────────────────────────────────────────┘
```

## Core responsibilities

| Component | Role |
|-----------|------|
| Protocol integration | `@modelcontextprotocol/sdk` Server + transports |
| Tool registry | Name, schema (Zod → JSON Schema), handler, `read`/`write`, profile |
| Resource registry | URI templates, permission-aware fetch |
| Prompt registry | Maps MCP prompt names → Prompt Hub ids / render |
| Request context | `baseUrl`, PAT, correlation ID, profile, client id |
| Execution | Timeout, cancellation, pagination caps |
| Approval (Phase 2+) | Delegates to `Raavi.Mcp` API — not in Process for Phase 1 writes |
| Authorization | **Never local** — every mutation/read via REST = server decides |

## Hosting

| Mode | Entry | Notes |
|------|-------|-------|
| Local STDIO | `node mcp/dist/stdio.js` | Logs to stderr only |
| Local bridge | STDIO host with `RAAVI_MCP_REMOTE_URL` | Forwards to remote HTTP with PAT — no auth bypass |
| Remote HTTP | `node mcp/dist/http.js` | Bind `127.0.0.1:PORT`; proxy `https://tenant/mcp` |

## Phase 2 addition (backend)

Feature module **`Raavi.Agents`** (ADR-061) — **platform-wide**, not MCP-only:

- Schema `agent.Operations` (`ITenantOwned`, RLS)
- API: `/api/v1/agent-operations/*`
- Handlers per domain (`wiki.page.create`, …) in owning modules
- MCP write tools call the same API (`mcp/src/agent-operations/`)

## Non-goals

- Second wiki/task permission engine
- EF access from Node
- Embedding MCP inside collaboration server