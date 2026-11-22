# ارتقا به Raavi 0.29.0

**بسته:** `F:\Raavi-artifacts\raavi-0.29.0.zip` (کپی در `C:\Projects\Ravi\artifacts\` در صورت موجود بودن)  
**پوشهٔ بازشده:** `F:\Raavi-artifacts\raavi-0.29.0\`  
**commit:** مقدار `release.json` داخل بسته (شامل تغییرات Jira Cloud، createmeta، مهاجرت Confluence و UX)

این نسخه نسبت به **0.28.0** به‌روزرسانی‌های اخیر Jira (فیلدهای createmeta، REST v3 برای Cloud)، مهاجرت Confluence (گرنت مشاهدهٔ فضا از REST، دکمهٔ نقشهٔ نویسنده) و بهبود ناوبری صفحه در فضا را دارد. **مایگریشن اسکیمای جدید DB در این بسته نیست** اگر از 0.28.0 می‌آیید — فقط همان `TenantFeatureFlags` و موارد قبلی.

## پیش از ارتقا

1. از **SQL Server** و پوشهٔ **`sandbox\`** نصب فعلی پشتیبان بگیرید.
2. **App Pool** API و سرویس **RaaviWorkers** را متوقف کنید.
3. زیپ را باز کنید (مثلاً `F:\Raavi-artifacts\raavi-0.29.0`).

## کپی فایل‌های برنامه

روی پوشهٔ نصب (مثال `D:\Raavi`) **فقط** این‌ها را از بسته جایگزین کنید:

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

**`sandbox\` نصب را هرگز پاک یا جایگزین نکنید.**

روی سرور collaboration: `cd collaboration` سپس `npm ci --omit=dev`.

## همگام‌سازی و مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;User Id=...;Password=...;TrustServerCertificate=True'
powershell -ExecutionPolicy Bypass -File F:\Raavi-artifacts\raavi-0.29.0\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi
```

## پس از ارتقا

1. App Pool و Workers را روشن کنید.
2. `/health/ready` و نسخه در `release.json` (**0.29.0**).
3. Jira: اتصال Cloud با همان PAT؛ ایجاد مسئله از صفحه/وظیفه — فیلدهای اضافه از createmeta.
4. Confluence: گزارش مهاجرت وضعیت دسترسی فضا را نشان می‌دهد (`applied:` / `discovered:`).

## ساخت مجدد بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.29.0 -OutputDirectory F:\Raavi-artifacts
```

روی دیسک **C:** فضای کافی باشد (frontend `npm ci` و publish). در صورت شکست نیمه‌کاره، پوشهٔ ناقص را حذف کنید و پس از `npm run build` از `Complete-PartialReleasePackage.ps1` استفاده کنید.