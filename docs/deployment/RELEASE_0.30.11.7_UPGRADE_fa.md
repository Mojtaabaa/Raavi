# ارتقا به Raavi 0.30.11.7 (فوری)

**شامل 0.30.11.6** (linkify متن ساده `vianna/…`) و **0.30.11.5** (رفع بدنه خالی لیست).

**این وصله:**
- بازگرداندن نمایش صفحات پس از 0.30.11.6 (بدون prune دوباره روی بدنهٔ API؛ بارگذاری امن در ادیتور).
- کلیک روی **صفحات مرتبط** و منابع «پرسش از ویکی» (نام پارامتر مسیر `key`/`id`).
- کلیک روی لینک‌های `vianna/…` در متن صفحه.

**مایگریشن DB:** خیر. حداقل **`web\`**؛ برای linkify در export همان **`api\`** 0.30.11.6+.

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.7 -OutputDirectory C:\Projects\Ravi\artifacts
```

بعد از جایگزینی، Recycle App Pool و `Ctrl+F5` روی صفحه «ایجاد آزمون عادی» و یک مورد در «صفحات مرتبط».