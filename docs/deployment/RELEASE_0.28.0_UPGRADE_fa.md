# ارتقا به Raavi 0.28.0

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.28.0.zip`  
**پوشهٔ بازشده:** `C:\Projects\Ravi\artifacts\raavi-0.28.0\`  
**commit:** `9cea7e8` (در `release.json` داخل بسته)

این نسخه علاوه بر مراحل قبلی وظایف (E1–E4، G)، شامل **قابلیت‌های قابل خاموش‌کردن در سطح فضای کاری** (ویکی، وایت‌برد، اسلاید، پایگاه داده، تقویم، وظایف، گردش‌کار)، **پرتال مستندسازی عمومی** (ADR-058) و **صندوق یکپارچهٔ وظایف/جیرا** است.

## پیش از ارتقا

1. از **SQL Server** و کل پوشهٔ **`sandbox\`** نصب فعلی پشتیبان بگیرید.
2. **App Pool** سایت API و سرویس **RaaviWorkers** را متوقف کنید.
3. زیپ را در مسیر دلخواه باز کنید (مثلاً `C:\Deploy\raavi-0.28.0`).

## کپی فایل‌های برنامه

روی پوشهٔ نصب (مثال `D:\Raavi`) **فقط** این‌ها را از بستهٔ جدید جایگزین کنید:

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` (بدون `node_modules` قدیمی؛ بعد `npm ci --omit=dev`) · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

**هرگز** `sandbox\` موجود را پاک یا جایگزین نکنید (تنظیمات، کلیدها، رازها).

## همگام‌سازی و مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;User Id=...;Password=...;TrustServerCertificate=True'
powershell -ExecutionPolicy Bypass -File C:\Deploy\raavi-0.28.0\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi
```

`ConfigSync` کلیدهای جدید تنظیم را به `sandbox\config` **اضافه** می‌کند (مقادیر فعلی شما را عوض نمی‌کند) و **Migrator** را اجرا می‌کند. پس از ارتقا فایل `feature-flags.json` در `sandbox-defaults` را با نصب خود همگام کنید؛ در صورت نیاز `public-documentation.json` هم اضافه می‌شود.

مایگریشن‌های مهم (اگر از 0.27.0 می‌آیید): `TenantFeatureFlags` (Tenancy)، `PublicDocumentationPortal` و مایگریشن‌های Wiki/Integrations مربوط به گردش‌کار وظیفه، یادآور، تکرار، جیرا و … — همه با اجرای Migrator یک‌جا اعمال می‌شوند.

## پس از ارتقا

1. App Pool و **RaaviWorkers** را روشن کنید.
2. `/health/ready` و `/status` را چک کنید؛ نسخه در `release.json` باید **0.28.0** باشد.
3. مدیر فضای کاری: **مدیریت ← قابلیت‌های فضای کاری** برای خاموش کردن ماژول‌های غیرضروری.
4. برای یادآور/تکرار وظیفه، Worker باید فعال باشد.

## ساخت مجدد بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.28.0 -OutputDirectory C:\Projects\Ravi\artifacts
```

اگر درایو `C:\` پر است، `-OutputDirectory` را به درایو با فضای کافی بدهید و پوشهٔ `raavi-0.28.0` قبلی را اول حذف کنید (اسکریپت روی‌نوشتن را قبول نمی‌کند).