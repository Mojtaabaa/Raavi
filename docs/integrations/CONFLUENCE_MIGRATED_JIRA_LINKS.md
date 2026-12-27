# Confluence-migrated pages — Jira / Templar issue links

**Date:** 2026-11-22  
**Status:** Phase A/B/C partially implemented (2026-11-22)  
**Related:** [JIRA_WIKI_LINKING_ARCHITECTURE.md](./JIRA_WIKI_LINKING_ARCHITECTURE.md), [TEMPLAR_PAGE_ISSUE_EVENTS.md](./TEMPLAR_PAGE_ISSUE_EVENTS.md), [CONFLUENCE_MIGRATION.md](../migration/CONFLUENCE_MIGRATION.md), Templar `docs/integrations/RAAVI_JIRA_LINKING_*.md`

## Goal

1. **After Confluence migration:** for each Raavi page that came from Confluence, restore **the same Jira issues** that were tied to that page in the old world (Jira remote links → Confluence URLs, Jira macros on the page, issue–page usage in Templar).
2. **Ongoing in Templar:** when a user creates or links a Jira issue and associates a wiki page, the relationship must resolve to a **Raavi** page when that Confluence page was migrated (not only still-live Confluence).
3. **In Raavi UI:** show linked issues on the page (`LinkedJiraPanel` — already shipped).

## What already exists (2026-11)

| Layer | Capability |
|-------|------------|
| **Raavi** | `integrations.PageIssueLinks` (source includes `Imported`), Jira connector read/write, Remote Link sync (`globalId = raavi:page:{tenantId}:{contentId}`), panel on page view, create/link from selection |
| **Raavi → Templar** | Outbox events `jira.page_issue_*` (webhook or future HTTP sink); payload schema v1 |
| **Templar** | Ingest `POST /api/v1/raavi/events`, projection `raavi.PageIssueLinks`, UI “Related Raavi Pages” on issue browse, reconcile Jira remote links vs projection |

## Gaps

1. ~~Migration without Jira import~~ — with **Import Jira links** enabled: in-page `jira` macros + **Jira remote-link scan** (JQL, capped by `Raavi:Migration:JiraRemoteLinkScanMaxIssues`) create `PageIssueLink` rows with source `Imported`.
2. ~~**No canonical map**~~ — **API (2026-12):** `GET /api/v1/integrations/jira/migrated-pages/resolve?sourceSystem=&sourceContentId=` (session, view permission on page); Templar server: `GET /api/v1/integrations/templar/migrated-pages/resolve` and `resolve-by-url` (`X-Templar-Api-Key`). Members: `POST /api/v1/confluence/resolve-page`.
3. **Raavi → Templar delivery** may be webhook-only in production; Templar ingest must be configured (`Raavi:ApiToken`, URL).
4. **Templar → Raavi (partial):** `POST /api/v1/integrations/templar/page-issue-links` imports a link after create in Jira (API key). Templar UI still defaults Confluence URLs until it calls resolve + this endpoint.

## Identity rules

| Key | Rule |
|-----|------|
| Migrated page | `SourceSystem = confluence:{hash}` (see `ConfluenceMigrationJob.System`), `SourceId` = Confluence content id string |
| Jira issue | `ConnectorId` + stable `IssueId` + display `IssueKey` (existing) |
| Remote link in Jira | Prefer upsert Raavi-shaped link; optionally mark Confluence remote links **superseded** (product decision — default: **add** Raavi link, keep Confluence link until admin cleanup) |

## Phase A — Raavi: migration import pass

**When:** Confluence job `execute`, after pages exist and **link pass** completed.

**Prerequisites:** Tenant has a **Jira Issue connector** (same instance as Templar/Jira). Migration job options add:

- `jiraConnectorId` (optional)
- `importPageIssueLinks` (default false)
- `confluenceBaseUrl` (for URL matching)

**Sources (union, dedupe by issue id):**

1. **In-page Jira macros** — extend converter or post-pass: collect `key` from storage `jira` macro per page → `LinkExisting` with `PageIssueLinkSource.Imported` (no create).
2. **Jira remote links (reverse)** — for each migrated page’s Confluence `pageId`, find issues whose remote link URL contains that `pageId` or matches known Confluence URL patterns (same regex family as Templar `ExtractWikiPageId`). Batch by connector: scan strategies:
   - *Preferred:* Confluence REST outgoing links if available on your DC version.
   - *Fallback:* Jira search/export constrained to projects in scope (admin option); rate-limited.
3. **Optional:** `raavi.jira` chip in body — migration could emit proper issue nodes instead of plain text (editor display only; links still from table).

**Actions per (page, issue):**

- `PageIssueLinkService.ImportAsync` (new internal method): same as link-existing, `Source = Imported`, enqueue Remote Link sync so Jira gets **Raavi** URL + `globalId`.
- Publish `jira.page_issue_linked` outbox event (Templar projection).
- Report counters: `issuesLinked`, `issuesSkipped`, `remoteLinkFailures`.

**Idempotency:** unique index on active `(TenantId, ContentId, ConnectorId, IssueId)` — re-run migration adds none.

## Phase B — Raavi: resolve migrated page API

**Shipped (Templar S2S):**

| Route | Auth | Notes |
|-------|------|-------|
| `GET /api/v1/integrations/templar/migrated-pages/resolve?sourceSystem=&sourceContentId=` | `X-Templar-Api-Key` | Confluence content id → Raavi page |
| `GET /api/v1/integrations/templar/migrated-pages/resolve-by-url?url=&sourceSystem=` | same | `viewpage?pageId=`, `/spaces/.../pages/{id}`, or `/display/SPACE/Title` |

**Member API (wiki):** `POST /api/v1/spaces/{spaceKey}/confluence-pages/resolve` (requires View on resolved page).

Lookup uses `content.Nodes` (`SourceSystem` + `SourceId`, or space key + title for display URLs).

## Phase C — Templar: Confluence → Raavi resolution

**Shipped (display rewrite):** when `Raavi:Enabled`, tenant URL + `TemplarInboundApiKey` are configured, and `PreferRaaviOverConfluenceUrls` is true (default), Templar rewrites **Linked pages** (Jira remotelinks), issue **description** (text + rendered HTML), and **comments** to Raavi `canonicalUrl` whenever resolve succeeds. Jira still stores the original Confluence URL; only the API response seen by the UI changes. Title resolution for generic “Wiki Page” stubs prefers Raavi before live Confluence REST.

When displaying or creating wiki remote links:

1. Parse Confluence `pageId` from URL/globalId (existing code).
2. Call Raavi **resolve** API (`Raavi:TenantApiBaseUrl`, `Raavi:TemplarInboundApiKey`, `ConfluenceSourceSystem`).
3. If resolved → use `canonicalPageUrl` + Raavi page id for projection; on **new issue** flow, POST ingest is **insufficient** — Templar must either:
   - **C1 (recommended):** call new Raavi endpoint `POST /api/v1/pages/{contentId}/jira-links` with service key (HMAC) after Jira issue exists, **or**
   - **C2:** only create Jira remote link to Raavi URL; Raavi **polling** job (heavy, not recommended).

Document shared secret in both sandboxes; no tenant id in query strings.

## Phase D — Templar: emit / sync on create

On issue create (or link wiki UI):

1. Create issue in Jira (existing).
2. If user picked a wiki page and resolution returned Raavi `contentId`:
   - Create Jira remote link to Raavi canonical URL (Raavi-shaped `globalId` prefix per `Raavi:RemoteLinkGlobalIdPrefix`).
   - Call Raavi link API (C1) so `PageIssueLink` and outbox fire from **authority** (Raavi).
3. Raavi outbox → Templar ingest updates projection (idempotent).

For **migrated-only** pages: resolution API is mandatory; Confluence URL alone is not enough once Confluence is retired.

## Phase E — Ops checklist (Vianna)

1. Jira connector in Raavi with link + remote link permissions.
2. Webhook or HTTP forwarder: Raavi `jira.page_issue_*` → Templar `POST /api/v1/raavi/events` (map payload fields per `RAAVI_JIRA_LINKING_API_CONTRACT.md`).
3. Templar `Raavi:*` points at production Raavi tenant URL + API token.
4. Re-run Confluence migration **import pass** once (or dedicated “link repair” job) after connector is live.

## Testing

- Fake Jira: remote links with Confluence URLs → migration pass creates links; panel lists issues; Templar ingest receives events.
- `PageIssueLinkTests` + new `ConfluenceJiraLinkImportTests`.
- Templar `RaaviLinkingServiceTests` + resolution fake Raavi HTTP.

## Non-goals (v1 of this track)

- Bi-directional GitHub/GitLab
- Auto-delete Confluence remote links in Jira
- Live Confluence + Raavi dual-write indefinitely