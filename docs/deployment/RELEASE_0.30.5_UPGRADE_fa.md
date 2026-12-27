# ارتقا به Raavi 0.30.5

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.5.zip`  
**commit:** در `release.json` داخل زیپ

نسبت به **0.30.4**:

| موضوع | تغییر |
|--------|--------|
| **لاگ خطا** | پاسخ‌های 5xx از نوع Problem Details (مثلاً `ai.provider_unavailable` روی `/prompts/.../execute`) دیگر فقط به‌صورت `http.server_error` ثبت نمی‌شوند؛ در `/system/errors` **کد پایدار API** دیده می‌شود |

نسبت به **0.30.3** (اگر 0.30.4 را نگذاشته‌اید): اصلاح **Prompt Hub — روش استفاده / تیک اجرا با هوش مصنوعی** در **`web\`** ([`RELEASE_0.30.4_UPGRADE_fa.md`](RELEASE_0.30.4_UPGRADE_fa.md)).

**مایگریشن:** ندارد.

## پیش از ارتقا

1. پشتیبان **SQL** و **`sandbox\`**
2. توقف App Pool API و **RaaviWorkers**
3. باز کردن زیپ `raavi-0.30.5`

## کپی فایل‌ها (بدون `sandbox\`)

حداقل: **`api\`** + **`release.json`** (برای لاگ خطا)  
اگر 0.30.4 ندارید: **`web\`** را هم عوض کنید.

توصیه: کل بسته — `api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync

در صورت نیاز همگام‌سازی `sandbox-defaults`؛ مایگریشن جدید نیست.

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <مسیر-نصب>
```

## پس از ارتقا

1. روشن کردن سرویس‌ها؛ **`release.json`** → **0.30.5**
2. `https://<system-host>/health/ready`
3. یک بار اجرای ناموفق پرامپت با AI → `/system/errors` باید کدی مثل `ai.provider_unavailable` نشان دهد نه فقط `http.server_error`

## ساخت مجدد

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.5 -OutputDirectory C:\Projects\Ravi\artifacts
```