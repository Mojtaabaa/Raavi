# ارتقا به Raavi 0.30.10

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.10.zip`  
**نسبت به 0.30.9**

| موضوع | تغییر |
|--------|--------|
| **AI Handoff** | انتقال محتوا به ChatGPT/Claude/Gemini/DeepSeek از طریق **کلیپ‌بورد + تب جدید** (بدون API به providerهای خارجی). API `/api/v1/handoff/*`؛ جداول `ai.HandoffProviders` و `ai.HandoffUserPreferences`؛ تنظیمات نصب `Raavi:Handoff:DefaultProviders` |
| **UI** | دکمهٔ «ارسال به AI» روی صفحه (نمایش/ویرایش، بلوک در نشانگر)، نظر، وظیفه، جستجوی هوشمند، وایت‌برد، پایگاه‌داده، تقویم، بلاگ، Prompt Hub؛ ترجیحات در پروفایل؛ ادمین فضا → **مقاصد AI Handoff** (فهرست merged، drag برای ترتیب، CRUD) |
| **مستندات** | راهنمای کاربر `#u-handoff` در `/help/fa/`؛ `docs/api/HANDOFF_API.md` داخل مخزن توسعه (در بسته: `docs/deployment/`) |
| **Wiki (schema)** | مهاجرت `PendingModelSyncHandoff`: عرض `TenantPathLinkRewrites.Prefix` → `varchar(200)` (بدون از دست رفتن داده) |

**نسبت به 0.30.9:** همان رفع پیوند Jira پس از مهاجرت Confluence و مجموعهٔ 0.30.8 (Prompt Hub، …) در این بسته است.

**مایگریشن پایگاه داده:** **بله** — `AiHandoff` (schema `ai`) + `PendingModelSyncHandoff` (wiki). **ConfigSync** مایگریتور را اجرا می‌کند.

## پیش از ارتقا

1. پشتیبان **SQL** و کل **`sandbox\`**.
2. توقف App Pool API و **RaaviWorkers**.
3. باز کردن زیپ `raavi-0.30.10`.

## نصب

کل بسته را روی نصب کپی کنید (**بدون** `sandbox\`):  
`api\` · `workers\` · `migrator\` · `web\` · `collaboration\` · `schema\` · `sandbox-defaults\` · `docs\` · `scripts\`

```powershell
cd <نصب>\collaboration
npm ci --omit=dev
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <نصب>
```

ConfigSync کلیدهای جدید از `sandbox-defaults` (از جمله `Raavi:Handoff:MaxContentLength` و `DefaultProviders`) را به `sandbox\config` **اضافه** می‌کند؛ مقادیر موجود را عوض نمی‌کند.

## پس از ارتقا

1. Recycle App Pool API + Workers؛ سرویس collaboration در صورت استفاده از وایت‌برد/ویرایش همزمان.
2. مدیر فضا → **مدیریت** → **مقاصد AI Handoff**: در صورت نیاز مقصد سفارشی یا ترتیب نمایش را تنظیم کنید (پیش‌فرض‌های نصب با نام یکسان قابل override هستند).
3. کاربران: پروفایل → ترجیحات Handoff (مقصد پیش‌فرض و پرامپت اختیاری).
4. `release.json` نصب → **`0.30.10`**؛ راهنما `/help/fa/#u-handoff`.

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.10 -OutputDirectory C:\Projects\Ravi\artifacts
```