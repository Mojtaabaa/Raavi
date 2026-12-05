# Phase 3c.1 — Calendar agent operations hardening (2026-11-28)

## Architecture (unchanged)

Handlers remain in `Raavi.Wiki/Application/AgentOperations/`; authorization and rules delegate to `CalendarService` / space edit rights. No handler redesign.

---

## Authorization test matrix

| Scenario | Prepare | Commit | Test |
|----------|---------|--------|------|
| Space viewer cannot create | **Block** | — | `Viewer_cannot_prepare_create_update_or_cancel` |
| Space viewer cannot update/cancel | **Block** | — | same |
| Cross-tenant get operation | — | — | **404** (`Cross_tenant_cannot_see_or_prepare_against_foreign_event`) |
| Cross-tenant prepare on foreign `eventId` | **Block** | — | same |
| Edit revoked before commit (create) | Allow at prepare | **403** | `Requester_permission_revoked_before_commit_fails` |
| PAT approve/reject | **403** | — | `Pat_cannot_approve_or_reject_calendar_operation` |
| Expired approval | — | **409** `agent.expired` | `Expired_approval_blocks_calendar_commit` |
| Update stale revision | — | **412** | `CalendarAgentOperationTests.Stale_revision_blocks_calendar_update_commit` |
| Shared PAT/session rules (wiki/tasks) | — | — | Existing `AgentOperationPatTests`, `AgentOperationSecurityTests` |

Commit re-validates via `CalendarService` (`CanEdit`, space `Edit`) on every handler `CommitAsync` — no duplicate authz in MCP.

---

## Tenant isolation

Foreign tenant cannot list or prepare against another tenant’s `eventId` or `operationId`. Calendar events on private spaces remain **404** to unauthorized users (unchanged `CalendarTests`).

---

## Lifecycle and concurrency

| Check | Result |
|-------|--------|
| Prepare create does not write events | **Pass** — occurrence count unchanged until commit (`Prepare_create_does_not_add_occurrences_until_commit`) |
| Revision bound at prepare for update/cancel | **Pass** — handlers store `expectedRevision` |
| Duplicate commit idempotent | **Pass** — `Duplicate_commit_on_create_is_idempotent` |
| Failed cancel does not delete series | **Pass** — `Invalid_occurrence_cancel_fails_without_deleting_series` → `Failed` + `calendar.occurrence_invalid` |
| Concurrent parallel calendar commit | **Not added** — shared orchestrator covered by `WikiPageUpdateAgentOperationTests.Double_commit_and_concurrent_commit_are_idempotent` |

---

## Recurrence and cancellation

| Case | Coverage |
|------|----------|
| Occurrence exclude vs full delete | Preview `cancelMode` **occurrence** vs **delete** (`Cancel_preview_distinguishes_occurrence_from_delete`); commit paths use `ExcludeAsync` / `DeleteAsync` (`CalendarAgentOperationTests`) |
| Invalid occurrence date | **Failed** at commit, series intact (hardening) |
| Persian monthly recurrence | Agent create + commit (`Persian_recurrence_round_trip_via_agent_create`) |
| Time zone / wall-clock on create | Implicit via timed meeting test + existing `CalendarTests` (Tehran UTC instants) |
| `editScope` / series split on update | **Not** exercised via agent suite (REST only; args supported) |

---

## Meetings

| Check | Result |
|-------|--------|
| `type: "Meeting"` + `attendees` via agent | **Pass** — member invite persisted (`Meeting_create_via_agent_invites_workspace_member`) |
| RSVP / meeting tasks / minutes | **Not exposed** in MCP (documented in Phase 3c report) |

---

## Tests added and executed

| Suite | Count | Type |
|-------|-------|------|
| `CalendarAgentOperationHardeningTests` | **12** | LocalDB API integration |
| `CalendarAgentOperationTests` (existing) | **3** | LocalDB API integration |
| Full `Raavi.Tests.Agents` | **51/51 pass** | Includes task/wiki agent suites |
| `mcp npm test` | **21/21 pass** | Mock Raavi HTTP only |
| `CalendarTests` (wiki) | unchanged | Direct REST + recurrence engine |
| Live MCP E2E on tenant | **Not run** | — |

Backend build: **pass** (via test compile). Frontend: **no changes** in 3c.1.

---

## Notifications

Calendar create prepare emits requester pending notification (`Calendar_prepare_emits_requester_notification`) — same pattern as task/wiki agent ops.

---

## Known limitations

1. **calendarId** create path: prepare checks calendar visibility in list, not full Create grant (commit re-checks).
2. **Concurrent** task/calendar-specific parallel commit not duplicated (orchestrator tests only).
3. **Live** Prepare → Approve → Commit through MCP host not verified.
4. **Status = Cancelled** without exclude/delete not implemented (product uses exclude/delete APIs).

---

## Phase 3c acceptance

**Accepted** for on-prem use: security and lifecycle behavior align with task agent hardening; recurrence/cancel semantics are explicit in previews and tests. Recommend live MCP E2E before production agent rollout.

---

## Phase 4

Phase 3 closed via [PHASE_3_CLOSURE.md](PHASE_3_CLOSURE.md). Phase **4a** read tools started — see [PHASE_4A_IMPLEMENTATION_REPORT.md](PHASE_4A_IMPLEMENTATION_REPORT.md).