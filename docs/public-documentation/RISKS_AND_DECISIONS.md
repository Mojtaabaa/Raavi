# RISKS AND DECISIONS — Public Documentation Portal

**Phase A+ gate:** Architecture direction approved 2026-11-13. Decisions below are **final for Phase B** unless marked *Deferred*.

---

## Locked decisions

| ID | Decision | Status |
|----|----------|--------|
| D1 | Separate `/api/v1/public/docs` group | **Accepted** |
| D2 | No fake anonymous user; `IPublicReadAuthorizer` | **Accepted** |
| D3 | View restrictions block public (no ACL bypass) | **Accepted** |
| D4 | **Explicit per-page only**; space enable ≠ auto-publish; **no parent inheritance** | **Accepted** |
| D5 | URLs: `spaceKey` + `pageSlug` | **Accepted** |
| D6 | Raavi JSON in SPA; optional sanitized HTML for SEO | **Accepted** |
| D7 | Attachment HMAC tokens (v1 payload in SECURITY_MODEL) | **Accepted** |
| D8 | `AllowSearchIndexing` ≠ `IsPublic` | **Accepted** |
| D9 | Optional docs host via verified custom domain | **Accepted** |
| D10 | **ADR-058** records this architecture | **Proposed → accept at B start** |
| D11 | Anonymous body = `CurrentVersionId` / ADR-019; no draft | **Accepted** |
| D12 | Strict token `pageVersionId` must match current published pointer | **Accepted** |

---

## Open questions — resolved

### Q1 — Public portal on path-addressed workspaces (ADR-045)?

| | |
|--|--|
| **Options** | (A) Yes: `/t/{slug}/docs/...` on system host. (B) Subdomain-only. (C) Separate docs host only. |
| **Pros A** | Single origin deployments; matches existing path tenancy. |
| **Cons A** | Cookie/session isolation discipline; SPA must use `prefixed()` for API. |
| **Security** | Low if public routes use `meta.bare` and APIs use tenant resolution from path segment (not client-supplied tenant id). |
| **Cost** | Low — routing + tests. |
| **Recommendation** | **(A) Yes** with explicit FE tests for path mode; same authorizer. |

**Decision: Accepted (A).**

---

### Q2 — `PublishEntireSpace` / inheritance modes in v1?

| | |
|--|--|
| **Options** | (A) Defer entirely. (B) Inherit from published ancestor. (C) One-click publish all current pages. |
| **Pros B/C** | Faster onboarding for large manuals. |
| **Cons B/C** | High risk of accidental exposure; conflicts with PO rule “private child stays private” (B) and “space enable ≠ auto publish” (C). |
| **Security** | **High** for B/C — single mis-click exposes corpus. |
| **Cost** | Medium for bulk publish UI + jobs. |
| **Recommendation** | **(A) Defer**; not in v1 scope. Future ADR if bulk tooling needed with typed confirmation + audit. |

**Decision: Deferred (not v1). Explicit per-page only (D4).**

---

### Q3 — Show last updated / author on public pages?

| | |
|--|--|
| **Options** | (A) Show `PageVersion.CreatedAt` + contributor display names. (B) Date only. (C) Hidden by default, portal flag `ShowLastUpdated`. (D) Never show. |
| **Pros A** | Trust, freshness signal for docs. |
| **Cons A** | Slight PII (display names); may reveal inactive contributors. |
| **Security** | Low — only public pages; names already in published version metadata for members. |
| **Cost** | Low — reuse version contributor query. |
| **Recommendation** | **(C)** default **on** for date; **author list off** by default; space portal can enable contributor line. |

**Decision: Accepted (C)** — `ShowLastUpdated` (default true), `ShowContributors` (default false).

---

### Q4 — Public feedback widget?

| | |
|--|--|
| **Options** | (A) v1 anonymous POST. (B) mailto link only. (C) defer. |
| **Security** | (A) spam/abuse; needs moderation and CSRF on POST. |
| **Cost** | High for (A). |
| **Recommendation** | **(C) Out of scope v1.** Optional `FooterMarkdown` link. |

**Decision: Deferred.**

---

### Q5 — Rate limit thresholds?

| | |
|--|--|
| **Options** | (A) 60/min/IP/tenant. (B) 120. (C) configurable only, no default. |
| **Security** | Too high → scraping; too low → CDN/user pain. |
| **Cost** | Low — reuse ASP.NET rate limiter. |
| **Recommendation** | **(A)** default; `Raavi:PublicDocumentation:RateLimitPerMinute` in both sandbox config files. |

**Decision: Accepted (A).**

---

### Q6 — `hreflang` with mixed-language pages?

| | |
|--|--|
| **Options** | (A) hreflang only when portal lists multiple supported locales **and** paired public pages exist. (B) Always from content language heuristics. |
| **Security** | Low. |
| **Cost** | Medium for (A) pairing model. |
| **Recommendation** | **(A)** for v1; single-locale portals omit hreflang. |

**Decision: Accepted (A).**

---

## Risks (updated)

| Risk | L | I | Mitigation |
|------|---|---|------------|
| Stale cache after unpublish | M | H | `PortalRevision`; remove keys; `no-store` on 404; tests |
| Old attachment token after wiki publish | M | H | Strict `pageVersionId` check; short TTL |
| Admin confuses governance Public vs portal | H | M | UI copy + ADR-058 cross-ref ADR-054 |
| Path-mode session bleed | M | M | Bare public layout; no member API without auth |
| Search snippet leak | L | H | SQL id filter only |
| Scope creep | M | M | Phase gates |

---

## Approval record

| Role | Phase A direction | Phase A+ decisions | Phase B start |
|------|-------------------|--------------------|---------------|
| PO | **Approved** (2026-11-13) | _Pending this revision_ | _Pending_ |
| Security | — | Review HMAC + cache § | Required before merge |

---

## ADR

Full text: [ADR-058](../architecture/adr/ADR-058-public-documentation-portal.md).
