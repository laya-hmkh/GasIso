; ============================================================
;  GasISO — اسکریپت نصب‌کننده (Inno Setup)
;
;  ساخت:  ISCC.exe installer\GasISO.iss
;  پیش‌نیاز: پوشه‌ی publish\ باید از پیش ساخته شده باشد:
;      dotnet publish src\GasISO.App\GasISO.App.csproj -c Release ^
;             -r win-x64 --self-contained true -o publish
; ============================================================

#define AppName        "GasISO"
#define AppTitle       "GasISO — Gas Isometric Drafting"
; نام‌های فارسیِ نصب‌های پیشین — میان‌برهایشان هنگام به‌روزرسانی پاک می‌شوند.
#define OldNameFa      "GasISO — نقشه‌کشی ایزومتریک گاز"
#define AppVersion     "2.0.0"
#define AppPublisher   "GasISO"
#define AppExe         "GasISO.exe"
#define SourceDir      "..\publish"

[Setup]
AppId={{9C2F5A31-7B4E-4A66-9E2D-1F8B3C6D5A07}
AppName={#AppTitle}
AppVersion={#AppVersion}
AppVerName={#AppTitle} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}

DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
UninstallDisplayName={#AppTitle}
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
Name: "desktopicon"; Description: "Create a desktop shortcut"; \
    GroupDescription: "Shortcuts:"
Name: "associate";   Description: "Open .giso files with GasISO"; \
    GroupDescription: "File association:"

[Files]
; کل خروجی publish، شامل زمان اجرای دات‌نت، داده‌های مرجع و قلم‌ها
Source: "{#SourceDir}\*"; DestDir: "{app}"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}";           Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}";     Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[InstallDelete]
; میان‌برهای فارسیِ نصب‌های پیشین (۱.۵.۰ و نسخه‌های آزمایشی ۲.۰.۰) — وگرنه کنار تازه‌ها می‌مانند.
Type: files; Name: "{group}\{#OldNameFa}.lnk"
Type: files; Name: "{group}\حذف {#AppName}.lnk"
Type: files; Name: "{autodesktop}\{#OldNameFa}.lnk"

[Registry]
; پیوند پسوند .giso — تا دوبار کلیک روی نقشه، برنامه را باز کند
Root: HKA; Subkey: "Software\Classes\.giso"; ValueType: string; \
    ValueName: ""; ValueData: "GasISO.Drawing"; \
    Flags: uninsdeletevalue; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing"; ValueType: string; \
    ValueName: ""; ValueData: "GasISO Drawing"; \
    Flags: uninsdeletekey; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing\DefaultIcon"; ValueType: string; \
    ValueName: ""; ValueData: "{app}\{#AppExe},0"; Tasks: associate
Root: HKA; Subkey: "Software\Classes\GasISO.Drawing\shell\open\command"; ValueType: string; \
    ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: associate

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; \
    Flags: nowait postinstall skipifsilent

[UninstallDelete]
; لاگ‌ها و فایل‌های بازیابی در پوشه‌ی کاربر می‌مانند و پاک نمی‌شوند،
; چون ممکن است حاوی نقشه‌ی بازیابی‌نشده باشند. فقط پوشه‌ی برنامه پاک می‌شود.
Type: filesandordirs; Name: "{app}"
