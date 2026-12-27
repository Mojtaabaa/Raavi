# تعمیر فوری اسکیمای Wiki (قبل یا بعد از deploy)

اگر لاگ خطا شامل موارد زیر است ولی `ConfigSync` می‌گوید دیتابیس به‌روز است، مایگریشن‌های hand-written بدون `Designer` اجرا نشده‌اند. از نسخهٔ **0.30.2** به بعد، مایگریشن `20261119092002_WikiOrphanSchemaSync` همین تغییرها را idempotent اعمال می‌کند.

## ثبت شده در تاریخچه ولی ستون نیست (`COL_LENGTH = -1`)

اگر `20261119092002_WikiOrphanSchemaSync` در `content.__EFMigrationsHistory` هست ولی:

| بررسی | نتیجهٔ شما | معنی |
|--------|------------|------|
| `VariablesJson` | `-1` | ستون هرگز `ALTER` نشده (فقط INSERT تاریخچه یا اجرای ناقص) |
| `SourceUid` | `500` | این بخش درست است |

**فوری (SSMS):** [`sql/wiki_variablesjson_repair.sql`](sql/wiki_variablesjson_repair.sql) را **دوباره** اجرا کنید (نسخهٔ اصلاح‌شده؛ شرط قدیمی `COL_LENGTH … IS NULL` هرگز `ALTER` را اجرا نمی‌کرد). در خروجی `VariablesJson_Status` باید `OK` باشد (`COL_LENGTH` می‌تواند `NULL` باشد = `nvarchar(max)`).

**پایدار (بعد از deploy):** مایگریشن `20261119121218_WikiTemplatesVariablesJsonRepair` با ConfigSync/Migrator برای نصب‌هایی که همین وضع را دارند اجرا می‌شود.

**مایگریشن‌های تعمیری جدید (پس از 0.30.11.32):** سه فایل hand-written بدون `Designer` (`PagePublicSeo`، `ContentPagePersonalHighlights`، `TaskSearchIndex`) هرگز توسط EF اجرا نمی‌شدند و حذف شدند. دو مایگریشن idempotent جدید جایگزین آن‌هاست و Migrator خودکار اجرا می‌کند:

- Wiki: `20261227055311_WikiOrphanColumnRepair` — `CalendarEvents.SourceUid` + ایندکس، `Notifications.ContentId` nullable + ایندکس، ستون‌های `PagePublicSettings`/`SpacePublicPortals`، جدول `content.ContentPagePersonalHighlights` + ایندکس‌ها + RLS.
- AI: `20261227060016_TaskSearchIndexRepair` — `ai.Chunks.TaskId` + ایندکس، جدول `ai.IndexedTasks` + ایندکس + RLS.

**جداول ثبت‌شده ولی `MISSING` در verify:** اگر `PersonalCalendarLinks`، `IcsSubscriptions`، `PageViewBuckets` یا `AiPrompts` در تاریخچه هستند ولی جدول نیست، بعد از deploy مایگریشن `20261119132513_WikiOrphanTablesRepair` را با Migrator اجرا کنید؛ یا فوری [`sql/wiki_orphan_manual_complete.sql`](sql/wiki_orphan_manual_complete.sql) (شامل `PersonalCalendarLinks`).

اعتبارسنجی: [`sql/wiki_orphan_schema_verify.sql`](sql/wiki_orphan_schema_verify.sql)

## خطاهای رایج

| خطا | علت |
|-----|-----|
| `Invalid column name 'VariablesJson'` | ستون روی `content.Templates` |
| `Invalid column name 'SourceUid'` | ستون روی `content.CalendarEvents` |
| `Invalid object name 'content.AiPrompts'` | جدول پرامپت‌های ویکی (قدیمی، جدا از Prompt Hub) |
| `Invalid object name 'content.PersonalCalendarLinks'` | اتصال تقویم شخصی در `/me` |

## SQL فوری (idempotent)

روی دیتابیس **Raavi** با حساب DDL (همان Migrator) اجرا کنید:

```sql
-- COL_LENGTH برای ستونِ موجود nvarchar(max) مقدار NULL می‌دهد؛ برای ستونِ ناموجود -1 — از sys.columns استفاده کنید.
IF NOT EXISTS (
    SELECT 1 FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson')
    ALTER TABLE [content].[Templates] ADD [VariablesJson] nvarchar(max) NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = N'content' AND t.name = N'CalendarEvents' AND c.name = N'SourceUid')
BEGIN
    ALTER TABLE [content].[CalendarEvents] ADD [SourceUid] varchar(500) NULL;
    IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_CalendarEvents_TenantId_CalendarId_SourceUid'
          AND object_id = OBJECT_ID(N'[content].[CalendarEvents]'))
        CREATE INDEX [IX_CalendarEvents_TenantId_CalendarId_SourceUid]
            ON [content].[CalendarEvents] ([TenantId], [CalendarId], [SourceUid])
            WHERE [SourceUid] IS NOT NULL;
END;
```

سپس API را recycle کنید و دوباره `GET /api/v1/spaces/.../templates` و `GET /api/v1/calendar/occurrences` را امتحان کنید.

## راه درست (پیشنهادی)

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
dotnet run --project C:\Projects\Ravi\backend\Raavi.Migrator
```

یا `ConfigSync.ps1` بعد از کپی بستهٔ جدید.

**تاریخچهٔ مایگریشن در Raavi جدول `dbo` ندارد** — هر ماژول جدول خودش را دارد، مثلاً Wiki → **`content.__EFMigrationsHistory`**، Tenancy → `system.__EFMigrationsHistory`، AI → `ai.__EFMigrationsHistory`.

```sql
SELECT TOP 20 MigrationId FROM content.__EFMigrationsHistory ORDER BY MigrationId DESC;
```

بعد از موفقیت باید `20261119092002_WikiOrphanSchemaSync` در **`content.__EFMigrationsHistory`** باشد.

### خطای `FILTER predicate ... content.AiPrompts` (۰.۳۰.۲ / ۰.۳۰.۲.۱)

اگر `content.AiPrompts` از قبل RLS روی `security.TenantIsolation` دارد، مایگریشن نباید دوباره predicate اضافه کند. نسخه‌های **۰.۳۰.۲.۲+** با `EXEC` درون شرط این را درست می‌کنند (SQL Server دستور `ALTER SECURITY POLICY` را حتی داخل `IF` قبل از اجرا چک می‌کند).

**راه اضطراری (بدون انتظار برای build جدید):** اسکریپت [`sql/wiki_orphan_manual_complete.sql`](sql/wiki_orphan_manual_complete.sql) را روی SQL اجرا کنید (ستون/جدول + ثبت ردیف در `content.__EFMigrationsHistory`؛ بدون دست زدن به RLS). بعد ConfigSync باید «up to date» بماند.

کپی **`migrator\`** از **۰.۳۰.۲.۲** و دوباره ConfigSync — معمولاً restore لازم نیست.

## `/admin/presentation` خالی

- مسیر فقط روی **هاست tenant** است (`meta.host: tenant`). روی هاست system به خانه برمی‌گردید، بدون پیام.
- نیاز به **مدیر فضای کاری** (`tenantAdmin`) دارد.
- جدول `system.TenantWebPresentation` باید با مایگریشن Tenancy ساخته شده باشد؛ اگر `GET /api/v1/tenant/presentation` ناموفق است، در UI پیام بارگذاری/خطا نمایش داده می‌شود (از 0.30.2).
- اگر فرانت قدیمی است، تب شبکهٔ مرورگر را برای `GET .../tenant/presentation` چک کنید.

## پرامپت‌های شخصی (Prompt Hub)

| کار | مسیر |
|-----|------|
| فهرست پرامپت‌های من | نوار بالا → **پرامپت‌ها** → «مربوط به من»، یا `/prompts?scope=mine` |
| ساخت / ویرایش | `/prompts/new` یا کلیک روی عنوان در همان فهرست → `/prompts/{id}` |
| اجرا از صفحه | دکمهٔ پرامپت روی صفحه (نسخهٔ منتشرشده؛ صفحه باید **منتشر** باشد تا `page.content` پر شود) |
| پرامپت‌های AI ویکی (قدیمی) | جدول `content.AiPrompts` — انتقال از **مرکز پرامپت** (پنل مدیر، `POST /admin/legacy-wiki-ai-prompts/migrate`) |

خطای «مقدارهای الزامی خالی‌اند: page.title, page.content» یعنی context صفحه به سرور نرسیده (مثلاً اجرا از هاب بدون باز کردن صفحه) یا صفحه **پیش‌نویس/غیرمنتشر** است. از دکمهٔ پرامپت روی خود صفحه استفاده کنید.