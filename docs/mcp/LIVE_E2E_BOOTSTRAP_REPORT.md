# Live MCP E2E — system bootstrap report (2026-11-29)

**Stop boundary:** Steps 1–4 only; **no PAT**, no agent Prepare/Approve/Commit, no business mutations.

**Ready for PAT creation?** **NO**

---

## Step 1 — Environment verification

| Check | Result | Status |
|-------|--------|--------|
| API process | `Raavi.Api.exe` listening on `http://localhost:5180` (started with `ConnectionStrings:System` → **`Database=RaaviE2eMcp`**, LocalDB, CL 130) | **READY** |
| Effective DB vs target | Session that launched API used `RaaviE2eMcp`; machine env `RAAVI_ConnectionStrings__System` is set but **must match** the running process after any restart | **READY** (re-verify after restart) |
| `GET /health/ready` + `Host: admin.raavi.localhost` | **200** | **READY** |
| `GET /health/status` SQL checks | `sql` + `sql_speed` **Healthy** | **READY** |
| System host config | `Raavi:Hosting:SystemHost` = `admin.raavi.localhost`; `TenantBaseDomains` = `raavi.localhost`; SPA public port **5173** | **READY** |
| `RaaviE2eMcp` tenants/users (read-only) | `system.Tenants` **0**; `identity.Users` **0** | **READY** (empty install) |
| Bootstrap settings in **running** API | `RAAVI_Raavi__Authentication__Bootstrap__SystemAdministrator__*` = **not set** at assessment time | **BLOCKED** for Step 2 until set |
| Migrator / schema changes this session | **Not run** | **READY** (per charter) |

### Documented bootstrap implementation (code review — no changes made)

| Item | Location | Matches docs? |
|------|----------|---------------|
| `Raavi:Authentication:Bootstrap:SystemAdministrator` | `BootstrapAdministratorSeeder`, `IdentitySecurity.BootstrapAdministratorSettings` | **YES** — [IDENTITY_API.md](../api/IDENTITY_API.md) § Bootstrapping |
| Seeder behavior | Creates user + `SystemAdministrator` role when none exist; `MustChangePassword`; temp password from config | **YES** |
| `POST /api/v1/auth/system/first-login` | `IdentityEndpoints` → `SystemIdentityService.FirstLoginAsync` → `{acceptUrl}` to `/system/setup` | **YES** |
| TOTP / setup | `/system/setup` inspect + complete; `SystemMfaRequired` default **true** (`authentication.json`) | **YES** |
| `POST /api/v1/system/tenants` | [TENANCY_API.md](../api/TENANCY_API.md) | **YES** (not exercised yet) |
| `POST /api/v1/system/tenants/{id}/invitations` | IDENTITY_API.md | **YES** (not exercised yet) |

**Deviations:** None found between documented flow and current API build.

**SPA:** `http://localhost:5173/` — **READY** (assumed running). System UI: `http://admin.raavi.localhost:5173` (browser; hostname must resolve — see [DEVELOPMENT_GUIDE.md](../development/DEVELOPMENT_GUIDE.md)).

**MCP HTTP:** `http://127.0.0.1:7823/health` — **NOT VERIFIED** in this bootstrap pass (not required for Steps 1–4).

---

## Step 2 — System Administrator bootstrap

| Item | Status |
|------|--------|
| Bootstrap env vars set on API process | **BLOCKED** — not set; seeder outcome = `NotConfigured` |
| API restart with bootstrap config | **NOT VERIFIED** |
| `POST /auth/system/first-login` | **NOT VERIFIED** |
| SPA `/system/setup` + TOTP | **NOT VERIFIED** |
| Remove bootstrap env + restart | **NOT VERIFIED** |
| MFA sign-in after bootstrap | **NOT VERIFIED** |

### Operator procedure (no secrets in repo/logs)

```powershell
# In the API process environment only (do not commit):
$env:RAAVI_ConnectionStrings__System='Server=(localdb)\MSSQLLocalDB;Database=RaaviE2eMcp;Integrated Security=true;TrustServerCertificate=true'
$env:RAAVI_Raavi__Database__CompatibilityLevel='130'
$env:RAAVI_Raavi__Authentication__Bootstrap__SystemAdministrator__Email='<operator-email>'
$env:RAAVI_Raavi__Authentication__Bootstrap__SystemAdministrator__InitialPassword='<temporary-strong-password>'

# Stop existing Raavi.Api on 5180, then:
cd C:\Projects\Ravi\backend
dotnet run --project Raavi.Api --launch-profile http
```

1. Open `http://admin.raavi.localhost:5173/system/login` — temp password → `auth.first_login_required`.
2. Complete first-login flow (`/auth/system/first-login` → setup URL).
3. Enroll TOTP; set **new** password (policy, ≠ temporary).
4. **Unset** bootstrap env vars; restart API.
5. Sign in with MFA.

---

## Step 3 — E2E tenant `acme`

| Item | Status |
|------|--------|
| Inspect existing `acme` tenant | **READY** — none in DB |
| `POST /api/v1/system/tenants` (authenticated system session) | **BLOCKED** — depends on Step 2 |

**Intended body (when unblocked):**

```json
{
  "code": "acme",
  "slug": "acme",
  "displayNameFa": "محیط آزمایشی MCP",
  "displayNameEn": "MCP E2E Test Workspace",
  "defaultLocale": "fa",
  "timeZone": "Asia/Tehran",
  "calendar": "persian"
}
```

**Verify after create:** status **Active**, provisioning complete, canonical host `http://acme.raavi.localhost:5173` (per hosting config).

---

## Step 4 — Tenant administrator invitation

| Item | Status |
|------|--------|
| Operator test email for invitation | **NOT VERIFIED** — not supplied in this session |
| `POST /api/v1/system/tenants/{id}/invitations` `{ tenantAdministrator: true }` | **BLOCKED** |
| Accept invitation on tenant SPA | **NOT VERIFIED** |
| `GET /api/v1/host/context` on tenant host | **NOT VERIFIED** |

---

## Step 5 — PAT

| Item | Status |
|------|--------|
| Create PAT | **NOT STARTED** (per charter) |

---

## Blockers summary

| ID | Blocker |
|----|---------|
| S2 | Bootstrap `Email` + `InitialPassword` env vars not applied to running API |
| S2b | SPA first-login + TOTP requires operator in browser |
| S3–S4 | System-authenticated session not available |
| S4 | Tenant administrator e-mail: operator chose **same as bootstrap e-mail** (value not recorded here) |
| S0 | Operator confirmed **cannot set bootstrap env yet** (2026-11-29) |

---

## Next steps (operator)

1. Set bootstrap env vars → restart API → complete Steps 2–4 in SPA.
2. Re-run verification queries (tenant count, host context) — optional addendum to this report.
3. Proceed to PAT minting only when Steps 2–4 are **READY** — see [LIVE_E2E_ENVIRONMENT_READINESS.md](LIVE_E2E_ENVIRONMENT_READINESS.md).

---

## Cross-reference

- Prior assessment: [LIVE_E2E_INITIAL_VERIFICATION_REPORT.md](LIVE_E2E_INITIAL_VERIFICATION_REPORT.md)
- Infrastructure: [LIVE_E2E_ENVIRONMENT_READINESS.md](LIVE_E2E_ENVIRONMENT_READINESS.md)