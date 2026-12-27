# Agent operation approval policy (Phase 2)

**Authoritative lifecycle:** [ADR-061](../architecture/adr/ADR-061-agent-operation-approval.md), [APPROVAL_MODEL.md](./APPROVAL_MODEL.md).

## Current model (shipped)

| Role | Who today | Authorization source |
|------|-----------|----------------------|
| **Requester** | User who called Prepare (PAT or session) | Must already hold module permissions (e.g. wiki `CanEdit`, `CanMove`) at prepare, preview, and commit |
| **Approver** | Same as **requester** (interactive session only) | Orchestrator checks `RequestedByUserId`; PAT blocked on approve/reject |
| **Executor** | Same identity as **requester** at Commit | Handler re-runs `PageService` with stored args; no elevation from approval |

Approval never grants permissions the requester did not already have. Delegated approval is **not** implemented.

**Operator runbook (expiry, rollback expectations, live checklist):** [PHASE_6_5_OPERATOR_RUNBOOK.md](PHASE_6_5_OPERATOR_RUNBOOK.md).

## Failed commits (cross-system)

Some handlers call **external systems** (e.g. Jira issue create) then persist in Raavi. These are **not** two-phase commits. If upstream succeeds and Raavi persist fails, the operation is **`Failed`**; the external artifact may exist without a Raavi link. **Re-commit** the same `operationId` after success is idempotent; after failure the requester must **prepare a new operation** (or fix via UI, e.g. link existing Jira issue). Operators should document pilot Jira orphan cleanup in runbooks — see [PHASE_4B_2_IMPLEMENTATION_REPORT.md](PHASE_4B_2_IMPLEMENTATION_REPORT.md).

## Notifications (Phase 2c)

In-app notifications (kinds `agent.*`) are delivered **only to the requester**, matching the approver role. No tenant-wide fan-out. Payloads contain summary + operation type only (no document body, no tokens).

## Future: delegated approvers (not implemented)

To add approvers without elevating agent privileges:

1. **Persist approver policy** on `agent.Operations` (e.g. `ApproverUserIds` or role key), distinct from `RequestedByUserId`.
2. **Prepare** still validates **requester** permissions only; proposed mutation unchanged.
3. **Approve/Reject** allowed only for identities in the approver set (session + antiforgery), still **not** PAT.
4. **Commit** always runs as **requester** (or explicit executor service account with audit), re-checking requester permissions at commit time — approver identity must not replace requester for `PageService` / `ICurrentUser` during mutation.
5. **Notifications:** pending → approvers; outcomes → requester (+ optional approver copy).

This preserves: approval is oversight, not permission grant.

## Future: executor separation

Some tenants may require commit under a **system executor** (worker) while preserving audit of requester + approver. Pattern:

- Store `RequestedByUserId` and `ApprovedByUserId` on the operation.
- Commit job uses `WikiActor.ActAs(requester)` (existing pattern) so permissions match the human who prepared, not the worker process.