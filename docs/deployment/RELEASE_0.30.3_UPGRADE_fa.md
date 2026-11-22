# ارتقا به Raavi 0.30.3

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.3.zip` یا `F:\Raavi-artifacts\raavi-0.30.3.zip`  
**commit:** در `release.json` داخل زیپ

نسبت به **0.30.2** / **0.30.2.1**:

| موضوع | تغییر |
|--------|--------|
| **DB (Wiki)** | `20261119121218_WikiTemplatesVariablesJsonRepair` — `Templates.VariablesJson` اگر در تاریخچه بود ولی ستون نبود |
| **DB (Wiki)** | `20261119132513_WikiOrphanTablesRepair` — جداول orphan (`PersonalCalendarLinks`, `AiPrompts`, `IcsSubscriptions`, `PageViewBuckets`, …) اگر `WikiOrphanSchemaSync` فقط در history مانده بود |
| **`/me`** | دیگر `Invalid object name 'content.PersonalCalendarLinks'` نیست (بعد از مایگریشن یا [`sql/wiki_orphan_manual_complete.sql`](sql/wiki_orphan_manual_complete.sql)) |
| **Prompt Hub** | تب‌های آمار/نسخه بعد از autosave به «امتیازها» برنمی‌گردند؛ کپی **متن نهایی** پرامپت از صفحه برای paste در ابزار AI دیگر |
| **جست‌وجو** | `wiki.quickFind.fulltextSearch` فارسی؛ `/wiki/search` با API (`items`) درست کار می‌کند |
| **فضاهای کاری** | `/system/tenants` — ویرایش کد، زیردامنه، نام نمایشی (`PUT /api/v1/system/tenants/{id}`) |
| **لاگ خطا** | `/system/errors` — دکمه «کپی برای هوش مصنوعی» (درخواست + پیام + stack) |

اگر از نسخهٔ قدیمی‌تر از **0.30.0** می‌آیید، حتماً [`RELEASE_0.30.2_UPGRADE_fa.md`](RELEASE_0.30.2_UPGRADE_fa.md) و [`WIKI_SCHEMA_REPAIR_fa.md`](WIKI_SCHEMA_REPAIR_fa.md) را هم ببینید.

## پیش از ارتقا

1. پشتیبان **SQL** (`Raavi`) و **`sandbox\`** (شامل `secrets` و `data\keys`)
2. توقف **App Pool** سایت API و سرویس **RaaviWorkers**
3. باز کردن زیپ (مثلاً `F:\Raavi-artifacts\raavi-0.30.3`)

## کپی فایل‌ها (بدون `sandbox\`)

`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\` · `release.json`

روی پوشهٔ نصب (مثلاً `C:\inetpub\Raavi` یا مسیر IIS شما) — **فقط** محتوای برنامه را جایگزین کنید؛ `sandbox\` دست‌نخورده بماند.

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
```

## ConfigSync + مایگریشن

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;User Id=...;Password=...;TrustServerCertificate=True'
powershell -ExecutionPolicy Bypass -File <مسیر-بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <مسیر-نصب>
```

پس از موفقیت، در SQL:

```sql
SELECT MigrationId FROM content.__EFMigrationsHistory
WHERE MigrationId IN (
  N'20261119121218_WikiTemplatesVariablesJsonRepair',
  N'20261119132513_WikiOrphanTablesRepair'
);
```

اعتبارسنجی اسکیما (اختیاری): [`sql/wiki_orphan_schema_verify.sql`](sql/wiki_orphan_schema_verify.sql) — `PersonalCalendarLinks` = `OK`.

### اگر ConfigSync قبلاً `WikiOrphanSchemaSync` را زده ولی جدول نیست

قبل یا بعد از deploy، یک‌بار SSMS:

[`sql/wiki_orphan_manual_complete.sql`](sql/wiki_orphan_manual_complete.sql)

سپس دوباره ConfigSync (باید مایگریشن‌های جدید Wiki را هم اجرا کند).

## پس از ارتقا

1. روشن کردن App Pool و Workers؛ **`release.json`** → **0.30.3**
2. `https://<system-host>/health/ready`
3. تست سریع:
   - `https://raavi.viannacloud.ir/t/dev/me` — بدون خطای تقویم شخصی
   - `Ctrl+K` → جست‌وجوی متن کامل فارسی → `/wiki/search?q=...` نتایج نشان دهد
   - صفحهٔ منتشرشده → پرامپت → **کپی متن نهایی**
   - `https://<system-host>/system/tenants` → ویرایش فضای کاری
   - `https://<system-host>/system/errors` → کپی برای AI
4. Recycle App Pool اگر کش قدیمی SPA دیدید.

## ساخت مجدد بسته

```powershell
$env:TEMP='F:\temp'; $env:TMP='F:\temp'
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.3 -OutputDirectory C:\Projects\Ravi\artifacts
```

خروجی: `artifacts\raavi-0.30.3\` و `artifacts\raavi-0.30.3.zip`