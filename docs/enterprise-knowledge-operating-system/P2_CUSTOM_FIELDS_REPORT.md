# P2.03 — Custom fields / content types (report)

**Status:** v1 shipped (2026-12-06)  
**Roadmap:** `docs/product/MASTER_ROADMAP_EKOS.md` P2.03

## Scope

Shared metadata for wiki **pages** in a space, reusing database field typing (`DbColumn` / `DatabaseRow.Normalise`).

| Layer | Deliverable |
|-------|-------------|
| Domain | `SpacePageFieldSchema`, `ContentPageCustomFields`; shared `DbColumnSchema` builder |
| API | `GET/PUT /spaces/{key}/page-fields` (admin, If-Match); `GET/PUT /content/{id}/custom-fields` (view / edit) |
| DB | Migration `20261206091319_PageCustomFields`, RLS on both tables |
| UI | Space settings tab **Page fields**; panel on page view (read) and draft editor (edit) |
| Tests | `PageCustomFieldTests` |

## Deferred

- Content-type-specific schemas (only `page` today)
- Search/filter by custom field values
- Required-field rules and conditional visibility
- Import/export of field definitions across spaces

## Verification

```text
cd backend && dotnet test Raavi.slnx --filter FullyQualifiedName~PageCustomFieldTests
cd frontend && npm run build && npm test
```