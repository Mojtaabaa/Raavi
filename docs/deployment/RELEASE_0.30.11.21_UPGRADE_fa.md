# ارتقا به Raavi 0.30.11.21

**بسته:** `artifacts\raavi-0.30.11.21.zip` (~۱۳۵ مگ)  
`release.json` داخل زیپ — commit و زمان build.

**پایه:** همان محتوای [0.30.11.20](RELEASE_0.30.11.20_UPGRADE_fa.md) (TM2، پیوست/پیش‌نمایش، Office) با **رفع blocking Migrator**.

---

> **۰.۳۰.۱۱.۲۲:** اگر خطای `NULL into column 'Number'` دیدید، از زیپ **0.30.11.22** یا اسکریپت `Repair-TaskNumberBackfill.sql` استفاده کنید (جزئیات در TM2 عیب‌یابی).

## تفاوت با 0.30.11.20

| موضوع | اصلاح |
|--------|--------|
| **Migrator / ConfigSync** | snapshot Wiki هم‌خوان شد؛ مایگریشن EF `20261220052508_TaskExternalTodoLinks` (+ RLS) — دیگر `PendingModelChangesWarning` روی `WikiDbContext` نمی‌دهد |
| **اگر 0.30.11.20 را نصب کرده بودید و Migrator خطا داد** | فقط جایگزینی `migrator\`, `api\`, `workers\` از این زیپ کافی است؛ `sandbox\` را دست نزنید؛ دوباره `ConfigSync.ps1` |

بقیهٔ مراحل نصب، smoke و مایگریشن: **[RELEASE_0.30.11.20_UPGRADE_fa.md](RELEASE_0.30.11.20_UPGRADE_fa.md)** و **[TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md)**.

---

## نصب (خلاصه)

1. پشتیبان SQL + `sandbox\`
2. توقف IIS / Workers / collaboration
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (نه `sandbox\`)
4. `.\scripts\release\ConfigSync.ps1 -InstallDirectory D:\Raavi`
5. در صورت نیاز: `cd migrator` → `dotnet Raavi.Migrator.dll`
6. راه‌اندازی سرویس‌ها؛ **نمایهٔ AI**؛ Ctrl+F5 در مرورگر