# ارتقا به Raavi 0.30.11.5 (فوری — بدنهٔ صفحه خالی)

**علت 0.30.11.4:** نرمال‌سازی لیست، پاراگراف اول `listItem` را قبل از لیست تودرتو حذف می‌کرد → JSON نامعتبر برای TipTap → **صفحه بدون محتوا**.

**این وصله:** حذف آن strip؛ حفظ پاراگراف leading برای schema؛ حذف لیست‌های خالی؛ `setContent` با try/catch در ادیتور.

**مایگریشن DB:** خیر. حداقل: **`web\` + `api\`** (Parse در API همان منطق را دارد).

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.5 -OutputDirectory C:\Projects\Ravi\artifacts
```

جایگزینی کل بسته روی نصب (بدون `sandbox\`)، سپس Recycle App Pool و `Ctrl+F5` روی صفحهٔ «ایجاد آزمون عادی».