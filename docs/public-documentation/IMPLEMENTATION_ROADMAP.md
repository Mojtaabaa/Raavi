# IMPLEMENTATION ROADMAP — Phases B–F

**Gate:** PO approves Phase A+ docs (this revision) → start Phase B.

Phase A ✅ assessment. Phase A+ ✅ publication version, HMAC, cache, Q1–Q6 decisions.

---

## Phase B — Publication foundation (proposed scope)

**Goal:** Backend can answer “is this page public?” and return published JSON for one page + public nav — no SPA, no attachments stream, no search yet (those are D with shared authorizer).

| # | Deliverable | Notes |
|---|-------------|-------|
| B1 | **ADR-058 Accepted** + README index | Copy decisions from this package |
| B2 | **Schema** | `PublicDocumentationPolicy` (tenant settings or config row), `SpacePublicPortal`, `PagePublicSettings`; RLS + `TenantIsolationModelTests` |
| B3 | **Config** | `Raavi:PublicDocumentation:*` in `sandbox/config` + `sandbox-defaults/config` (signing key env only) |
| B4 | **`IPublicReadAuthorizer`** | Implements PUBLICATION_MODEL algorithm; unit tests |
| B5 | **`PublicDocumentationService`** | Load page by slug; `CurrentVersionId` body; breadcrumb/nav public set |
| B6 | **API** | `GET portal config`, `GET page`, `GET navigation`; `MapPublicDocsEndpoints` |
| B7 | **Outbox + `PortalRevision`** | Bump on settings/unpublish/archive hooks |
| B8 | **`ITenantCache` integration** | Page + nav keys; invalidation helpers |
| B9 | **Tests** | `PublicDocumentationTests`: 404 matrix, cross-tenant, restrictions block, draft not exposed, unpublish revokes cache |
| B10 | **`EndpointAuthorizationTests`** | Register public GET allow-list |

**Explicitly NOT in Phase B:** attachment GET, search, sitemap, admin UI, SPA, preview token.

**Exit:** `dotnet test` green; manual anonymous `curl` for page+nav.

---

## Phase C — Public experience (SPA)

Routes `/docs/**`, `PublicDocsLayout`, `DocumentBody`, i18n fa/en, FE tests (no AppShell).

**Exit:** Manual read of one public space.

---

## Phase D — Assets & search

| Item | Deliverable |
|------|-------------|
| D1 | `PublicAttachmentTokenService` + `GET /attachments/{token}` |
| D2 | `PublicSearchService` + tests |
| D3 | Cache hardening for attachments/search per SECURITY_MODEL |
| D4 | Security regression suite (IDOR, version change) |

**Exit:** Requirements §14 backend attachment/search tests.

---

## Phase E — Administration & SEO

Space portal UI, per-page public toggle + warnings, copy URL, indexing, preview token, sitemap/robots/meta, audit events.

---

## Phase F — Stabilization

Perf smoke, user guide fa, `WIKI_API.md`, full regression, `IMPLEMENTATION_STATUS.md`.

---

## Suggested sequencing

| Sprint | Focus |
|--------|--------|
| 1 | B1–B6 |
| 2 | B7–B10 |
| 3 | C |
| 4 | D |
| 5 | E–F |

---

## Dependencies

OpenSearch (7c) → SQL search in D. S3 (7b) → same token gate before pre-signed URL extension.

---

## Definition of Done

Requirements §17; verified in Phase F.
