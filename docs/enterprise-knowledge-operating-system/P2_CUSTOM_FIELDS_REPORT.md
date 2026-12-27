# P2.03 — Custom fields / content types (report)

**Status:** v1.1 shipped (2026-12-06) — required fields + wiki search filters  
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

## P2.03c (2026-12-06)

- Wiki search: space picker in facets; URL query for `spaces` / `cf`.
- Workflows: `PageCustomField` condition field. See `P2_03C_REPORT.md`.

## P2.03b (2026-12-06)

- Schema field flag `required`; publish / scheduled publish / approval publish return `page_fields.required_missing` when empty.
- `GET /search` accepts repeated `cf=fieldId:value` (AND, SQL path); wiki search UI when one space is selected.
- i18n + ErrorHelp + `WIKI_API.md`; user guide § page fields.

## Deferred

- Content-type-specific schemas (only `page` today)
- Smart search / OpenSearch indexing of custom field values
- Conditional visibility; import/export of schemas across spaces

## Verification

```text
cd backend && dotnet test Raavi.slnx --filter FullyQualifiedName~PageCustomFieldTests
cd frontend && npm run build && npm test
```