<#
    ساخت ابزار صدور لایسنس (gasiso-issuer.exe)

    فقط برای رایانه‌ی صاحب نرم‌افزار. خروجی یک فایل exe تک و خودشمول است که
    بدون نصب دات‌نت اجرا می‌شود، به‌همراه راهنمای فارسی.

    اجرا از ریشه‌ی پروژه:
        powershell -ExecutionPolicy Bypass -File installer\build-issuer.ps1

    خروجی: installer\out\issuer\  (زیر out/ است و هرگز وارد گیت نمی‌شود)

    ⚠ این پوشه هرگز نباید داخل نصب‌کننده‌ی مشتری یا کنار publish\ برود.
#>

$ErrorActionPreference = 'Stop'

$root    = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\GasISO.LicenseIssuer\GasISO.LicenseIssuer.csproj'
$out     = Join-Path $PSScriptRoot 'out\issuer'
$guide   = Join-Path $root 'docs\issuer-guide.md'

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

Write-Host '--- انتشار ابزار صدور (تک‌فایل، خودشمول) ---' -ForegroundColor Cyan
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'انتشار ابزار صدور ناموفق بود.' }

Copy-Item $guide (Join-Path $out 'راهنمای ابزار صدور لایسنس.md')

# نگهبان: هیچ کلید یا لایسنسی نباید در پوشه‌ی خروجی باشد.
$leaked = Get-ChildItem $out -Recurse -File -Include *.pem, *.key, *.gisolic, *.gisoreq, issued-licenses.csv
if ($leaked) { throw "فایل حساس در خروجی پیدا شد: $($leaked.Name -join ', ')" }

$exe = Join-Path $out 'gasiso-issuer.exe'
if (-not (Test-Path $exe)) { throw 'gasiso-issuer.exe ساخته نشد.' }

Write-Host ("ابزار صدور: {0}  ({1} MB)" -f $exe, [math]::Round((Get-Item $exe).Length / 1MB, 1)) -ForegroundColor Green
Write-Host 'این پوشه را با فلش به رایانه‌ی صاحب نرم‌افزار ببرید — نه تلگرام، نه ایمیل.' -ForegroundColor Yellow
