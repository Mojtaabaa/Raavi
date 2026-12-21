# Feature shipping checklist (Raavi)

Use this list when adding or changing user-visible behavior so you do not hunt every doc by hand.

## 1. Code

| Area | Typical touchpoints |
|------|---------------------|
| API | `backend/Raavi.*` feature module + `*Endpoints.cs`; register in host module |
| Auth guard | `Raavi.Tests/Api/EndpointAuthorizationTests.cs` (new routes) |
| Tenant data | `ITenantOwned`, `AddRaaviDbContext`, EF migration + `AddTenantIsolation` in migration `Up` |
| Module boundary | Abstractions in `Raavi.Application.Abstractions`; no cross–feature-module references |
| i18n | `frontend/src/core/i18n/messages/fa.json` **and** `en.json` (matched keys) |
| UI route | `frontend/src/router/index.ts`, `AppShell.vue` admin nav if needed, `core/navigation/trail.ts` |

## 2. Tests & build

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx
dotnet test Raavi.slnx --filter "FullyQualifiedName~<YourArea>"
cd C:\Projects\Ravi\frontend
npm run build
npm test
```

## 3. Documentation (minimum)

| Doc | When |
|-----|------|
| `docs/IMPLEMENTATION_STATUS.md` | One short bullet for the release |
| `docs/deployment/RELEASE_<version>_UPGRADE_fa.md` | DB migration, config, operator steps |
| `docs/deployment/RELEASE_TM2_PREVIEW_UPGRADE_fa.md` | Large in-flight feature set before a stamped package (TM2-style) |
| `docs/user-guide/fa/index.html` | Any **user-visible** workflow change |
| `docs/product/FEATURE_MATRIX.md` | New product capability (optional but preferred) |
| ADR under `docs/architecture/adr/` | Architecture or security boundary change only |

## 4. Package

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version <x.y.z> -OutputDirectory C:\Projects\Ravi\artifacts
```

## 5. Sandbox / config

- Non-secret defaults: `sandbox-defaults/config/*.json` **and** `sandbox/config/*.json` (mirror keys)
- Secrets: env `RAAVI_*` only; never in the zip

## Feature index (quick links)

| Topic | Doc |
|-------|-----|
| Confluence migration + Jira issue import | `docs/integrations/CONFLUENCE_MIGRATED_JIRA_LINKS.md`, `docs/migration/CONFLUENCE_MIGRATION.md` |
| Templar inbound API | `docs/integrations/CONFLUENCE_MIGRATED_JIRA_LINKS.md`, `integrations.json` |
| Per-tenant path link rewrites | Admin → **نگاشت پیوندها**; table `content.TenantPathLinkRewrites`; API `/tenant/path-link-rewrites` |
| Migration admin UI | `/admin/migrations/confluence` (edit/delete when not running; failed page links in report) |
| Prompt Hub on page edit | `PageEditView` → `PagePromptsDialog`; draft text via `PageTextReader` for `{{page.content}}` |
| Approval chains + workflow | `RELEASE_0.30.11_UPGRADE_fa.md`, user guide `#u-approvals` / `#a-workflows`, ADR-032, `WIKI_API.md` |