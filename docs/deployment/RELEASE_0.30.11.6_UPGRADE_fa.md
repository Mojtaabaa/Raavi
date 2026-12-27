# ارتقا به Raavi 0.30.11.6

**شامل 0.30.11.5** (رفع بدنهٔ خالی بعد از prune لیست).

**این وصله:** نگاشت پیوند روی **متن ساده** در نمایش خواندن — مسیرهای `vianna/…` و URLهای http(s) تطبیق‌دار (مثلاً browse جیرا → تمپلار) بدون نیاز به `<a href>` قابل کلیک می‌شوند؛ JSON ذخیره‌شده در ویرایش عوض نمی‌شود. رفتار لینک‌های واقعی و همان قوانین tenant/نصب **بدون تغییر**.

**مایگریشن DB:** خیر. حداقل: **`web\` + `api\`** (HTML export و پیش‌نمایش از بک‌اند هم linkify دارند).

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.6 -OutputDirectory C:\Projects\Ravi\artifacts
```

جایگزینی کل بسته روی نصب (بدون `sandbox\`)، `ConfigSync.ps1` در صورت نیاز، Recycle App Pool، `Ctrl+F5` روی صفحاتی که مسیر `vianna/…` فقط به‌صورت متن دارند.