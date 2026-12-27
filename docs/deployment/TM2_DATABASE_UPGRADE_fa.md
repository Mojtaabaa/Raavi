# ارتقای پایگاه داده — مدیریت وظایف ۲ (TM2)

برای نصب‌هایی که از بسته‌ای **قبل از TM2** (حدود آذر ۱۴۰۵ / دسامبر ۲۰۲۶) به شاخهٔ فعلی یا زیپ حاوی این مایگریشن‌ها می‌آیند.

**قبل از هر کار:** پشتیبان کامل SQL Server + پوشهٔ `sandbox\` (پیکربندی و اسرار).

## ۱. توقف و جایگزینی برنامه

1. توقف App Poolهای IIS (API، وب)، سرویس **Workers** و در صورت استفاده **collaboration**.
2. جایگزینی پوشه‌های `api\`, `workers\`, `migrator\`, `web\`, `schema\` (و در صورت نیاز `mcp\`) از زیپ جدید — **`sandbox\` را جایگزین نکنید.**
3. `.\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi` — merge از `sandbox-defaults\config\` (از جمله `calendar.json` برای Google/Microsoft).

## ۲. اجرای Migrator

با حساب **`raavi_migrator`** (فقط migrator؛ API/Workers از `raavi_app` استفاده می‌کنند):

```powershell
cd D:\Raavi\migrator
dotnet Raavi.Migrator.dll
```

Migrator همهٔ DbContextها را به‌ترتیب اعمال می‌کند. برای TM2 مهم‌ترین‌ها در **schema `wiki`** و **`ai`**:

### Wiki (`Raavi.Wiki`)

| مایگریشن (نام کلاس) | موضوع |
|---------------------|--------|
| `TaskCategories` | درخت دستهٔ وظیفه + RLS |
| `WorkTaskPrimaryCategory` | `PrimaryCategoryId` روی `WorkTasks` |
| `TaskSecurityRoles` | نقش/مجوز سفارشی وظیفه، تخصیص principal |
| `TaskVisibilityAndNumbers` | محرمانگی، شمارهٔ `TASK-n`، backfill شماره |
| `TaskExternalTodoLinks` (`20261220052508_…`) | پیوند Google Tasks / Microsoft To Do + RLS |
| `WikiOrphanColumnRepair` (`20261227055311_…`) | تعمیر idempotent: `CalendarEvents.SourceUid`، `Notifications.ContentId` nullable، ستون‌های SEO، جدول `ContentPagePersonalHighlights` + RLS |

(مایگریشن‌های hand-written قدیمی `PagePublicSeo`، `ContentPagePersonalHighlights` و `TaskSearchIndex` که Designer قابل‌کشف نداشتند حذف شدند؛ مایگریشن‌های تعمیری بالا همان تغییرات را idempotent اعمال می‌کنند.)

(اگر از نسخهٔ قدیمی‌تر می‌آیید، مایگریشن‌های میانی EKOS هم در همان اجرا اعمال می‌شوند — جدول کامل در `RELEASE_0.30.11.13_UPGRADE_fa.md`.)

### AI (`Raavi.AI`)

| مایگریشن | موضوع |
|----------|--------|
| `TaskSearchIndexRepair` (`20261227060016_…`) | ستون/ایندکس `TaskId` و جدول `ai.IndexedTasks` (+ RLS) برای جست‌وجوی هوشمند وظایف / RAG |

### Identity (در صورت فعال بودن MCP OAuth)

| مایگریشن | موضوع |
|----------|--------|
| `McpOAuthOpenIddict` | کلاینت/توکن OAuth برای MCP |

## ۳. راه‌اندازی مجدد

1. راه‌اندازی API، Workers، collaboration.
2. مرورگر: Ctrl+F5.

## ۴. پس از مایگریشن (عملیاتی)

| کار | چرا |
|-----|-----|
| **Workers روشن** | سینک دوره‌ای Hangfire `system:task-external-todo-sync` (هر ۳۰ دقیقه، per-tenant fan-out)، یادآور وظیفه، تکرار، … |
| **مدیریت ← هوش مصنوعی ← نمایه** | اجرای **نمایه‌سازی** (یا صبر تا job شبانه) تا وظایف در `ai.Chunks` بیایند |
| **مدیریت ← امنیت وظایف** | نقش‌های سفارشی و تخصیص مدیر دسته |
| **مدیریت ← دسته‌های وظیفه** | درخت دسته قبل از استفاده در فضاها |
| **پروفایل ← تقویم شخصی** | برای push/pull Google Tasks و Microsoft To Do |

تنظیمات تقویم/To Do در `sandbox/config/calendar.json` (بدون secret؛ OAuth از env `RAAVI_*`).

## ۵. چک‌لیست smoke (TM2)

- [ ] `GET /api/v1/task-categories` — درخت دسته (مدیر فضای کاری)
- [ ] ساخت وظیفه با دسته + `TASK-n` در فهرست
- [ ] وظیفه **محرمانه** برای کاربر غیرشرکت‌کننده در فهرست نیست (۴۰۴)
- [ ] `/admin/task-security` — نقش و تخصیص ذخیره می‌شود
- [ ] **جست‌وجوی هوشمند** با `scope=tasks` و فیلتر دسته نتیجه می‌دهد (پس از نمایه)
- [ ] `/wiki/search` با فیلتر **دستهٔ کار** بخش وظایف را نشان می‌دهد
- [ ] Ctrl+K — وظیفه با عنوان / `TASK-n` / یادداشت
- [ ] در صورت اتصال تقویم: push به To Do و تکمیل در بیرون → وضعیت راوی (Workers)
- [ ] ویرایش وظیفه → **چند پیوست** + پیش‌نمایش (تصویر/PDF/Office) — بدون مایگریشن جدید (جدول `TaskAttachments` از قبل)

**بستهٔ کامل:** [RELEASE_0.30.11.23_UPGRADE_fa.md](RELEASE_0.30.11.23_UPGRADE_fa.md)

## ۶. عیب‌یابی کوتاه

| علامت | احتمال |
|--------|--------|
| `PendingModelChangesWarning` / «Add a new migration» هنگام Migrator | بستهٔ **0.30.11.20 اولیه** snapshot Wiki را کامل نداشت — از **0.30.11.21+** استفاده کنید. |
| `Cannot insert the value NULL into column 'Number'` روی `content.Tasks` | backfill شمارهٔ وظیفه زیر **RLS** هیچ سطری را پر نکرده — **0.30.11.22+** (اصلاح مایگریشن) یا اسکریپت `scripts/sql/Repair-TaskNumberBackfill.sql` با حساب migrator، سپس دوباره Migrator. قبل از اسکریپت در صورت شک: پشتیبان SQL. |
| خطای ۵۰۰ روی `/tasks` یا دسته | Migrator Wiki اجرا نشده یا ناقص |
| جست‌وجوی هوشمند وظیفه نمی‌آورد | نمایه AI اجرا نشده؛ `TaskSearchIndexRepair` اعمال نشده |
| سینک To Do کار نمی‌کند | Workers خاموش؛ OAuth تقویم؛ جدول `TaskExternalTodoLinks` |

مستند محصول: `docs/task-management/TASK_MANAGEMENT_2.0_MASTER_ROADMAP.md` · API: `docs/api/WIKI_API.md`