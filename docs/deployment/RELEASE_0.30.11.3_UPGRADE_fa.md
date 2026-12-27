# ارتقا به Raavi 0.30.11.3

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.3.zip`  
**commit:** مقدار `release.json` داخل زیپ  
**نسبت به 0.30.11.2** — وصلهٔ AI Handoff (بدون مایگریشن DB)

| موضوع | تغییر |
|--------|--------|
| **مودال Handoff** | عنوان فارسی «انتقال محتوا به هوش مصنوعی خارجی»؛ راهنمای کوتاه زیر انتخاب پرامپت |
| **کپی صفحه** | کپی پایدارتر بعد از «باز کردن سایت و کپی» (clipboard در همان کلیک کاربر؛ پشتیبان `execCommand`؛ پیش‌بارگذاری حد طول؛ در نمای صفحه متن از ادیتور فقط‌خواندنی اگر JSON خالی بود) |
| **پرمپت کتابخانه** | فقط پرامپت‌های سازگار: `page`، `selection`، `section`، `space`، `generic` — بدون `jira-issue`، `jira-project`، `templar-report`، `pages` |

**مایگریشن DB:** خیر.  
**حداقل کپی:** `web\` (فقط SPA)؛ در عمل کل بسته را جایگزین کنید.

## پیش از ارتقا

پشتیبان اختیاری؛ توقف App Pool API کافی است (Workers لازم نیست).

## نصب

کل بسته روی نصب (**بدون** `sandbox\`). `ConfigSync.ps1` اختیاری است.

## پس از ارتقا

1. Recycle App Pool.
2. `release.json` → **`0.30.11.3`**.
3. راهنمای فارسی: `/help/fa/` (پاورقی **0.30.11.3**).

زنجیرهٔ وصله‌ها: [`RELEASE_0.30.11.2_UPGRADE_fa.md`](RELEASE_0.30.11.2_UPGRADE_fa.md) · [`RELEASE_0.30.11.1_UPGRADE_fa.md`](RELEASE_0.30.11.1_UPGRADE_fa.md) · [`RELEASE_0.30.11_UPGRADE_fa.md`](RELEASE_0.30.11_UPGRADE_fa.md).

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.3 -OutputDirectory C:\Projects\Ravi\artifacts
```

## وصلهٔ 0.30.11.4 (پس از 0.30.11.3)

اگر **لیست‌های تو درتو** هنوز ردیف بولت اضافه نشان می‌دهند، **کپی Handoff** بعد از باز کردن تب شکست می‌خورد، یا دکمهٔ جداگانهٔ **کپی متن** لازم است — به **0.30.11.4** بروید. راهنما: [`RELEASE_0.30.11.4_UPGRADE_fa.md`](RELEASE_0.30.11.4_UPGRADE_fa.md).