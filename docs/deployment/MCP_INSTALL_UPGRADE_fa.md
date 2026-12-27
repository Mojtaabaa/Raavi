# نصب و به‌روزرسانی دروازه MCP (راوی)

راهنمای **مدیر نصب** برای استقرار بستهٔ Node `mcp/` کنار Raavi (API + SPA). این سرویس **جایگزین API نیست**؛ فقط پروتکل MCP را به همان REST موجود با **توکن دسترسی شخصی (PAT)** وصل می‌کند (ADR-060).

> **UI راوی:** **مدیریت ← عامل‌های MCP** آمار عملیات عامل، وضعیت ایندکس جست‌وجوی هوشمند و **بررسی درگاه** (`Raavi:Mcp:GatewayHealthUrl` → معمولاً `http://127.0.0.1:7823/health`) را نشان می‌دهد؛ **نصب سرویس Node همچنان روی سرور (NSSM/IIS) انجام می‌شود، نه از داخل SPA.**

---

## ۱. قبل از شروع

| مورد | الزام |
|------|--------|
| Raavi API + SPA | نصب‌شده و `GET /health/ready` سالم |
| نسخهٔ راوی | **≥ 0.30.11.12** (schema `agent` + PAT) |
| Node.js | **22.18+** روی ماشینی که `mcp` را اجرا می‌کند |
| HTTPS | برای کلاینت‌های شبکه؛ listener MCP فقط روی **127.0.0.1** |
| PAT | هر کاربر از **حساب من ← توکن‌های دسترسی** می‌سازد (در `sandbox/config` نگذارید) |

**دو الگوی استقرار:**

| الگو | کاربرد |
|------|---------|
| **A — HTTP روی سرور** | IDE/کلاینت از شبکه به `https://{tenant}/mcp` |
| **B — STDIO روی PC کاربر** | بدون سرویس روی سرور؛ Cursor/Claude Desktop با `node dist/stdio.js` |

اگر تا کنون MCP نصب نکرده‌اید و فقط می‌خواهید یک توسعه‌گر آزمایش کند، الگو **B** کافی است. برای تیم یا کلاینت از راه دور، الگو **A** لازم است.

---

## ۲. نصب اولیه (از بستهٔ انتشار)

### ۲.۱ کپی فایل‌ها

از زیپ `raavi-<version>.zip` (مثلاً 0.30.11.12):

```
D:\Raavi\mcp\
  package.json
  package-lock.json
  tsconfig.json
  src\
  dist\          ← اگر در زیپ هست
  scripts\
```

پوشهٔ **`sandbox\`** را از زیپ جایگزین **نکنید**.

### ۲.۲ وابستگی‌ها و بیلد

```powershell
cd D:\Raavi\mcp
npm ci --omit=dev
# اگر dist\ در زیپ نبود یا خالی بود:
npm run build
```

بررسی:

```powershell
node -e "console.log(process.version)"   # v22.18.x یا بالاتر
Test-Path .\dist\http.js, .\dist\stdio.js
```

### ۲.۳ پیکربندی محیط (HTTP روی سرور)

متغیرها را در **NSSM / سرویس ویندوز / متغیر محیط ماشین** بگذارید، **نه** در `sandbox/config/*.json`.

| متغیر | الزام | توضیح |
|--------|--------|--------|
| `RAAVI_BASE_URL` | بله | نشانی عمومی **همان تننت**، مثلاً `https://wiki.acme.local` (بدون `/api`) |
| `RAAVI_MCP_HTTP_PORT` | خیر | پیش‌فرض **7823** |
| `RAAVI_MCP_PROFILE` | خیر | پیش‌فرض `KnowledgeReader` — جدول پروفایل را ببینید |
| `RAAVI_MCP_CLIENT_ID` | خیر | شناسهٔ لاگ/عملیات عامل |
| `RAAVI_MCP_CORRELATION_PREFIX` | خیر | پیش‌فرض `mcp` |

**در production برای HTTP:** `RAAVI_PAT` را روی سرور **تنظیم نکنید**. هر درخواست باید `Authorization: Bearer <PAT-کاربر>` بفرستد. (فقط حالت STDIO روی PC توسعه‌گر معمولاً PAT را در env می‌گذارد.)

### ۲.۴ اجرای سرویس HTTP (NSSM — نمونه)

یک سرویس **به ازای هر فضای کاری (هاست تننت)**؛ اگر چند subdomain دارید، پورت‌ها را جدا کنید (7823، 7824، …).

```powershell
# مسیر node را با نصب واقعی عوض کنید
$node = "C:\Program Files\nodejs\node.exe"
$app  = "D:\Raavi\mcp"

nssm install RaaviMcp-Acme $node "$app\dist\http.js"
nssm set RaaviMcp-Acme AppDirectory $app
nssm set RaaviMcp-Acme AppStdout "$app\logs\mcp-stdout.log"
nssm set RaaviMcp-Acme AppStderr "$app\logs\mcp-stderr.log"
nssm set RaaviMcp-Acme AppEnvironmentExtra `
  "RAAVI_BASE_URL=https://acme.raavi.local" `
  "RAAVI_MCP_HTTP_PORT=7823" `
  "RAAVI_MCP_PROFILE=KnowledgeReader"
nssm start RaaviMcp-Acme
```

بررسی محلی:

```powershell
Invoke-RestMethod http://127.0.0.1:7823/health
```

انتظار: `status: ok`, `product: raavi-mcp`.

**نمایش در UI راوی (ادمین تننت):** در هر دو فایل `sandbox/config/appsettings.json` و `sandbox-defaults/config/appsettings.json` مقدار زیر را تنظیم کنید تا صفحهٔ **مدیریت ← عامل‌های MCP** بتواند همان endpoint را از API پروب کند (فقط loopback؛ بدون secret):

```json
"Raavi": {
  "Mcp": {
    "GatewayHealthUrl": "http://127.0.0.1:7823/health"
  }
}
```

پس از تغییر، برنامهٔ API را یک‌بار ری‌استارت کنید.

### ۲.۵ پروکسی IIS (ARR + URL Rewrite)

به **سایت SPA** همان تننت (جایی که `web.config` قرار دارد) یک قانون **قبل از** SPA fallback اضافه کنید. نشانی API داخلی را مثل `web.config` موجود تنظیم کنید.

```xml
<!-- نمونه: فقط مسیر /mcp به listener محلی -->
<rule name="Raavi MCP proxy" stopProcessing="true">
  <match url="^mcp(/.*)?$" />
  <serverVariables>
    <set name="HTTP_X_FORWARDED_HOST" value="{HTTP_HOST}" />
    <set name="HTTP_X_FORWARDED_PROTO" value="https" />
  </serverVariables>
  <action type="Rewrite" url="http://127.0.0.1:7823{R:1}" />
</rule>
```

- کلاینت: `POST https://acme.raavi.local/mcp` با هدر `Authorization: Bearer …`
- **هرگز** PAT را در query string نگذارید.
- در صورت نیاز، محدودیت IP یا احراز اضافه در IIS/فایروال.

جزئیات کلی IIS: [INSTALL_WINDOWS_IIS_fa.md](INSTALL_WINDOWS_IIS_fa.md).

### ۲.۶ پروفایل ابزار (`RAAVI_MCP_PROFILE`)

هر **پروسهٔ MCP** یک پروفایل دارد. برای پروفایل دیگر سرویس دوم با پورت دیگر بسازید (یا STDIO روی PC کاربر).

| پروفایل | کاربرد تقریبی |
|---------|----------------|
| `KnowledgeReader` | جست‌وجو و خواندن صفحه |
| `KnowledgeEditor` | خواندن + نوشتن صفحه (با تأیید) |
| `ProjectManager` | وظایف + تقویم + Jira وظیفه |
| `GovernanceAgent` | نگهداری دانش، کیفیت، compositeها |
| `DeveloperAgent` | Jira صفحه + پوشش مستند |
| `AdminAgent` | نمایه AI، سلامت، آمار عملیات (مدیر فضای کاری) |

فهرست کامل: `docs/mcp/TOOL_CATALOG.md` داخل زیپ.

### ۲.۷ تأیید عملیات نوشتن

ابزارهای نوشتن **prepare → تأیید در مرورگر (session) → commit** می‌روند. PAT **نمی‌تواند** تأیید کند. کاربران از **حساب من ← تأیید عملیات عامل** استفاده می‌کنند.

---

## ۳. نصب سبک — STDIO روی PC توسعه‌گر (بدون سرویس سرور)

```powershell
# از مخزن یا از D:\Raavi\mcp کپی‌شده
cd D:\Raavi\mcp
npm ci
npm run build

$env:RAAVI_BASE_URL="https://acme.raavi.local"
$env:RAAVI_PAT="<PAT-شخصی>"          # هرگز commit نکنید
$env:RAAVI_MCP_PROFILE="KnowledgeEditor"
node dist\stdio.js
```

نمونه Cursor (`mcp.json`):

```json
{
  "mcpServers": {
    "raavi-acme": {
      "command": "node",
      "args": ["D:\\Raavi\\mcp\\dist\\stdio.js"],
      "env": {
        "RAAVI_BASE_URL": "https://acme.raavi.local",
        "RAAVI_PAT": "…",
        "RAAVI_MCP_PROFILE": "KnowledgeEditor"
      }
    }
  }
}
```

---

## ۴. به‌روزرسانی MCP

با هر ارتقای Raavi که پوشهٔ `mcp\` را در زیپ دارد (از **0.30.11.12**):

1. سرویس NSSM مربوط را **توقف** کنید (`nssm stop RaaviMcp-Acme`).
2. پوشهٔ `mcp\` را از زیپ جایگزین کنید (**`logs\` محلی را نگه دارید** اگر دارید).
3. ```powershell
   cd D:\Raavi\mcp
   npm ci --omit=dev
   npm run build
   ```
4. اگر `package.json` / lock عوض شده، همان `AppEnvironmentExtra` را نگه دارید (معمولاً تغییر نمی‌کند).
5. سرویس را **start** کنید؛ `GET http://127.0.0.1:7823/health`.
6. در صورت تغییر قوانین proxy، `web.config` را بازبینی کنید (معمولاً ثابت می‌ماند).
7. چک‌لیست smoke بخش **د)** در [RELEASE_0.30.11.12_UPGRADE_fa.md](RELEASE_0.30.11.12_UPGRADE_fa.md).

**توجه:** ارتقای `api\` / `migrator\` با **ConfigSync** جدا از MCP است؛ هر دو را در یک پنجره نگهداری هماهنگ کنید.

اگر قبلاً فقط API را ارتقا داده‌اید و `mcp\` نداشته‌اید، این سند همان **نصب اولیه** §۲ است؛ مایگریشن DB را دوباره نزنید مگر نسخهٔ Raavi عقب باشد.

---

## ۵. آزمون پس از نصب / به‌روزرسانی

### محلی (سرور)

```powershell
cd D:\Raavi\mcp
$env:RAAVI_VERIFY_BASE_URL="https://acme.raavi.local"
$env:RAAVI_VERIFY_PAT="<PAT-مدیر-یا-عضو>"
npm run smoke:governance
```

خروجی: `governance-smoke-results.json` — تعداد failed باید **۰** باشد (با PAT مناسب).

### از شبکه

با کلاینت MCP یا `curl` (فقط health عمومی از بیرون **توصیه نمی‌شود**؛ health روی پورت loopback است):

- پروکسی: `POST https://{tenant}/mcp` با Bearer و بدنه JSON-RPC مطابق MCP Streamable HTTP.

### UI راوی

- مدیر: **مدیریت ← عامل‌های MCP**
- عضو: ساخت PAT + صفحهٔ تأیید عملیات

### تأیید نهایی عامل (E2E زنده، اختیاری)

پس از smoke، با PAT همان کاربری که در مرورگر تأیید می‌کند: `docs/mcp/AGENT_WRITE_E2E.md` یا `mcp\scripts\run-agent-write-e2e.ps1` (متغیر `RAAVI_E2E_PAT` را فقط در نشست بگذارید). خروجی بدون راز: `mcp\agent-write-e2e-results.json`.

---

## ۶. عیب‌یابی

| علامت | احتمال | اقدام |
|--------|--------|--------|
| `401` روی `/mcp` | PAT نامعتبر/منقضی | PAT تازه؛ هدر `Authorization: Bearer` |
| `403` روی ابزار admin | نقش/پروفایل | `AdminAgent` + مدیر فضای کاری |
| `404` روی محتوا | ACL راوی | طبیعی است؛ MCP حق بیشتر از کاربر ندارد |
| سرویس بالا نمی‌آید | Node قدیمی یا بدون build | `node -v`، `npm run build` |
| پروکسی 502 | سرویس MCP خاموش یا پورت اشتباه | health روی 127.0.0.1:7823 |
| تأیید کار نمی‌کند | تأیید با PAT | فقط ورود مرورگر + UI تأیید |
| چند تننت روی یک سرور | یک `RAAVI_BASE_URL` | سرویس جدا per host + پورت جدا |

لاگ: stderr سرویس NSSM (`AppStderr`). **PAT را در لاگ نچسبانید.**

---

## ۷. امنیت (خلاصه)

- PAT = همان حقوق کاربر در API؛ در ویکی یا تیکت نفرستید.
- Listener روی `127.0.0.1` نگه دارید؛ TLS را IIS/ARR تمام کند.
- **OAuth برای MCP (HTTP دور):** طراحی فاز ۱۱ پذیرفته شده (افزونه ADR-060) — تا پیاده‌سازی، فقط **PAT**؛ پس از فعال‌سازی `Raavi:Mcp:OAuth:Enabled` کلاینت‌های از راه دور با PKCE.
- جزئیات: `docs/mcp/SECURITY_MODEL.md` در زیپ.

---

## ۸. مراجع

| سند | موضوع |
|-----|--------|
| [RELEASE_0.30.11.12_UPGRADE_fa.md](RELEASE_0.30.11.12_UPGRADE_fa.md) | ارتقای کل راوی + smoke |
| [../mcp/DEPLOYMENT_GUIDE.md](../mcp/DEPLOYMENT_GUIDE.md) | خلاصه انگلیسی |
| [../mcp/README.md](../mcp/README.md) | فازها و گزارش‌ها |
| [../mcp/PHASE_6_IMPLEMENTATION_REPORT.md](../mcp/PHASE_6_IMPLEMENTATION_REPORT.md) | UI مدیر MCP |