; ============================================================
;  GasISO — اسکریپت نصب‌کننده (Inno Setup)
;
;  ساخت:  ISCC.exe installer\GasISO.iss
;  پیش‌نیاز: پوشه‌ی publish\ باید از پیش ساخته شده باشد:
;      dotnet publish src\GasISO.App\GasISO.App.csproj -c Release ^
;             -r win-x64 --self-contained true -o publish
; ============================================================

#define AppName        "GasISO"
#define AppNameFa      "GasISO — نقشه‌کشی ایزومتریک گاز"
#define AppVersion     "1.5.0"
#define AppPublisher   "GasISO"
#define AppExe         "GasISO.exe"
#define SourceDir      "..\publish"

[Setup]
AppId={{9C2F5A31-7B4E-4A66-9E2D-1F8B3C6D5A07}
AppName={#AppNameFa}
AppVersion={#AppVersion}
AppVerName={#AppNameFa} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}

DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
UninstallDisplayName={#AppNameFa}
UninstallDisplayIcon={app}\{#AppExe}

; خروجی نصب‌کننده
OutputDir=.\out
OutputBaseFilename=GasISO-{#AppVersion}-setup
SetupIconFile=..\src\GasISO.App\assets\gasiso.ico

; فشرده‌سازی قوی — بسته خودشمول است و حجمش بالاست
Compression=lzma2/max
SolidCompression=yes

; برنامه ۶۴بیتی است و فقط روی ویندوز ۶۴بیتی نصب می‌شود
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; نصب برای همه‌ی کاربران نیاز به دسترسی مدیر دارد
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog

WizardStyle=modern
DisableProgramGroupPage=yes
ShowLanguageDialog=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "ایجاد میان‌بر روی میزکار"; \
    GroupDescription: "میان‌برها:"
Name: "associate";   Description: "باز کردن فایل‌های .giso با GasISO"; \
    GroupDescription: "پیوند فایل:"

[Files]
; کل خروجی publish، شامل زمان اجرای دات‌نت، داده‌های مرجع و قلم‌ها
Source: "{#SourceDir}\*"; DestDir: "{app}"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppNameFa}";      Filename: "{app}\{#AppExe}"
Name: "{group}\حذف {#AppName}";    Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppNameFa}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; پیوند پسوند .giso — تا دوبار کلیک روی نقشه، برنامه را باز کند
Root: HKA; Subkey: "Software\Classes\.giso"; ValueType: string; \
    ValueName: ""; ValueData: "GasISO.Drawing"; \
    Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing"; ValueType: string; \
    ValueName: ""; ValueData: "نقشه‌ی ایزومتریک گاز"; \
    Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing\DefaultIcon"; ValueType: string; \
    ValueName: ""; ValueData: "{app}\{#AppExe},0"; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing\shell\open\command"; ValueType: string; \
    ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: associate

[Run]
Filename: "{app}\{#AppExe}"; Description: "اجرای {#AppName}"; \
    Flags: nowait postinstall skipifsilent

[UninstallDelete]
; لاگ‌ها و فایل‌های بازیابی در پوشه‌ی کاربر می‌مانند و پاک نمی‌شوند،
; چون ممکن است حاوی نقشه‌ی بازیابی‌نشده باشند. فقط پوشه‌ی برنامه پاک می‌شود.
Type: filesandordirs; Name: "{app}"
