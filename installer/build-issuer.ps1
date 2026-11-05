<#
    ساخت ابزار صدور لایسنس: پنجره‌ی گرافیکی (gasiso-issuer-gui.exe) و خط فرمان
    پشتیبان (gasiso-issuer.exe)

    فقط برای رایانه‌ی صاحب نرم‌افزار. هر کدام یک فایل exe تک و خودشمول است که
    بدون نصب دات‌نت اجرا می‌شود، به‌همراه راهنمای فارسی.

    اجرا از ریشه‌ی پروژه:
        powershell -ExecutionPolicy Bypass -File installer\build-issuer.ps1

    خروجی: installer\out\issuer\  (زیر out/ است و هرگز وارد گیت نمی‌شود)

    ⚠ این پوشه هرگز نباید داخل نصب‌کننده‌ی مشتری یا کنار publish\ برود.
#>

$ErrorActionPreference = 'Stop'

$root    = Split-Path -Parent $PSScriptRoot
$projects = @(
    (Join-Path $root 'src\GasISO.LicenseStudio\GasISO.LicenseStudio.csproj'),
    (Join-Path $root 'src\GasISO.LicenseIssuer\GasISO.LicenseIssuer.csproj')
)
$out     = Join-Path $PSScriptRoot 'out\issuer'
$guide   = Join-Path $root 'docs\راهنمای صدور لایسنس GasISO.docx'

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

foreach ($project in $projects) {
    Write-Host "--- انتشار $(Split-Path -Leaf $project) (تک‌فایل، خودشمول) ---" -ForegroundColor Cyan
    dotnet publish $project -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none -o $out --nologo
    if ($LASTEXITCODE -ne 0) { throw 'انتشار ابزار صدور ناموفق بود.' }
}

Copy-Item $guide $out

# نگهبان: هیچ کلید، لایسنس یا سابقه‌ی مشتری نباید در پوشه‌ی خروجی باشد.
$leaked = Get-ChildItem $out -Recurse -File -Include *.pem, *.key, *.gisolic, *.gisoreq, issued-licenses.csv, *.jsonl, templates.json
if ($leaked) { throw "فایل حساس در خروجی پیدا شد: $($leaked.Name -join ', ')" }

foreach ($name in 'gasiso-issuer-gui.exe', 'gasiso-issuer.exe') {
    $exe = Join-Path $out $name
    if (-not (Test-Path $exe)) { throw "$name ساخته نشد." }
    Write-Host ("{0}  ({1} MB)" -f $exe, [math]::Round((Get-Item $exe).Length / 1MB, 1)) -ForegroundColor Green
}
Write-Host 'این پوشه را با فلش به رایانه‌ی صاحب نرم‌افزار ببرید — نه تلگرام، نه ایمیل.' -ForegroundColor Yellow
