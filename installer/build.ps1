<#
    ساخت نصب‌کننده‌ی GasISO

    این اسکریپت دو کار می‌کند:
      ۱. انتشار نسخه‌ی خودشمول (شامل زمان اجرای دات‌نت)
      ۲. کامپایل نصب‌کننده با Inno Setup

    اجرا از ریشه‌ی پروژه:
        powershell -ExecutionPolicy Bypass -File installer\build.ps1
#>

$ErrorActionPreference = 'Stop'

$root      = Split-Path -Parent $PSScriptRoot
$project   = Join-Path $root 'src\GasISO.App\GasISO.App.csproj'
$publish   = Join-Path $root 'publish'
$script    = Join-Path $PSScriptRoot 'GasISO.iss'

# ---------- ۰) نگهبان کلید لایسنس ----------
# برنامه‌ای که با کلید توسعه ساخته شده، لایسنس‌هایی را می‌پذیرد که کلید خصوصی‌شان
# دست برنامه‌نویس است — نه صاحب نرم‌افزار. چنین نصب‌کننده‌ای هرگز نباید ساخته شود.
# تا وقتی کلید عمومی واقعیِ صاحب نرم‌افزار در ProductKey.cs ننشسته، اینجا متوقف می‌شویم.
# برای ساختن آزمایشی با کلید توسعه:  build.ps1 -AllowDevelopmentKey
$productKey = Join-Path $root 'src\GasISO.App\Licensing\ProductKey.cs'
if ((Select-String -Path $productKey -Pattern 'DEVELOPMENT-KEY-DO-NOT-SHIP' -Quiet) -and
    -not ($args -contains '-AllowDevelopmentKey')) {
    Write-Host ''
    Write-Host 'برنامه هنوز با کلید توسعه‌ی لایسنس ساخته می‌شود.' -ForegroundColor Red
    Write-Host 'کلید عمومی صاحب نرم‌افزار را در ProductKey.cs بگذارید و نشان' -ForegroundColor Red
    Write-Host 'DEVELOPMENT-KEY-DO-NOT-SHIP را بردارید. (راهنما: HANDOVER بخش ۱۱)' -ForegroundColor Red
    throw 'نصب‌کننده با کلید توسعه ساخته نمی‌شود.'
}

# ---------- ۱) انتشار ----------
Write-Host '--- انتشار نسخه‌ی خودشمول ---' -ForegroundColor Cyan

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

# خودشمول عمدی است: کاربر ایرانی ممکن است نتواند زمان اجرای دات‌نت را
# از سایت مایکروسافت دانلود کند. بسته سنگین‌تر است ولی آفلاین کار می‌کند.
dotnet publish $project -c Release -r win-x64 --self-contained true -o $publish --nologo
if ($LASTEXITCODE -ne 0) { throw 'انتشار ناموفق بود.' }

$size = [math]::Round((Get-ChildItem $publish -Recurse -File |
                       Measure-Object -Property Length -Sum).Sum / 1MB, 1)
Write-Host "خروجی انتشار: $size MB" -ForegroundColor Green

# ---------- بررسی سلامت بسته ----------
# اگر یکی از این‌ها جا بماند، برنامه روی رایانه‌ی مشتری خراب بالا می‌آید
# ولی روی رایانه‌ی توسعه سالم است — پس همین‌جا گرفته می‌شود.
$required = @(
    'GasISO.exe'
    'data\capacity-table.json'
    'data\consumers.json'
    'data\pipe-sizes.json'
    'assets\fonts\Vazirmatn-Regular.ttf'
    'assets\fonts\OFL.txt'
    # فایل‌های زبان: بدون این‌ها رابط کاربری بدون متن بالا می‌آید
    'assets\lang\fa.json'
    'assets\lang\en.json'
)
foreach ($file in $required) {
    if (-not (Test-Path (Join-Path $publish $file))) {
        throw "فایل لازم در بسته نیست: $file"
    }
}
Write-Host 'بررسی سلامت بسته: همه‌ی فایل‌های لازم موجودند.' -ForegroundColor Green

# ---------- ۲) نصب‌کننده ----------
Write-Host '--- کامپایل نصب‌کننده ---' -ForegroundColor Cyan

# winget بسته به نوع نصب، Inno Setup را در پوشه‌ی کاربر یا Program Files می‌گذارد.
$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) {
    Write-Warning 'Inno Setup پیدا نشد. نصب:  winget install JRSoftware.InnoSetup'
    Write-Host "بسته‌ی منتشرشده آماده است: $publish" -ForegroundColor Yellow
    exit 1
}

& $iscc $script
if ($LASTEXITCODE -ne 0) { throw 'ساخت نصب‌کننده ناموفق بود.' }

Get-ChildItem (Join-Path $PSScriptRoot 'out\*.exe') |
    ForEach-Object {
        Write-Host ("نصب‌کننده: {0}  ({1} MB)" -f $_.Name,
                    [math]::Round($_.Length / 1MB, 1)) -ForegroundColor Green
    }
