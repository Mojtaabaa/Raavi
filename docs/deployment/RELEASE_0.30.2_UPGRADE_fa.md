# ارتقا به Raavi 0.30.2

**ترجیح:** اگر **0.30.2** اولیه را نصب کردید و ConfigSync با خطای `FILTER predicate ... content.AiPrompts` متوقف شد، از **0.30.2.1** (فقط کافی است پوشهٔ `migrator\` را عوض کنید و ConfigSync را دوباره بزنید).

**بسته:** `artifacts\raavi-0.30.2.1.zip` یا `F:\Raavi-artifacts\raavi-0.30.2.1.zip` (و نسخهٔ `0.30.2` قدیمی‌تر)  
**commit:** `release.json` → معمولاً همان commit زمان ساخت

نسبت به **0.30.1**:

| موضوع | تغییر |
|--------|--------|
| **مایگریشن Wiki** | `20261119092002_WikiOrphanSchemaSync` — ستون‌های/جدول‌هایی که قبلاً در ConfigSync اعمال نمی‌شدند (`VariablesJson`, `SourceUid`, `AiPrompts`, `IcsSubscriptions`, …) |
| **قالب صفحه** | دیگر `Invalid column name 'VariablesJson'` روی `/api/v1/spaces/.../templates` نیست |
| **تقویم** | دیگر `Invalid column name 'SourceUid'` روی `/api/v1/calendar/occurrences` نیست |
| **Prompt Hub** | context از صفحه اولویت `page`؛ در حالت selection هم `page.content` پر می‌شود |
| **Presentation** | پیام بارگذاری/خطا اگر `GET /api/v1/tenant/presentation` ناموفق باشد |
| **تعمیر دستی** | اگر فوری می‌خواهید قبل از deploy، [`WIKI_SCHEMA_REPAIR_fa.md`](WIKI_SCHEMA_REPAIR_fa.md) |

اگر از نسخهٔ قدیمی‌تر از **0.30.0** می‌آیید، مرحلهٔ **ConfigSync** الزامی است.

## پیش از ارتقا

1. پشتیبان **SQL** و **`sandbox\`** (شامل `secrets` و `data\keys`)
2. توقف **App Pool** API و **RaaviWorkers**
3. باز کردن زیپ در محل دلخواه (مثلاً `F:\Raavi-artifacts\raavi-0.30.2`)

## متغیرهای محیطی (اگر هنوز نیست)

```text
RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey=<حداقل ۳۲ کاراکتر>
```

## کپی (بدون `sandbox\`)

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync + مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
```

پس از موفقیت، در SQL باید ردیف `20261119092002_WikiOrphanSchemaSync` در `[dbo].[__EFMigrationsHistory]` (context Wiki) دیده شود.

## پس از ارتقا

1. روشن کردن سرویس‌ها؛ **`release.json`** باید **0.30.2** باشد.
2. **`/health/ready`**
3. تست:
   - `GET /api/v1/spaces/<KEY>/templates` (بدون ۵۰۰)
   - تقویم → رویدادها بارگذاری شوند (بدون `SourceUid`)
   - از یک صفحهٔ **منتشرشده** پرامپت با `page.title` / `page.content`
   - `/admin/presentation` روی هاست tenant با حساب مدیر فضای کاری
4. Error log: خطاهای تکراری `VariablesJson` / `SourceUid` نباید برگردند.

## WebSocket (اختیاری)

اگر `wss://…/hubs/events` قطع است، [`INSTALL_WINDOWS_IIS.md`](INSTALL_WINDOWS_IIS.md) — WebSocket و ARR؛ REST بدون آن هم کار می‌کند.

## ساخت مجدد

```powershell
$env:TEMP='F:\temp'; $env:TMP='F:\temp'
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.2 -OutputDirectory F:\Raavi-artifacts
```