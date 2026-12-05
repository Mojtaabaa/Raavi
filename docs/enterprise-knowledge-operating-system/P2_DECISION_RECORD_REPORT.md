# EKOS-3.1 — Decision / incident records (P2.09)

**Date:** 2026-12-05  
**Status:** Complete

## Approach

Structured **pages** from global system templates (`decision-record`, `incident-record`) — no separate entity tables. `ContentGovernance.RecordKind` set at create-from-template; lifecycle starts **Draft**.

## API

- `GET /api/v1/knowledge-records?kind=Decision|Incident` (+ optional `spaceKey`, `lifecycleStatus`) — ACL-filtered list
- `POST /api/v1/admin/knowledge-records/backfill` — heuristic heading match for legacy pages (tenant admin)

## UI

- `/decisions`, `/incidents` — `KnowledgeRecordsHubView.vue`
- Create → `page-create?systemTemplate=decision-record|incident-record`
- Governance panel shows record type; **Relationships** + Jira panels link to other pages/issues

## Tests

- `KnowledgeRecordRegisterTests`, `KnowledgeRecordHeadingMatcherTests`
- `frontend/tests/knowledge-records.test.ts`