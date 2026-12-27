# P2.03c — Search UI + workflow conditions on page fields

**Status:** shipped (2026-12-06)  
**Depends on:** P2.03b (custom fields, `cf` search)

## Deliverables

| Area | Change |
|------|--------|
| Wiki search UI | Space picker in `SearchView` facets; shareable query (`spaces`, `cf`, facet params) |
| Workflows | `WfField.PageCustomField`; value `{fieldGuid}\|{compare}`; engine uses `PageCustomFieldRules` |
| Designer (P3.04 slice) | Field-specific condition values (content type, task enums, page field pickers) |
| Tests | `WorkflowTests` domain + integration; existing `PageCustomFieldTests` unchanged |

## Deferred

- Smart-search / OpenSearch indexing of custom field values (still P2.03 gap)

## Verification

```text
cd backend && dotnet test Raavi.slnx --filter "FullyQualifiedName~WorkflowTests|PageCustomFieldTests"
cd frontend && npm run build && npm test -- --run tests/locales.test.ts tests/workflows.test.ts
```