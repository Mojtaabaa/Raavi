# ارتقا به Raavi 0.30.11.16

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.16.zip`  
**ساخت:** ۲۰۲۶-۱۲-۰۹ — commit در `release.json`: **`40d5f8c`**

**شامل 0.30.11.15** و همهٔ تغییرات قبل‌تر.

## این نسخه (خلاصه)

### سئو و صفحات عمومی

- **تنظیمات سئؤ صفحه** — از «کارهای بیشتر» → «تنظیمات سئو» (عنوان، توضیح متا، کاننیکال، تصویر OG، noarchive) با پیش‌نمایش کیفیت
- **HTML سمت سرور** برای خزنده و اشتراک: `GET|HEAD /docs/{space}/{slug}` و `/p/{space}/{slug}` (قانون IIS **Raavi public page SSR** در `web\web.config`)
- **sitemap / robots** در API عمومی
- **مایگریشن Wiki:** `PagePublicSeo` — ستون‌های سئو در `wiki.PagePublicSettings`

### هایلایت شخصی خواندن

- هایلایت متن روی صفحهٔ منتشرشده، پیش‌نویس، و `/docs` / `/p` بدون ورود (کوکی مهمان)
- پنل فهرست، پرش، حذف با کلیک، ادغام مهمان پس از ورود
- **مایگریشن Wiki:** `ContentPagePersonalHighlights`

اگر از **0.30.11.15** ارتقا می‌دهید و فقط همین دو مایگریشن Wiki جدید است؛ از نسخهٔ قدیمی‌تر ابتدا [RELEASE_0.30.11.15_UPGRADE_fa.md](RELEASE_0.30.11.15_UPGRADE_fa.md) را ببینید.

**پشتیبان SQL** قبل از ارتقا **الزامی** است.

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\` (merge با ConfigSync)، `scripts\`, `docs\`, `release.json`. **`sandbox\` را جایگزین نکنید.**

**IIS:** بعد از جایگزینی `web\`، قانون پراکسی SSR عمومی در `web.config` را با نسخهٔ جدید بسته هم‌راستا کنید (اگر دستی ویرایش کرده‌اید).

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx -c Release

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.16 -OutputDirectory C:\Projects\Ravi\artifacts
```

---

## نصب

1. **پشتیبان SQL**
2. توقف App Poolها + Workers (+ MCP اگر دارید)
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (**نه** `sandbox\`)
4. از ریشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

5. راه‌اندازی مجدد؛ در مرورگر **Ctrl+F5**

---

## چک‌لیست smoke (۱۵ دقیقه)

- [ ] `/status` یا `release.json` نصب → **`0.30.11.16`**
- [ ] یک صفحهٔ **عمومی** با View Source: تگ `title` و توضیح متا از API/سئو
- [ ] `GET /api/v1/public/docs/spaces/{key}/sitemap.xml` (یا robots) بدون خطا
- [ ] روی صفحه: انتخاب متن → هایلایت؛ پنل «نمایش هایلایت‌ها»؛ کلیک برای حذف
- [ ] مهمان روی `/docs/...` هایلایت بزند → بعد از login همان مرورگر، هایلایت در حساب عضو دیده شود
- [ ] `/help/fa/` — فوتر راهنما **۰.۳۰.۱۱.۱۶**

---

## عیب‌یابی

- **مایگریشن شکست خورد:** دیتابیس را از پشتیبان برگردانید؛ لاگ Migrator را ببینید.
- **صفحهٔ عمومی بدون متا در View Source:** قانون IIS برای `/docs` و `/p` به API (پورت API، `web.config` جدید).
- **هایلایت ذخیره نمی‌شود:** برای مهمان کوکی `raavi_hl_guest`؛ برای عضو API `highlights` و دسترسی view روی صفحه.