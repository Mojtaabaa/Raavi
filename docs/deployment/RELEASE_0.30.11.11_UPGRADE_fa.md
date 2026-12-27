# ارتقا به Raavi 0.30.11.11

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.11.zip`

**شامل 0.30.11.10** (درون‌ریزی PDF/Word هنگام ایجاد صفحه، و همهٔ تغییرات 0.30.11.9).

**این نسخه:** اصلاح **متن معکوس فارسی/عربی** در بسیاری از PDFها هنگام **بارگذاری از فایل** (`PdfExtractedTextNormalizer`؛ هشدار `pdf.rtl_reordered`). فهرست‌های پیچیده با نقطه‌چین و چندستونه ممکن است هنوز نیاز به ویرایش دستی داشته باشند.

**مایگریشن DB:** خیر (فقط باینری `api\`؛ برای متن هشدار جدید `web\` هم توصیه می‌شود).

**حداقل جایگزینی:** `api\` (الزامی برای اصلاح PDF). `web\` اگر می‌خواهید پیام هشدار فارسی/انگلیسی در فرم ایجاد دیده شود.

---

## ساخت بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.11 -OutputDirectory C:\Projects\Ravi\artifacts -SkipFrontend
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\Complete-PartialReleasePackage.ps1 -PackageDirectory C:\Projects\Ravi\artifacts\raavi-0.30.11.11 -Version 0.30.11.11
```

پس از `npm run build` در `frontend\` (اگر فرانت در همان جلسه build نشده).

## نصب

1. پشتیبان SQL (اختیاری برای این وصله).
2. جایگزینی `api\` و در صورت تمایل `web\` (یا کل پوشه‌های برنامه از زیپ؛ **`sandbox\` را دست نزنید**).
3. Recycle App Pool؛ `Ctrl+F5`.
4. آزمایش: فضا → ایجاد → **بارگذاری از فایل** → PDF فارسی → متن باید خوانا باشد (مثلاً «کاربردی» نه «یدربراک»). صفحه‌های قبلاً ساخته‌شده از همان PDF را برای اصلاح متن باید دوباره import کنید یا دستی ویرایش کنید.