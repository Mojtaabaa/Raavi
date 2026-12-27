# ارتقا به Raavi 0.27.0

**بسته:** `F:\Raavi-artifacts\raavi-0.27.0.zip` (حدود ۱۱۶ مگابایت، ۹۳۵ فایل)  
**پوشهٔ بازشده:** `F:\Raavi-artifacts\raavi-0.27.0\`  
**commit:** در `release.json` داخل بسته.

این نسخه شامل **مرحلهٔ E (وظایف)** — یادآور سررسید (E1)، تکرار وظیفه (E2) — و به‌روزرسانی‌های قبلی D3–D5 (اقدام جلسه، پیوند جیرا، صندوق یکپارچه) است.

## پیش از ارتقا

1. از **SQL Server** و کل پوشهٔ **`sandbox\`** نصب فعلی پشتیبان بگیرید.
2. **App Pool** سایت API و سرویس **RaaviWorkers** را متوقف کنید.
3. فایل زیپ را در مسیر دلخواه باز کنید، مثلاً `C:\Deploy\raavi-0.27.0`.

## کپی فایل‌های برنامه

روی پوشهٔ نصب (مثال `D:\Raavi`) **فقط** این‌ها را از بستهٔ جدید جایگزین کنید:

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` (بدون `node_modules` قدیمی؛ بعد `npm ci --omit=dev`) · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

**هرگز** `sandbox\` موجود را پاک یا جایگزین نکنید (تنظیمات، کلیدها، رازها).

## همگام‌سازی و مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;User Id=...;Password=...;TrustServerCertificate=True'
powershell -ExecutionPolicy Bypass -File C:\Deploy\raavi-0.27.0\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi
```

`ConfigSync` تنظیمات تازهٔ نسخه را به `sandbox\config` **اضافه** می‌کند (مقادیر شما را عوض نمی‌کند) و **Migrator** را اجرا می‌کند.

مایگریشن‌های Wiki مهم این نسخه (اگر از 0.26.3 می‌آیید):

- `TaskMeetingCapturesD3`
- `TaskIssueLinksD4` (اسکیمای Integrations)
- `TaskRemindersE1`
- `TaskRecurrenceE2`

اگر Migrator را جدا اجرا می‌کنید: `dotnet Raavi.Migrator.dll migrate` از همان پوشهٔ نصب و با `RAAVI_ConnectionStrings__Migrator`.

## پس از ارتقا

1. App Pool و **RaaviWorkers** را روشن کنید.
2. `/health/ready` و صفحهٔ `/status` را چک کنید؛ نسخه باید **0.27.0** در `release.json` دیده شود.
3. برای یادآور و تکرار وظیفه، سرویس Worker باید فعال باشد (کارهای `system:task-reminders` و `system:task-recurrence`).

## ساخت مجدد بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.27.0 -OutputDirectory F:\Raavi-artifacts
```

اگر دیسک `C:\` پر است، `-OutputDirectory` را به درایو با فضای کافی بدهید.