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