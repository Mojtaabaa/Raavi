# ارتقا به Raavi 0.30.11.28

**بسته:** `artifacts\raavi-0.30.11.28.zip`

**پایه:** [0.30.11.27](RELEASE_0.30.11.27_UPGRADE_fa.md) یا 0.30.11.x.

---

## این نسخه (خلاصه)

| موضوع | توضیح |
|--------|--------|
| **وظایف — UX** | ستون/کارت KPI پیوست؛ گردش‌کار روی وظیه؛ شمارندهٔ «نمایش n از m» |
| **وظایف — عملکرد** | متریک یک‌پاس؛ جستجوی debounce؛ کش جزئیات؛ مدال تنبل |
| **Backend** | رفع هشدار EF `WorkTask.Visibility` (sentinel) در Migrator |
| **راهنما** | `web/help/fa/#u-tasks` |

**مایگریشن SQL:** خیر.

---

## نصب

1. توقف App Pool (+ Workers در صورت نیاز)
2. جایگزینی **`web\`**, **`api\`**, **`migrator\`** — `sandbox\` را دست نزنید
3. `ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi`
4. راه‌اندازی؛ **Ctrl+F5**

## smoke

- [ ] فهرست وظایف: KPI، ستون پیوست، workflow در تب خلاصه
- [ ] Migrator بدون هشدار JSON 20601 (اختیاری)
- [ ] `/help/fa/#u-tasks`