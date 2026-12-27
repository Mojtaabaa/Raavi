# ارتقا به Raavi 0.30.9

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.9.zip`  
**نسبت به 0.30.8**

| موضوع | تغییر |
|--------|--------|
| **مهاجرت Confluence + Jira** | رفع باگ: اسکن remote link جیرا صدها برخورد می‌داد ولی **۰** `PageIssueLink` می‌ساخت — job پس‌زمینه کاربر نداشت و `IPageTextReader` صفحه را نمی‌دید. با `IPageIssueMigrationPageLookup` و sync غیرهمزمان Jira برای لینک‌های `Imported` |

**نسبت به 0.30.7:** همهٔ تغییرات 0.30.8 (Prompt Hub، گزارش مهاجرت، …) در این بسته هست.

**مایگریشن DB:** ندارد.

## پیش از ارتقا

1. پشتیبان **SQL** و **`sandbox\`**
2. توقف App Pool API و **RaaviWorkers**
3. باز کردن زیپ `raavi-0.30.9`

## نصب

کل بسته را روی نصب کپی کنید (**بدون** `sandbox\`): `api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <نصب>
```

## پس از ارتقا — بازیابی پیوندهای Jira پس از مهاجرت

1. Workers را روشن کنید (Hangfire برای sync remote link به Jira).
2. همان job مهاجرت Confluence را **دوباره با Execute** بزنید؛ گزینهٔ **وارد کردن پیوند Jira** و اتصال جیرا روشن باشد. صفحات تکراری وارد نمی‌شوند؛ فاز **اسکن remote link** آخر job دوباره اجرا می‌شود.
3. در گزارش انتظار `remoteLinked` نزدیک تعداد برخورد Confluence (مثلاً ~۹۷۳).
4. `release.json` → **0.30.9**

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.9 -OutputDirectory C:\Projects\Ravi\artifacts
```