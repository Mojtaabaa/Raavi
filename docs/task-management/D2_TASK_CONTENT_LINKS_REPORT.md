# D2 — Task↔content multi-links (Stage D)

## Delivered

- **ADR-059** — `TaskContentLinks` table (not KnowledgeRelationships); primary dual-write with `WorkTask.ContentId`.
- Migration `TaskContentLinksD2` + backfill + RLS.
- API: list/add/make-primary/remove (see `WIKI_API.md`).
- **Related pages** panel in the task editor; page **Related tasks** includes secondary links.

## Verification

- `TaskTests.Task_content_links_support_secondary_pages_and_primary_sync`
- `TaskTests.Content_tasks_list_requires_page_view_and_returns_linked_tasks_only` (unchanged + secondary case)