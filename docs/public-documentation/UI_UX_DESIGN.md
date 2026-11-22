# UI/UX DESIGN — Public Documentation Portal

## Layout strategy

| Shell | Use |
|-------|-----|
| `AppShell.vue` | **Never** for public docs |
| `PublicDocsLayout.vue` (new) | All `/docs/**` routes |
| `meta.bare: true` | Like `/status` — no authenticated chrome |

Router pattern (proposed):

```ts
// Illustrative — exact paths in Phase C
{ path: '/docs/:spaceKey', name: 'public-docs-home', meta: { bare: true, public: true, host: 'tenant' } }
{ path: '/docs/:spaceKey/:slug(.*)', name: 'public-docs-page', meta: { bare: true, public: true, host: 'tenant' } }
```

Guard: **do not** redirect to login when `meta.public`; still load `host/context` for tenant branding.

Path-addressed tenants: routes live under `prefixed('/docs/...')` via existing `base.ts` helper.

---

## Structure

### Header

- Portal logo (`GET /host/logo` or portal override)  
- Portal title  
- Language selector (if tenant supports fa/en)  
- Search toggle (if enabled)  
- Optional link “Sign in” → member login (does not embed member app)

### Main column

- Breadcrumbs (public-only chain)  
- Page title + optional description  
- Last updated (if settings allow)  
- `DocumentBody` (read-only `RaaviEditor`)  
- Prev / next (siblings in public nav)

### Side column (desktop)

- Page tree (filtered public nav)  
- Table of contents (headings from document; collapsible on mobile)

### Footer

- Configurable footer text  
- Copyright / product link (no script)

---

## Responsive

| Breakpoint | Behavior |
|------------|----------|
| Desktop | 2-column: nav/TOC + content |
| Tablet | Collapsible nav drawer |
| Mobile | Hamburger for tree; TOC as accordion above content |

Tables/code: horizontal scroll (`overflow-x: auto`) in content area — reuse wiki reader styles.

---

## Accessibility

- Landmarks: `header`, `nav`, `main`, `footer`  
- Skip link to content  
- TOC buttons keyboard-focusable  
- Search keyboard operable  
- RTL: `dir` from locale store; logical CSS only (workspace rule)  
- All strings via i18n (`en` + `fa` parity)

---

## What is hidden (must not appear)

- Workspace sidebar, tasks, calendar, admin  
- Edit / delete / publish / comment / AI / collaboration cursors  
- Notifications, profile, “More” admin menu  
- Internal page ids in visible UI (slugs in URLs only)

---

## Preview (admin, Phase E)

- `PublicPreviewView` with `bare` layout + banner “Member preview”  
- Uses preview token API; watermarked optional

---

## Theming

Reuse CSS variables from tenant theme (`--raavi-primary`, etc.) where branding provides colors. No arbitrary custom CSS injection v1.

---

## Component reuse

| Existing | Public use |
|----------|------------|
| `DocumentBody.vue` | Primary renderer |
| `Breadcrumbs.vue` | Adapted for public-only crumbs |
| `PageTree` logic | Fork to `PublicPageTree.vue` with public nav API |
| `BrandLogo.vue` | Header |
| `ErrorHelp` / not-found | 404 public page |

No import of `SpaceLayout.vue` or collaborative editor bundles on public routes (code-split).

---

## i18n keys (prefix `publicDocs.*`)

Examples: `title`, `search`, `toc`, `nav`, `empty`, `notFound`, `enableWarning`, admin strings under `spaceSettings.publicDocs.*`.

Update Persian user guide when feature ships (Phase F).
