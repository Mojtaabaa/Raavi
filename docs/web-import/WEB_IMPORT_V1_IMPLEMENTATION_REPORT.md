# Web Import V1 — Implementation Report

## Repository assessment (summary)

| Area | Reuse |
|------|--------|
| Page create | `PageService.CreateAsync` with `publish: false` (draft) |
| Provenance | `ContentNode.MarkImported` (`SourceSystem=web`, `SourceUrl`) |
| Editor contract | `RaaviDocument.Parse`, `EditorSchema` validation |
| Images | `AttachmentService.UploadAsync`, `IObjectStorage` staging |
| AI | `AiService.CompleteAsync` with explicit untrusted-content system prompt |
| Auth | Same space create permission as Confluence/file import |
| UI pattern | `PageEditView` create flow + dialog (Confluence/file import) |

## Architecture

- **Module:** `Raavi.Wiki` (`WebImport/*`, `WebImportService`, `content.WebImportPreviews` table).
- **Extraction:** SmartReader (MIT) on sanitized HTML (Ganss.Xss).
- **SSRF:** `PublicWebSsrfGuard` — deny private/loopback/metadata + DNS connect-time check; manual redirect validation.
- **Preview state:** SQL `WebImportPreviews` (tenant RLS, user-scoped, TTL, revision/token for stale/tamper).
- **No** crawler, sync, or authenticated fetch.

## API

| Method | Path | Purpose |
|--------|------|---------|
| POST | `/api/v1/spaces/{key}/web-import/preview?parentId=` | Fetch + extract + stage images |
| POST | `/api/v1/spaces/{key}/web-import/previews/{id}/ai?revision=` | AI on cached preview |
| POST | `/api/v1/spaces/{key}/web-import/commit` | Create draft page + provenance |
| GET | `/api/v1/web-import/previews/{id}/images/{order}` | Staged image bytes (auth) |

Config: `Raavi:WebImport:*` in `sandbox/config` and `sandbox-defaults/config`.

## Tests & build (2026-11-30)

- `dotnet test Raavi.slnx --filter FullyQualifiedName~WebImport` — **8 passed**
- `dotnet build Raavi.Wiki` — OK
- `npm run build` (frontend) — run after delivery; fixes applied to `WebImportDialog.vue` CSS

## Known limitations (V1)

- Single page, public HTTP(S) only; no batch/sitemap.
- HTML→Raavi mapping is conservative (tables/lists/headings/links/images/code); exotic layouts may simplify.
- AI returns plain text for some ops (re-wraps via `FromPlainText`); baseline JSON kept server-side.
- Staged image preview in editor before commit: image nodes lack `attachmentId` until commit completes.
- No dedicated Hangfire job (sync preview; size/timeout bounded).

## Deployment

1. Run migrator (adds `content.WebImportPreviews` + RLS).
2. `ConfigSync` for `Raavi:WebImport` defaults.
3. Optional: tune limits/timeouts per installation.

## Next steps

- Integration tests with mocked `HttpMessageHandler`
- Source attribution UI on page view (`SourceUrl`)
- Frontend unit tests + Vitest for dialog
- Low-confidence flow: allow preview despite warning (currently warn-only in DTO)