# ارتقا به Raavi 0.30.11.8 (نگاشت پیوند روی صفحه)

**شامل 0.30.11.7.**

**علت:** نگاشت `vianna/…` و جیرا فقط در مرورگر و بعد از `/editor/link-rewrites` اعمال می‌شد؛ اگر قوانین خالی بود یا لینک فقط متن بود، روی صفحه اثر نمی‌گذاشت.

**این وصله:** هنگام **خواندن صفحه منتشرشده**، API همان قوانین (`Raavi:Links:PathRewrites` + نگاشت tenant) را روی JSON **فقط برای نمایش** اعمال می‌کند (لینک متن ساده + `href` مطلق). ذخیره در DB عوض نمی‌شود.

**مایگریشن DB:** خیر. **`api\` + `web\`** (حداقل API برای اثر روی بدنه).

**پیکربندی سرور:** در `sandbox\config\appsettings.json` بخش `Raavi:Links:PathRewrites` (مثلاً `vianna` → `https://svn.viannacloud.ir`) باید باشد؛ بعد از نصب `ConfigSync` یا دستی.

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.8 -OutputDirectory C:\Projects\Ravi\artifacts
```

پس از deploy: صفحهٔ نمونه LTE + کلیک روی `vianna/…` باید به SVN برود.