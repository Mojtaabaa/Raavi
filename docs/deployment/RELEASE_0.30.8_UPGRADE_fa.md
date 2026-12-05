# ارتقا به Raavi 0.30.8

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.8.zip`  
**نسبت به 0.30.7**

| موضوع | تغییر |
|--------|--------|
| **Prompt Hub** | پنل انتقال پرامپت‌های قدیمی `content.AiPrompts` (`GET`/`POST` admin legacy)؛ اجرای stream با metadata پایانی، توقف (`AbortSignal`) و fallback به `execute`؛ باطل‌کردن کش لیست پرامپت پس از انتشار/انتقال/حذف |
| **ویرایش صفحه** | flush پیش‌نویس هنگام `visibilitychange` / `pagehide` |
| **مهاجرت Confluence** | گزارش **نظرات**؛ فهرست **ماکروهای نیازمند بازبینی دستی**؛ مسیر XML برای **دسترسی فضا**؛ **رفع**: واردات پیوند Jira از remote link در job پس‌زمینه (بدون سشن کاربر) دیگر ۰ لینک نمی‌دهد |

**مایگریشن پایگاه داده:** ندارد (به‌روزرسانی `api\` · `workers\` · `web\`؛ `migrator` فقط در صورت همگام‌سازی config).

## پیش از ارتقا

1. پشتیبان **SQL** (`deployment\scripts\backup\Backup-Raavi.ps1`) و کل **`sandbox\`** (شامل `config`، `data`، `secrets` در صورت وجود).
2. توقف App Pool سایت API و سرویس **RaaviWorkers**.
3. باز کردن زیپ `raavi-0.30.8`.

## کپی فایل‌ها (بدون `sandbox\`)

توصیه: کل محتوای بسته به‌جای پوشهٔ موجود در نصب —  
`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` + `release.json`

**`sandbox\` را هرگز بازنویسی نکنید.**

```powershell
cd <مسیر-نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <مسیر-نصب>
```

ConfigSync تنظیمات جدید را از `sandbox-defaults` اضافه می‌کند؛ مقادیر موجود را عوض نمی‌کند. مایگریشن EF جدید در این نسخه نیست.

## پس از ارتقا

1. مدیر فضا → **مرکز پرامپت** → در صورت بنر «انتقال»، پرامپت‌های قدیمی wiki AI را یک‌بار منتقل کنید.
2. **مهاجرت Confluence:** در گزارش job بخش **نظرات** و **ماکروهای دستی** را ببینید؛ اگر `spacePermissions=unavailable` است، در تنظیمات job مسیر zip حاوی `entities.xml` روی سرور را در **مسیر XML دسترسی فضا** بگذارید.
3. Recycle App Pool API + Workers.
4. در `release.json` نصب، **`version`** باید **`0.30.8`** باشد؛ در UI راهنما `/help/fa/` به‌روز است.

## ساخت مجدد بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.8 -OutputDirectory C:\Projects\Ravi\artifacts
```

خروجی: `artifacts\raavi-0.30.8\` و `artifacts\raavi-0.30.8.zip`.