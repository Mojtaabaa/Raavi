# ارتقا به Raavi 0.30.11.4

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.4.zip`  
**commit:** مقدار `release.json` داخل زیپ  
**نسبت به 0.30.11.3** — وصلهٔ UX + لیست Confluence + Handoff (بدون مایگریشن DB)

| موضوع | تغییر |
|--------|--------|
| **لیست‌های مهاجرت‌شده** | حذف/بالا کشیدن آیتم‌های wrapper فقط با پاراگراف خالی + لیست تودرتو؛ CSS جایگزین برای باگ `:has` در Chromium؛ نرمال‌سازی در خواندن (API + `pruneListGhosts` در SPA) |
| **AI Handoff** | کپی **قبل از** `window.open`؛ دکمه **«کپی متن»**؛ هشدار وقتی محتوا خالی است؛ چیدمان پابرگ مودال؛ متن راهنما به‌روز |
| **صفحه** | متن Handoff ابتدا از ادیتور فقط‌خواندنی |

**مایگریشن DB:** خیر.  
**حداقل کپی:** `web\` + `api\` (لیست در سرور هنگام خواندن نرمال می‌شود). توصیه: کل بسته.

## پیش از ارتقا

پشتیبان اختیاری؛ توقف App Pool API کافی است (Workers لازم نیست).

## نصب

کل بسته روی نصب (**بدون** `sandbox\`). `ConfigSync.ps1` اختیاری است.

## پس از ارتقا

1. Recycle App Pool.
2. `release.json` → **`0.30.11.4`**.
3. راهنمای فارسی: `/help/fa/` (پاورقی **0.30.11.4**).
4. صفحهٔ عمومی با لیست تو درتو (مثلاً مستندات LTE) را یک‌بار بازبینی کنید؛ در صورت نیاز `Ctrl+F5` برای SPA.

زنجیرهٔ وصله‌ها: [`RELEASE_0.30.11.3_UPGRADE_fa.md`](RELEASE_0.30.11.3_UPGRADE_fa.md) · [`RELEASE_0.30.11.2_UPGRADE_fa.md`](RELEASE_0.30.11.2_UPGRADE_fa.md).

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.4 -OutputDirectory C:\Projects\Ravi\artifacts
```