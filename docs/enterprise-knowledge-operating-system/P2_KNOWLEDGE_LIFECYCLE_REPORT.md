# P2.01 — Knowledge lifecycle (EKOS)

**Date:** 2026-12-05  
**Status:** Complete (stewardship slice)

## Stewardship states

`ContentGovernance.LifecycleStatus`: Draft, Current, InReview, Approved, Archived, Expired — separate from wiki `ContentStatus` (draft/publish/archive/trash).

## Publish integration

- Publish **approval requested** → `InReview` (unless already archived stewardship).
- **Published** (direct or after approve) → `Current`.
- **Rejected / withdrawn** publish request → stewardship mirrors content status (`Draft` if never published, else `Current`).

## UI

- Page meta tag for non-Current stewardship (and while publish approval is pending).
- Governance panel quick actions: submit for review, mark approved, mark current (+ mark reviewed).

## APIs

Existing `PUT /content/{id}/governance`; publish paths update governance in `PublishingService`.

## Tests

- `PublishingTests.Spaces_requiring_approval_publish_only_the_approved_snapshot` (governance lifecycle assertions)
- `ContentGovernanceTests` (unchanged manual lifecycle)