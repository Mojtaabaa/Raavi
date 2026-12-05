# ارتقا به Raavi 0.30.7

**بسته:** `artifacts\raavi-0.30.7.zip`

## تغییرات

| موضوع | توضیح |
|--------|--------|
| **مهاجرت Confluence** | ویرایش تنظیمات job (وقتی در حال اجرا نیست)، حذف job، جدول صفحات خطادار با لینک Confluence / راوی |
| **نگاشت پیوند** | جدول per-tenant `TenantPathLinkRewrites` + UI مدیریت فضا؛ ادغام با `Raavi:Links:PathRewrites` سراسری |
| **رفع باگ** | ایجاد پست بلاگ (FK BlogMeta)، آمار popular صفحات (LINQ) |

## مایگریشن

EF: `TenantPathLinkRewrites` (schema `content`)؛ ایندکس `BlogMeta` با پیشوند `TenantId`؛ ایندکس کمکی `IX_BlogMeta_ContentId` در migration دوم.

```powershell
$env:RAAVI_ConnectionStrings__Migrator = 'Server=...;Database=Raavi;...'
powershell -ExecutionPolicy Bypass -File <بسته>\scripts\release\ConfigSync.ps1 -InstallDirectory <نصب>
```

## پس از ارتقا

1. **نگاشت vianna:** مدیریت فضا → **نگاشت پیوندها** → پیشوند `vianna` و base `https://svn.viannacloud.ir` (برای هر tenant جدا).
2. **مهاجرت:** در جزئیات job دکمه‌های ویرایش/حذف؛ بخش «صفحات با خطا» در گزارش.
3. Recycle App Pool API + Workers.

## ساخت مجدد

```powershell
cd C:\Projects\Ravi
powershell -ExecutionPolicy Bypass -File deployment\scripts\release\New-ReleasePackage.ps1 -Version 0.30.7 -OutputDirectory C:\Projects\Ravi\artifacts
```