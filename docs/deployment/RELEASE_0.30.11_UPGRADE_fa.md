# ارتقا به Raavi 0.30.11

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.zip`  
**commit (توسعه):** `6e090fa` (مقدار دقیق در `release.json` داخل زیپ)  
**نسبت به 0.30.10**

| موضوع | تغییر |
|--------|--------|
| **تأییدیه‌ها (10b+)** | زنجیرهٔ تأیید حداکثر ۵ مرحله (هر مرحله همه/یک تأیید؛ کاربر و گروه). فهرست «منتظر من» فقط مرحلهٔ جاری؛ یادآوری با `Raavi:Approvals:ReminderLeadDays`؛ گذشت از مهلت به مدیران مجوز فضا هم اعلان می‌دهد |
| **گردش‌کار** | شاخهٔ «وگرنه»، شرط «همه / حداقل یک»، محرک‌های تأییدیه، اکشن «درخواست تأیید»، وب‌هوک در قاعده |
| **ویرایشگر (schema v8)** | ماکروهای سربرگی (`raavi.tabs` / `raavi.tab`)، شمارش معکوس، جدول ویژگی‌های صفحه؛ بدنهٔ قدیمی v7 هنگام ذخیره ارتقا می‌یابد |
| **راهنما** | `/help/fa/` — بخش‌های تأییدیه، گردش‌کار، ویرایشگر |

**شامل تغییرات 0.30.10** (AI Handoff، مهاجرت Handoff و …) در صورت نصب از نسخه‌های قدیمی‌تر.

**مایگریشن پایگاه داده:** **بله** — Wiki: `WorkflowBranching` (`ConditionsMatchAll`, `ElseActionsJson` روی `content.Workflows`) و `ApprovalChains` (`FlowKind`, `CurrentStepIndex`, `StepsJson`, `StepIndex` روی تأییدیه‌ها). **ConfigSync** مایگریتور را اجرا می‌کند.

**تنظیمات تازه (بدون راز):** `Raavi:Approvals:ReminderLeadDays` در `sandbox-defaults/config/appsettings.json` (پیش‌فرض ۱ روز). پس از ConfigSync فقط اگر کلید در نصب نبود اضافه می‌شود.

## پیش از ارتقا

1. پشتیبان **SQL** و کل **`sandbox\`**
2. توقف App Pool API و **RaaviWorkers** (و collaboration در صورت استفاده)
3. باز کردن زیپ `raavi-0.30.11`

## نصب

کل بسته را روی نصب کپی کنید (**بدون** `sandbox\`):  
`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <نصب>
```

ConfigSync کلیدهای جدید از `sandbox-defaults` را **اضافه** می‌کند و مقادیر موجود را عوض نمی‌کند. پوشهٔ `schema\` باید با SPA و API هم‌نسخه باشد (ویرایشگر از رجیستری v8 می‌خواند).

## پس از ارتقا

1. Recycle App Pool API + Workers؛ collaboration در صورت نیاز.
2. صفحهٔ `/health/ready` و `/status`؛ در `release.json` نصب **`version`** = **`0.30.11`**.
3. راهنما: `/help/fa/#u-approvals` · `#a-workflows` · `#u-editor`.
4. (اختیاری) مدیر نصب: در `sandbox\config\appsettings.json` مقدار `Raavi:Approvals:ReminderLeadDays` (۰–۳۰) را برای یادآوری قبل از مهلت تأییدیه تنظیم کنید.
5. قواعد گردش‌کار قدیمی بدون تغییر کار می‌کنند (`ConditionsMatchAll` = true، `ElseActions` خالی). درخواست‌های تأیید «در انتظار» قبل از ارتقا به‌صورت موازی تک‌مرحله‌ای می‌مانند.

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11 -OutputDirectory C:\Projects\Ravi\artifacts
```

پس از ساخت، اسکریپت `Test-ReleaseScripts.ps1` را در محیط CI یا دستی برای اطمینان از سلامت بسته اجرا کنید.

---

## وصلهٔ 0.30.11.1 (پس از 0.30.11)

اگر 0.30.11 را نصب کرده‌اید و این سه مورد را می‌بینید: بنر قرمز لحظه‌ای هنگام لود، بولت خالی در لیست‌های مهاجرت‌شده، یا برچسب «پیوند از راه دور شکست خورد» روی مسائل جیرا — به **0.30.11.1** بروید (بدون مایگریشن DB). راهنما: [`RELEASE_0.30.11.1_UPGRADE_fa.md`](RELEASE_0.30.11.1_UPGRADE_fa.md).