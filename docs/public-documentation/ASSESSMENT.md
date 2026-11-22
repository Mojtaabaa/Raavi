# ASSESSMENT — Public Documentation Portal

## Executive summary

Raavi already has a mature **tenant-scoped Wiki** with published-version readers, centralized authorization (`WikiAuthorizer` / `IPermissionEvaluator`), Tiptap JSON (`RaaviDocument`) with a read-only SPA renderer, tenant/host resolution, and branding hooks. **Nothing today exposes wiki content to unauthenticated visitors.** All wiki REST routes require `RaaviPolicies.AuthenticatedUser`; the SPA gates wiki routes with `meta.requires: 'user'`.

Implementing a public portal is **feasible as an extension** of Wiki + Tenancy + Identity, with new publication state, anonymous read endpoints, a dedicated SPA shell, and attachment/search integration. It must **not** reuse member ACL alone (`SpaceVisibility.Open` is *members only*). `ContentGovernance.Classification.Public` is metadata only (ADR-054) and must not be confused with internet visibility.

---

## 1. Tenancy & routing (actual)

| Area | Implementation |
|------|----------------|
| Context | `ITenantContext`, `TenantResolutionMiddleware`, `TenantResolver`, `TenantDirectory` (HybridCache) |
| Hosting | `Raavi:Hosting` — `Subdomain`, `Path` (`/t/{slug}/`), `Both`, `DefaultTenantCode`, verified custom domains (ADR-004) |
| Public bootstrap | `GET /api/v1/host/context`, `GET /api/v1/host/logo` — **AllowAnonymous** (`TenancyEndpoints`) |
| Frontend | `host` store, `core/runtime/base.ts` path prefixes, session cookies scoped to host (ADR-004) |

**Implication:** Anonymous users can resolve **which tenant** they are on without logging in. They cannot load wiki content yet.

---

## 2. Authentication & SPA routing (actual)

| Area | Implementation |
|------|----------------|
| Session | `RaaviSessionAuthentication`; unauthenticated → no `actorType=user` |
| Wiki API | `WikiEndpoints.MapWikiEndpoints` → entire group `RequireAuthorization(AuthenticatedUser)` |
| Reviewed anonymous routes | `EndpointAuthorizationTests` (~24 routes: health, host, discovery, auth flows, errors client, collaboration internal) — **no wiki** |
| SPA | `router/index.ts`: wiki under `SpaceLayout` + `requires: 'user'`; `bare: true` for `/status`, print views; `public: true` only `/status` |

**Implication:** A new **public docs route subtree** and **AllowAnonymous read API group** are required, with explicit security review listing.

---

## 3. Authorization (actual)

| Area | Implementation |
|------|----------------|
| Evaluator | `WikiAuthorizer` implements `IPermissionEvaluator` |
| Unauthenticated | `PrincipalSnapshot.None` → `not_member`; `ViewableSpaceIdsAsync` → `[]` |
| Invisible content | `PageService.LoadAsync` → `WikiErrors.ContentNotFound` (404, no enumeration) |
| ADR-012 plan | Anonymous subject, shared links, `EffectiveViewAcl`, content-scope grants — **partially implemented** (`IMPLEMENTATION_STATUS.md`) |

**Implication:** Public read needs a **separate, narrow code path** (e.g. `IPublicDocumentationAuthorizer`) that does **not** treat anonymous users as members and does **not** weaken existing member checks.

---

## 4. Wiki content model (actual)

| Entity | Notes |
|--------|--------|
| `Space` | `SpaceStatus` Active/Archived; `HomePageId`; no public flag |
| `ContentNode` | `Slug`, tree via `ContentClosure`, `ContentStatus` Current/Archived/Trashed/Draft |
| Reader body | Published `PageVersions.ContentJson` only (`PublishingService`, ADR-019) |
| Drafts | Not visible to readers; must never leak on public endpoints |
| Hierarchy | `GET /spaces/{key}/tree` (authenticated); breadcrumbs in `PageService.ToDtoAsync` |

**Implication:** Publication flags are **additive**; reader pipeline already distinguishes published vs draft.

---

## 5. Rendering (actual)

| Layer | Notes |
|-------|--------|
| Canonical | `RaaviDocument` + `EditorSchema` validation |
| SPA read | `DocumentBody.vue` → `RaaviEditor` read-only on JSON (no raw `v-html` on body) |
| Server HTML | `DocumentHtmlRenderer` + Ganss.Xss sanitizer; `GET /content/{id}/html` (authenticated) |
| Collaboration | Yjs/Hocuspocus only for editing — must stay disabled for anonymous |

**Implication:** Reuse **read-only editor** or sanitized HTML for public; no second content format.

---

## 6. Attachments (actual)

| Area | Notes |
|------|--------|
| Storage | SQL inline bytes (ADR-014; S3 deferred Phase 7b) |
| Delivery | `GET /api/v1/attachments/{id}` — authenticated; `Cache-Control: private`; CSP sandbox |
| Authorization | Via `PageService.LoadAsync` / edit checks on upload |

**Gap (critical):** No tokenized public delivery; guessing IDs must not work.

---

## 7. Search (actual)

| Area | Notes |
|------|--------|
| Smart search | `GET /api/v1/ai/search` — authenticated; `RagService` + `IViewableContentFilter` |
| Index source | `ContentIndexSource` — `ContentStatus.Current` + published version |
| OpenSearch | ADR-013; **deferred** (Phase 7c) |

**Implication:** Phase D should use **SQL discovery-style search** filtered by public corpus, or extend existing filter with `PublicDocumentationFilter` — never client-only filtering.

---

## 8. Caching (actual)

| Area | Notes |
|------|--------|
| Tenant directory | HybridCache ~30s |
| Wiki pages | No CDN-oriented public cache headers today |
| Attachments | `private, max-age=300` |

**Implication:** Public portal needs **tenant-scoped cache keys** + invalidation on publish/unpublish events (outbox or version bump).

---

## 9. Audit & activity (actual)

| Area | Notes |
|------|--------|
| Wiki events | `WikiEvents` / outbox → `content.Activity` |
| APIs | Space/tenant activity — authenticated |

**Implication:** Log publication config changes via existing audit patterns; avoid per-view audit noise.

---

## 10. Administration UX (actual)

| Area | Notes |
|------|--------|
| Space settings | `SpaceSettingsView.vue` — no public portal section |
| Branding | Tenant branding + profile/ logos (ADR-046/047) — reusable for portal logo |

---

## 11. Requirements coverage matrix

| Requirement area | Current support | Gap |
|------------------|-----------------|-----|
| Explicit public publish | None | Space/portal config + optional page flags |
| Anonymous read | Denied everywhere | Public read API + authorizer |
| Dedicated UI | AppShell only | `PublicDocsLayout` + routes |
| SEO / sitemap | Minimal (`/status` public) | New meta + `sitemap.xml` generator |
| Public search | N/A | Filtered search API |
| Safe assets | Member-only | Token + publication check |
| Default deny | Yes | Preserve; add parallel allow path |
| i18n/RTL | Yes (ADR-022) | New strings + public layout |
| Tenant isolation | Strong (RLS, ADR-005) | Must extend tests |

---

## 12. Reusable assets (build on)

1. `PageService` published-version read path and 404 semantics  
2. `DocumentBody` / editor fixtures for read-only rendering  
3. `DocumentHtmlRenderer` for optional SSR/SEO  
4. `ContentClosure` for hierarchy, breadcrumbs, tree filtering  
5. `TenantResolver` + custom domains for `docs.customer.com`  
6. `HybridCache` patterns with tenant-prefixed keys  
7. Wiki outbox for index/cache invalidation hooks  
8. `EndpointAuthorizationTests` pattern for anonymous allow-list  

---

## 13. Phase A conclusion

**Recommendation:** Proceed to Phase B after PO approval, with **ADR-058** capturing public authorization, URL strategy, and attachment tokens. Do not implement anonymous access by granting `AllMembers`-style pseudo-access or by creating fake user records.
