# ارتقا به Raavi 0.30.11.15

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.15.zip`  
**ساخت:** ۲۰۲۶-۱۲-۰۷ — commit در `release.json`: **`40d5f8c`** (MCP OAuth فاز ۱۱a–۱۱b)

**شامل 0.30.11.14** و همهٔ تغییرات قبل‌تر.

## این نسخه (خلاصه)

### MCP OAuth برای کلاینت HTTP از راه دور (فاز ۱۱)

- **۱۱a — metadata محافظت‌شده (RFC 9728):**  
  `GET /.well-known/oauth-protected-resource` و `GET /api/v1/mcp/oauth/challenge` (پیش‌فرض OAuth **خاموش** → ۴۰۴؛ بدون تغییر برای PAT/STDIO)
- **۱۱b — صدور توکن (OpenIddict):**  
  `/.well-known/openid-configuration`, `/connect/authorize` (نیاز به session), `/connect/token` (authorization code + **PKCE**)  
  API ادمین: `GET/POST/PUT/DELETE /api/v1/admin/mcp/oauth-clients`  
  Bearer JWT روی API با claim `raavi:mcp_oauth_client_id` (بدون `raavi:pat_id`)
- **تنظیمات (هر دو درخت sandbox):** `Raavi:Mcp:OAuth:Enabled` (پیش‌فرض `false`), `AllowDynamicClientRegistration`, `AccessTokenLifetimeMinutes`, `RefreshTokenLifetimeDays`
- **پیش‌نیاز فعال‌سازی:** بعد از `Enabled: true` حتماً **ری‌استارت API** (ثبت OpenIddict فقط در راه‌اندازی)

**هنوز در این نسخه نیست:** UI ثبت کلاینت (۱۱d)، صفحهٔ رضایت کاربر (۱۱e)، انتقال `WWW-Authenticate` در MCP Node (۱۱f). تا ۱۱e، authorize با session موجود به‌صورت خودکار تأیید می‌شود.

راهنمای MCP: `docs/mcp/MCP_INSTALL_UPGRADE_fa.md` و گزارش‌ها `PHASE_11A_IMPLEMENTATION_REPORT.md`, `PHASE_11B_IMPLEMENTATION_REPORT.md`.

### همان 0.30.11.14

فیلدهای صفحه، فرم درخواست + playbook، cron گردش‌کار، MCP فاز ۹–۱۰، و مایگریشن‌های Wiki/Agent قبلی.

**مایگریشن DB (از 0.30.11.14):** **بله** — اگر قبلاً ۰.۳۰.۱۱.۱۴ را اعمال کرده‌اید، فقط Identity:

| مایگریشن | موضوع |
|-----------|--------|
| `McpOAuthOpenIddict` | `identity.McpOAuthClients` (RLS) + جداول OpenIddict |

اگر از نسخهٔ قدیمی‌تر می‌آیید، ابتدا [RELEASE_0.30.11.14_UPGRADE_fa.md](RELEASE_0.30.11.14_UPGRADE_fa.md) را ببینید.

**پشتیبان SQL** قبل از ارتقا **الزامی** است.

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\` (merge با ConfigSync)، `scripts\`, `docs\`, `release.json`. **`sandbox\` را جایگزین نکنید.**

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx

cd C:\Projects\Ravi\frontend
npm ci
npm run build

cd C:\Projects\Ravi\mcp
npm ci
npm run build

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.15 -OutputDirectory C:\Projects\Ravi\artifacts
```

---

## نصب

1. **پشتیبان SQL**
2. توقف App Poolها + Workers (+ سرویس MCP در صورت وجود)
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (**نه** `sandbox\`)
4. از ریشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

5. ConfigSync کلیدهای جدید `Raavi:Mcp:OAuth` را از `sandbox-defaults` به `sandbox\config` اضافه می‌کند (مقدار پیش‌فرض OAuth خاموش است).
6. راه‌اندازی مجدد API و Workers؛ در مرورگر **Ctrl+F5**
7. چک‌لیست smoke زیر

### فعال‌سازی اختیاری MCP OAuth

1. در `sandbox\config\appsettings.json`: `Raavi:Mcp:OAuth:Enabled` → `true`
2. **ری‌استارت API**
3. با ادمین tenant: `POST /api/v1/admin/mcp/oauth-clients` (redirect URIهای https یا http روی localhost)
4. smoke: `GET /.well-known/openid-configuration` روی هاست tenant؛ authorize با session مرورگر + PKCE

---

## چک‌لیست smoke (۱۵ دقیقه)

| # | کار | انتظار |
|---|-----|--------|
| 1 | ورود به فضای تست | بدون خطا |
| 2 | `GET …/health/status` یا `/status` | نسخه **0.30.11.15** |
| 3 | MCP OAuth خاموش | `GET /.well-known/oauth-protected-resource/mcp` → **۴۰۴**؛ PAT MCP مثل قبل |
| 4 | (اختیاری) OAuth روشن + restart API | metadata ۲۰۰؛ ثبت کلاینت از API ادمین |
| 5 | فیلد صفحه / درخواست (از 0.30.11.14) | یک سناریو کوتاه |
| 6 | پروفایل ← تأیید عملیات عامل | در صورت استفاده از MCP |

---

## عیب‌یابی

- **Migrator خطا روی OpenIddict:** لاگ Identity؛ پشتیبان را برگردانید.
- **OAuth روشن است ولی `/connect/*` ۴۰۴:** API بعد از تغییر `Enabled` ری‌استارت نشده.
- **نسخه در /status قدیمی است:** `release.json` در ریشهٔ نصب و کش مرورگر (Ctrl+F5).