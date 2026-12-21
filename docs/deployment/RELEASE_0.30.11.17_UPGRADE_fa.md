# ارتقا به Raavi 0.30.11.17

**بسته:** `artifacts\raavi-0.30.11.17.zip` (۱۳۳٫۷ مگابایت؛ commit **`40d5f8c`**, ساخت UTC `2026-12-13T08:29:04Z`)  
**ساخت روی این ماشین (در صورت کمبود فضای دیسک C:):** `F:\Projects\Ravi\artifacts\raavi-0.30.11.17.zip`

**شامل 0.30.11.16** و همهٔ تغییرات قبل‌تر.

## این نسخه (خلاصه)

### Confluence — به‌روزرسانی و یافتن صفحه

- روی **نمایش** و **ویرایش** صفحات مهاجرت‌شده: پنل **منبع Confluence** (پیوند به کانفلوئنس، نشان‌دادن نسخهٔ import / نسخهٔ فعلی منبع، **به‌روزرسانی از Confluence**)
- **Ctrl+K** → **یافتن صفحه از نشانی Confluence** (`viewpage` یا `/display/SPACE/Title`)
- توکن Confluence **یک‌بار** توسط **مدیر فضای کاری** در **مدیریت ← مهاجرت** ذخیره می‌شود (جدول `migration.ConfluenceConnections`، رمزنگاری‌شده)؛ ویرایشگران در UI توکن وارد نمی‌کنند

**مایگریشن پایگاه دادهٔ جدید لازم نیست** (همان جدول اتصال و فیلدهای `SourceSystem` / `SourceId` موجود).

### مستندات فنی (مخزن)

- API: `docs/api/WIKI_API.md` — `GET|POST /api/v1/content/{id}/confluence*`, `POST /api/v1/confluence/resolve-page`
- مهاجرت: `docs/migration/CONFLUENCE_MIGRATION.md` — §6c (per-page refresh)
- راهنمای کاربر فارسی: `/help/fa/` — بخش کاربران و «خروجی داده و مهاجرت»

اگر از **0.30.11.16** ارتقا می‌دهید، فقط جایگزینی باینری و SPA کافی است. از نسخهٔ قدیمی‌تر ابتدا [RELEASE_0.30.11.16_UPGRADE_fa.md](RELEASE_0.30.11.16_UPGRADE_fa.md) را ببینید.

**پشتیبان SQL** قبل از ارتقا توصیه می‌شود (برای این نسخه الزام سخت‌گیرانهٔ مایگریشن نیست).

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\` (merge با ConfigSync)، `scripts\`, `docs\`, `release.json`. **`sandbox\` را جایگزین نکنید.**

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx -c Release

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.17 -OutputDirectory C:\Projects\Ravi\artifacts -SkipTests
```

---

## نصب

1. **پشتیبان SQL** (توصیه)
2. توقف App Poolها + Workers (+ MCP اگر دارید)
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (**نه** `sandbox\`)
4. از ریشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

5. راه‌اندازی مجدد؛ در مرورگر **Ctrl+F5**

---

## چک‌لیست smoke (۱۵ دقیقه)

- [ ] `/status` یا `release.json` نصب → **`0.30.11.17`**
- [ ] مدیر فضای کاری: **مدیریت ← مهاجرت** → اتصال Confluence با توکن **ذخیره** شده باشد (`hasToken`)
- [ ] صفحهٔ مهاجرت‌شده: پنل «منبع Confluence»، پیوند خارجی، در صورت نسخهٔ جدیدتر در منبع برچسب «نسخهٔ جدیدتر»
- [ ] با مجوز ویرایش: **به‌روزرسانی از Confluence** (بدون وارد کردن توکن در صفحه)
- [ ] **Ctrl+K** → یافتن صفحه از URL کانفلوئنس → همان صفحه در راوی باز شود
- [ ] `/help/fa/` — فوتر راهنما **۰.۳۰.۱۱.۱۷**

---

## عیب‌یابی

- **دکمهٔ به‌روزرسانی نیست / پیام پیکربندی:** مدیر فضای کاری باید **اتصال** را در مهاجرت ذخیره کند (نه مدیر نصب سامانه).
- **`confluence.token_required`:** اتصال بدون توکن یا توکن خراب — توکن را دوباره در مهاجرت ذخیره کنید.
- **`confluence.page_not_migrated`:** آن `pageId` هنوز به صفحهٔ راوی پیوند ندارد (مهاجرت یا ورود تک‌صفحه).
- **`confluence.not_linked`:** صفحهٔ جاری اصلاً از Confluence import نشده است.