# ارتقا به Raavi 0.30.11.14

**بسته:** `C:\Projects\Ravi\artifacts\raavi-0.30.11.14.zip`  
**ساخت:** ۲۰۲۶-۱۲-۰۷ — commit در `release.json`: **`9d87b8b`** (MCP فاز ۹–۱۰، کتابخانهٔ playbook فضا)

**شامل 0.30.11.13** و همهٔ تغییرات قبل‌تر.

## این نسخه (خلاصه)

### فیلدهای صفحه و درخواست محتوا (EKOS)

- **فیلدهای سفارشی صفحه** — تا ۲۰ فیلد نوع‌دار؛ اجباری قبل از انتشار؛ شرط در گردش‌کار
- **فرم درخواست صفحه** — فعال‌سازی در تنظیمات فضا؛ پیش‌نویس با فیلدها
- **بعد از ارسال درخواست** — اختیاری: درخواست انتشار، درخواست تأیید صفحه، **پلی‌بوک** (گام‌های سفارشی یا **کتابخانهٔ playbook** فضا → کار + چک‌لیست)
- **جستجوی هوشمند** — متن فیلدهای سفارشی در شاخص AI گنجانده می‌شود

### گردش‌کار

- محرک **برنامهٔ cron (UTC)** — پایش هر ۱۵ دقیقه؛ فقط اقدام **فراخوانی وب‌هوک** (بدون شرط/وگرنه)

### سایر (همان شاخه EKOS)

- صف دانش (`/knowledge-queue`) — فیلتر نوع، جستجو، همگام‌سازی آفلاین
- کتابخانهٔ قالب — دسته و تاریخچهٔ نسخه
- ثبت سیستم‌ها — `/systems` در کنار تصمیم‌ها و حادثه‌ها

**مایگریشن DB:** **بله** — اگر از **0.30.11.13** می‌آیید، Migrator Wiki این‌ها را (به‌ترتیب) اعمال می‌کند:

| مایگریشن | موضوع |
|-----------|--------|
| `TemplateLibraryCategoryRevisions` | دسته و نسخهٔ قالب فضا |
| `PageCustomFields` | تعریف فیلد و مقادیر صفحه |
| `PageRequestForm` | تنظیمات فرم درخواست صفحه |
| `PageRequestFollowUpAndWorkflowCron` | follow-up درخواست + `Workflow.ScheduleCron` |
| `PageRequestFollowUpSync` | هم‌ترازسازی مدل (بدون تغییر داده) |
| `SpaceRequestPlaybooks` | کتابخانهٔ playbook فضا + پیوند فرم درخواست |

### MCP (در همین بسته)

- فاز **۹:** ابزارهای خواندن ترکیبی (`get_my_day_context`, `get_page_ekos_context`, `get_page_prompt_context`)
- فاز **۱۰:** `publish_page`, `set_page_restrictions` (از طریق تأیید عملیات عامل)

**پشتیبان SQL** قبل از ارتقا **الزامی** است.

**حداقل جایگزینی:** `api\`, `workers\`, `migrator\`, `web\`, `mcp\`, `collaboration\`, `schema\`, `sandbox-defaults\` (merge با ConfigSync)، `scripts\`, `docs\`, `release.json`. **`sandbox\` را جایگزین نکلید.**

---

## ساخت بسته (توسعه)

```powershell
cd C:\Projects\Ravi\backend
dotnet build Raavi.slnx

cd C:\Projects\Ravi\frontend
npm ci
npm run build

cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.11.14 -OutputDirectory C:\Projects\Ravi\artifacts
```

---

## نصب

1. **پشتیبان SQL**
2. توقف App Poolها + Workers (+ سرویس MCP اگر دارید)
3. استخراج زیپ؛ جایگزینی پوشه‌های برنامه (**نه** `sandbox\`)
4. از ریشهٔ نصب:

   ```powershell
   .\scripts\release\ConfigSync.ps1 -InstallDirectory C:\inetpub\Raavi
   ```

5. راه‌اندازی مجدد؛ در مرورگر **Ctrl+F5**
6. چک‌لیست smoke زیر

---

## چک‌لیست smoke (۱۵ دقیقه)

| # | کار | انتظار |
|---|-----|--------|
| 1 | ورود به فضای تست | بدون خطا |
| 2 | `GET …/health/status` یا `/status` | نسخه **0.30.11.14** |
| 3 | تنظیمات فضا ← فیلدهای صفحه | playbook کتابخانه + پیوند فرم درخواست؛ ذخیره |
| 4 | درخواست صفحه از منوی فضا | پیش‌نویس + toast follow-up در صورت تنظیم |
| 5 | گردش‌کار ← محرک cron | ذخیره با وب‌هوک (UTC) |
| 6 | جستجوی هوشمند | پرس‌وجو روی مقدار فیلد سفارشی (پس از ایندکس) |
| 7 | صف دانش | فیلتر و بارگذاری لیست |
| 8 | پروفایل ← تأیید عملیات عامل | پیش‌نمایش publish/restrictions (در صورت تست MCP) |

---

## عیب‌یابی

- **Migrator خطا:** لاگ را بخوانید؛ پشتیبان را برگردانید؛ با پشتیبانی تماس بگیرید.
- **نسخه در /status قدیمی است:** `release.json` در ریشهٔ نصب و کش مرورگر (Ctrl+F5).
- **Workers بعد از ارتقا:** سرویس Windows Workers را restart کنید تا job cron گردش‌کار فعال بماند.