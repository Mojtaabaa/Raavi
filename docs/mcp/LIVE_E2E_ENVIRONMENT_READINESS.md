# Live MCP E2E — environment readiness (2026-11-29)

**Overall:** **BLOCKED** for first Prepare → Approve → Commit test — schema stack for E2E is **READY** on `RaaviE2eMcp`, but **no tenant, users, PAT, or Jira** yet. **Do not use `RaaviDev`** until migration failure is resolved or data is repaired.

**Bootstrap (2026-11-29):** [LIVE_E2E_BOOTSTRAP_REPORT.md](LIVE_E2E_BOOTSTRAP_REPORT.md) — system admin/tenant provisioning **BLOCKED** pending operator bootstrap env + SPA TOTP.

---

## 1. Environment inventory

| Component | Designation | Status |
|-----------|-------------|--------|
| SQL Server | `(localdb)\MSSQLLocalDB` | **READY** |
| Disposable schema DB | **`RaaviE2eMcp`** (new, empty install + full migrator) | **READY** |
| Legacy dev DB | **`RaaviDev`** | **BLOCKED** (migrator fails at `LabelTaxonomy`) |
| API | `http://localhost:5180` | **READY** (running against **`RaaviE2eMcp`**) |
| SPA (Vite) | `http://localhost:5173/` | **READY** |
| MCP HTTP | `http://127.0.0.1:7823` (`GET /health`, `POST /mcp`) | **READY** |
| Tenant host (config) | `*.raavi.localhost`, system `admin.raavi.localhost` | **NOT VERIFIED** (no tenant row; `acme.raavi.localhost:5173` not reachable from probe — use bootstrap + browser per [DEVELOPMENT_GUIDE.md](../development/DEVELOPMENT_GUIDE.md)) |
| Jira connector | — | **BLOCKED** (0 rows in `integrations.IssueConnectors`) |

### Backup (RaaviDev, before mutation attempt)

| File | Notes |
|------|--------|
| `sandbox/data/RaaviDev_pre_mcp_e2e_20261129.bak` | Full backup **before** migrator run on `RaaviDev` (LocalDB, no compression). Restore only with explicit approval. |

---

## 2. Database / migrations

### Command (approved disposable DB)

From repository root:

```powershell
$env:RAAVI_ConnectionStrings__System='Server=(localdb)\MSSQLLocalDB;Database=RaaviE2eMcp;Integrated Security=true;TrustServerCertificate=true'
$env:RAAVI_Raavi__Database__CompatibilityLevel='130'   # LocalDB 2016 only
$env:ASPNETCORE_ENVIRONMENT='Development'
cd backend
dotnet run --project Raavi.Migrator
```

Expected output: `Raavi database is up to date.`

### Applied heads on `RaaviE2eMcp` (2026-11-29)

| Context | Latest `MigrationId` |
|---------|-------------------|
| `system` (tenancy) | (initial chain applied) |
| `identity` | `20261127090106_Adr012NestedGroups` |
| `content` (wiki/tasks/calendar) | `20261127090150_Adr012ContentGrantsAndShareLinks` |
| `integrations` | (full chain applied) |
| `agent` | `20261128064703_AgentOperationsInitial` |
| `ai`, `migration` | (full chain applied) |
| Hangfire | schema installed |

### Required tables verified (`RaaviE2eMcp`)

| Table | Schema | Present |
|-------|--------|---------|
| `Operations` | `agent` | **YES** |
| `PersonalAccessTokens` | `identity` | **YES** |
| `Tasks` | `content` | **YES** |
| `CalendarEvents` | `content` | **YES** |
| `IssueConnectors` | `integrations` | **YES** (empty) |
| `Tenants` | `system` | **YES** (empty) |

### `RaaviDev` — **BLOCKED**

| Item | Detail |
|------|--------|
| Pre-migration identity head | `20261109155345_UserTheme` (no PAT table) |
| After failed migrator | Identity advanced to `20261118140000_PersonalAccessTokens` + `Adr012NestedGroups`; wiki stalled before `20261111152222_LabelTaxonomy` |
| Failure | `CREATE UNIQUE INDEX IX_Labels_TenantId_NormalizedName` — duplicate `(TenantId, NormalizedName)` empty string |
| Content head at stall | `20261111144314_CalendarMeetings` |
| `agent` schema | **Not applied** on `RaaviDev` |

**Data preservation:** Existing `RaaviDev` content was **not dropped**; migrator was **not** forced after failure. Use backup to restore if needed. Prefer **`RaaviE2eMcp`** for E2E.

**Missing vs code (RaaviDev):** dozens of wiki migrations after `CalendarMeetings`, full `agent` module, integrations/AI updates after applied heads, etc.

---

## 3. Services (this session)

Startup (after stopping a stale `Raavi.Api` on 5180):

```powershell
# API (same connection string as migrator)
$env:RAAVI_ConnectionStrings__System='Server=(localdb)\MSSQLLocalDB;Database=RaaviE2eMcp;Integrated Security=true;TrustServerCertificate=true'
$env:RAAVI_Raavi__Database__CompatibilityLevel='130'
$env:ASPNETCORE_ENVIRONMENT='Development'
cd backend; dotnet run --project Raavi.Api --launch-profile http

# SPA (separate terminal)
cd frontend; npm run dev

# MCP HTTP (separate terminal; PAT required for tools, not for GET /health)
cd mcp; npm run build
$env:RAAVI_BASE_URL='http://localhost:5180'   # prefer tenant URL after bootstrap — see below
$env:RAAVI_PAT='<minted in SPA — not stored in repo>'
$env:RAAVI_MCP_PROFILE='ProjectManager'      # Scenario A
# or DeveloperAgent for Scenario B
$env:RAAVI_MCP_HTTP_PORT='7823'
node dist/http.js
```

### Health results (2026-11-29)

| Check | Result |
|-------|--------|
| `GET http://localhost:5180/health/ready` + `Host: admin.raavi.localhost` | **200** |
| `GET http://localhost:5180/health/ready` + `Host: acme.raavi.localhost` | **200** (no tenant row yet) |
| `GET http://localhost:5173/` | **200** |
| `GET http://127.0.0.1:7823/health` | **200** |
| MCP → API with env PAT + `Host: acme.raavi.localhost` (`GET /api/v1/agent-operations`) | **404** (no tenant / no user — **NOT VERIFIED** as auth failure vs missing tenant) |

**Tenant resolution:** Kestrel accepts tenant `Host` headers; **registry empty** until installation bootstrap.

**MCP ↔ API:** HTTP transport up; authenticated tool calls **NOT VERIFIED** until a PAT exists for a member of a real tenant.

---

## 4. Authentication readiness

| Item | Status |
|------|--------|
| Reuse prior `RAAVI_PAT` (issued for `127.0.0.1:29999`) | **BLOCKED** — wrong stack; do not use |
| Fresh PAT | **NOT VERIFIED** |
| Supported method | **Interactive session** on tenant host → Account → create token → `POST /api/v1/account/tokens` (`Raavi.Identity` tenant API; requires `RequireAuthorization`) |
| DB state | `identity.Users` = **0**, `identity.TenantMembers` = **0** |

### Operator steps (no secrets in logs)

1. Bootstrap installation: [IDENTITY_API.md](../api/IDENTITY_API.md) + `http://admin.raavi.localhost:5173` (after system admin setup).
2. Create workspace (e.g. slug `acme`, domain `acme.raavi.localhost`).
3. Invite/create **dedicated E2E user** with task-create, page-edit, and (for Scenario B) Jira permissions.
4. Sign in on tenant SPA; create PAT with scoped name e.g. `mcp-e2e-local`; store in **OS environment variable only**.
5. Set `RAAVI_BASE_URL` to the **same API base the SPA uses** (often `http://acme.raavi.localhost:5180` or proxied `http://localhost:5180` **with correct tenant Host on each request** — see [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md)).

Verify without printing token:

```powershell
# Expect 200 or empty list — not 401
Invoke-WebRequest -Uri 'http://localhost:5180/api/v1/agent-operations' `
  -Headers @{ Host='acme.raavi.localhost'; Authorization='Bearer <PAT>' } -UseBasicParsing
```

---

## 5. MCP profile verification (static, from build)

Source: `mcp/dist/profiles.js` (`npm run build`), **no code changes**.

| Profile | Required tools | Present |
|---------|----------------|---------|
| **ProjectManager** | `create_task` | **YES** |
| **DeveloperAgent** | `create_jira_issue` | **YES** (also `link_jira_issue_to_page`, `unlink_jira_issue_from_page`) |
| **GovernanceAgent** | `create_knowledge_relation`, `remove_knowledge_relation`, `update_page_governance` | **YES** |

**Note:** `create_task` is **not** on `DeveloperAgent` (by design). Scenario A → **`RAAVI_MCP_PROFILE=ProjectManager`** or generic `prepare_agent_operation` with `task.create`.

GovernanceAgent: **no** Jira write tools (by design).

---

## 6. Jira connectivity readiness

| Item | Status |
|------|--------|
| `integrations.IssueConnectors` on `RaaviE2eMcp` | **0 rows** — **BLOCKED** |
| Config path | Tenant admin → Integrations / Connectors UI; credentials via connector setup (`sandbox/config/integrations.json` — no secrets in repo; `AllowHttpConnectorTokens` false by default) |
| Live Jira Server/DC | **NOT CONFIGURED** in this environment |
| Jira issue creation in prep phase | **Not performed** (per charter) |

---

## 7. Remaining blockers

| ID | Blocker | Severity |
|----|---------|----------|
| B1 | Installation bootstrap (system admin + tenant + member) on `RaaviE2eMcp` | **Blocker** |
| B2 | Fresh PAT minted and verified for that tenant | **Blocker** |
| B3 | Jira connector + disposable project (Scenario B) | **Blocker** for Jira E2E |
| B4 | `RaaviDev` migration failure if team insists on old DB | **High** (use `RaaviE2eMcp` instead) |
| B5 | MCP `RAAVI_BASE_URL` / Host header alignment for tenant APIs | **Medium** — document in first live run |

---

## 8. Next steps for Live E2E (operator)

1. Complete §4 bootstrap on running API+SPA (`RaaviE2eMcp`).
2. Mint PAT; export `RAAVI_PAT` + `RAAVI_E2E_*` per [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md).
3. Configure Jira connector (disposable project only).
4. Run **Scenario A** (`ProjectManager`, `create_task`) then **Scenario B** (`DeveloperAgent`, `create_jira_issue`).
5. Record results in addendum to [LIVE_E2E_INITIAL_VERIFICATION_REPORT.md](LIVE_E2E_INITIAL_VERIFICATION_REPORT.md).

Optional: repair or replace `RaaviDev` using `sandbox/data/RaaviDev_pre_mcp_e2e_20261129.bak` if daily dev must stay on that database.

---

## 9. Safe for first live Prepare → Approve → Commit?

| Question | Answer |
|----------|--------|
| Infrastructure safe (disposable DB, no prod)? | **YES** — use **`RaaviE2eMcp`**, not production |
| Schema ready for agent operations? | **YES** on `RaaviE2eMcp` |
| Services running? | **YES** (API 5180, SPA 5173, MCP 7823) — re-start after reboot using §3 |
| Ready for first live E2E test? | **NO** — complete blockers B1–B3 first |

**READY:** SQL migrator path, table inventory, MCP profiles, local service health.  
**BLOCKED:** tenant/users/PAT/Jira.  
**NOT VERIFIED:** PAT auth, MCP tool calls, tenant SPA hostname, Jira upstream.