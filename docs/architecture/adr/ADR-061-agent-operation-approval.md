# ADR-061 — Agent operation approval (platform-wide)

**Status:** Accepted (2026-11-28) · **Phase:** MCP Phase 2, integrations, future agents

## Context

Autonomous actors (MCP gateways, future workflow bots, integration runners) must perform **mutations** without bypassing tenant isolation, `IPermissionEvaluator`, or human oversight. Phase 1 MCP is read-only (ADR-060).

Page **approvals** (ADR-032) govern publish/review workflows for a single page. They are not a substitute for “an agent asked to create a page” or “an integration queued a bulk update.” A separate **per-operation** approval model was sketched in `docs/mcp/APPROVAL_MODEL.md` under `mcp.PendingOperations`, which would duplicate approval stores if every integration built its own.

## Decision

1. **One approval platform** in feature module **`Raavi.Agents`**, SQL schema **`agent`**. Persistence: `agent.Operations` (`ITenantOwned`, RLS). MCP, integrations, and future agents use the **same** Prepare → Approve → Commit lifecycle.

2. **Channels, not duplicate stores.** Each operation records:
   - `Channel` (`mcp`, `integration`, `workflow`, `api`, …)
   - `ClientId` (optional opaque client label, e.g. MCP profile)
   - `OperationType` (stable string key, e.g. `wiki.page.create`)
   - Normalized `ArgumentsJson` + SHA-256 hash for tamper detection

3. **Handler registry (extensibility).** `IAgentOperationHandler` implementations live in **owning modules** (e.g. Wiki registers `wiki.page.create`). `Raavi.Agents` orchestrates state transitions only; **no wiki business logic** inside Agents.

4. **Prepare** (automation auth: PAT or session): validate args via handler, run read-only preview, insert `PendingApproval`, return `operationId`, summary, preview, `expiresAt`. **No mutation.**

5. **Approve / Reject** (interactive session + antiforgery): only the **requesting user** (`RequestedByUserId`) may approve or reject in the SPA Approval Center. Requests authenticated with a **Personal Access Token** (`raavi:pat_id` claim) are **rejected** for approve/reject — agents must not approve via the same credential used to prepare/commit.

6. **Commit** (automation auth after `Approved`): verify hash, expiry, status, re-check permissions via handler, execute mutation, idempotency by `operationId`. Transition to `Committed` or `Failed`.

7. **API surface:** `POST /api/v1/agent-operations/prepare`, `GET /agent-operations`, `GET /agent-operations/{id}`, `POST …/approve`, `POST …/reject`, `POST …/cancel`, `POST …/commit`. MCP tools call these routes; they do not embed approval state in Node.

8. **MCP-specific:** ADR-060 Node gateway remains out-of-process; write tools are thin wrappers over the agent-operations API. **Supersedes** the MCP-only `mcp.PendingOperations` design in early MCP docs.

## Alternatives considered

- **`Raavi.Mcp` module with `mcp` schema** — rejected; would force Integrations to add `integration.PendingOperations` later.
- **Client-only approval** — rejected (ADR-060).
- **Reuse page approval requests** — rejected; different lifecycle and domain (content review vs autonomous tool call).

## Consequences

- New module in solution, migrator order, `TenantIsolationModelTests` includes `AgentsDbContext`.
- Frontend **Approval Center** lists `agent` operations (not MCP-branded persistence).
- Phase 2 ships `wiki.page.create`, `wiki.page.update`, `wiki.page.move`, `wiki.page.label.add` (create/update/move revision-bound where applicable); in-app lifecycle notifications to the requester; additional handlers added per module without changing the orchestration layer (e.g. Phase 3 `task.*` / `calendar.event.*`, Phase 4b `content.*` / `jira.page.*` in Wiki and Integrations modules).
- OAuth for remote MCP remains deferred; PAT + SPA approval sufficient for on-prem Phase 2.