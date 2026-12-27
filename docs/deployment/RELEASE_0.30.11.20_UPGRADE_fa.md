# ارتقا به Raavi 0.30.11.20

**بسته:** `artifacts\raavi-0.30.11.20.zip`  
پس از ساخت: `.\deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.20`  
اگر زیپ روی `C:` ساخته نشد (کمبود فضا): پوشهٔ `artifacts\raavi-0.30.11.20\` را با `Compress-Archive` روی درایو دیگر فشرده کنید.

**commit:** `40d5f8c` (در `release.json`؛ شامل تغییرات commit‌شدهٔ همان HEAD + فایل‌های محلی زمان build — قبل از استقرار production حتماً commit و rebuild توصیه می‌شود).

> **Hotfix Migrator (۲۰۲۵-۱۲-۲۰):** اگر ConfigSync با `PendingModelChangesWarning` روی `WikiDbContext` شکست خورد، زیپ را با build جدید (مایگریشن EF `20261220052508_TaskExternalTodoLinks` + snapshot) دوباره بسازید — جزئیات در [TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md) بخش عیب‌یابی.

**شامل [0.30.11.19](RELEASE_0.30.11.19_UPGRADE_fa.md)** و تغییرات زیر.

---

## این نسخه (خلاصه)

### مدیریت وظایف ۲ (TM2)

- **دستهٔ وظیفه** (درخت فضای کاری)، **نقش/مجوز سفارشی**، **وظیفهٔ محرمانه**، شمارهٔ ثابت **`TASK-n`**
- **جست‌وجوی هوشمند و RAG** روی وظایف (`scope=tasks`، فیلتر `taskCategory` در smart search و wiki search)
- **یافتن سریع** (Ctrl+K): عنوان، یادداشت، شماره، دسته
- **Google Tasks / Microsoft To Do** (push + سینک Worker هر ۳۰ دقیقه)
- صفحات ادمین: **دسته‌های وظیفه**، **امنیت وظایف**؛ راهنمای دیتابیس: [TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md)

### پیوست وظیفه و پیش‌نمایش وب

- چند **پیوست** روی یک وظیفه (انتخاب چند فایل در ویرایش وظیفه → همکاری)
- پیش‌نمایش در مرورگر: تصویر، PDF، صوت، ویدیو، متن
- **Office Open XML** (docx / xlsx / pptx): HTML امن در iframe — همهٔ برگه‌های اکسل، تصاویر روی برگهٔ اکسل، چند تصویر در هر اسلاید PowerPoint، تصاویر در Word
- API: `GET …/task-attachments/{id}/preview`، `…/preview/office` (و معادل پیوست **صفحه**)

### دیگر (این شاخه)

- **MCP OAuth** (Identity) در صورت استفاده از MCP با OAuth — مایگریشن `McpOAuthOpenIddict`
- **Confluence**: بهره‌برداری delta + پنل صفحه؛ [CONFLUENCE_OPERATIONS_fa.md](CONFLUENCE_OPERATIONS_fa.md)
- **صفحهٔ عمومی**: سئو + هایلایت شخصی (مایگریشن‌های Wiki میانی آذر ۱۴۰۵ در صورت نبود)
- راهنمای بهره‌بردار و فنی به‌روز ([راهنمای فارسی](../user-guide/fa/index.html)، [فنی fa](../technical/fa/index.html))

---

## الزامات ارتقا

| موضوع | اقدام |
|--------|--------|
| **مایگریشن SQL** | **بله** — Wiki TM2 + `TaskSearchIndex` در AI (+ Identity اگر MCP OAuth) |
| **ConfigSync** | **بله** — `calendar.json` و سایر کلیدهای جدید از `sandbox-defaults` |
| **Workers** | **بله** — سینک To Do، نمایهٔ AI، یادآور/تکرار وظیفه |
| **نمایهٔ AI** | **بله** — پس از مایگریشن، یک‌بار **نمایه‌سازی** (مدیریت ← هوش مصنوعی) |

جزئیات مایگریشن: **[TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md)**

**حداقل جایگزینی فایل‌ها:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\`, `scripts\`, `docs\`, `release.json`.  
**`sandbox\` را جایگزین نکنید.**

---

## نصب (مراحل)

1. پشتیبان **SQL** + `sandbox\`
2. توقف App Poolها، **Workers**، collaboration
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (نه `sandbox\`)
4. ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi
   cd D:\Raavi\migrator
   dotnet Raavi.Migrator.dll
   ```
5. راه‌اندازی API، Workers، collaboration
6. **مدیریت ← هوش مصنوعی** — اجرای نمایه‌سازی (وظایف در جست‌وجوی هوشمند)
7. مرورگر: Ctrl+F5

---

## چک‌لیست smoke

### TM2

- [ ] ساخت وظیفه با دسته + نمایش `TASK-n`
- [ ] وظیفه محرمانه برای غیرعضو در فهرست نیست
- [ ] `/search?scope=tasks` و فیلتر `taskCategory` (پس از نمایه)
- [ ] `/wiki/search` — فیلتر دستهٔ کار
- [ ] Ctrl+K — جستجوی وظیفه با شماره/یادداشت
- [ ] (اختیاری) اتصال تقویم + push Microsoft To Do / Google Tasks

### پیوست وظیفه

- [ ] ویرایش وظیفه → همکاری → بارگذاری چند فایل
- [ ] پیش‌نمایش تصویر / PDF / txt در همان دیالوگ
- [ ] بارگذاری `.docx` یا `.xlsx` — پیش‌نمایش Office در iframe

### پایه

- [ ] ورود و یک عملیات wiki
- [ ] صفحهٔ `/status` یا worker heartbeat برای ادمین

---

## عیب‌یابی کوتاه

| علامت | اقدام |
|--------|--------|
| خطای ۵۰۰ روی `/tasks` یا دسته | Migrator Wiki را دوباره بررسی کنید |
| وظیفه در smart search نیست | نمایهٔ AI + `TaskSearchIndex` migration |
| پیش‌نمایش Office خالی | فرمت docx/xlsx/pptx و حجم ≤ ۲۵ مگ برای تبدیل |
| To Do همگام نمی‌شود | Workers + `calendar.json` + OAuth env |

---

## ساخت بسته (توسعه‌دهنده)

```powershell
cd C:\Projects\Ravi
.\deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.20
# اختیاری سریع‌تر (بدون تست): -SkipTests
```

قبل از ساخت: `dotnet build` و `npm run build` + `npm test` روی شاخهٔ release توصیه می‌شود.