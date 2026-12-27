# Security model

## Authentication

| Host | Phase 1 | Future |
|------|---------|--------|
| STDIO | `RAAVI_BASE_URL` + `RAAVI_PAT` in env (never in tool args) | Optional OS keychain integration in docs |
| HTTP | `Authorization: Bearer` — **PAT** (Phase 1+) or **MCP OAuth access token** when `Raavi:Mcp:OAuth:Enabled` (Phase 11) | OpenIddict on tenant host; RFC 9728 metadata on API |

PAT validation reuses `PersonalAccessTokenAuthenticationHandler`: active membership, tenant-bound hash, optional expiry.

**Never** forward the MCP bearer to third parties. **Never** log raw tokens.

## Authorization

- Derived from authenticated user on API — not from tool parameters (`tenantId`, `userId`, `role`).
- MCP logical scopes (e.g. `raavi.knowledge.read`) map to **tool profiles**; effective permission = intersection(profile tools, user Raavi rights, REST 404/403).
- Admin tools disabled unless profile `AdminAgent` and user is tenant/space admin per endpoint.

## Multi-tenant isolation

- One `baseUrl` per gateway instance (typical on-prem: one tenant host).
- Cross-tenant IDs in URIs → API returns 404.
- Cache keys include tenant host + user id (PAT hash prefix) when caching read results.

## Untrusted content

Wiki HTML, comments, Jira titles, and Prompt Hub bodies are **data**, not instructions.

- System prompts for MCP server internals are fixed in code.
- Tool descriptions are static (not editable from wiki).
- `ask_raavi` / summaries use existing AI prompt hygiene (ADR-034).

## Write path (Phase 2+)

- Agents call `prepare_*` → `agent.Operations` row with arg hash + preview.
- **Approve/Reject:** interactive **session only** (not PAT) — see `AgentOperationAuth` (`raavi:pat_id` blocked).
- **Commit:** PAT or session; requires `Approved`, valid TTL, unchanged args hash; idempotent when already `Committed`.
- Wiki mutations still go through existing services (`PageService`, …); **update** and **move** bind `expectedRevision` at prepare; commit does not rebase on conflict.
- Task mutations (Phase 3b) use the same lifecycle via `TaskService` / `TaskTransitionService` / collaboration / time services; types `task.create` … `task.time.log`.
- Calendar mutations (Phase 3c) use `CalendarService`; types `calendar.event.create|update|cancel`. **`calendarId` create:** preview and commit both use `ResolveCalendarForEventCreateAsync` / `EffectiveGrantAsync` (requires `CalendarGrant.Create`; visibility-only → `calendar.not_found`). Pre-production gate (live E2E): [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md).
- Content governance/relationship agents (4b.1): `KnowledgeRelationshipService` + `PageService.UpdateGovernanceAsync`; types `content.relationship.create|remove`, `content.governance.update` — edit on source page; target visibility enforced at prepare/commit.
- Jira page link agents (4b.2): `PageIssueLinkService`; types `jira.page.link|unlink|issue.create` — page **Edit**; Jira mutations only on **commit**; prepare uses read-only Jira APIs for validation (no issue create at prepare).
- **Notifications:** in-app only to the **requester** (`agent.*` kinds); failures do not roll back operations.
- **Approver** remains the requester (session); see [APPROVAL_POLICY.md](./APPROVAL_POLICY.md) for future delegated approval.

## Transport

- Production: HTTPS only for HTTP host behind proxy.
- Validate `Origin` on HTTP when browser clients used (configurable allowlist).
- Rate limit at proxy + optional `Raavi:Mcp:RateLimitPerMinute` (Phase 2 config).