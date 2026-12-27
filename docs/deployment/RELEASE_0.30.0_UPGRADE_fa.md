# ارتقا به Raavi 0.30.0

**بسته:** `F:\Raavi-artifacts\raavi-0.30.0.zip` (پوشه: `F:\Raavi-artifacts\raavi-0.30.0\`)  
**commit:** مقدار `release.json` داخل بسته (نزدیک `ef90c87` + تغییرات محلی تا زمان build)

نسبت به **0.29.0** این نسخه شامل: **ثبت یکپارچهٔ خطاها** (Error log سیستم + لاگ اپلیکیشن برای exceptionهای handle‌نشده، domain، 5xx بدون exception، و عملیات پس‌زمینه مثل `RecordViewAsync`)، **پورتال مستندات عمومی** (کلید امضای پیوست، پیام خطای روشن در UI)، **ظاهر tenant** (`TenantWebPresentation`، GA4، `/admin/presentation`)، **embedهای ویرایشگر** (YouTube/Vimeo/OSM/Google Maps)، و مایگریشن‌های **`PageViewBuckets`** (RLS) است.

## پیش از ارتقا

1. از **SQL Server** و **`sandbox\`** نصب فعلی پشتیبان بگیرید.
2. **App Pool** API و سرویس **RaaviWorkers** را متوقف کنید.
3. زیپ را باز کنید (مثلاً `F:\Raavi-artifacts\raavi-0.30.0`).

## متغیر محیطی مهم (پورتال عمومی)

اگر از **`/docs/...`** یا پیوست/پیش‌نمایش عمومی استفاده می‌کنید، روی سرور حتماً تنظیم کنید (حداقل ۳۲ کاراکتر تصادفی):

```text
RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey=<کلید-۶۴-هگز-یا-طولانی‌تر>
```

نمونه در `sandbox-defaults/installation.env.example` داخل بسته. بدون این کلید، صفحات دارای تصویر/پیوست ممکن است **۵۰۰** بدهند (اکنون در **مدیریت سیستم → Error log** ثبت می‌شود).

## کپی فایل‌های برنامه

روی پوشهٔ نصب (مثال `C:\inetpub\Raavi` یا `D:\Raavi`) **فقط** این‌ها را از بسته جایگزین کنید:

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

**`sandbox\` نصب را هرگز پاک یا جایگزین نکنید.**

روی سرور collaboration:

```powershell
cd <مسیر-نصب>\collaboration
npm ci --omit=dev
```

## همگام‌سازی و مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;User Id=...;Password=...;TrustServerCertificate=True'
powershell -ExecutionPolicy Bypass -File F:\Raavi-artifacts\raavi-0.30.0\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
```

(`InstallDirectory` را با مسیر واقعی نصب عوض کنید.)

## پس از ارتقا

1. App Pool و Workers را روشن کنید؛ recycle در صورت نیاز.
2. **`/health/ready`** و نسخه در **`release.json`** (**0.30.0**).
3. صفحهٔ عمومی نمونه و یک صفحهٔ داخلی را باز کنید؛ در صورت خطا **Error log** را در پنل سیستم بررسی کنید (`source`: `server` یا `background`).
4. IIS: host باید **`Raavi.Api.dll`** باشد، نه `Raavi.AI.dll`.

## ساخت مجدد بسته (توسعه)

```powershell
# فضای کافی روی دیسک (ترجیحاً خروجی روی F:)
New-Item -ItemType Directory -Path F:\temp -Force | Out-Null
$env:TEMP='F:\temp'; $env:TMP='F:\temp'
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.0 -OutputDirectory F:\Raavi-artifacts
```

اگر publish نیمه‌کاره ماند: پوشهٔ ناقص را حذف کنید، `frontend` را با `npm run build` بسازید، سپس `Complete-PartialReleasePackage.ps1`.