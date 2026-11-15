# SECURITY MODEL — Public Documentation Portal

## Threat model summary

| Threat | Mitigation |
|--------|------------|
| Cross-tenant data leak | `ITenantContext` + RLS; tenant from host only; token payload `tid` must match resolved tenant |
| IDOR on pages/attachments | `IPublicReadAuthorizer`; attachment HMAC + live republication check |
| Enumeration of private pages | Uniform **404** for unpublished / forbidden |
| XSS in public HTML | Sanitized renderer; CSP on public layout |
| Open redirect | Allow-list; no unvalidated `redirect` query params |
| Cache poisoning / stale public data | Tenant-scoped keys; `PortalRevision`; purge on unpublish (see caching) |
| Host header attacks | ADR-004 resolution; reject unknown hosts |
| Rate abuse | Per-IP + per-tenant limits on `/api/v1/public/docs/*` |
| Auth bypass | Separate endpoint group; `EndpointAuthorizationTests` |
| Draft leak | Never read `PageDrafts`; only `CurrentVersionId` |
| Token replay / swap | HMAC, expiry, version binding, republication check on every GET |
| Cross-tenant token reuse | `tid` in payload + tenant-scoped signing purpose |

---

## Authorization: two parallel worlds

### World A — Members (unchanged)

`WikiAuthorizer` + session; all existing wiki routes require `AuthenticatedUser`.

### World B — Public readers (new)

- No session; no synthetic user or membership.  
- `IPublicReadAuthorizer` implements [PUBLICATION_MODEL.md](./PUBLICATION_MODEL.md) algorithm.  
- Attachments only via signed tokens (below).

---

## Attachment tokens (HMAC) — v1 specification

### Goals

- URLs are not guessable (`/attachments/{guid}` remains member-only).  
- Tampering, cross-tenant reuse, and replay outside TTL fail closed.  
- **Unpublish**, archive, trash, portal disable, or **wiki republish** (`CurrentVersionId` change) revoke access even if an old URL is cached.

### Secret material

- Configuration: `Raavi:PublicDocumentation:AttachmentSigningKey` (256-bit secret in `sandbox/secrets`, mirrored in env `RAAVI_*`).  
- Signing: **HMAC-SHA256** with purpose prefix `Raavi.PublicDocs.Attachment.v1` (+ optional per-tenant pepper `tid` in AAD).  
- Same pattern family as webhook signatures (see ADR-036); **not** embedded in query strings on member routes.

### Payload (canonical UTF-8, before signature)

Pipe-delimited fixed field order (reject unknown extra segments):

```
v1|{tenantId:N}|{attachmentId:N}|{contentId:N}|{pageVersionId:N}|{expUnix}
```

| Field | Role |
|-------|------|
| `tenantId` | Must equal `ITenantContext.Tenant.TenantId` |
| `attachmentId` | `Attachments.Id` |
| `contentId` | Page `ContentNode.Id` referencing the attachment |
| `pageVersionId` | `ContentNode.CurrentVersionId` at token mint time |
| `exp` | Unix seconds; max TTL **7 days** (configurable cap); minted TTL default **24 h** for inline images |

### Wire format

`base64url(payload) + "." + base64url(hmac_sha256(secret, payload))`

Token appears only in public page JSON as `/api/v1/public/docs/attachments/{token}`.

### Minting (page GET)

1. Authorizer confirms page is public.  
2. Parse `CurrentVersionId` body JSON; collect attachment ids referenced by the document manifest (existing attachment extractor).  
3. Mint one token per attachment in that version.

### Validation (attachment GET) — order matters

1. Parse token; verify HMAC and `exp >= now`.  
2. `tid` matches current tenant.  
3. Load attachment row under tenant RLS; ensure `ContentId` matches payload.  
4. **Republication check:**  
   - `PagePublicSettings.IsPublic` and `ContentStatus.Current`.  
   - `ContentNode.CurrentVersionId == pageVersionId` from token (**strict**). If the wiki published a newer version, old tokens **404** even if the file still exists.  
   - Optionally verify attachment id still appears in that version’s JSON (defense in depth).  
5. Stream bytes; set `Content-Type` from stored media type; `Content-Disposition: inline` or `attachment` per query flag.

### Replay note

Within TTL, replay of the same token is **allowed** (normal browser/cache behavior). Risk is bounded by short TTL, version binding, and republication check on each request (do not serve attachment bytes from cache without re-running steps 3–4 unless using `private` cache — see caching).

---

## Search

- SQL query restricted to content ids from `IPublicReadAuthorizer.GetPublicPageIdsAsync(spaceId)`.  
- Snippets only from `PageVersions` tied to `CurrentVersionId`.  
- No smart search / RAG / AI on anonymous routes.

---

## SEO vs access

| Control | Meaning |
|---------|---------|
| `IsPublic` + authorizer | Anonymous may read |
| `AllowSearchIndexing` | `sitemap.xml`, `robots` allow, full OG tags |

Public + `noindex` supported. Sitemap excludes non-public and `AllowSearchIndexing = false`.

---

## Public HTTP caching (security-first)

Uses existing `ITenantCache` / `HybridCache` (`CacheKeys.Tenant(tenantId, key)`).

### Cache key structure

All keys **must** include:

- `tenantId` (via `ITenantCache.Scoped`)  
- `portalRevision` (space or tenant stamp)  
- For pages: `spaceKey`, `slug`, `currentVersionId:N`  
- For nav: `spaceKey`, `portalRevision`  
- For search: `spaceKey`, `portalRevision`, normalized `q` hash  

**Never** key only by slug or attachment id.

### HTTP response headers

| Resource | `Cache-Control` (anonymous) | Notes |
|----------|----------------------------|-------|
| Page JSON/HTML | `public, max-age=60` + strong `ETag` | Short edge TTL; `ETag` includes version id |
| Navigation | `public, max-age=120` | Invalidates on `portalRevision` bump |
| Search | `private, no-store` or `max-age=30` | Prefer **private** when snippets sensitive |
| Attachment bytes | `private, max-age=300` + `ETag` on `{attachmentId}:{pageVersionId}` | Revalidate republication every request at app layer even if CDN caches |
| 404 | `no-store` | Prevent negative caching of transient state |

Set `Vary: Host` when subdomain and custom docs host coexist (ADR-004).

### Invalidation triggers

Bump `PortalRevision` or call `ITenantCache.RemoveAsync` prefixes on:

- `IsPublic` true → false (unpublish)  
- Space portal disabled  
- Page archive / trash / purge  
- Wiki publish changing `CurrentVersionId` (page + attachment tokens)  
- Portal branding/homepage/nav settings change  

**Unpublish rule:** before returning 404, remove page/nav/search keys for that tenant+space; do not serve stale L1/L2 after revoke (remove beats TTL).

### Attachment & search cache control

- Do not use a shared “attachment by id” cache without tenant + version in the key.  
- Search: default **no CDN caching**; in-process cache TTL ≤ 30 s and keyed by `portalRevision`.

---

## Audit

Authenticated only: portal enable/disable, page public publish/unpublish, indexing changes, homepage change.  
No per-view audit rows for anonymous traffic.

---

## Compliance with workspace rules

TenantId never from client input. Foreign-tenant → 404. New routes in security review list.
