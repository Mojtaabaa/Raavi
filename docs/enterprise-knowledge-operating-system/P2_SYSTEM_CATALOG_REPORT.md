# EKOS-3.3 — System / service catalog (P2)

**Date:** 2026-12-05  
**Status:** Complete

## Approach

Same pattern as decision/incident registers: global **`system-catalog`** template, `ContentGovernance.RecordKind = System`, filtered list via `GET /api/v1/knowledge-records?kind=System`.

## Template sections

Overview, Owners, APIs, Dependencies, Operations, SLAs, Related Content.

## UI

- `/systems` — `KnowledgeRecordsHubView` (tab alongside decisions/incidents)
- Nav **More → System catalog**, command palette, breadcrumbs
- Create → `page-create?systemTemplate=system-catalog`

## Backfill

`KnowledgeRecordHeadingMatcher.SystemHeadings` included in admin backfill counts (`systemTagged`).

## Tests

- `KnowledgeRecordHeadingMatcherTests.System_catalog_sections_infer_System_kind`