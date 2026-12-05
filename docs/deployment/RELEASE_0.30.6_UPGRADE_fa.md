# ارتقا به Raavi 0.30.6

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.6.zip`  
**commit:** در `release.json` داخل زیپ

نسبت به **0.30.5**:

| موضوع | تغییر |
|--------|--------|
| **مهاجرت Confluence → پیوند جیرا** | در واردات واقعی: ماکروهای `jira`، اسکن **remote link** جیرا به صفحات مهاجرت‌شده، انتخاب اتصال جیرا، محدودیت اختیاری **کلید پروژه** برای اسکن |
| **صفحه ↔ مسئله** | پنل «مسئله‌های جیرای پیوندشده» (واردشده از مهاجرت با منبع Imported) |
| **تمپلار (خارج از بسته)** | API `integrations/templar` با `X-Templar-Api-Key`؛ مستندات در `docs/integrations/CONFLUENCE_MIGRATED_JIRA_LINKS.md`؛ بسته ارتقا: `C:\Projects\Templar.Jira.Web\artifacts\templar-0.30.6.zip` و راهنمای `docs/deployment/RELEASE_0.30.6_UPGRADE_fa.md` |
| **پیکربندی** | `Raavi:Migration:JiraRemoteLinkScanMaxIssues` (پیش‌فرض ۳۰۰۰) در `sandbox-defaults`؛ `Raavi:Integrations:TemplarInboundApiKey` (راز محیط) |

**مایگریشن پایگاه داده:** ندارد (همان جداول `PageIssueLink` موجود).

## پیش از ارتقا

1. پشتیبان **SQL** و **`sandbox\`**
2. توقف App Pool API و **RaaviWorkers**
3. اگر از تمپلار استفاده می‌کنید: کلید مشترک inbound و `ConfluenceSourceSystem` را آماده کنید

## کپی فایل‌ها (بدون `sandbox\`)

حداقل: **`api\`** · **`workers\`** · **`web\`** · **`release.json`** · **`sandbox-defaults\`** (برای کلید `JiraRemoteLinkScanMaxIssues`)

توصیه: کل بسته — `api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync و مایگریشن

مایگریشن EF جدید نیست. در صورت به‌روز بودن `sandbox-defaults`:

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <مسیر-نصب>
```

اگر تمپلار را به راوی وصل می‌کنید، پس از ConfigSync در **هر دو** طرف مقداردهی کنید:

- راوی (راز): `RAAVI_Raavi__Integrations__TemplarInboundApiKey`
- تمپلار `appsettings`: `Raavi:TenantApiBaseUrl`, `Raavi:TemplarInboundApiKey`, `Raavi:ConfluenceSourceSystem`, `Raavi:JiraConnectorId`, `Raavi:DefaultActorUserId`

## پس از ارتقا

1. روشن کردن سرویس‌ها؛ **`release.json`** → **0.30.6**
2. `https://<system-host>/health/ready`
3. مهاجرت آزمایشی Confluence با «واردات پیوند جیرا» و گزارش شمارنده‌های `issueLinks` / remote scan
4. راهنمای فارسی کاربر (`docs/user-guide/fa` در بسته) — بخش مهاجرت و پیوند جیرا

## ساخت مجدد بسته

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.6 -OutputDirectory C:\Projects\Ravi\artifacts
```