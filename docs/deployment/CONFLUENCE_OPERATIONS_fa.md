# Confluence — بهره‌برداری پس از مهاجرت

خلاصهٔ عملیاتی برای مدیر فضای کاری (نه مدیر نصب سامانه). جزئیات فنی: [`CONFLUENCE_MIGRATION.md`](../migration/CONFLUENCE_MIGRATION.md).

## اتصال workspace

1. **مدیریت ← مهاجرت از Confluence**
2. ذخیرهٔ **نشانی پایه** و **توکن** REST (Personal Access Token یا معادل) در `migration.ConfluenceConnections`
3. توکن در UI ویرایشگران عادی دیده نمی‌شود؛ فقط مدیر فضای کاری آن را می‌گذارد.

بدون توکن ذخیره‌شده: پنل «منبع Confluence» روی صفحه لینک بیرونی نشان می‌دهد ولی **به‌روزرسانی از Confluence** و probe نسخهٔ دور کار نمی‌کند.

## همگام‌سازی تدریجی (delta)

پس از یک **import کامل** موفق:

| کار | مسیر |
|-----|------|
| تنظیم فضاهای delta | همان صفحهٔ مهاجرت — فیلدهای sync (خالی = همهٔ فضاهای قابل خواندن با توکن) |
| **هم‌اکنون همگام کن** | دکمهٔ Sync now → job با mode `DeltaExecute` |
| CQL | فقط صفحات با `lastmodified` از ~`LastDeltaSyncAt` (با overlap ۵ دقیقه) |

**نکات:**

- حذف صفحه در Confluence → در Raavi **خودکار حذف نمی‌شود**.
- مجوزهای فضا/صفحه در delta دوباره اعمال نمی‌شوند.
- منبع **Site XML** delta ندارد (فقط REST).

## به‌روزرسانی تک‌صفحه

روی **نمایش** یا **ویرایش** صفحهٔ مهاجرت‌شده:

- پنل **منبع Confluence** — نسخهٔ import‌شده در Raavi در برابر نسخهٔ فعلی Confluence
- **به‌روزرسانی از Confluence** — نسخهٔ منتشرشدهٔ جدید به‌عنوان نسخهٔ Import در Raavi (نیاز به **ویرایش** صفحه + توکن workspace)

**Ctrl+K** → «یافتن صفحه از نشانی Confluence» برای رفتن به صفحهٔ متناظر با URL قدیمی.

## نقشهٔ صفحه برای یکپارچه‌سازی

| مخاطب | API |
|--------|-----|
| عضو (با دسترسی دیدن صفحه) | `GET /api/v1/integrations/jira/migrated-pages/resolve` |
| تمپلار (کلید API) | `GET …/integrations/templar/migrated-pages/resolve-by-url` |
| عضو (URL) | `POST /api/v1/confluence/resolve-page` |

## محدودیت‌های شناخته‌شده (§8)

- **تاریخچهٔ پیوست:** فقط **آخرین** نسخهٔ هر پیوست؛ به‌روزرسانی صفحه بایت‌ها را تازه می‌کند، تاریخچهٔ نسخهٔ پیوست Confluence نیست.
- **Cloud** Confluence (REST v2) — آداپتر جدا؛ فعلاً Server/DC + Site XML.
- **S3** برای بایت پیوست تا فاز ۷b (ذخیره SQL).

چک‌لیست smoke پس از deploy: `ConfluencePageSyncTests` · API: `docs/api/WIKI_API.md` (مسیرهای `confluence`).