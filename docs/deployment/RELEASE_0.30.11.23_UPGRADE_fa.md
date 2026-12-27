# ارتقا به Raavi 0.30.11.23

**بسته:** `artifacts\raavi-0.30.11.23.zip`  
`release.json` داخل زیپ — commit و زمان build.

**پایه:** [0.30.11.22](RELEASE_0.30.11.22_UPGRADE_fa.md) (TM2 + Migrator) یا مستقیم از 0.30.11.21 با همان مایگریشن‌ها.

---

## این نسخه (خلاصه)

| موضوع | توضیح |
|--------|--------|
| **دسته‌بندی وظایف** | ورود دسته‌ای درخت از Textarea (تورفتگی = فرزند) در `/admin/task-categories` |
| **مسئول پیش‌فرض** | عکس پروفایل در جست‌وجوی کاربر (PrincipalPicker / directory) |
| **وظایف** | ساخت وظیفه از `/tasks` (انتخاب فضا)؛ جست‌وجوی پیشرفته در فهرست (`overdue`، `ضمیمه:yes`، …) |
| **API** | فیلد `attachmentCount` روی فهرست وظایف |
| **راهنما** | به‌روز `web/help/fa/` — نمایه در **مدیریت ← دستیار هوش مصنوعی** (`/admin/ai`) |

**نسخهٔ بعدی (UX وظایف + بهینه‌سازی وب):** [0.30.11.24](RELEASE_0.30.11.24_UPGRADE_fa.md)

**مایگریشن SQL جدید:** خیر (فقط جایگزینی `api\` + `web\` + در صورت تمایل `workers\` کافی است؛ `migrator\` همان 0.30.11.22).

---

## نصب (خلاصه)

1. پشتیبان اختیاری از `sandbox\`
2. توقف App Pool / Workers
3. استخراج زیپ؛ جایگزینی `api\`, `web\` (و `workers\` اگر همراه بسته به‌روز است) — **`sandbox\` را دست نزنید**
4. `.\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi`
5. راه‌اندازی سرویس‌ها؛ مرورگر **Ctrl+F5**

اگر از نسخهٔ قدیمی‌تر از 0.30.11.22 می‌آیید: **[TM2_DATABASE_UPGRADE_fa.md](TM2_DATABASE_UPGRADE_fa.md)** و **[RELEASE_0.30.11.21_UPGRADE_fa.md](RELEASE_0.30.11.21_UPGRADE_fa.md)**.

---

## smoke

- [ ] `/admin/task-categories` — ورود دسته‌ای چندسطحی
- [ ] انتخاب مسئول پیش‌فرض — آواتار در پیشنهادها
- [ ] `/tasks` — «وظیفهٔ تازه» + جست‌وجوی `overdue` / `ضمیمه:yes`
- [ ] راهنما: `/help/fa/#u-tasks` — مسیر نمایه و ساخت وظیفه