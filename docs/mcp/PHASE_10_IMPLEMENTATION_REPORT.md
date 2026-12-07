# MCP Phase 10 — publish and page restrictions

**Date:** 2026-12-07  
**ADR:** ADR-061 agent operations

## Scope

| Item | Detail |
|------|--------|
| Backend ops | `wiki.page.publish`, `wiki.page.restrictions.set` |
| MCP tools | `publish_page`, `set_page_restrictions` (KnowledgeEditor profile) |
| Approval UI | Structured previews in Agent operation approvals |
| Tests | `WikiPagePublishAgentOperationTests`, `WikiPageRestrictionsSetAgentOperationTests`, MCP profile assertions |

## Behavior

- **Publish:** Normalizes draft revision from live draft; commit calls `PublishingService.PublishAsync` (requires `CanPublish`).
- **Restrictions:** Replaces view/edit subject lists (`User` / `Group` UUIDs); preview shows before/after; commit uses `PageService.ReplaceRestrictionsAsync`.

## Operator notes

- Approvals remain user-scoped; agents only **prepare** via PAT.
- Restriction op does not accept `AllMembers` subjects.

## Deferred

- Phase **11:** MCP OAuth for remote clients (ADR-060 addendum).