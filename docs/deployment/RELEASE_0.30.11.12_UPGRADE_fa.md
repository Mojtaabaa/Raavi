# ارتقا به Raavi 0.30.11.12

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.12.zip`

**شامل 0.30.11.11** (اصلاح RTL در PDF، و همهٔ تغییرات 0.30.11.10 و قبل‌تر).

## این نسخه (خلاصه)

**دروازهٔ عامل MCP (ADR-060/061)** — عملیات خودکار با توکن دسترسی شخصی (PAT):

- جدول `agent.Operations` و API `/api/v1/agent-operations/*` (آماده‌سازی → تأیید در مرورگر → ثبت)
- UI **تأیید عملیات عامل** در پروفایل کاربر (`/me/agent-approvals`)
- UI مدیر: **مدیریت ← عامل‌های MCP** — آمار عملیات، وضعیت نمایهٔ جست‌وجو، راهنمای استقرار
- نوشتن از طریق عامل: صفحه، وظیفه، تقویم، حاکمیت/پیوند دانش، Jira (صفحه و وظیفه) — همان سیاست تأیید
- بستهٔ Node **`mcp/`** در زیپ (پروفایل‌های `KnowledgeReader`، `GovernanceAgent`، `ProjectManager`، `AdminAgent`، …) — راه‌اندازی جدا از IIS؛ مستندات در `docs/mcp/` داخل مخزن

**مایگریشن DB:** **بله** — حداقل `AgentOperationsInitial` (schema `agent`) اگر از نسخه‌های قبل از گردش‌کار عامل نیامده‌اید. با نصب ≥ 0.30.11.9 معمولاً `PersonalAccessTokens` و ADR-012 قبلاً اعمال شده‌اند.

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\` (برای کلاینت‌های MCP). پوشهٔ **`sandbox\` را دست نزنید**.

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\frontend
npm ci
npm run build

cd C:\Projects\Ravi\mcp
npm ci
npm run build

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.12 -OutputDirectory C:\Projects\Ravi\artifacts
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\Complete-PartialReleasePackage.ps1 -PackageDirectory C:\Projects\Ravi\artifacts\raavi-0.30.11.12 -Version 0.30.11.12
```

اگر فرانت یا MCP از قبل build شده، می‌توانید `-SkipFrontend` بزنید و فقط `web\` / `mcp\dist` را دستی کپی کنید.

## نصب

1. **پشتیبان SQL** (الزامی اگر اولین بار schema `agent` را می‌گیرید).
2. سرویس‌ها و App Poolها را متوقف کنید.
3. پوشه‌های برنامه را از زیپ جایگزین کنید (**نه** `sandbox\`).
4. از پوشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

   (مسیر را با محل واقعی عوض کنید؛ بدون `-SkipMigrator` تا مایگریشن‌ها اعمال شوند.)

5. App Pool و Workers را بالا بیاورید؛ در مرورگر **Ctrl+F5**.
6. چک‌لیست **smoke** زیر را اجرا کنید.

## چک‌لیست smoke بعد از ارتقا

هدف: مطمئن شوید API، UI و (در صورت نیاز) دروازه MCP سالم‌اند. **بدون تغییر داده در production** مگر در بند «تأیید عملیات» که خودتان آگاهانه انجام می‌دهید.

### الف) پلتفرم (۵ دقیقه)

| # | بررسی | انتظار |
|---|--------|--------|
| 1 | `GET https://{tenant}/health/ready` | `200` Healthy |
| 2 | `GET https://{tenant}/health/status` | `200`، نسخه **0.30.11.12** در JSON (یا صفحهٔ وضعیت `/status`) |
| 3 | ورود مدیر فضای کاری + یک عضو عادی | هر دو بدون خطای ۵۰۰ |
| 4 | یک صفحهٔ شناخته‌شده باز کنید + جست‌وجوی هوشمند | محتوا و ACL مثل قبل |

### ب) UI جدید — MCP و عامل (۱۰ دقیقه)

| # | نقش | مسیر | انتظار |
|---|-----|------|--------|
| 5 | مدیر | **مدیریت ← عامل‌های MCP** | جداول «وضعیت / کانال / نوع» بارگذاری می‌شوند (حتی اگر همه صفر) |
| 6 | مدیر | همان صفحه → لینک **تنظیمات هوش مصنوعی** | نمایهٔ جست‌وجو بدون خطا |
| 7 | عضو | **حساب من ← توکن‌های دسترسی** | ساخت PAT با نام؛ توکن یک‌بار نمایش داده می‌شود |
| 8 | عضو | **حساب من ← تأیید عملیات عامل** | لیست خالی یا عملیات قبلی؛ بدون ۴۰۳ برای کاربر عضو |
| 9 | عضو (نه مدیر) | **مدیریت ← عامل‌های MCP** | دسترسی ندارد (منو نیست یا ۴۰۳) |
| 10 | راهنما | `/help/fa/` | فوتر «نسخهٔ ۰.۳۰.۱۱.۱۲» و بخش «عامل‌های MCP» |

### ج) API با PAT (فقط خواندن، اختیاری ولی توصیه‌شده)

با Bearer همان PAT عضو (نه مدیر سیستم):

```http
GET /api/v1/agent-operations?take=5
Authorization: Bearer <PAT>
```

انتظار: `200` و `{ "items": [...], "total": ... }` (می‌تواند خالی باشد).

```http
GET /api/v1/admin/agent-operations/summary?days=7
```

با PAT **عضو عادی:** `403`. با **مدیر فضای کاری:** `200`.

### د) دروازه MCP روی سرور (اگر استقرار داده‌اید)

پیش‌نیاز: Node ≥ 22.18، `npm ci --omit=dev` در `mcp\`، `npm run build` (یا `dist` از زیپ).

**خواندن (بدون نوشتن):**

```powershell
cd <install>\mcp
$env:RAAVI_VERIFY_BASE_URL="https://{tenant-host}"
$env:RAAVI_VERIFY_PAT="<PAT-مدیر-یا-عضو>"
npm run smoke:governance
```

خروجی: `governance-smoke-results.json` — **۰ failed** (اگر env نباشد اسکریپت skip می‌کند و خطا نیست).

**STDIO سریع (KnowledgeReader):**

```powershell
$env:RAAVI_BASE_URL="https://{tenant-host}"
$env:RAAVI_PAT="<PAT>"
$env:RAAVI_MCP_PROFILE="KnowledgeReader"
node dist\stdio.js
```

از کلاینت MCP: `tools/list` سپس `search_pages` با `q=test`, `take=1` — `success` بدون `isError`.

**AdminAgent (فقط مدیر فضای کاری):**

```powershell
$env:RAAVI_MCP_PROFILE="AdminAgent"
```

`get_agent_operations_summary` → `200` از API؛ `get_indexing_status` در صورت روشن بودن AI.

### ه) تأیید عملیات (اختیاری — یک بار در محیط تست یا صفحهٔ آزمایشی)

فقط اگر می‌خواهید کل زنجیره Prepare → Approve → Commit را در production بسنجید:

1. با کلاینت MCP یا `POST /api/v1/agent-operations/prepare` (مثلاً `wiki.page.label.add` روی صفحهٔ آزمایشی).
2. در مرورگر (ورود با **cookie**، نه PAT): **تأیید عملیات عامل** → تأیید.
3. همان کلاینت: `commit` — وضعیت `Committed`.

**هشدار:** PAT نمی‌تواند «تأیید» کند (`agent.approval_requires_session`). تأیید فقط در UI با ورود عادی.

### پایان

اگر بندهای **۵، ۷، ۱۰** و **health/ready** سبز بودند، ارتقای **0.30.11.12** برای استفادهٔ روزمره قابل قبول است. شکست smoke MCP فقط به معنی «دروازه MCP را چک کنید» است، نه شکست کل راوی.

## دروازه MCP روی سرور

اگر تا کنون MCP نصب نکرده‌اید، از صفر: **[MCP_INSTALL_UPGRADE_fa.md](MCP_INSTALL_UPGRADE_fa.md)** (نصب اولیه، NSSM، IIS، به‌روزرسانی، عیب‌یابی).

خلاصه:

- باینری در زیپ: `mcp\` (Node ≥ 22.18)
- معمول: listener HTTP روی `127.0.0.1:7823` + قانون IIS برای `https://{tenant}/mcp`
- انگلیسی: `docs/mcp/DEPLOYMENT_GUIDE.md` در زیپ

## بازگشت (Rollback)

پوشهٔ قبلی `api\` / `web\` را از پشتیبان فایل برگردانید. مایگریشن `agent` را با بازگردانی DB هم‌زمان کنید؛ حذف دستی schema توصیه نمی‌شود.