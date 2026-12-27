# Live MCP E2E — Initial verification report (2026-11-29)

**Outcome:** **BLOCKED** — no live prepare/approve/commit scenarios executed. Environment assessment and connectivity probes only. **No production data touched.**

**Environment prep (2026-11-29):** [LIVE_E2E_ENVIRONMENT_READINESS.md](LIVE_E2E_ENVIRONMENT_READINESS.md) — `RaaviE2eMcp` schema + services; tenant/PAT/Jira still **BLOCKED**.

**Agent constraint:** No backend/frontend code, migrations, or approval-semantics changes during this run (per verification charter).

---

## 1. Environment assessment

| Item | Finding | Status |
|------|---------|--------|
| **Configured Raavi API** (`RAAVI_BASE_URL`) | `http://127.0.0.1:29999` (host/port only; no secrets logged) | **Not listening** (connection refused) |
| **Default dev API profile** | `http://localhost:5180` (launch profile `http`) | **Was down** at start; started temporarily for probes (stopped after assessment) |
| **SPA** (`5173` or `RAAVI_E2E_APP_URL`) | Not reachable | **Down** |
| **MCP HTTP** (`127.0.0.1:7823`, `POST /mcp`) | Not listening | **Down** |
| **`sandbox/secrets/`** | Empty (no `installation.env` / PAT file in repo) | **No repo-stored credentials** |
| **User env** | `RAAVI_PAT` present (redacted); `RAAVI_E2E_*` not set | PAT **not valid** against local `RaaviDev` probe (see below) |
| **SQL** | Docker not installed; **LocalDB** `(localdb)\MSSQLLocalDB` | `RaaviDev` exists; tenant slug **`acme`** |
| **RaaviDev schema** | No `identity.PersonalAccessTokens` table | **Schema behind current code** — live PAT auth / agent ops not viable on this DB without **Migrator** |
| **Feature flags** (`sandbox/config/feature-flags.json`) | Wiki, Tasks, Calendar enabled | OK for planned scenarios (once stack is current) |
| **Jira connector** | Not verified (no live Integrations API; disposable Jira project not configured in this session) | **Missing for Scenario B** |
| **Dedicated E2E tenant** | Only `acme` on `RaaviDev` — dev data, not an isolated disposable E2E tenant | **Use pilot tenant or fresh workspace** for real E2E |

### Connectivity evidence (non-secret)

| Probe | Result |
|-------|--------|
| `GET http://127.0.0.1:29999/health/ready` | Connection refused |
| `GET http://localhost:5180/health/ready` (no tenant host) | Connection refused (before API start) |
| `GET http://localhost:5180/health/ready` with `Host: acme.raavi.localhost` | **200 Healthy** (after temporary API + LocalDB `RaaviDev`) |
| `GET http://localhost:5180/api/v1/host/context` with tenant `Host` | **500** (stale DB / tenancy stack on aged `RaaviDev`) |
| `GET http://localhost:5180/api/v1/account/profile` with PAT + tenant `Host` | **404** |
| `GET http://localhost:5173/` | Connection refused |
| `GET http://127.0.0.1:7823/health` | Connection refused |

---

## 2. Profile / tool plan vs. requested scenarios

| Requested tool | Profile named in charter | Actual MCP registration (`mcp/src/profiles.ts`) |
|----------------|--------------------------|---------------------------------------------------|
| `create_jira_issue` | `DeveloperAgent` | **Yes** — `JIRA_WRITE_TOOLS` |
| `create_task` | `DeveloperAgent` | **No** — `create_task` is on **`ProjectManager`** only |

`DeveloperAgent` still exposes **`prepare_agent_operation`** / **`commit_agent_operation`**, so `task.create` could be prepared generically if the user has task permissions, but the named tool **`create_task`** is not in `tools/list` for `DeveloperAgent`. **Recommendation:** run Scenario A with **`RAAVI_MCP_PROFILE=ProjectManager`** or extend profile design explicitly if `DeveloperAgent` must own task writes.

---

## 3. Scenario A — Create task

| Step | Result |
|------|--------|
| 1. Authenticate test user | **NOT RUN** — no matching live API + session |
| 2. MCP transport connect | **NOT RUN** |
| 3. `tools/list` (DeveloperAgent) | **NOT RUN** (live); mock profile tests in CI only |
| 4–10. Prepare → approve → commit → verify task / audit | **NOT RUN** |
| Negative cases (re-commit, revoke, reject, expire) | **NOT RUN** |

**Reason:** Primary API endpoint down; local `RaaviDev` not migrated for PAT/agent tables; SPA down for approval; configured PAT not bound to reachable API.

---

## 4. Scenario B — Create Jira issue

| Step | Result |
|------|--------|
| 1–8. Full Jira + Raavi link flow | **NOT RUN** |
| Prepare does not POST Jira | **Not observed live** (covered only by `Raavi.Tests.Agents` + fake HTTP) |
| Duplicate commit / invalid project / connection failure | **NOT RUN** live |

**Reason:** Same stack blockers as Scenario A; no verified disposable Jira project + connector on a running API.

---

## 5. Evidence collected this session

- Environment table and probe results above.
- Temporary API listener log: bound to `http://localhost:5180`; tenant resolution errors on `Host: localhost` (expected — must use `*.raavi.localhost`).
- **No** MCP `initialize` / `tools/list` JSON from live host.
- **No** `operationId`, approval screenshots, Jira issue keys, or audit exports.
- Credentials **not** written to this report or to `agent-write-e2e-results.json`.

---

## 6. Defects / gaps (severity)

| ID | Severity | Description |
|----|----------|-------------|
| E2E-ENV-01 | **Blocker** | Configured API (`127.0.0.1:29999`) not running — PAT cannot be exercised. |
| E2E-ENV-02 | **Blocker** | SPA + MCP HTTP hosts not running — full MCP transport path not available. |
| E2E-ENV-03 | **Blocker** | `RaaviDev` missing `identity.PersonalAccessTokens` — schema drift; run **Migrator** or use a current pilot DB. |
| E2E-ENV-04 | **High** | No disposable Jira project + connector documented for E2E tenant. |
| E2E-PLAN-01 | **Medium** | Charter pairs `create_task` with `DeveloperAgent`; product maps task writes to **ProjectManager**. |

No application **code** defects filed from live mutation tests (none executed).

---

## 7. Configuration checklist (execute before re-run)

Complete in order; do **not** use production tenant or production Jira.

1. **Database:** Apply migrations to a dedicated DB (`cd backend && dotnet run --project Raavi.Migrator`) or use a pilot SQL instance; confirm `identity.PersonalAccessTokens` exists.
2. **API:** Start `Raavi.Api` with connection string + `ASPNETCORE_ENVIRONMENT=Development`; confirm `GET /health/ready` with tenant `Host` (e.g. `acme.raavi.localhost`) → 200.
3. **Workers (optional):** For notifications/outbox parity during E2E.
4. **SPA:** `cd frontend && npm run dev`; open `http://<slug>.raavi.localhost:5173`.
5. **Test user:** Workspace member with **task create** + **page edit** + **Jira** permissions; mint **PAT** from Account (store in OS env only).
6. **Align URLs:** Set `RAAVI_BASE_URL` to the **same** API the PAT was issued against (include tenant host if reverse-proxied).
7. **MCP HTTP:**  
   ```powershell
   cd mcp; npm ci; npm run build
   $env:RAAVI_BASE_URL="http://localhost:5180"   # or pilot URL
   $env:RAAVI_PAT="<from step 5>"
   $env:RAAVI_MCP_PROFILE="ProjectManager"       # Scenario A
   # $env:RAAVI_MCP_PROFILE="DeveloperAgent"      # Scenario B (+ prepare_agent_operation for task if required)
   $env:RAAVI_MCP_HTTP_PORT="7823"
   node dist/http.js
   ```
8. **Jira (Scenario B):** Admin → Integrations → Jira connector to **disposable** Server/DC project; note `connectorId`, `pageId` with edit rights, `projectKey`, `issueTypeId`.
9. **Hosts file (local):** `acme.raavi.localhost` → 127.0.0.1 if using dev hosting config.
10. **Runbook:** [AGENT_WRITE_E2E.md](AGENT_WRITE_E2E.md) and this report’s scenarios; record results in a **follow-up** report dated after execution.

### Suggested execution command (after checklist)

Semi-automated REST leg (approval still manual):

```powershell
$env:RAAVI_E2E_BASE_URL="http://localhost:5180"
$env:RAAVI_E2E_APP_URL="http://acme.raavi.localhost:5173"
$env:RAAVI_E2E_PAT=$env:RAAVI_PAT
$env:RAAVI_E2E_SPACE_KEY="acme"   # or actual space key
cd mcp; npm run e2e:agent-writes
```

For **MCP-native** evidence, use an MCP client against `POST http://127.0.0.1:7823/mcp` with `Authorization: Bearer <PAT>` and capture `initialize`, `tools/list`, `create_task` / `create_jira_issue`, `commit_agent_operation` responses (redact tokens).

---

## 8. Recovery / cleanup

- Background API instance started for probes on this machine was **stopped** (`Raavi.Api` on port 5180).
- **No** tasks, Jira issues, or agent operations were created in this session.
- No database migrations or destructive SQL executed.

---

## 9. Production blockers (unchanged)

1. **Live** MCP E2E (task + calendar minimum; Jira recommended) — **not completed**.
2. Pilot sign-off on cross-system Jira create partial-failure policy (documented in Phase 4b.2).
3. Operator runbook with real dates for E2E execution on pilot tenant.

---

## 10. Recommendation

**Live MCP approval + commit flow is *not* ready for broader E2E sign-off** until the checklist in §7 is satisfied and Scenarios A/B are re-run with captured evidence (operation IDs, approval outcome, committed resources, audit).

**Ready for next step:** Provision a **current** pilot stack (or refresh `RaaviDev` via Migrator), start API + SPA + MCP HTTP, align `RAAVI_BASE_URL` with the PAT issuer, run Scenario A on **ProjectManager** (or adjust profile charter), Scenario B on **DeveloperAgent**, then file **`LIVE_E2E_INITIAL_VERIFICATION_REPORT.md`** addendum or `LIVE_E2E_EXECUTION_REPORT.md` with pass/fail per step.

Once stack is up, the assignee can re-invoke this verification without code changes using the checklist above.