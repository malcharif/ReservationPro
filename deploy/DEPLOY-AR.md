# تنصيب ReservationPro على سيرفر البنك (بدون إنترنت)

الحزمة **مكتفية ذاتياً**: بيئة .NET 10 (10.0.16) وكل المكتبات موجودة داخل مجلد `app`. السيرفر لا يحتاج إنترنت ولا NuGet ولا تنصيب .NET.

## محتوى الحزمة

| المسار | المحتوى |
|---|---|
| `app/` | النظام جاهز للنسخ إلى IIS (win-x64) |
| `app/appsettings.TEMPLATE.json` | قالب الإعدادات فقط، **لا يحل محل** `appsettings.json` الموجود على السيرفر |
| `sql/2026-12-AppDb-migration.sql` | تحديث قاعدة `CustomerCheckerApp` |
| `sql/2026-12-DataDb-migration.sql` | تحديث `CustomerCheckerData1` و `CustomerCheckerData2` |
| `Deploy-ReservationPro.ps1` | سكربت التنصيب مع نسخة احتياطية تلقائية |
| `SHA256SUMS.txt` | بصمات الملفات للتأكد أن النسخ سليم |

## المتطلبات على السيرفر

- قاعدة البيانات SQL Server 2014 أو أحدث (النظام مضبوط افتراضياً على مستوى توافق 2014).
- IIS مع **ASP.NET Core Module V2**. هو موجود لأن النسخة الحالية تعمل به.
- مجمع التطبيقات (Application Pool) على `No Managed Code`، كما هو الآن.
- إذا ظهر بعد التنصيب خطأ **500.30** أو **500.31** أو **500.19**، فهذا يعني أن نسخة الوحدة على السيرفر قديمة جداً. الحل: نزّل **ASP.NET Core 10.0 Hosting Bundle** (`dotnet-hosting-10.0.x-win.exe`) من موقع مايكروسوفت على أي جهاز فيه إنترنت، وانقله إلى السيرفر، ونصّبه، ثم نفّذ `iisreset`. هذا المثبت يعمل بدون إنترنت.

## الخطوات

1. **نسخة احتياطية** من القواعد الثلاث: `CustomerCheckerApp` و `CustomerCheckerData1` و `CustomerCheckerData2`.
2. **قاعدة البيانات** من SQL Server Management Studio:
   - شغّل `sql/2026-12-AppDb-migration.sql` على `CustomerCheckerApp`.
   - شغّل `sql/2026-12-DataDb-migration.sql` على `CustomerCheckerData1`، ثم على `CustomerCheckerData2`.
   - السكربتات آمنة إذا شُغّلت أكثر من مرة.
3. **انسخ الحزمة** إلى السيرفر، مثلاً إلى `D:\deploy\`. تأكد من البصمات (اختياري) بالأمر:
   `Get-FileHash .\app\ReservationPro.dll -Algorithm SHA256` وقارنها مع `SHA256SUMS.txt`.
4. **التنصيب**: افتح PowerShell **كمسؤول (Run as Administrator)** داخل مجلد الحزمة ونفّذ:
   ```powershell
   Get-ChildItem -Recurse | Unblock-File   # الملفات نازلة من الإنترنت: بدون هالسطر Windows بيسأل "Do you want to run" وبيبين السكربت كأنو عالق
   powershell -ExecutionPolicy Bypass -File .\Deploy-ReservationPro.ps1 -SuperAdminPassword 'كلمة-سر-قوية-لحساب-دارسوفت'
   ```
   السكربت:
   - يوقف مجمع تطبيقات هذا الموقع فقط،
   - يجد مجلد الموقع تلقائياً من IIS (المجلد الذي فيه `ReservationPro.dll`، على سيرفر البنك `C:\inetpub\wwwroot\SKBCustomerChecker`)،
   - يعيد تسمية المجلد الحالي إلى `SKBCustomerChecker_backup_<التاريخ>` (لا يحذف شيئاً)،
   - ينسخ النسخة الجديدة بنفس الصلاحيات،
   - ينسخ من النسخة القديمة `appsettings.json` و `appsettings.Production.json`، **وينقل** (لا ينسخ) مجلد `SKB_IO` فلا يحتاج مساحة إضافية،
   - يشغّل الموقع.
   ليحدد المسار بنفسه أضف مثلاً `-SitePath 'C:\inetpub\wwwroot\SKBCustomerChecker'`. السكربت يطبع المسار الذي اختاره قبل أي تغيير.
5. **ادخل بحساب `darsoft`** بكلمة السر التي وضعتها، ثم **احذف** سطر `SuperAdmin__Password` من `web.config` في مجلد الموقع. الحساب يبقى، وكلمة السر محفوظة بقاعدة البيانات.
6. ادخل إلى **إدارة ملفات القرارات** (`/DecisionImport`) واضغط **إعادة مطابقة كل العملاء** مرة واحدة.
7. افتح **سجل العمليات** (`/DecisionImport/Logs`) وتأكد أن السحب التلقائي "شغّال" بعد 10 دقائق.

## ملاحظات

- **الاتصال بقاعدة البيانات**: مكتبة SQL الجديدة تشفّر الاتصال افتراضياً. إذا لم يكن في نص الاتصال الموجود `Encrypt`، فالنظام يستخدم `Encrypt=False` تلقائياً كما كان سابقاً، فلا حاجة لتعديل `appsettings.json`.
- **رفع ملفات قرارات كبيرة**: `web.config` الجديد يسمح بحتى 1 GB.
- **السجلات**: لتفعيل سجل الأخطاء عند مشكلة في التشغيل، ضع `stdoutLogEnabled="true"` في `web.config` وأنشئ مجلد `logs` داخل الموقع.

## التراجع

```powershell
Stop-WebAppPool '<اسم المجمع>'
Move-Item 'C:\inetpub\wwwroot\SKBCustomerChecker\SKB_IO' 'C:\inetpub\wwwroot\SKBCustomerChecker_backup_<التاريخ>\SKB_IO'
Rename-Item 'C:\inetpub\wwwroot\SKBCustomerChecker' 'SKBCustomerChecker_new'
Rename-Item 'C:\inetpub\wwwroot\SKBCustomerChecker_backup_<التاريخ>' 'SKBCustomerChecker'
Start-WebAppPool '<اسم المجمع>'
```
يطبع السكربت هذا الأمر جاهزاً باسم المجمع والتاريخ الصحيحين في نهاية التنصيب. إذا لزم التراجع عن تحديث قاعدة البيانات أيضاً، استرجع النسخة الاحتياطية من الخطوة 1.
