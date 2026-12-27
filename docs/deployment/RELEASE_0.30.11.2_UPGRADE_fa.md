# ارتقا به Raavi 0.30.11.2

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.2.zip`  
**commit:** مقدار `release.json` داخل زیپ  
**نسبت به 0.30.11.1** — وصلهٔ لیست مهاجرت + جیرا (بدون مایگریشن DB)

| موضوع | تغییر |
|--------|--------|
| **لیست‌های Confluence** | حذف `listItem`های فاصله‌ده فقط با پاراگراف خالی؛ نرمال‌سازی هنگام خواندن سند؛ CSS برای آیتم wrapper و spacer؛ تشخیص `&nbsp;` به‌عنوان پاراگراف خالی در مهاجرت |
| **پیوند جیرا** | اگر توکن مسئله را بخواند ولی Remote Link را رد کند (`issue.upstream_denied`)، در راوی **همگام** می‌ماند (بدون Remote Link در جیرا)؛ اصلاح رکوردهای قدیمی هنگام باز کردن پنل مسائل صفحه |

**مایگریشن DB:** خیر.  
**حداقل کپی:** `api\` + `web\` (در عمل کل بسته را جایگزین کنید).

## پیش از ارتقا

1. پشتیبان `sandbox\` (اختیاری برای وصله).
2. توقف App Pool API (Workers در صورت استفاده از sync جیرا).

## نصب

مثل 0.30.11 — کل بسته روی نصب (**بدون** `sandbox\`).

```powershell
# کپی api و web از زیپ؛ collaboration/schema فقط در صورت تغییر همان نسخه
```

`ConfigSync.ps1` اختیاری است (کلید تنظیمات جدیدی نیست).

## پس از ارتقا

1. Recycle App Pool؛ Workers روشن.
2. `release.json` → **`0.30.11.2`**.
3. **صفحات با لیست تو‌رفته:** یک بار رفرش کافی است (JSON هنگام خواندن نرمال می‌شود).
4. **جیرا:** صفحهٔ دارای پیوند را رفرش کنید؛ مسائلی که فقط مجوز خواندن دارند باید «همگام» شوند. برای ثبت Remote Link در خود جیرا همچنان **Link Issues** لازم است (یا `Raavi:Integrations:Jira:SkipRemoteLinkSync`).

وصله‌های قبلی: [`RELEASE_0.30.11.1_UPGRADE_fa.md`](RELEASE_0.30.11.1_UPGRADE_fa.md) · پایه: [`RELEASE_0.30.11_UPGRADE_fa.md`](RELEASE_0.30.11_UPGRADE_fa.md).

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.2 -OutputDirectory C:\Projects\Ravi\artifacts
```

---

## وصلهٔ 0.30.11.3 (پس از 0.30.11.2)

اگر **کپی Handoff** روی صفحه کار نمی‌کند، عنوان مودال نامناسب است، یا پرامپت‌های نامرتبط (مثلاً جیرا) در لیست Handoff دیده می‌شوند — به **0.30.11.3** بروید. راهنما: [`RELEASE_0.30.11.3_UPGRADE_fa.md`](RELEASE_0.30.11.3_UPGRADE_fa.md).