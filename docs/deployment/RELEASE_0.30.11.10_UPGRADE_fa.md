# ارتقا به Raavi 0.30.11.10

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.10.zip`

**شامل 0.30.11.9** (همگام‌سازی دلتای Confluence، ADR-012، UI مجوز/پیوند اشتراک).

**این نسخه:** ایجاد صفحه از **فایل PDF یا Word (.docx)** — `POST /api/v1/spaces/{key}/file-import` و بخش **بارگذاری از فایل** در فرم **ایجاد محتوا** (تبدیل متن به بدنهٔ پیش‌نویس؛ تصویر/جدول/قالب پیچیده حفظ نمی‌شود؛ `.doc` قدیمی پشتیبانی نمی‌شود).

**مایگریشن DB:** خیر (فقط باینری `api\` + `web\`).

**حداقل جایگزینی:** `api\`, `web\` (در صورت نیاز کل بسته همانند 0.30.11.9).

---

## ساخت بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.10 -OutputDirectory C:\Projects\Ravi\artifacts -SkipFrontend
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\Complete-PartialReleasePackage.ps1 -PackageDirectory C:\Projects\Ravi\artifacts\raavi-0.30.11.10 -Version 0.30.11.10
```

پس از `npm run build` در `frontend\` (اگر فرانت در همان جلسه build نشده).

## نصب

1. پشتیبان SQL (اختیاری برای این وصله).
2. جایگزینی `api\` و `web\` (یا کل پوشه‌های برنامه از زیپ؛ **`sandbox\` را دست نزنید**).
3. Recycle App Pool؛ `Ctrl+F5`.
4. آزمایش: فضا → ایجاد صفحه → **بارگذاری از فایل** → `.docx` یا `.pdf` → **ساخت پیش‌نویس**.