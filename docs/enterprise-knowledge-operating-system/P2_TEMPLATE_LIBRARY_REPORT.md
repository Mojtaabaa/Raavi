# P2.02 — Template library (EKOS)

**Date:** 2026-12-05  
**Status:** Complete

## Scope

- **Categories** on page templates (built-in + custom identifiers), grouped lists in space settings and the new-page template picker.
- **Version history** for space-managed templates: snapshot on each PUT (max 30), list + restore with If-Match (system templates cannot be restored).

## Backend

- `Template.Category`, `TemplateCategories`, migration `TemplateLibraryCategoryRevisions`.
- `content.TemplateRevisions` with tenant RLS.
- `GET /templates/{id}/revisions`, `POST /templates/{id}/revisions/{revision}/restore` (ManageTemplates).
- System seeds (`KnowledgeSystemTemplates`) get category via `TemplateCategories.ForSystemKey`.

## Frontend

- `SpaceSettingsView`: category on create/edit, filter, grouped list, version history dialog.
- `PageEditView`: template picker labels by category + system template i18n (meeting minutes, system catalog).
- `templateCategories.ts` + vitest.

## Tests

- `TemplateLibraryTests` (category, system categories, restore + If-Match)
- `KnowledgeSystemTemplateTests` (category on decision template)

## Docs

- `WIKI_API.md` revision endpoints; Persian user guide (templates section); `MASTER_ROADMAP_EKOS.md` P2.02 done.