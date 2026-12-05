# ارتقا به Raavi 0.30.11.9

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.9.zip`

**شامل 0.30.11.8** (linkify روی بدنهٔ صفحهٔ منتشرشده در API).

**این نسخه**

1. **همگام‌سازی دلتای Confluence** — فقط صفحات تغییرکرده (CQL `lastmodified`)، دکمه **هم‌اکنون همگام کن**، گزارش رویداد مثل مهاجرت؛ فیلد `LastDeltaSyncAt` روی اتصال.
2. **ADR-012 (MVP)** — گروه تو در تو (والد هنگام ایجاد)، `AclRevision`، مجوز سطح صفحه (ویرایش/نظر)، پیوند اشتراک با انقضا، هاب یکپارچه‌سازی/پیام‌رسانی در مدیریت.
3. **رابط کاربری** — از منوی **کارهای بیشتر** روی صفحه: **مجوزهای صفحه…** و **پیوند اشتراک…** (صفحهٔ منتشرشده)، مسیر عمومی `/share/{token}`.

**مایگریشن پایگاه داده:** بله — پس از جایگزینی باینری‌ها و **`workers\`/`migrator\`**, `ConfigSync.ps1` (یا `Raavi.Migrator.dll migrate`) را اجرا کنید.

| ماژول | مایگریشن |
|--------|-----------|
| Migration | `ConfluenceConnectionDeltaSync` |
| Identity | `Adr012NestedGroups` |
| Tenancy | `Adr012AclAndShareSettings` |
| Wiki | `Adr012ContentGrantsAndShareLinks` |

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `collaboration\`, `schema\`, `sandbox-defaults\` (از بسته — **`sandbox\` نصب را دست نزنید**).

**تنظیمات جدید:** پس از `ConfigSync`، کلیدهای جدید در `sandbox-defaults` با مقادیر پیش‌فرض روی نصب همگام می‌شوند (از جمله `AllowShareLinks` در تنظیمات tenant در SQL از طریق مایگریشن).

---

## ساخت بسته (توسعه)

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.9 -OutputDirectory C:\Projects\Ravi\artifacts
```

## نصب روی سرور (خلاصه)

1. پشتیبان SQL (و در صورت تمایل `sandbox\`).
2. توقف App Pool / سرویس Workers (اختیاری ولی توصیه‌شده).
3. باز کردن زیپ `raavi-0.30.11.9` و جایگزینی پوشه‌های برنامه (نه `sandbox\`).
4. از پوشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1
   ```

5. Recycle App Pool؛ همکاری: `cd collaboration && npm ci --omit=dev` در صورت به‌روز بودن lockfile.
6. در مستاجر Confluence در صورت استفاده از دلتا: زمان آخرین همگام‌سازی و فضاها را بررسی کنید؛ یک **هم‌اکنون همگام کن** آزمایشی.
7. روی یک صفحهٔ منتشرشده با حق محدودسازی: **پیوند اشتراک…** → کپی پیوند → باز کردن در پنجره ناشناس.

**راهنمای کاربر:** `web\help\fa\index.html` (نسخهٔ راهنما را در صورت به‌روزرسانی متن فارسی هماهنگ کنید).