# ارتقا به Raavi 0.30.4

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.4.zip` یا مسیر دلخواه شما  
**commit:** در `release.json` داخل زیپ

نسبت به **0.30.3**:

| موضوع | تغییر |
|--------|--------|
| **Prompt Hub** | تیک‌های **روش استفاده** (مثلاً «اجرا با هوش مصنوعی») پس از **ذخیره پیش‌نویس**، **انتشار** و **رفرش** درست می‌مانند؛ جلوگیری از بازنویسی فرم با پاسخ ذخیرهٔ قدیمی |

**مایگریشن پایگاه داده:** ندارد (فقط به‌روزرسانی `web\` کافی است اگر از 0.30.3 می‌آیید؛ برای یکپارچگی توصیه می‌شود کل بسته کپی شود).

اگر از نسخهٔ قدیمی‌تر از **0.30.0** می‌آیید، [`RELEASE_0.30.3_UPGRADE_fa.md`](RELEASE_0.30.3_UPGRADE_fa.md) و در صورت نیاز [`WIKI_SCHEMA_REPAIR_fa.md`](WIKI_SCHEMA_REPAIR_fa.md) را ببینید.

## پیش از ارتقا

1. پشتیبان **SQL** (`Raavi`) و **`sandbox\`**
2. توقف **App Pool** API و سرویس **RaaviWorkers**
3. باز کردن زیپ (`raavi-0.30.4`)

## کپی فایل‌ها (بدون `sandbox\`)

حداقل برای این نسخه: **`web\`** + **`release.json`**

کامل (توصیه‌شده): `api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync + مایگریشن

اگر فقط `web` عوض شده و اسکیما قبلاً به‌روز است، می‌توانید ConfigSync را برای همگام‌سازی `sandbox-defaults` اجرا کنید یا رد شوید.

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <مسیر-نصب>
```

## پس از ارتقا

1. روشن کردن App Pool و Workers؛ **`release.json`** → **0.30.4**
2. `https://<system-host>/health/ready`
3. پرامپت → تیک **اجرا با هوش مصنوعی** → **ذخیره پیش‌نویس** → **F5** → تیک روشن بماند
4. Recycle App Pool اگر SPA کش قدیمی داشت

## ساخت مجدد بسته

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.4 -OutputDirectory C:\Projects\Ravi\artifacts
```

خروجی: `artifacts\raavi-0.30.4\` و `artifacts\raavi-0.30.4.zip`