# Phase F — Stabilization report

**Date:** 2026-11-13  
**ADR:** [ADR-058](../architecture/adr/ADR-058-public-documentation-portal.md) (Accepted)

## Delivered

| Item | Location |
|------|----------|
| API reference (member + anonymous) | [docs/api/WIKI_API.md](../api/WIKI_API.md) § Public documentation portal |
| Persian admin/user guide | [docs/user-guide/fa/index.html](../user-guide/fa/index.html) `#a-public-docs` |
| Implementation status | [docs/IMPLEMENTATION_STATUS.md](../IMPLEMENTATION_STATUS.md) |
| Regression | `PublicDocumentationTests` (8); `dotnet test` **594** passed; `npm test` **267** passed (`public-docs.test.ts` + stabilized `promptsrun.test.ts` bootstrap stubs) |
| Automated build | `dotnet build Raavi.slnx` (0 warnings); `npm run build` (vue-tsc + vite) — 2026-11-13 |

## Verification checklist (manual)

1. Tenant: set `RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey` (32+ byte secret).
2. Space admin: Settings → Public docs → enable portal → mark one published page public.
3. Anonymous (or private window): open `/docs/{spaceKey}/{slug}` — full HTML (meta + body) on first navigation; member chrome absent. Same for short URL `/p/{spaceKey}/{slug}`.
4. Copy URL from admin matrix; attachment images load via token URLs.
5. Optional: `GET /api/v1/public/docs/sitemap.xml` and per-space sitemap list only indexable public pages.
6. Production reverse proxy: forward anonymous **GET** `/docs/*/*` and `/p/*/*` (no `previewToken`) to the Raavi API host, not only the SPA static bundle.

## Out of scope (deferred)

- Dedicated docs hostname only (uses tenant host + `/docs/**`).
- OpenSearch-backed public search (SQL only until Phase 7c).
- Per-page public toggle from page editor toolbar (admin matrix only v1).
- Outbox consumer dedicated to cache purge (relies on `PortalRevision` + short HTTP TTL).

## Definition of done

Requirements package §17 satisfied for shipped scope; remaining items tracked in [IMPLEMENTATION_ROADMAP.md](./IMPLEMENTATION_ROADMAP.md) dependencies (7b/7c).
