# Confluence Migration

A first-class administrative module (`Raavi.Migration`, UI at `/admin/migrations/confluence`). Highest-priority requirement: **preserve every available page version** with its content, author, timestamp and version comment.

## 1. Sources

| Source | When | Notes |
|---|---|---|
| REST API (Server/Data Center) | Live source reachable from the Raavi network | Version-specific adapters. Content: `/rest/api/content?spaceKey=…&type=page,blogpost&status=current`, children/ancestors (pages only), `…/content/{id}?status=historical&version=N&expand=body.storage,version,history`, version listing (`/rest/experimental/content/{id}/version` on older 6.x/7.x builds, `/rest/api/content/{id}/version` where available — detected at runtime), attachments (`/child/attachment` + download), labels, comments, space permissions (where exposed; otherwise via XML). Blog posts import as Raavi `blog` content (space blog list, not the page tree). |
| Site XML backup (`entities.xml` + `attachments/`) | Full history incl. permissions and restrictions; source offline | Streamed with `XmlReader` (DTD prohibited, no resolver). Hibernate object graph → staging tables → neutral model. Attachments resolved from the archive's directory structure (`attachments/{contentId}/{attachmentId}/{version}`) — layout verified per Confluence version. |
| Space XML export | Single spaces | Same reader; verify per version that historical versions are included. |
| Confluence Cloud (future) | | v2 REST API adapter; designed for, not implemented. |

The adapter **detects** edition, version and build (`/rest/applinks/1.0/manifest` or `/rest/api/settings/systemInfo` where present; `exportDescriptor.properties` for XML) and selects the matching adapter. Unknown versions → explicit error with the detected values, never a guess.

## 2. Pipeline

```mermaid
flowchart LR
  SRC[Source adapter<br/>REST / XML] --> STG[(migration staging<br/>tenant-scoped)]
  STG --> MAP[Mapping<br/>spaces · users · groups · permissions · macros]
  MAP --> DRY[Dry run report]
  DRY -->|approve| EXE[Executor<br/>checkpointed batches]
  EXE --> LNK[Link resolution pass]
  LNK --> VAL[Validation + report]
```

1. **Source configuration** — URL, edition, version (auto-detected and confirmed), auth (PAT/Basic for a migration service account over TLS — credentials encrypted with the tenant data key), or archive path (uploaded to object storage or a server-side path allow-listed in global config). Connection test via SSRF-guarded client.
2. **Discovery** — spaces, page tree, versions, attachments (+ versions), comments, labels, users, groups, permissions, restrictions → counts and sizes into staging. Resumable.
3. **Destination** — the destination tenant is fixed at job creation by the tenant context of the admin who creates it (tenant admin) or explicitly chosen and audited by a system admin on the system host. The job row stores `TenantId`; every executor batch runs in a `TenantJobContext` for that tenant and RLS rejects anything else.
4. **Mapping** — Spaces (create/merge, key collisions), users (by mapped identity provider + Confluence `userKey`; e-mail as suggestion only, requires admin confirmation), groups, permission conversion (with warnings), macro registry selection.
5. **Dry run** — runs discovery + conversion into staging only and produces the report: spaces, pages, versions, attachments (count + bytes), users, groups, comments, unsupported macros (by name and count), unsupported content, mapping conflicts, permission warnings, estimated storage. No tenant production tables touched (staging is a separate schema with its own cleanup).
6. **Execution** — Hangfire job per space, batches of N pages; for each page all versions oldest → newest; attachments streamed source → object storage (never buffered fully in memory); progress (current operation, totals, completed, failed, warnings) persisted and pushed via SignalR; pause/cancel between batches; retry of failed items; checkpoints after every batch.
7. **Link resolution** — after all pages exist, rewrite `ri:page`/`ri:attachment`/`ri:space` references and URLs (`/display/KEY/Title`, `/pages/viewpage.action?pageId=…`, tiny links `/x/…`) through `MigrationSourceMappings`; unresolved → `PageLinks` with unresolved target + warning.
8. **Validation** — counts per space (pages, versions, attachments), hierarchy check (parent ids present in the discovered tree), attachment SHA-256 vs source size, unmapped users, failed records → final report (downloadable, stored with the job). Optional `reconvert` refreshes stored bodies and attachment bytes when the converter improves.
9. **Search index** — after a successful **execute**, schedules `AiIndexJob` for the tenant (`ScheduleSearchReindex` job option, default on) so smart search/RAG catches new pages.

## 3. History preservation

For each source page: every available version becomes a `PageVersions` row with `VersionType=Import`, `VersionNumber` = Raavi sequence (1..n in source order), `SourceSystem='confluence'`, `SourceVersionIdentifier` = Confluence version number (and content id of the historical entity for XML), original `CreatedAt`, author mapped (`CreatedBy`) or preserved unmapped (`SourceAuthorJson` — never an invented user), version comment → `ChangeSummary`. The current source version is also the Raavi `PublishedVersionId`. Provenance (`ContentProperties: migration.sourceId, migration.jobId, migration.sourceUrl`) is kept and shown in the UI ("Imported from Confluence").

Drafts and trashed content in the source are reported, not imported, unless the admin selects them.

## 4. Content conversion

Confluence storage format is parsed as **XML** (wrapped in a synthetic root with `ac`, `ri`, `at` namespace declarations; HTML entities mapped via a fixed table), never as HTML into the DOM. The converter walks the tree and emits Raavi Document JSON via a registry:

| Source | Raavi |
|---|---|
| `h1–h6, p, ul/ol/li, table, blockquote, pre, strong/em/u/s/code, a, br, hr` | Core nodes/marks |
| `ac:image` + `ri:attachment`/`ri:url` | `raavi.image` |
| `ac:link` (+ `ri:page`, `ri:attachment`, `ri:user`) | link / mention (resolved in link pass) |
| `ac:structured-macro name=code / noformat` | `raavi.codeBlock` |
| `info / note / warning / tip / panel` | `raavi.panel` |
| `expand` | `raavi.expand` |
| `status` | `raavi.status` |
| `toc` | `raavi.toc` |
| `include`, `excerpt-include`, `excerpt`, `roadmap`, `recently-updated` | `raavi.include`, `raavi.excerpt`, `raavi.excerptInclude`, `raavi.roadmap`, `raavi.recentlyUpdated` |
| legacy `ac:macro` (same shape as `structured-macro`) | same registry as `structured-macro` |
| `jira` | `raavi.jira` (needs Jira integration; else smart link) |
| `ac:task-list` | task list |
| `ac:emoticon` | emoji |
| draw.io / Gliffy / PlantUML | attachment preview + `raavi.unsupported` (Mermaid conversion not possible in general) |
| anything else | `raavi.unsupported` with macro name, parameters and raw source kept as **escaped text**; warning recorded |

The resulting JSON is validated by the editor schema registry before persisting. Imported content is never trusted: no raw HTML, scripts, iframes or styles pass through.

## 5. Identity and permissions

- Users: mapped by Confluence `userKey` → Raavi user via the chosen mapping strategy (identity provider subject, LDAP/AD attribute, manual CSV). E-mail match is only a suggestion requiring confirmation.
- Groups → tenant groups (create or map).
- Space permissions → Raavi space grants; page view/edit restrictions → `ContentRestrictions`.
- **Never widen access:** when a restriction cannot be represented (e.g. unmapped user/group in a view restriction), the page is imported **restricted to space administrators** and a warning is raised. Anonymous access in the source is not carried over unless the tenant policy allows public access and the admin opts in.

## 5.1 Admin API (0.30.7+)

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/v1/migrations/confluence/connection` | Tenant admin; `{url, hasToken, lastDeltaSyncAt?, …}` — token never returned |
| `PUT` | `/api/v1/migrations/confluence/connection` | `{url, token?}` stores encrypted PAT on `migration.ConfluenceConnections` for the workspace (migration, delta sync, single-page import, per-page refresh, resolve-by-URL) |
| `PATCH` | `/api/v1/migrations/confluence/{id}` | Update job options when status is not running |
| `DELETE` | `/api/v1/migrations/confluence/{id}` | Remove job and events |
| `GET` | `/api/v1/migrations/confluence/{id}/failed-pages` | Pages with error events; optional Raavi page id when import partially succeeded |

UI: edit/delete on `/admin/migrations/confluence`; report panel lists failed pages with Confluence and Raavi links, comment totals (`comments.found|imported|skipped|failed`), pages flagged for manual macro review (`manualMacroPages`), and a hint to set `spacePermissionsXmlArchivePath` when REST cannot read space view grants. Operator checklist: `docs/development/FEATURE_SHIPPING.md`.

### 5.2 XML backup adapter (partial)

`SiteXmlBackupSource` reads `entities.xml` from a Confluence site/space export ZIP:

| Entity | Supported |
|---|---|
| Spaces, current pages, bodies, attachments | Yes |
| Space `VIEWSPACE` permissions | Yes (also used as fallback when REST is unreadable via job option `spacePermissionsXmlArchivePath`) |
| Comments | Yes — `Comment` rows plus `BodyContent` whose `content` references the comment; `containerContent` → page; optional `parent`, inline flags, `originalSelection` |
| Page restrictions, users, full version history | No (REST is the primary source today) |

## 6. Idempotency and resume

- `MigrationSourceMappings` unique on `(TenantId, MigrationSourceId, SourceObjectType, SourceObjectId, SourceVersionIdentifier)`; every write checks/creates the mapping in the same transaction as the destination row → re-running a batch cannot duplicate pages, versions or attachments.
- Checkpoints store the last completed source cursor per space and phase. After a crash, the job resumes from the checkpoint.
- Attachment uploads use deterministic object keys from the mapping id; re-upload overwrites the same key.

## 6a. Re-migrating after new Confluence content

Because the migration is idempotent, you can re-run it against the same Confluence source at any time to pick up new or updated content:

| Confluence change | Raavi result |
|---|---|
| New page added | Imported as a new Raavi page; a new mapping row is created |
| Existing page edited (new version) | Imported as a new Raavi version; `SourceVersionIdentifier` is the Confluence version number, so the new version gets its own mapping row while the old one is kept |
| Unchanged page | Skipped; the existing mapping row is found and nothing is written |
| Page deleted in Confluence | **Not** automatically deleted in Raavi — delete manually if needed |

**Procedure:** run the migration job again on the same source. No reset or cleanup is needed. Run a Dry Run first to see how many pages will be added before committing.

## 6c. Per-page Confluence link and refresh (members)

Pages imported from Confluence keep `SourceSystem` / `SourceId` / `SourceUrl` on the content node.

- On **view** and **edit**, a **Confluence source** panel shows an external link to the source page and **Update from Confluence** when the caller can edit and the **workspace connection** has a stored token (`migration.ConfluenceConnections`, saved by a **tenant administrator** under Administration → Migration — not system admin). Editors never configure tokens in the page UI. A newer Confluence version is imported as a new published `Import` version; unchanged sources return `{ changed: false }`.
- **Quick find** (Ctrl/⌘+K) → **Find page from Confluence URL** resolves a Confluence `viewpage` or `/display/SPACE/Title` URL to the linked Raavi page (`POST /api/v1/confluence/resolve-page`). Requires view access on the Raavi page.

API: `docs/api/WIKI_API.md` (content confluence routes).

## 6b. Incremental sync (delta, REST only)

After the workspace Confluence connection is saved and an initial import has run, tenant administrators can **Sync now** from Administration → Migrate from Confluence. Each sync:

- Uses CQL `lastmodified` on the REST API to list only changed pages (and blog posts) per selected space, with ~5 minutes overlap from `LastDeltaSyncAt` on the connection.
- Runs as a migration job in mode `DeltaExecute`: same progress counters, event stream, and JSON report as a full migration (no separate log).
- Imports only new Confluence versions (idempotent mappings); unchanged Raavi pages are untouched.
- Does **not** re-apply space permissions or home-page fixes, and does **not** delete Raavi pages removed in Confluence.
- On success, updates `LastDeltaSyncAt`. First sync when never run before looks back ~90 days.

API: `PUT /api/v1/migrations/confluence/sync-settings`, `POST /api/v1/migrations/confluence/sync` (tenant admin). XML backup sources do not support delta sync.

## 7. Performance

Streaming readers, batched inserts (`SqlBulkCopy` on a tenant-scoped connection), parallelism per space with a global concurrency cap, throttling for REST sources (configurable requests/second, `429` back-off), search indexing deferred to the end (bulk reindex job).

## 8. Open items (post Phase 8 completion)

**Operator guide (Persian):** [`docs/deployment/CONFLUENCE_OPERATIONS_fa.md`](../deployment/CONFLUENCE_OPERATIONS_fa.md) — workspace token, delta sync, per-page refresh, integration resolve APIs, limitations.

**Done in product (0.30.11+):** blog posts (REST), excerpt/roadmap/recently-updated macros, legacy `ac:macro`, cross-page image attachments copied to the importing page, space VIEWSPACE via REST + XML fallback, comments (REST + XML), post-import smart-search reindex, hierarchy validation in report.

**Still requires customer data or deferred by design:**

- Full **space/page permission** parity on servers where neither REST nor your `spacePermissionsXmlArchivePath` export is available (verify with a real Site XML export).
- **Attachment version history** (latest version only; re-convert refreshes bytes).
- **S3** for attachment bytes (SQL storage until 7b).
- **User/group auto-creation** from Confluence (mapping only; no invented accounts).
- **Content-hash spot sampling** on every page (manual `reconvert` + attachment replace covers converter upgrades).
- **Cloud** adapter (v2 REST) — not implemented.
- Verify REST version-history endpoints and XML attachment layout against the customer's actual Confluence version (Q2).
- Comment historical versions (default: latest body + original author/time).
