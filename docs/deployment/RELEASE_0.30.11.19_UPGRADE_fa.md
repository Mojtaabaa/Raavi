# ارتقا به Raavi 0.30.11.19

**بسته:** `artifacts\raavi-0.30.11.19.zip` — اگر زیپ روی `C:` ساخته نشد (کمبود فضا)، پوشهٔ کامل `artifacts\raavi-0.30.11.19\` آماده است؛ زیپ را روی درایو دیگر بسازید:  
`Compress-Archive -Path artifacts\raavi-0.30.11.19\* -DestinationPath F:\Projects\Ravi\artifacts\raavi-0.30.11.19.zip`

**commit:** `40d5f8c` (در `release.json`)

**شامل 0.30.11.18** و تغییرات این نسخه.

## این نسخه (خلاصه)

### یکپارچگی تمپلار + کانفلوئنس

- API جدید: `GET /api/v1/integrations/templar/migrated-pages/resolve-by-url` (همراه `resolve` با `pageId`)
- برای تمپلار: نگاشت URLهای Confluence به صفحهٔ مهاجرت‌شده در راوی (بدون نیاز به REST زندهٔ Confluence)

### نشست کاربر

- پیش‌فرض `Raavi:Authentication:Session:AbsoluteTimeoutHours` → **۱۶۸** (یک هفته). `IdleTimeoutMinutes` همچنان **۶۰** است.
- پس از **ConfigSync** مقدار جدید از `sandbox-defaults` merge می‌شود؛ اگر قبلاً ۱۲ ساعت دستی تنظیم کرده‌اید، در `sandbox/config/authentication.json` خودتان بروز کنید.

### گراف دانش (UI)

- برچسب‌های گراف کمتر روی هم می‌افتند؛ عنوان بلند در SVG خلاصه و در tooltip کامل است.

**مایگریشن پایگاه دادهٔ جدید لازم نیست**؛ **ConfigSync** را اجرا کنید (`authentication.json`).

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\`, `scripts\`, `docs\`, `release.json`. **`sandbox\` را جایگزین نکنید.**

هم‌تراز با تمپلار **0.30.7** برای بازنویسی لینک Confluence در UI مسئله.

---

## نصب

1. پشتیبان SQL + `sandbox\`
2. توقف App Poolها + Workers
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه
4. `.\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi`
5. راه‌اندازی مجدد؛ Ctrl+F5

## چک‌لیست smoke

- [ ] ورود؛ نشست تا یک هفته (با فعالیت) منقضی نشود مگر idle یک ساعت
- [ ] `GET /api/v1/integrations/templar/migrated-pages/resolve-by-url?url=...` با `X-Templar-Api-Key` برای مهاجرت آزمایشی
- [ ] گراف دانش: برچسب‌ها خوانا و بدون هم‌پوشانی شدید