# ارتقا به Raavi 0.30.1

**بسته:** `F:\Raavi-artifacts\raavi-0.30.1.zip` (پوشه: `F:\Raavi-artifacts\raavi-0.30.1\`)  
**commit:** `release.json` → معمولاً `ef90c87` (شامل fix مهاجرت schema v7→v8)

نسبت به **0.30.0** / **0.29.0**: همان قابلیت‌های 0.30.0 (لاگ خطا، پورتال عمومی، presentation، …) به‌اضافهٔ **رفع `KeyNotFoundException` کلید `7`** هنگام خواندن صفحات با `schemaVersion` قدیمی‌تر از registry (مثلاً `/api/v1/public/docs/...` و باز کردن صفحه).

اگر از نسخهٔ قدیمی‌تر می‌آیید، **حتماً** مرحلهٔ **ConfigSync** را بزنید تا جداولی مثل `content.AiPrompts` و `BlogMeta` ساخته شوند.

## پیش از ارتقا

1. پشتیبان **SQL** و **`sandbox\`**
2. توقف **App Pool** API و **RaaviWorkers**
3. باز کردن زیپ در `F:\Raavi-artifacts\raavi-0.30.1`

## کلید پورتال عمومی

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
powershell -ExecutionPolicy Bypass -File F:\Raavi-artifacts\raavi-0.30.1\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
```

## پس از ارتقا

1. روشن کردن سرویس‌ها؛ **`release.json`** باید **0.30.1** باشد.
2. **`/health/ready`**
3. تست: `/api/v1/ai-prompts` (بدون ۵۰۰)، یک صفحهٔ JOOM، `/docs/JOOM/...`
4. Error log: نباید خطای جدید `KeyNotFoundException '7'` ببینید.

## ساخت مجدد

```powershell
$env:TEMP='F:\temp'; $env:TMP='F:\temp'
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.1 -OutputDirectory F:\Raavi-artifacts
```