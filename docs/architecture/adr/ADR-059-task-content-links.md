# ADR-059 — Task↔content links (Stage D2)

## Status

Accepted — Enterprise Task Management Stage D2

## Context

ADR-026 / ADR-056 store a single optional `Tasks.ContentId` (primary related page). KnowledgeRelationships (ADR-055) models Content↔Content only; we rejected `TargetKind=Task` on that table to avoid mixing graph semantics (page panel, discovery) with executable work items.

## Decision

1. Add **`content.TaskContentLinks`**: many pages per task, typed edge (`RelationshipType` reuses ADR-055 built-in names).
2. **`IsPrimary`**: at most one per task; mirrors and drives `WorkTask.ContentId` (dual-write on create/update/make-primary/remove).
3. Secondary links require **Edit** on the task space + **View** on the target page; invisible pages are omitted from lists (404 semantics).
4. Page “Related tasks” queries union primary `ContentId` and secondary links.
5. **Not** stored in KnowledgeRelationships; cross-discovery of task edges can follow in OpenSearch/SQL later.

## Consequences

New API under `/tasks/{id}/content-links`. Task editor gains a related-pages section. Migrations backfill primary links from existing `ContentId`.