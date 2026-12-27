# ارتقا به Raavi 0.30.11.13

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.13.zip`

**شامل 0.30.11.12** (دروازه MCP، عامل‌ها) و همهٔ تغییرات قبل‌تر.

## این نسخه (خلاصه)

### دانش و EKOS

- **گراف دانش** — API همسایگی + نمای `/spaces/{key}/pages/{id}/graph`
- **ثبت تصمیم/حادثه** — `/decisions`, `/incidents`؛ ستون `RecordKind`؛ backfill در **نگهداری دانش**
- **صف دانش / واردات وب** — صف سروری، انواع capture
- **کیفیت دانش** — اسنپ‌شات روزانه فضا
- **جست‌وجوی فارسی** — `TitleQueryVariants` برای یافتن سریع و جست‌وجوی SQL

### تجربهٔ کاربری

- **My Day** — بازدیدهای اخیر، چیدمان ویجت خانه، همگام‌سازی capture
- **میان‌برها** — `g`+`h/i/f/c/q/s/t`، لینک تصمیم‌ها
- **وظایف** — فیلترهای ذخیره‌شده روی سرور (`UserTaskFilterPresets`)

### صفحهٔ عمومی بدون ورود (ساده)

- تنظیم **`Raavi:PublicDocumentation:SimplePublicPages`** (پیش‌فرض `true` در `sandbox-defaults`)
- آدرس کوتاه **`/p/{spaceKey}/{slug}`** (همان محتوای `/docs/...`)
- از صفحه: **بیشتر ← پیوند عمومی** → «نمایش بدون ورود» (بدون اجبار پورتال فضا)

### MCP

- اسکریپت E2E: `mcp\scripts\run-agent-write-e2e.ps1`؛ مستند `docs\mcp\TENANT_E2E_RECORD.md`

**مایگریشن DB:** **بله** — اگر از **0.30.11.12** یا قدیمی‌تر می‌آیید، مایگریشن‌های Wiki زیر (Migrator همه را به‌ترتیب اعمال می‌کند):

| مایگریشن | موضوع |
|-----------|--------|
| `WebImportPreviews` | پیش‌نمایش واردات وب |
| `InboxRowDispositions` | صندوق ورودی |
| `ContentPageFavorites` | علاقه‌مندی‌های صفحه |
| `HomeUserPreferences` | چیدمان خانه |
| `UserQuickCaptures` | ثبت سریع سروری |
| `UserRecentPageVisits` | صفحات اخیر |
| `InboxViewPreferencesAndUserCollections` | inbox UI + مجموعه‌ها |
| `UserNamedListShares` / `UserNamedListGroupShares` | اشتراک مجموعه |
| `SpaceQualityDailySnapshots` | روند کیفیت |
| `ContentGovernanceRecordKind` | ثبت ADR/حادثه |
| `UserTaskFilterPresets` | فیلتر وظایف ذخیره‌شده |
| `SavedSearches` | جست‌وجوهای ذخیره‌شدهٔ هوشمند (EKOS-1.5) |

**پشتیبان SQL** قبل از ارتقا **الزامی** است.

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\` (در صورت هم‌ورژن بودن). **`sandbox\` را جایگزین نکنید** — فقط `ConfigSync.ps1` تنظیمات جدید را merge می‌کند.

**تنظیم جدید در defaults:** `sandbox-defaults\config\public-documentation.json` → `SimplePublicPages: true` (اگر در `sandbox\config` نیست، بعد از ConfigSync اضافه می‌شود).

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx
dotnet test Raavi.slnx

cd C:\Projects\Ravi\frontend
npm ci
npm run build

cd C:\Projects\Ravi\mcp
npm ci
npm run build

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.13 -OutputDirectory C:\Projects\Ravi\artifacts
```

اگر فقط بک‌اند عوض شده: `-SkipFrontend` بزنید و بعد `Complete-PartialReleasePackage.ps1` با `web\` از build قبلی.

---

## نصب

1. **پشتیبان SQL**
2. توقف App Poolها + Workers (+ سرویس MCP اگر دارید)
3. جایگزینی پوشه‌های برنامه از زیپ (**نه** `sandbox\`)
4. از ریشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

   (`-SkipMigrator` نزنید مگر دلیل خاص دارید.)

5. راه‌اندازی مجدد؛ در مرورگر **Ctrl+F5**
6. smoke زیر

---

## چک‌لیست smoke (۱۵ دقیقه)

### پلتفرم

| # | بررسی | انتظار |
|---|--------|--------|
| 1 | `GET …/health/ready` | `200` Healthy |
| 2 | `GET …/health/status` یا `/status` | نسخه **0.30.11.13** |
| 3 | ورود + باز کردن یک صفحه | بدون ۵۰۰ |
| 4 | جست‌وجوی هوشمند یک کلمهٔ فارسی | نتیجه |

### دانش / EKOS

| # | بررسی | انتظار |
|---|--------|--------|
| 5 | صفحه → گراف همسایگی (اگر لینک دارید) | نمودار یا پیام خالی |
| 6 | `/decisions` یا منو «تصمیم‌ها» | فهرست (ممکن است خالی) |
| 7 | `/knowledge-queue` | باز شدن |
| 8 | فضا → وظایف → ذخیرهٔ فیلتر | بعد از refresh همان preset |

### عمومی بدون ورود

| # | بررسی | انتظار |
|---|--------|--------|
| 9 | صفحهٔ منتشر → **پیوند عمومی** → روشن کردن «بدون ورود» | آدرس `/p/SPACE/slug` |
| 10 | همان URL در پنجرهٔ ناشناس (بدون کوکی) | متن منتشرشده |

### MCP (اختیاری)

| # | بررسی | انتظار |
|---|--------|--------|
| 11 | مدیر → عامل‌های MCP | بارگذاری جداول |
| 12 | PAT + `run-agent-write-e2e.ps1` (محیط تست) | طبق `docs\mcp\AGENT_WRITE_E2E.md` |

---

## عیب‌یابی

| علامت | اقدام |
|--------|--------|
| Migrator خطا | لاگ Migrator؛ اتصال SQL؛ نسخهٔ قبلی DB |
| `/p/...` ۴۰۴ | صفحه **منتشر** + **عمومی**؛ `PublicDocumentation:Enabled: true` |
| منبع صفحهٔ عمومی فقط `index.html` | `web.config` را از نسخهٔ جدید بگیرید و قانون SSR برای `/docs/{فضا}/{صفحه}` و `/p/…` را نگه دارید؛ پس از ارتقا دوباره بررسی کنید |
| فیلتر وظایف reset | مایگریشن `UserTaskFilterPresets`؛ API `GET /me/task-filter-presets` |
| مجموعه اشتراکی نمی‌بینم | مایگریشن shares؛ عضو گروه shared |

---

## پس از ارتقا

- راهنما: `/help/fa/` — فوتر **۰.۳۰.۱۱.۱۳**
- مستند اپراتور MCP: `docs\deployment\MCP_INSTALL_UPGRADE_fa.md` (در زیپ: `docs\deployment\`)

اگر smokeهای **۱–۳، ۹–۱۰** سبز بودند، ارتقا برای کار روزمره قابل قبول است.