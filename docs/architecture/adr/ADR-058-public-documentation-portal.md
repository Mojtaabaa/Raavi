# ADR-058: Public documentation portal (anonymous read-only wiki)

**Status:** Accepted (Phase B foundation, 2026-11-13)  
**Date:** 2026-11-13  
**Supersedes:** none  
**Extends:** ADR-004, ADR-012, ADR-019, ADR-022, ADR-023, ADR-045, ADR-054

## Context

Raavi Wiki serves authenticated members with ACL-enforced spaces and pages. Product documentation, help centers, and public API guides need **anonymous read-only** access on a **dedicated UI** without weakening tenant isolation or exposing drafts.

ADR-012 defines member permissions; ADR-019 defines drafts (`PageDrafts`) vs reader snapshots (`ContentNode.CurrentVersionId` → `PageVersions`). ADR-054 governance classification must not be confused with internet publication.

Phase A assessment: no anonymous wiki endpoints today; reuse wiki content storage and `DocumentBody` rendering.

## Decision

### 1. Publication model

- **Tenant** may enable public documentation (killswitch + defaults in config).
- **Space** `SpacePublicPortal.Enabled` opens the portal **shell only** — it does **not** publish pages.
- **Page** `PagePublicSettings.IsPublic` is **explicit**, default **false**, **no inheritance** from parents.
- **Orthogonal** to `WikiAuthorizer`, View restrictions (restrictions **deny** public by default), and `ContentGovernance.Classification`.
- **Lifecycle:** archive, trash, unpublish (`IsPublic = false`), or disable portal → **immediate** anonymous 404.

### 2. Published version (ADR-019)

- Anonymous readers receive `PageVersions.ContentJson` for `ContentNode.CurrentVersionId` only.
- **Never** read `PageDrafts` or unpublished draft nodes (`ContentStatus.Draft`).
- Wiki **Publish** updates public-visible body when `IsPublic` remains true; draft edits do not.
- **No** separate public version table.

### 3. Authorization

- **`IPublicReadAuthorizer`** for World B; **no** synthetic user or membership.
- Existing **`WikiAuthorizer`** unchanged for World A.
- New **`/api/v1/public/docs`** route group: GET/HEAD, `AllowAnonymous`, rate-limited, tenant-resolved host/path.

### 4. Attachments

- Member `GET /attachments/{guid}` unchanged.
- Public uses **`GET /api/v1/public/docs/attachments/{token}`** with HMAC-SHA256 token:

  `v1|{tenantId}|{attachmentId}|{contentId}|{pageVersionId}|{exp}`

- Secret: `Raavi:PublicDocumentation:AttachmentSigningKey` (env/sandbox secrets).
- On each request: verify signature, expiry, tenant, `IsPublic`, `ContentStatus.Current`, and **`CurrentVersionId == pageVersionId`**.

### 5. Caching

- Use **`ITenantCache`** (`t:{tenantId}:…`) with keys including `portalRevision` and `currentVersionId`.
- Purge on unpublish, portal disable, wiki republish, archive/trash.
- Attachments: conservative caching; republication check every request.
- Search: `private` / short TTL.

### 6. UI & routing

- SPA routes under `/docs/…` with **`meta.bare`** — no `AppShell`.
- Path and subdomain addressing per ADR-004/045.

### 7. SEO

- `AllowSearchIndexing` independent of `IsPublic`.
- `sitemap.xml` / `robots.txt` on public group include only eligible pages.

### 8. Audit & outbox

- Authenticated audit for portal and public publish/unpublish.
- Outbox events for cache invalidation (`wiki.public.*`).
- No audit row per anonymous page view.

### 9. Deferred (not v1)

- Bulk / inherit-from-ancestor publish modes.
- Anonymous feedback POST.
- Public comments.
- OpenSearch-backed public search (SQL until Phase 7c).

## Alternatives considered

| Alternative | Rejected because |
|-------------|------------------|
| Reuse wiki endpoints with optional auth | Weakens `AuthenticatedUser` boundary; hard to test |
| `PublishEntireSpace` on portal enable | Violates default-deny and explicit page publish |
| Public read of draft or “latest save” | Breaks ADR-019; leaks in-progress content |
| Unguessable attachment GUIDs for anonymous | IDOR risk without live ACL check on every byte |
| Separate public JSON schema | Duplicates editor contract (ADR-010) |

## Consequences

- New `content` tables: `SpacePublicPortal`, `PagePublicSettings` (+ optional tenant policy row).
- `EndpointAuthorizationTests` and security review must list every public route.
- Attachment URLs in public JSON are tokens with TTL; **break** after wiki republish until page re-fetched.
- Administrators need clear UI separation: wiki publish vs public publish.
- When OpenSearch (7c) ships, public search must still prefilter ids in SQL or index a **public** facet fed only by outbox — never filter-only in the browser.

## References

- Design package: `docs/public-documentation/`
- ADR-019 Versioning and Publishing
- ADR-012 Permission and ACL
- ADR-054 Content governance metadata
