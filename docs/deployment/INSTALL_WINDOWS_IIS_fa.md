# راهنمای نصب راوی روی سرور ویندوز (IIS + یک سرویس برای workers)

> برای نسخه‌های 0.13.x نوشته شده (۱۴۰۵/۰۸/۱۷). هنوز هیچ نصب واقعی انجام نشده است؛ این راهنما را فهرست بررسی بدانید و هر چه در اجرای اول غلط بود گزارش کنید. نسخهٔ انگلیسی: `INSTALL_WINDOWS_IIS.md`.

## ۰. شکل کلی نصب

```
مرورگر ──https──► سایت IIS به نام RaaviWeb  (مسیر D:\Raavi\web، bindingها: admin.<دامنه> و *.<دامنه>)
                   ├─ فایل‌های استاتیک رابط کاربری (و بازگشت به index.html)
                   └─ مسیرهای api/ hubs/ health/ ──پروکسی (ARR با حفظ Host)──►  سایت IIS به نام RaaviApi
                                                                                 (مسیر D:\Raavi\api، آدرس http://127.0.0.1:5180، in-process)
سرویس ویندوز RaaviWorkers (با NSSM) – outbox، اعلان‌ها، کارهای زمان‌بندی‌شده (بدون وب و بدون پورت)
SQL Server ◄── API و workers (لاگین raavi_app)      migrator (لاگین raavi_migrator، دستی اجرا می‌شود)
D:\Raavi\sandbox\ – تنظیمات، کلیدهای رمزنگاری، رازها (مال شماست؛ در ارتقا حفظ می‌شود)
```

چرا دو سایت IIS؟ رابط کاربری و API باید با **یک نام میزبان** در دسترس باشند (کوکی‌ها فقط برای همان میزبان معتبرند و فضای کاری از روی نام میزبان تعیین می‌شود). پس سایت عمومی، مسیرهای API را به سایت داخلی API می‌فرستد.

## ۱. پیش‌نیازهای سرور

- IIS با این موارد: **URL Rewrite**، **Application Request Routing (ARR)**، قابلیت **WebSocket Protocol** و **.NET 10 Hosting Bundle** (ماژول ASP.NET Core را هم نصب می‌کند). با `dotnet --list-runtimes` باید `Microsoft.AspNetCore.App 10.x` ببینید. بعد از نصب Hosting Bundle دستور `iisreset` را بزنید.
- SQL Server نسخهٔ 2016 یا بالاتر (2022 پیشنهاد می‌شود). مقدار `Raavi:Database:CompatibilityLevel` را برابر سطح سازگاری واقعی دیتابیس بگذارید (۱۳۰ برای 2016، ۱۴۰، ۱۵۰، ۱۶۰ برای 2022).
- **NSSM** (از `nssm.cc`) فقط برای سرویس workers.
- Node.js نسخهٔ 22.18 یا بالاتر، فقط اگر بعداً ویرایش هم‌زمان را روشن کنید.
- DNS برای `admin.<دامنه>` و `*.<دامنه>`، و گواهی TLS wildcard که در IIS import شده باشد.

## ۲. باز کردن بسته و نصب اول

```powershell
Expand-Archive raavi-0.24.0.zip C:\Deploy\raavi-0.24.0
# پوشه‌های برنامه را خودتان کپی کنید (api، workers، migrator، web، collaboration، schema، sandbox-defaults، docs، scripts، release.json) به D:\Raavi — هرگز sandbox\ موجود را عوض نکنید.
powershell -ExecutionPolicy Bypass -File C:\Deploy\raavi-0.24.0\scripts\release\ConfigSync.ps1 `
  -InstallDirectory D:\Raavi -SkipMigrator
```

این دستور در صورت نبودن، `D:\Raavi\sandbox\{config,data,secrets}` را می‌سازد و `config` را از پیش‌فرض‌های نسخه پر می‌کند. برنامه‌ها `D:\Raavi\sandbox\config` را با نگاه به بالاتر از پوشهٔ خودشان پیدا می‌کنند؛ فقط اگر آن را جای دیگری گذاشتید، متغیر `RAAVI_SANDBOX_PATH` را بگذارید. **از `sandbox\` همراه دیتابیس backup بگیرید.** بدون `data\keys` مقادیر رمزشده (TOTP، کلیدهای AI، رازهای وب‌هوک) خوانا نیستند.

## ۳. تنظیمات (`D:\Raavi\sandbox\config\appsettings.json`)

| کلید | مقدار |
|---|---|
| `Raavi:Hosting:SystemHost` | `admin.example.com` |
| `Raavi:Hosting:TenantBaseDomains` | `["example.com"]` (فضاهای کاری می‌شوند `<slug>.example.com`) |
| `Raavi:Hosting:PublicScheme` | `https` |
| `Raavi:Hosting:KnownProxies` | `["127.0.0.1"]` (پروکسی از loopback وصل می‌شود؛ loopback به‌طور پیش‌فرض هم مورد اعتماد است) |
| `Raavi:Database:CompatibilityLevel` | مثلاً `160` |
| در `notifications.json` ← `Raavi:Email` | `Mode: Smtp` و تنظیمات SMTP؛ وگرنه ایمیل اعلان فرستاده نمی‌شود |

رازها **در فایل نوشته نمی‌شوند.** آن‌ها متغیر محیطی App Pool مربوط به API و سرویس workers هستند (بخش‌های ۵ و ۶): `RAAVI_ConnectionStrings__System`، `RAAVI_Raavi__Database__CompatibilityLevel` و `ASPNETCORE_ENVIRONMENT=Production`. فقط migrator از `RAAVI_ConnectionStrings__Migrator` استفاده می‌کند.

فهرست‌های مجاز اختیاری (خالی یعنی آن قابلیت خاموش است): `Raavi:Ai:AllowedHosts`، `Raavi:Integrations:AllowedWebhookHosts`، `Raavi:Integrations:AllowedConnectorHosts` و `Raavi:Migration:AllowedSourceHosts`.

### ردیاب‌های کار و پیوند صفحه به جیره

- `Raavi:Integrations:AllowedConnectorHosts` را با نام میزبان جیره / GitHub Enterprise / GitLab پر کنید (مثلاً `jira.example.com` یا `*.example.com`). خالی = هیچ اتصالی ساخته یا فراخوانی نمی‌شود (محافظ SSRF).
- اگر ردیاب فقط با **http** (بدون TLS) در دسترس است: در `sandbox/config/integrations.json` مقدار `Raavi:Integrations:AllowHttpConnectorTokens` را `true` کنید (پیش‌فرض `false`). توکن روی آن مسیر بدون رمز می‌رود — فقط در شبکهٔ قابل‌اعتماد.
- Templar تقویم: `sandbox/config/calendar.json` → `Raavi:Calendar:Templar` (`Enabled` + `BaseUrl`); تا قرارداد API زنده، رخداد برنمی‌گردد.
- برای **خواندن** ارجاع در ویرایشگر، توکن اختیاری است (عمومی) یا با دسترسی Browse کافی است.
- برای **ایجاد/پیوند مسئلهٔ جیره از صفحهٔ ویکی** اتصال باید نوع Jira باشد و توکن حداقل مجوزهای **Browse Projects**، **Create Issues** و **Link Issues** را بدهد. GitHub/GitLab همچنان فقط‌خواندنی‌اند.
- پس از ارتقا، migrator جدول‌های `integrations.PageIssueLinks` / `PageIssueLinkContexts` و outbox یکپارچه‌سازی را می‌سازد؛ قبل از ارتقا پشتیبان بگیرید، سرویس‌ها را متوقف کنید، سپس `ConfigSync.ps1` را اجرا کنید.

## ۳ب. یک آدرس برای همه چیز (بدون DNS و TLS wildcard) — آدرس‌دهی مسیری و فضای پیش‌فرض

با `Addressing = Path` همهٔ فضاهای کاری زیر **یک نام میزبان** (`SystemHost`) قرار می‌گیرند؛ پس یک رکورد DNS و یک گواهی کافی است:

| چه چیزی | آدرس |
|---|---|
| فضای پیش‌فرض (اگر تنظیم شده باشد) | `https://raavi.example.com/` |
| هر فضای کاری | `https://raavi.example.com/t/<زیردامنه‌ی-فضا>/` (مثلاً `/t/dev/`) |
| بخش مدیریت سیستم | `https://raavi.example.com/system/login` |

```json
"Hosting": {
  "SystemHost": "raavi.example.com",
  "Addressing": "Path",
  "PathPrefix": "t",
  "DefaultTenantCode": "DEVELOPMENT",
  "PublicScheme": "https",
  "KnownProxies": [ "127.0.0.1" ]
}
```

- `Addressing`: `Subdomain` (پیش‌فرض: `slug.<دامنهٔ پایه>` و نیازمند DNS و TLS wildcard)، `Path` (همین بالا؛ دیگر به `TenantBaseDomains` نیاز نیست) یا `Both` (هر دو پذیرفته می‌شوند؛ لینک‌ها زیردامنه‌ای ساخته می‌شوند). دامنهٔ سفارشی تأییدشده در هر حالت کار می‌کند.
- `DefaultTenantCode`: **کد** فضایی که به هر درخواست روی همین میزبان که فضایی را نام نبرد (یعنی ریشهٔ `/`) پاسخ می‌دهد. خالی یعنی ریشه همان بخش مدیریت سیستم است (مثل قبل). وقتی پر باشد، بخش مدیریت فقط از `/system/...` در دسترس است (API آن `/system/api/...` است)؛ اگر کد وجود نداشته باشد، ریشه «فضای کاری یافت نشد» می‌دهد ولی `/system/login` همچنان کار می‌کند.
- `PathPrefix` (پیش‌فرض `t`) قابل تغییر است؛ واژه‌های `system`، `api`، `hubs`، `health`، `internal` و `assets` پذیرفته نمی‌شوند.
- لینک‌هایی که سیستم می‌سازد (دعوت‌نامه، ایمیل، «باز کردن فضا») در حالت `Path` به شکل `https://raavi.example.com/t/<slug>/` است.
- **IIS:** فایل `web.config` همراه بسته در `web\` از قبل مسیرهای `t/<slug>/api|hubs|health` و `system/api` را با مسیر اصلی به API می‌فرستد؛ قاعدهٔ اضافه یا binding اضافه لازم نیست. بعد از تغییر تنظیمات، pool مربوط به API را ری‌استارت کنید.

بهایی که می‌پردازید (مرورگر دیگر فضاها را از هم جدا نمی‌کند): همهٔ فضاها یک origin مشترک دارند، پس **یک کوکی نشست**: مرورگر در هر لحظه فقط به یک فضا (یا به بخش مدیریت) وارد است و ورود به فضای دیگر نشست قبلی را جایگزین می‌کند. همچنین حفرهٔ XSS در یک فضا می‌تواند صفحات فضای دیگر را برای همان کاربرِ واردشده بخواند. فقط وقتی `Path` را بگذارید که همهٔ فضاها متعلق به سازمان‌هایی باشند که به یک اندازه به آن‌ها اعتماد دارید (ADR-045).

## ۴. دیتابیس و migrator

۱. یک دیتابیس **خالی** بسازید (migrator جدول می‌سازد، خود دیتابیس را نمی‌سازد).

۲. migrator را **از داخل پوشهٔ خودش** اجرا کنید (تنظیمات را از پوشهٔ جاری پیدا می‌کند) با لاگینی که اجازهٔ ساخت جدول دارد:

```powershell
cd D:\Raavi\migrator
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:RAAVI_Raavi__Database__CompatibilityLevel = '160'
$env:RAAVI_ConnectionStrings__Migrator = 'Server=SQLHOST;Database=Raavi;User Id=raavi_migrator;Password=...;TrustServerCertificate=true'
dotnet .\Raavi.Migrator.dll       # در پایان می‌نویسد: Raavi database is up to date.
```

(برای Windows Authentication به‌جای کاربر و رمز بنویسید `Integrated Security=true`.) اجرای دوباره بی‌خطر است.

۳. اسکریپت‌های `D:\Raavi\scripts\sql\01-database-roles.sql` و `02-logins.sql` را اجرا کنید (توضیح در `DEPLOYMENT_GUIDE.md` بخش ۴). آن‌ها لاگین محدود `raavi_app` را می‌سازند. API و workers از **همین** لاگین استفاده می‌کنند، نه لاگین migrator.

۴. حالت FULL recovery را بگذارید و backup را زمان‌بندی کنید (`BACKUP_AND_RESTORE.md` و پوشهٔ `D:\Raavi\scripts\backup`).

## ۵. API به‌صورت سایت IIS

۱. **Application Pool** با نام `RaaviApi`: گزینهٔ .NET CLR version را روی **No Managed Code** بگذارید؛ Start Mode را `AlwaysRunning` و Idle Time-out را `0` کنید.

۲. **Site** با نام `RaaviApi`: مسیر فیزیکی `D:\Raavi\api`، همان pool، و binding از نوع **http با IP برابر 127.0.0.1 و پورت 5180** (فقط داخلی). فایل `web.config` همراه بسته برنامه را in-process اجرا می‌کند و `--urls` لازم نیست.

۳. **متغیرهای محیطی را روی خود pool بگذارید**، نه در `web.config` (چون در هر ارتقا جایگزین می‌شود):

```powershell
$a = "$env:windir\System32\inetsrv\appcmd.exe"
$cs = 'Server=SQLHOST;Database=Raavi;User Id=raavi_app;Password=...;TrustServerCertificate=true'
& $a set config -section:system.applicationHost/applicationPools /+"[name='RaaviApi'].environmentVariables.[name='ASPNETCORE_ENVIRONMENT',value='Production']" /commit:apphost
& $a set config -section:system.applicationHost/applicationPools /+"[name='RaaviApi'].environmentVariables.[name='RAAVI_Raavi__Database__CompatibilityLevel',value='160']" /commit:apphost
& $a set config -section:system.applicationHost/applicationPools /+"[name='RaaviApi'].environmentVariables.[name='RAAVI_ConnectionStrings__System',value='$cs']" /commit:apphost
```

۴. **دسترسی‌ها** برای `IIS AppPool\RaaviApi`: خواندن روی `D:\Raavi\api`، `D:\Raavi\sandbox\config` و `D:\Raavi\sandbox\secrets`؛ و **Modify** روی `D:\Raavi\sandbox\data` (کلیدهای رمزنگاری آنجا نوشته می‌شود). اگر با Windows Authentication به SQL وصل می‌شوید، pool را با یک حساب دامنه یا سرویس اجرا کنید و به آن حساب در SQL دسترسی بدهید.

۵. روی خود سرور امتحان کنید: `Invoke-WebRequest http://127.0.0.1:5180/health/ready -UseBasicParsing` باید `Healthy` بدهد. برای خطاهای شروع، Event Log ویندوز را ببینید یا موقتاً در `D:\Raavi\api\web.config` مقدار `stdoutLogEnabled="true"` بگذارید (لاگ در `D:\Raavi\api\logs` نوشته می‌شود).

## ۶. workers به‌صورت سرویس ویندوز (NSSM)

```powershell
$n = 'C:\Tools\nssm.exe'; $cs = '<همان رشتهٔ اتصال raavi_app>'
& $n install RaaviWorkers "C:\Program Files\dotnet\dotnet.exe" "D:\Raavi\workers\Raavi.Workers.dll"
& $n set RaaviWorkers AppDirectory D:\Raavi\workers
& $n set RaaviWorkers AppEnvironmentExtra "ASPNETCORE_ENVIRONMENT=Production" "RAAVI_Raavi__Database__CompatibilityLevel=160" "RAAVI_ConnectionStrings__System=$cs"
New-Item -ItemType Directory -Force D:\Raavi\logs | Out-Null
& $n set RaaviWorkers AppStdout D:\Raavi\logs\workers.log
& $n set RaaviWorkers AppStderr D:\Raavi\logs\workers.err.log
& $n set RaaviWorkers AppRotateFiles 1
& $n set RaaviWorkers Start SERVICE_AUTO_START
Start-Service RaaviWorkers
```

مقدار `AppDirectory` باید پوشهٔ workers باشد (برنامه از همین‌جا `sandbox\config` را پیدا می‌کند). حساب سرویس روی `sandbox` همان دسترسی‌های pool را لازم دارد. workers **اجباری** است: بدون آن نه اعلان و ایمیل داریم، نه رویدادهای outbox، نه کارهای زمان‌بندی‌شده. بعد از شروع، فایل `workers.log` را از نظر خطا ببینید.

## ۷. سایت عمومی (رابط کاربری + پروکسی)

۱. تنظیمات یک‌بارهٔ سرور (روشن‌کردن پروکسی ARR و اجازهٔ هدرهای forwarded):

```powershell
$a = "$env:windir\System32\inetsrv\appcmd.exe"
& $a set config -section:system.webServer/proxy /enabled:"True" /commit:apphost
& $a set config -section:system.webServer/rewrite/allowedServerVariables /+"[name='HTTP_X_FORWARDED_HOST']" /commit:apphost
& $a set config -section:system.webServer/rewrite/allowedServerVariables /+"[name='HTTP_X_FORWARDED_PROTO']" /commit:apphost
```

**گزینهٔ `preserveHostHeader` را روی سرور روشن نکنید.** این گزینه در سطح کل سرور اثر می‌گذارد: سایت‌های دیگری که روی همین سرور با reverse proxy به یک backend با نام داخلی وصل می‌شوند، نام عمومی را به backend می‌فرستند و 404 می‌گیرند (در اولین نصب همین اتفاق افتاد). راوی به آن نیاز ندارد: قاعدهٔ `web.config` میزبان و پروتکل اصلی را با `X-Forwarded-Host` و `X-Forwarded-Proto` می‌فرستد و API آن‌ها را از پروکسی روی loopback قبول می‌کند (`KnownProxies`).

۲. **Site** با نام `RaaviWeb`: مسیر فیزیکی `D:\Raavi\web`، bindingهای https برای `admin.example.com` و `*.example.com` با گواهی wildcard. pool با No Managed Code کافی است.

۳. فایل `D:\Raavi\web\web.config` (همراه بسته و با منبع `deployment/iis/web.config`) بقیهٔ کار را می‌کند: مسیرهای `api/`، `hubs/` و `health/` را به `http://127.0.0.1:5180` می‌فرستد؛ درخواست‌های **GET/HEAD** روی `/docs/{فضا}/{صفحه}` و `/p/{فضا}/{صفحه}` را برای HTML عمومی (سئو) هم به API می‌فرستد؛ برای هر آدرس دیگری که فایل نیست `index.html` می‌دهد؛ Content-Security-Policy را می‌گذارد و فقط فایل‌های هش‌دارِ پوشهٔ `assets/` را cache می‌کند. مسیر `/internal/*` **عمداً** پروکسی نمی‌شود. اگر API روی آدرس دیگری گوش می‌دهد، URLهای پروکسی داخل همین فایل را عوض کنید (و بعد از هر ارتقا دوباره اعمالش کنید).

۴. هیچ‌وقت `sandbox\` را داخل پوشهٔ وب نگذارید؛ برنامه اگر داخل ریشهٔ وب باشد شروع نمی‌شود.

## ۸. اولین راه‌اندازی (مدیر پیش‌فرض)

۱. در `D:\Raavi\sandbox\config\authentication.json` حساب bootstrap را پر کنید (به‌طور پیش‌فرض چیزی همراه بسته نیست؛ مقدار خالی یعنی «حساب bootstrap نداریم»):

```json
"Bootstrap": { "SystemAdministrator": { "Email": "admin@vesta.local", "InitialPassword": "<گذرواژهٔ موقت>", "DisplayName": "Administrator" } }
```

«نام کاربری» یک نشانی شبیه ایمیل است (لازم نیست واقعاً وجود داشته باشد). گذرواژهٔ موقت را سخت‌حدس انتخاب کنید؛ تا وقتی وارد نشده‌اید سایت از اینترنت در دسترس است. بعد pool را ری‌استارت کنید (`Restart-WebAppPool RaaviApi`). API هنگام شروع حساب را می‌سازد، **فقط اگر هنوز هیچ مدیر سیستمی وجود نداشته باشد** (در لاگ می‌نویسد «waiting for its first sign-in»).

۲. آدرس `https://admin.example.com/system/login` را باز کنید، ایمیل و گذرواژهٔ موقت را بنویسید (فیلد کد را خالی بگذارید) و وارد شوید. خودکار به صفحهٔ راه‌اندازی می‌روید: **گذرواژهٔ تازه** (دست‌کم ۱۲ نویسه) انتخاب کنید، QR را با برنامهٔ احراز هویت اسکن کنید و کد ۶ رقمی را بنویسید. وارد می‌شوید و گذرواژهٔ موقت دیگر کار نمی‌کند. (مدیر سیستم بعد از آن به کد برنامهٔ احراز هویت هم نیاز دارد، مگر اینکه تأیید دومرحله‌ای را با `Raavi:Authentication:SystemMfaRequired` = `false` در `authentication.json` خاموش کنید؛ آن‌وقت QR و کد اصلاً نیست و گذرواژه به‌تنهایی کافی است. اگر آدرس سیستم از اینترنت در دسترس است، روی `true` نگه دارید.)

۳. **مقادیر `Bootstrap` را از `authentication.json` پاک کنید** (دوباره خالی) و pool را ری‌استارت کنید. بعد از سامانه اولین فضای کاری را بسازید و مدیرش را دعوت کنید.

۴. اگر گذرواژهٔ موقت را قبل از اولین ورود گم کردید، آن را در تنظیمات عوض کنید و pool را ری‌استارت کنید: تا وقتی حساب اولین ورودش را کامل نکرده، گذرواژهٔ تنظیم‌شده دوباره اعمال می‌شود. کلید اپراتور و دعوت‌نامه (`Raavi:Security:SystemApiKeys` و `docs/api/IDENTITY_API.md`) هنوز به‌عنوان راه جایگزین هستند.

## ۹. چه چیزهایی لازم نیست یا در این نسخه نیست

S3/MinIO، OpenSearch و Redis برای قابلیت‌های پیاده‌شده لازم نیستند (رشتهٔ اتصال Redis خالی می‌ماند). ویرایش هم‌زمان به سرور collaboration نیاز دارد (Node نسخهٔ 22.18 یا بالاتر، اجرای `npm ci --omit=dev` در `D:\Raavi\collaboration`، فایل `sandbox\secrets\collaboration.env`، مقدار `Raavi:Collaboration:Enabled`، کلید امضای `.pem`، کلید سرویس حداقل ۳۲ نویسه در هر دو طرف و یک سرویس NSSM دیگر). برای اولین راه‌اندازی آن را خاموش بگذارید.

**عامل‌های MCP (اختیاری، از نسخهٔ 0.30.11.12):** دروازهٔ Node در `mcp\` + سرویس NSSM روی `127.0.0.1:7823` و قانون IIS برای `/mcp`. نصب اولیه و ارتقا: [MCP_INSTALL_UPGRADE_fa.md](MCP_INSTALL_UPGRADE_fa.md).

## ۱۰. ارتقا

```powershell
Expand-Archive raavi-<نسخهٔ-جدید>.zip C:\Deploy\raavi-<نسخهٔ-جدید>
# خودتان pool/سرویس را متوقف کنید، از DB و sandbox\ پشتیبان بگیرید، پوشه‌های برنامه را کپی کنید (sandbox\ را نگه دارید)، سپس:
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File C:\Deploy\raavi-<نسخهٔ-جدید>\scripts\release\ConfigSync.ps1 `
  -InstallDirectory D:\Raavi
# خودتان pool/سرویس را روشن کنید.
```

`ConfigSync.ps1` فقط `sandbox sync` (تنظیمات تازهٔ نسخه را بدون تغییر مقادیر شما اضافه می‌کند) و migrator دیتابیس را اجرا می‌کند. کپی فایل و توقف/روشن‌کردن سرویس‌ها با شماست. اگر migrator را دستی می‌زنید `-SkipMigrator` بگذارید. اگر مایگریشن وسط کار شکست خورد، دیتابیس را از backup برگردانید. پیش از هر ارتقا از دیتابیس و `sandbox\` پشتیبان بگیرید.

## ۱۱. مهاجرت از Confluence

### ۱۱.۱. اجرای اولیه

۱. در پنل مدیریت فضا، گزینهٔ **«مهاجرت از Confluence»** را انتخاب کنید و آدرس پایه و کلید API سرور Confluence را وارد کنید (کلید در `Raavi:Migration:AllowedSourceHosts` باید مجاز باشد).

۲. **اجرای آزمایشی (Dry Run)** را اول بزنید: خلاصهٔ تعداد صفحات، پیوست‌ها و فضاهایی که پردازش می‌شوند را نمایش می‌دهد، بدون اینکه چیزی ذخیره شود.

۳. **اجرای واقعی** را تأیید کنید. در حین اجرا می‌توانید وضعیت را در همان صفحه پی‌گیری کنید؛ در صورت قطع شدن، کار از آخرین checkpoint از سر گرفته می‌شود.

### ۱۱.۲. اضافه شدن محتوای جدید در Confluence پس از مهاجرت

مهاجرت **تکرارپذیر** است. اگر پس از اجرای اول محتوای تازه‌ای در Confluence اضافه یا ویرایش شد، کافی است مهاجرت را **دوباره اجرا** کنید:

- صفحاتی که قبلاً مهاجرت شده‌اند و تغییر نکرده‌اند **حذف نمی‌شوند** و **تکرار نمی‌شوند** — جدول `MigrationSourceMappings` با کلید یکتای `(TenantId, MigrationSourceId, SourceObjectType, SourceObjectId, SourceVersionIdentifier)` این را تضمین می‌کند.
- صفحاتی که در Confluence **ویرایش** شده‌اند (نسخهٔ تازه‌تر) به‌عنوان نسخهٔ جدید در راوی اضافه می‌شوند.
- صفحاتی که در Confluence **تازه ساخته** شده‌اند وارد می‌شوند؛ صفحاتی که در راوی دستی ساخته شده‌اند دست‌نخورده می‌مانند.
- صفحاتی که در Confluence **حذف** شده‌اند به‌طور خودکار از راوی حذف **نمی‌شوند** (حذف باید دستی انجام شود).

**نتیجه:** برای همگام‌سازی دوره‌ای کافی است مهاجرت را روی همان منبع دوباره اجرا کنید. نیازی به پاک کردن یا ریست کردن چیزی نیست.

## ۱۲. مشکلات رایج

| نشانه | کجا را ببینید |
|---|---|
| خطای 500.30 یا 502.5 از سایت API | Hosting Bundle نصب نیست، رشتهٔ اتصال غلط است، یا `sandbox\config` پیدا نشده؛ موقتاً `stdoutLogEnabled="true"` را در `D:\Raavi\api\web.config` بگذارید |
| `/health/ready` وضعیت Unhealthy می‌دهد | دیتابیس در دسترس نیست یا لاگین `raavi_app` دسترسی ندارد (بخش ۴ مرحلهٔ ۳) |
| ورود روی `admin.` کار می‌کند ولی میزبان فضای کاری «پیدا نشد» می‌دهد | `TenantBaseDomains` یا `SystemHost` با هم نمی‌خوانند، یا قاعدهٔ پروکسی `X-Forwarded-Host` را نمی‌فرستد (متغیر در `allowedServerVariables` مجاز نشده) |
| صفحهٔ رابط کاربری باز می‌شود ولی همهٔ فراخوانی‌های API شکست می‌خورند | URL Rewrite یا ARR نصب نیست، یا پروکسی روشن نشده؛ `https://admin.example.com/health/live` را امتحان کنید |
| کوکی نمی‌ماند یا ورود بی‌پایان است | `PublicScheme` برابر `https` نیست، یا سایت با نام میزبانی غیر از تنظیمات باز شده |
| ایمیل اعلان نمی‌آید و رویدادها اجرا نمی‌شوند | سرویس `RaaviWorkers` اجرا نمی‌شود (`workers.err.log`) یا `Mode` ایمیل `Disabled` است |

## ۱۳. یکپارچه‌سازی با ATRA RAG

[ATRA](https://atra.viannacloud.ir) یک سامانهٔ RAG چندمستأجری مستقل است که می‌تواند از محتوای راوی برای پاسخ به پرسش‌ها استفاده کند.

### ۱۳.۱. روش‌های دسترسی ATRA به محتوای راوی

#### گزینهٔ الف — استفاده از جست‌وجوی هوشمند راوی (پیشنهادی)

اگر **قابلیت AI و جست‌وجوی هوشمند** را در راوی راه‌اندازی کرده باشید (تنظیم `embeddingModel` و اجرای ایندکس‌ساز)، ATRA می‌تواند مستقیماً از API جست‌وجوی راوی استفاده کند:

```
GET https://<slug>.example.com/api/ai/search?q=<پرسش>&space=<کلید-فضا>&take=10
Authorization: Bearer <توکن>
```

```
POST https://<slug>.example.com/api/ai/ask
Authorization: Bearer <توکن>
Content-Type: application/json

{ "question": "<پرسش>", "space": "<کلید-فضا>" }
```

این روش:
- دسترسی به **همهٔ فضاها** را با یک endpoint واحد فراهم می‌کند (پارامتر `space` اختیاری است)
- **مجوزهای مشاهده** را در سطح راوی اعمال می‌کند — service account فقط فضاهایی را می‌بیند که به آن دسترسی دارد
- ایندکس‌سازی و chunking را راوی انجام می‌دهد و ATRA نتایج آماده می‌گیرد

#### گزینهٔ ب — خواندن مستقیم صفحات از API راوی

اگر می‌خواهید ATRA ایندکس خودش را بسازد، باید صفحات را از API راوی بخواند:

```
# دریافت فهرست همهٔ فضاها
GET https://<slug>.example.com/api/spaces
Authorization: Bearer <توکن>

# دریافت درخت صفحات یک فضا
GET https://<slug>.example.com/api/spaces/<key>/tree
Authorization: Bearer <توکن>

# دریافت محتوای یک صفحه
GET https://<slug>.example.com/api/content/<id>
Authorization: Bearer <توکن>
```

### ۱۳.۲. ساخت service account برای ATRA

۱. در **پنل مدیریت فضای کاری**، یک کاربر جدید با ایمیل مثلاً `atra-bot@example.com` بسازید و دعوت کنید.

۲. در هر فضایی که ATRA باید بخواند، این کاربر را با نقش **Member** (یا View) اضافه کنید. برای دسترسی به همهٔ فضاها: نقش **Workspace Admin** را به او بدهید (تنظیمات فضای کاری → اعضا).

۳. این کاربر باید از API راوی **توکن JWT** دریافت کند. فعلاً توکن session مبتنی بر کوکی است؛ برای دسترسی برنامه‌ای از **API Key سیستمی** (`Raavi:Security:SystemApiKeys` در `sandbox/config/security.json`) استفاده کنید — مستند در `docs/api/IDENTITY_API.md`.

### ۱۳.۳. تنظیمات مجاز بودن آدرس ATRA در راوی

راوی برای جلوگیری از SSRF، لیست مجاز دارد. ATRA نیازی به اضافه شدن به این لیست‌ها **ندارد** چون فقط مصرف‌کنندهٔ API است، نه webhook یا connector. فراخوانی‌های ورودی از ATRA روی همان endpoint عمومی راوی (port 443) انجام می‌شوند.

### ۱۳.۴. بازسازی ایندکس پس از تغییر محتوا

اگر از گزینهٔ الف استفاده می‌کنید، ایندکس‌ساز راوی به‌صورت خودکار هر ۱۵ دقیقه اجرا می‌شود (workers). برای اجرای فوری:

```http
POST https://<slug>.example.com/api/ai/index/run
Authorization: Bearer <توکن-مدیر-فضا>
```

اگر از گزینهٔ ب استفاده می‌کنید، زمان‌بندی crawl را در تنظیمات ATRA تعیین کنید.
