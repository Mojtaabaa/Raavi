# TARGET ARCHITECTURE — Public Documentation Portal

## Principles

1. **Extend** `Raavi.Wiki` — no parallel wiki engine or alternate JSON schema.  
2. **Default deny**; space portal enable ≠ page exposure.  
3. **Explicit per-page** `IsPublic`.  
4. **Backend enforcement** on every public route.  
5. **Dedicated SPA shell** — no authenticated `AppShell`.  
6. **Reader snapshot = `ContentNode.CurrentVersionId`** (ADR-019); drafts never exposed.  
7. **Publication ⊥ ACL ⊥ classification** (ADR-012, ADR-054).  
8. **Indexing ≠ anonymous access.**

---

## Logical architecture

```
                    ┌─────────────────────────────────────┐
                    │  Browser (anonymous)                 │
                    └──────────────┬──────────────────────┘
                                   │ HTTPS
          ┌────────────────────────┼────────────────────────┐
          │  SPA — PublicDocsLayout (bare routes /docs/…)   │
          │    GET /api/v1/public/docs/*                    │
          └────────────────────────┬────────────────────────┘
                                   │
          ┌────────────────────────▼────────────────────────┐
          │  Raavi.Api                                      │
          │    TenantResolutionMiddleware (existing)        │
          │    MapPublicDocsEndpoints() — AllowAnonymous     │
          │    Rate limiting (public read group)            │
          └────────────────────────┬────────────────────────┘
                                   │
     ┌─────────────────────────────┼─────────────────────────────┐
     │ Raavi.Wiki (extended)        │                             │
     │  PublicDocumentationService  │                             │
     │  IPublicReadAuthorizer       │                             │
     │  PublicAttachmentTokens      │                             │
     │  PublicSearchService         │                             │
     │  PageVersions (read)         │                             │
     └─────────────────────────────┴─────────────────────────────┘
                                   │
                         SQL Server (content.* + portal tables)
```

---

## Module boundaries

| Component | Location | Depends on |
|-----------|----------|------------|
| `IPublicReadAuthorizer` | `Raavi.Application.Abstractions` | Tenancy |
| `PublicDocumentationService` | `Raavi.Wiki.Application` | Wiki DbContext |
| `PublicAttachmentTokenService` | `Raavi.Wiki.Application` | HMAC config |
| `PublicDocsEndpoints` | `Raavi.Wiki.Api` | Services above |
| Portal persistence | `Raavi.Wiki.Persistence` | `ITenantOwned` |
| `PublicDocsLayout` | `frontend/src/modules/public-docs` | `DocumentBody`, i18n |

---

## URL & host strategy

| Mode | Base |
|------|------|
| Subdomain | `https://{tenant}.example.com/docs/{spaceKey}/{pageSlug}` |
| Path (ADR-045) | `https://{systemHost}/t/{slug}/docs/{spaceKey}/{pageSlug}` |

Optional docs-only verified custom domain (ADR-004) → same tenant, public routes only.

---

## Data (high level)

- `content.SpacePublicPortal` — portal shell; **does not** imply page publication.  
- `content.PagePublicSettings` — `IsPublic`, SEO flags, audit timestamps.  
- No `PublicVersionId` — use `Content.CurrentVersionId`.

---

## Rendering path (anonymous)

1. `GetPageAsync(spaceKey, slug)` → authorizer.  
2. Load `PageVersions.ContentJson` for `CurrentVersionId`.  
3. Mint attachment tokens bound to that version id.  
4. DTO: title, body, breadcrumbs (public-only), optional `updatedAt` per portal flag, SEO meta.  
5. SPA: `DocumentBody` read-only; no collab/AI/comments.

---

## Caching (summary)

Detail: [SECURITY_MODEL.md](./SECURITY_MODEL.md#public-http-caching-security-first).

- `ITenantCache` keys: `pub:page:{space}:{slug}:v{versionId}:pr{portalRevision}`.  
- Invalidation via `PortalRevision` increment + targeted `RemoveAsync` on unpublish/archive/wiki publish.  
- Attachments: republication check always; conservative `Cache-Control`.

---

## Integration

- **Outbox:** `wiki.public.page_published`, `wiki.public.page_unpublished`, `wiki.public.portal_updated` → cache bump worker (same transaction as settings change).  
- **Branding:** tenant defaults when portal logo null.  
- **i18n:** ADR-022.

---

## Explicit non-goals (v1)

Anonymous edit/upload, Yjs, public comments, OpenSearch (SQL search only), arbitrary JS/CSS injection, space-wide auto-publish.
