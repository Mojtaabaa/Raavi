# API DESIGN — Public Documentation Portal (proposed)

**Status:** Finalized for Phase B implementation (names may adjust minimally during coding).

Prefix: **`/api/v1/public/docs`** · `AllowAnonymous` · GET/HEAD only · rate-limited · `RequireHostKind(Tenant)` (or verified docs host).

---

## Discovery & config

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/spaces` | Spaces with `SpacePublicPortal.Enabled` |
| GET | `/spaces/{spaceKey}` | Portal chrome config + `portalRevision` |
| GET | `/spaces/{spaceKey}/navigation` | Tree of **explicitly public** pages only |

---

## Pages

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/spaces/{spaceKey}/pages/{slug}` | Reader DTO: title, `body` (Raavi JSON), breadcrumbs, `versionId` (`CurrentVersionId`), attachment URLs with tokens, SEO meta |
| HEAD | same | `ETag`: `{versionId}:{portalRevision}:{publicSettingsRowVersion}` |
| GET | `/spaces/{spaceKey}/pages/{slug}/html` | Sanitized HTML (crawlers); same authorizer |

**404** uniform for wrong tenant, disabled portal, `IsPublic = false`, draft/archived/trashed, missing published version.

**Draft isolation:** handler never queries `PageDrafts`.

**Wiki republish:** when `CurrentVersionId` changes, `ETag` changes; clients revalidate.

---

## Attachments

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/attachments/{token}` | Stream after [token validation](./SECURITY_MODEL.md#attachment-tokens-hmac--v1-specification) |

Query: `?disposition=attachment` for download filename.

Member route `GET /api/v1/attachments/{guid}` remains authenticated.

---

## Search

| Method | Route | Query | Description |
|--------|-------|-------|-------------|
| GET | `/spaces/{spaceKey}/search` | `q`, `locale?`, `limit` | Title + published body (SQL); ids prefiltered by authorizer |

`Cache-Control: private` recommended.

---

## SEO

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/robots.txt` | Disallow when tenant/portal off |
| GET | `/sitemap.xml` | `IsPublic` && `AllowSearchIndexing` only |

---

## Admin / member APIs (authenticated — Phase B/E)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| GET/PUT | `/spaces/{key}/public-portal` | Administer space | Portal shell settings |
| GET | `/spaces/{key}/public-pages` | Administer | Matrix: wiki state + `IsPublic` + restrictions blocker |
| PUT | `/content/{id}/public-settings` | Administer + wiki published page | Set `IsPublic`, indexing, meta |
| POST | `/spaces/{key}/public-portal/preview-token` | Admin | Phase E preview |

Permissions: `SpaceRights.CanAdminister`; public toggle may also require `CanPublish` when page has no `CurrentVersionId` (UI blocks).

---

## DTO principles

- Expose `versionId` for debugging/ETag only; URLs use slugs.  
- Never expose: drafts, restrictions detail, governance classification, internal ids in URLs, activity, collab state.  
- Breadcrumbs: public ancestors only.

---

## Frontend

`publicDocsApi.ts` with path-prefix awareness (ADR-045).
