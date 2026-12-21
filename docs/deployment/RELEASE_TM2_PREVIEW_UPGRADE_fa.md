# ارتقا — پیش‌نمایش «مدیریت وظایف ۲» (شاخهٔ توسعه)

> **نسخهٔ رسمی:** [RELEASE_0.30.11.20_UPGRADE_fa.md](RELEASE_0.30.11.20_UPGRADE_fa.md) — زیپ `raavi-0.30.11.20.zip`. این سند فقط مرجع تاریخی پیش‌نمایش است.

## خلاصهٔ قابلیت‌ها

| حوزه | آنچه اضافه شده |
|------|----------------|
| **دسته و امنیت** | درخت `TaskCategory`، نقش/مجوز سفارشی، مدیر دسته، وظیفهٔ محرمانه، `TASK-n` |
| **جست‌وجو** | وظایف در smart search / RAG (`ai.Chunks`)، `scope=tasks`، فیلتر `taskCategory` |
| **Wiki search** | `GET /search?taskCategory=` · یافتن سریع (یادداشت + دسته) |
| **To Do بیرونی** | Google Tasks / Microsoft To Do (push + سینک Worker هر ۳۰ دقیقه) |
| **Confluence** | راهنمای بهره‌برداری + delta؛ بدون تغییر schema جدید در این برش |

## پیش‌نیاز

1. پشتیبان **SQL** + `sandbox\`
2. توقف API، Workers، collaboration
3. جایگزینی باینری از build محلی یا زیپ آینده — **نه** `sandbox\`

## پایگاه داده (الزامی)

راهنمای کامل: **[TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md)**

```powershell
.\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi
cd D:\Raavi\migrator
dotnet Raavi.Migrator.dll
```

حداقل مایگریشن‌های جدید:

- Wiki: `TaskCategories` … `TaskExternalTodoLinks`
- AI: `TaskSearchIndex`
- Identity (اگر MCP OAuth فعال است): `McpOAuthOpenIddict`

## پیکربندی

| فایل | موضوع |
|------|--------|
| `sandbox/config/calendar.json` | Google / Microsoft OAuth (merge از `sandbox-defaults`) |
| env `RAAVI_*` | سکرت‌های OAuth تقویم |

## پس از راه‌اندازی

1. **Workers** در حال اجرا
2. **مدیریت ← دسته‌های وظیفه** — درخت قبل از assign در وظایف
3. **مدیریت ← امنیت وظایف** — نقش‌ها
4. **مدیریت ← هوش مصنوعی** — اجرای **نمایه‌سازی** (وظایف در جست‌وجوی هوشمند)
5. کاربران: **پروفایل ← تقویم شخصی** برای To Do

## چک‌لیست smoke

- [ ] ساخت وظیفه با دسته و `TASK-n`
- [ ] وظیفه محرمانه برای غیرشرکت‌کننده نامرئی
- [ ] `/search?scope=tasks` + `taskCategory` (پس از نمایه)
- [ ] `/wiki/search` + فیلتر دستهٔ کار
- [ ] Ctrl+K — وظیفه با شماره یا یادداشت
- [ ] فهرست وظایف → لینک‌های جست‌وجوی هوشمند / ویکی در دسته
- [ ] (اختیاری) push To Do + تکمیل در بیرون با Workers روشن

## Confluence

بهره‌برداری: **[CONFLUENCE_OPERATIONS_fa.md](CONFLUENCE_OPERATIONS_fa.md)** · راهنمای فنی: `/help/technical/fa/#confluence`

## مستندات محصول

- `docs/task-management/TASK_MANAGEMENT_2.0_MASTER_ROADMAP.md`
- `docs/IMPLEMENTATION_STATUS.md` (برش‌های P10–P16)
- کاربران: `docs/user-guide/fa/index.html`

## ساخت بسته (تیم توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx -c Release
dotnet test Raavi.slnx

cd C:\Projects\Ravi\frontend
npm run build
npm test

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.12.0 -OutputDirectory C:\Projects\Ravi\artifacts
```

سپس `RELEASE_0.30.12.0_UPGRADE_fa.md` را از این پیش‌نمایش + commit واقعی `release.json` بنویسید.