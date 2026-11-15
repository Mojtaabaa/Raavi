# PUBLICATION MODEL — Public Documentation Portal

## Scope hierarchy

```
Tenant
  └─ PublicDocumentationPolicy (tenant-wide killswitch + defaults)
       └─ SpacePublicPortal (per space — portal shell + branding)
            └─ PagePublicSettings (per page — explicit public flag)
```

**Default deny:** anonymous readers see nothing until the tenant allows public docs, the space portal is enabled, and the page is **explicitly** marked public.

---

## Core invariants (locked for Phase B)

| # | Rule |
|---|------|
| I1 | **Enabling public documentation on a Space does not publish any page.** It only allows administrators to publish selected pages and exposes portal chrome (home, nav shell, search when enabled). |
| I2 | **Each page is published to the public corpus independently** via `PagePublicSettings.IsPublic = true` (admin action). |
| I3 | **New pages default to not public.** Absent row or `IsPublic = false`. |
| I4 | **No inheritance from parents.** A private child of a public parent stays private. A public child of a private parent is impossible without breaking breadcrumb policy (see navigation). |
| I5 | **Publication is orthogonal to member ACL** (`WikiAuthorizer`, View restrictions, space grants). |
| I6 | **Publication is orthogonal to governance classification** (ADR-054 `ContentGovernance.Classification`). A “Public” label does not grant anonymous access. |
| I7 | **Archive, trash, and unpublish revoke public access immediately** (see lifecycle). |
| I8 | **Anonymous body = member reader body** for the same moment in time: latest **wiki-published** snapshot only (see published version policy). |

---

## Space-level (`SpacePublicPortal` — proposed)

| Field | Purpose |
|-------|---------|
| `Enabled` | Allows public portal for this space (still no page exposure without per-page flags) |
| `PortalTitle`, `PortalDescription` | Header/footer branding |
| `LogoMediaId` | Optional override (reuse branding asset pipeline) |
| `DefaultLocale` | `fa` / `en` for chrome |
| `HomePageContentId` | Portal landing (**must** be a page with `IsPublic = true`) |
| `ShowSearch`, `ShowToc`, `ShowBreadcrumbs`, `ShowLastUpdated` | Feature flags (see Q3 in [RISKS_AND_DECISIONS.md](./RISKS_AND_DECISIONS.md)) |
| `FooterMarkdown` | Safe markdown/plain text only (no raw HTML/JS) |
| `PortalRevision` | Monotonic revision; bumped on any portal or publication-set change (cache stamp) |

**Removed from v1:** `InheritanceMode`, `PublishEntireSpace`, `InheritFromPublishedAncestor`. Explicit per-page publication only.

---

## Page-level (`PagePublicSettings` — proposed)

| Field | Purpose |
|-------|---------|
| `ContentId` | FK to `ContentNode` |
| `IsPublic` | Explicit anonymous read (required `true` for public access) |
| `AllowSearchIndexing` | SEO / sitemap (independent of member visibility) |
| `MetaDescription` | Optional SEO override |
| `PublicPublishedAt`, `PublicPublishedBy` | When the page entered the public corpus (audit) |
| `PublicUnpublishedAt` | Last revoke timestamp |
| `PortalRevisionAtPublish` | Optional: copy of space `PortalRevision` at publish time for diagnostics |

No duplicate content version pointer: public readers use the same **`ContentNode.CurrentVersionId`** as members (ADR-019 implementation).

---

## Published version policy (wiki vs public portal)

Raavi already separates **draft** from **published reader content** (ADR-019):

| Store | Purpose | Visible to members | Visible to anonymous |
|-------|---------|------------------|---------------------|
| `PageDrafts` | Shared autosave / collaboration draft | Editors | **Never** |
| `PageVersions` + `ContentNode.CurrentVersionId` | Immutable published snapshot | Readers with View | **Only if** `IsPublic` and authorizer passes |

**Anonymous users always receive JSON from `PageVersions` where `Id = ContentNode.CurrentVersionId`.** That row is created only by the wiki **Publish** flow (`VersionType` = `Published`, `Restore`, or `Import`). Draft saves do not update `CurrentVersionId`.

Implications:

1. A page can be **public** while editors hold a stale draft; public HTML/JSON stays on the last wiki-published version until the next Publish.  
2. When editors **Publish** a new wiki version, anonymous readers see the new content **automatically** as long as `IsPublic` remains true (no second “public publish” step).  
3. Pages with `ContentStatus.Draft` (never wiki-published) cannot be made public until the first wiki publish moves them to `Current` with a `CurrentVersionId`.  
4. **No parallel public versioning table** — unpublish-from-public only toggles `IsPublic`; it does not fork `PageVersions`.

**ETag / cache for public page GET:** `CurrentVersionId` + space `PortalRevision` + `IsPublic` generation (row version on `PagePublicSettings`).

---

## Effective visibility algorithm

For anonymous request targeting page `P`:

1. Tenant `PublicDocumentationPolicy.Enabled` → otherwise **404**.  
2. `SpacePublicPortal.Enabled` and space not archived → otherwise **404**.  
3. `P.Status == ContentStatus.Current` → otherwise **404** (includes never-published draft pages, archived, trashed).  
4. `P.CurrentVersionId != null` and version row exists → otherwise **404**.  
5. `PagePublicSettings.IsPublic == true` → otherwise **404** (same envelope as not found).  
6. **Member View restrictions:** if `P` or any ancestor has View restrictions that would hide the page from a non-member principal, **deny public** (default; no “public override”). Publication does not weaken ACL.  
7. Optional: block if `ContentGovernance` lifecycle flags demand it (future); classification alone does **not** grant or deny public portal.

**Children:** eligibility is evaluated **per page** on step 5 only. Parent `IsPublic` does not imply child `IsPublic`.

**Navigation / breadcrumbs:** include only pages passing steps 1–6. Private parents are **skipped** (link upward to nearest public ancestor; do not expose private titles or slugs).

---

## Lifecycle interactions

| Event | Public access |
|-------|----------------|
| Space portal disabled | Immediate **404** for all pages in space |
| `IsPublic` set false (unpublish from portal) | Immediate **404**; purge caches; invalidate attachment tokens |
| `ContentStatus` → Archived | Immediate **404** |
| Move to trash / soft delete | Immediate **404** |
| Purge | **404** |
| Wiki draft edit | No change to public body |
| Wiki **Publish** (new `CurrentVersionId`) | Public body updates; re-mint attachment tokens; bump page ETag |
| Wiki restore version | Same as publish (new published pointer) |
| Space archived | Entire public corpus **404** |
| Tenant suspended | **404** |

---

## Relation to existing concepts

| Existing | Relation |
|----------|----------|
| `SpaceVisibility.Open` | Member grants only — **orthogonal** |
| `ContentGovernance.Classification.Public` | Stewardship label only (ADR-054) |
| `ContentRestrictions` View | **Blocks** public when present on page or ancestor (default) |
| Shared links (ADR-012, not built) | Different mechanism; may coexist later |
| Wiki **Publish** permission | Required to have reader content; separate from **public publish** admin action |

---

## Schema & migration notes (Phase B)

- New tables in `content` schema, `ITenantOwned`.  
- Unique: `(TenantId, SpaceId)` → `SpacePublicPortal`; `(TenantId, ContentId)` → `PagePublicSettings`.  
- Index: `(TenantId, SpaceId, IsPublic)` where `IsPublic = 1` for nav/search.  
- RLS: `migrationBuilder.AddTenantIsolation("content", table)`.  
- Backfill: none (all off).

---

## Administration visibility

Effective state per page:

- 🟢 Public (indexed / not indexed)  
- 🟡 Wiki-published, member-only (`IsPublic = false`)  
- 🔴 Draft / no published version  
- ⛔ Blocked by View restrictions (cannot enable public until resolved or restrictions removed)

Preview (Phase E): short-lived member minted token; renders public authorizer path without session cookie.
