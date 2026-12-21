# ارتقا به Raavi 0.30.11.22

**بسته:** `artifacts\raavi-0.30.11.22.zip`

**پایه:** [0.30.11.21](RELEASE_0.30.11.21_UPGRADE_fa.md) + **رفع backfill شمارهٔ وظیفه زیر RLS** در مایگریشن `TaskVisibilityAndNumbers`.

| موضوع | اصلاح |
|--------|--------|
| خطای `NULL into column 'Number'` | RLS خاموش در backfill؛ اسکریپت `scripts/sql/Repair-TaskNumberBackfill.sql` |

**نسخهٔ بعدی (UI وظایف):** [0.30.11.23](RELEASE_0.30.11.23_UPGRADE_fa.md)