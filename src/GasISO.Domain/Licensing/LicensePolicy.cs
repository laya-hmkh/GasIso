using GasISO.Domain.Model;

namespace GasISO.Domain.Licensing;

/// <summary>وضعیت کلی لایسنس روی این دستگاه.</summary>
public enum LicenseState
{
    /// <summary>هیچ لایسنسی نصب نشده.</summary>
    Missing,

    /// <summary>فعال — ثبت و خروجی مجاز.</summary>
    Active,

    /// <summary>هنوز به تاریخ شروع نرسیده.</summary>
    NotYetValid,

    /// <summary>مهلت تمام شده.</summary>
    Expired,

    /// <summary>سهمیه‌ی نقشه تمام شده؛ خروجی نقشه‌های ثبت‌شده هنوز مجاز است.</summary>
    QuotaExhausted,

    /// <summary>لایسنس برای دستگاه دیگری صادر شده.</summary>
    WrongMachine,

    /// <summary>ساعت سیستم عقب کشیده شده.</summary>
    ClockTampered,

    /// <summary>دفتر مصرف دستکاری یا برگردانده شده.</summary>
    LedgerTampered
}

/// <summary>وضعیت لایسنس به‌همراه شمارنده‌ها، برای نمایش در برنامه.</summary>
public sealed record LicenseStatus(
    LicenseState State, License? License, int Used, string? Detail = null)
{
    public static LicenseStatus Missing(string? detail = null) =>
        new(LicenseState.Missing, null, 0, detail);

    public int Quota => License?.DrawingQuota ?? 0;
    public int Remaining => Math.Max(0, Quota - Used);

    /// <summary>آیا می‌شود نقشه‌ی تازه ثبت کرد (توکن مصرف کرد)؟</summary>
    public bool CanRegister => State == LicenseState.Active;

    /// <summary>
    /// آیا می‌شود از نقشه‌ی <b>از قبل ثبت‌شده</b> دوباره خروجی گرفت؟
    /// </summary>
    /// <remarks>
    /// تمام شدن سهمیه جلوی چاپ دوباره‌ی نقشه‌ای را که توکنش قبلاً پرداخت شده
    /// نمی‌گیرد. ولی تمام شدن <b>مهلت</b> جلویش را می‌گیرد: اشتراک ماهانه یعنی
    /// استفاده از برنامه در همان ماه.
    /// </remarks>
    public bool CanReExport => State is LicenseState.Active or LicenseState.QuotaExhausted;

    /// <summary>روزهای باقی‌مانده، گرد به بالا.</summary>
    public int DaysLeft(DateTime nowUtc) => License is null
        ? 0
        : Math.Max(0, (int)Math.Ceiling((License.ValidUntilUtc - nowUtc).TotalDays));
}

/// <summary>جایگاه یک نقشه نسبت به سیستم لایسنس.</summary>
public enum DrawingLicenseState
{
    /// <summary>پیش از لایسنس ساخته شده — فقط‌خواندنی.</summary>
    Legacy,

    /// <summary>زیر لایسنس ساخته شده ولی هنوز ثبت (خروجی اول) نشده.</summary>
    Unregistered,

    /// <summary>ثبت‌شده‌ی خود این مشتری و مُهرهایش درست است.</summary>
    Registered,

    /// <summary>
    /// ثبت سالمِ مشتری دیگر — فایلی که شرکت برای اتحادیه یا بازرس فرستاده.
    /// نقشه و مهرهای دیگران قفل است؛ فقط مهر نقش‌های خودم را می‌شود اضافه کرد.
    /// </summary>
    Received,

    /// <summary>
    /// گواهی ثبت یا یکی از مهرها دستکاری شده — فقط‌خواندنی، بی‌خروجی.
    /// </summary>
    Unverified
}

/// <summary>نتیجه‌ی تصمیم برای گرفتن خروجی.</summary>
public enum ExportVerdict
{
    /// <summary>خروجی مجاز است؛ توکنی مصرف نمی‌شود.</summary>
    Allowed,

    /// <summary>اولین خروجی — نقشه باید ثبت شود و یک توکن مصرف می‌کند.</summary>
    RequiresRegistration,

    /// <summary>بیش از سقف تغییر کرده — باید به‌عنوان نقشه‌ی تازه ثبت شود.</summary>
    RequiresNewRegistration,

    /// <summary>خروجی ممکن نیست؛ دلیلش در پیام است.</summary>
    Blocked
}

/// <summary>تصمیم خروجی، به‌همراه دلیل و گزارش تغییر (اگر سنجیده شد).</summary>
public sealed record ExportDecision(ExportVerdict Verdict, string? Reason = null, ChangeReport? Change = null);

/// <summary>
/// قواعد لایسنس به‌صورت تابع خالص — هیچ دیسک، ساعت یا رابطی اینجا نیست.
/// </summary>
/// <remarks>
/// همه‌ی تصمیم‌های «مجاز است یا نه» از همین‌جا گرفته می‌شوند تا یک منبع داشته
/// باشند و تست خودکار بگیرند. رابط کاربری فقط نتیجه را نشان می‌دهد.
/// </remarks>
public static class LicensePolicy
{
    /// <summary>پیام کاربرپسند برای هر وضعیت مسدودکننده.</summary>
    public static string Describe(LicenseState state) => state switch
    {
        LicenseState.Missing => "لایسنسی نصب نشده است.",
        LicenseState.Active => "لایسنس فعال است.",
        LicenseState.NotYetValid => "دوره‌ی این لایسنس هنوز شروع نشده است.",
        LicenseState.Expired => "مهلت لایسنس تمام شده است. برای تمدید با پشتیبانی تماس بگیرید.",
        LicenseState.QuotaExhausted =>
            "توکن‌های این دوره تمام شده است. نقشه‌های ثبت‌شده هنوز ویرایش و چاپ " +
            "می‌شوند؛ برای ثبت یا مهر نقشه‌ی تازه، لایسنس را تمدید کنید.",
        LicenseState.WrongMachine =>
            "این لایسنس برای رایانه‌ی دیگری صادر شده است. " +
            "برای انتقال لایسنس با پشتیبانی تماس بگیرید.",
        LicenseState.ClockTampered =>
            "ساعت رایانه عقب‌تر از زمانی است که برنامه آخرین بار دیده است. " +
            "تاریخ و ساعت ویندوز را درست کنید.",
        LicenseState.LedgerTampered =>
            "اطلاعات مصرف لایسنس روی این رایانه آسیب دیده یا تغییر کرده است. " +
            "با پشتیبانی تماس بگیرید.",
        _ => state.ToString()
    };

    /// <summary>
    /// آیا می‌شود از این نقشه خروجی گرفت، و اگر آری با چه هزینه‌ای؟
    /// </summary>
    /// <param name="change">
    /// گزارش تغییر نسبت به خط مبنا — فقط برای نقشه‌ی <see cref="DrawingLicenseState.Registered"/>.
    /// </param>
    public static ExportDecision DecideExport(
        LicenseStatus status, DrawingLicenseState drawing, ChangeReport? change)
    {
        // نقشه‌ی قدیمی و نقشه‌ای که ثبتش تأیید نمی‌شود، فقط‌خواندنی‌اند —
        // صرف‌نظر از وضعیت لایسنس.
        if (drawing == DrawingLicenseState.Legacy)
            return new(ExportVerdict.Blocked,
                "این نقشه پیش از فعال شدن لایسنس ساخته شده و فقط‌خواندنی است.");

        if (drawing == DrawingLicenseState.Unverified)
            return new(ExportVerdict.Blocked, UnverifiedReason);

        // نقشه‌ی دریافتی را می‌شود چاپ کرد؛ زدن مهر جداست و توکنش را همان‌جا می‌دهد.
        if (drawing == DrawingLicenseState.Received)
            return status.CanReExport
                ? new(ExportVerdict.Allowed)
                : new(ExportVerdict.Blocked, Describe(status.State));

        if (drawing == DrawingLicenseState.Unregistered)
        {
            if (!status.CanRegister)
                return new(ExportVerdict.Blocked, Describe(status.State));
            if (status.License is { CanDraw: false } noCompany)
                return new(ExportVerdict.Blocked, NoDrawRole(noCompany));
            return new(ExportVerdict.RequiresRegistration);
        }

        // ---- نقشه‌ی ثبت‌شده ----
        if (!status.CanReExport)
            return new(ExportVerdict.Blocked, Describe(status.State));

        if (change is { ExceedsLimit: true })
        {
            if (status.License is { CanDraw: false } noCompany)
                return new(ExportVerdict.Blocked, NoDrawRole(noCompany), change);

            if (!status.CanRegister)
                return new(ExportVerdict.Blocked,
                    $"این نقشه {change.Percent}٪ نسبت به نسخه‌ی ثبت‌شده تغییر کرده و باید " +
                    "به‌عنوان نقشه‌ی تازه ثبت شود، ولی " + Describe(status.State), change);

            return new(ExportVerdict.RequiresNewRegistration,
                $"این نقشه {change.Percent}٪ نسبت به نسخه‌ی ثبت‌شده تغییر کرده است " +
                $"(سقف مجاز {(int)(ChangeMeter.Limit * 100)}٪).", change);
        }

        return new(ExportVerdict.Allowed, null, change);
    }

    /// <summary>
    /// پیش‌شرط‌های ثبت: آنچه باید پیش از مصرف توکن کامل باشد.
    /// </summary>
    /// <returns>فهرست کمبودها؛ خالی یعنی آماده‌ی ثبت.</returns>
    /// <remarks>
    /// این سه فیلد پس از ثبت منجمد می‌شوند، پس باید <b>پیش از</b> ثبت درست
    /// باشند. اگر بعداً معلوم شود غلط بوده‌اند، تنها راه ثبت تازه است — یعنی
    /// یک توکن دیگر. برای همین کمبود اینجا مانع ثبت است، نه یک هشدار.
    /// </remarks>
    public static IReadOnlyList<string> RegistrationProblems(
        License license, string? drawingNumber, string? ownerAddress,
        EmbeddedImage? companyStamp, GasNetwork network,
        EmbeddedImage? inspectorStamp = null, string? inspectorDetails = null)
    {
        var problems = new List<string>();

        if (!license.CanDraw)
            problems.Add(NoDrawRole(license));

        //DELETE:
        // if (string.IsNullOrWhiteSpace(drawingNumber))
        //     problems.Add("شماره‌ی نقشه (از نظام مهندسی) وارد نشده است.");

        if (string.IsNullOrWhiteSpace(ownerAddress))
            problems.Add("آدرس ملک وارد نشده است.");

        // نبودِ مهر جلوی ثبت را نمی‌گیرد (تصمیم کارفرما، ۱۴۰۵/۰۸/۱۵): نقشه بی‌آن مهر
        // ثبت می‌شود و مهر بعداً با «زدن مهر…» اضافه می‌شود. فقط گفته می‌شود —
        // RegistrationNotes.

        if (network.Pipes.Count == 0)
            problems.Add("نقشه هیچ لوله‌ای ندارد.");

        return problems;
    }

    /// <summary>
    /// مهری که هنگام ثبت زده می‌شود — مهر طراح، اگر بارگذاری شده و در لایسنس هست.
    /// </summary>
    /// <returns>نوع و تصویر مهر، یا <c>null</c> اگر نقشه بی‌مهر طراح ثبت می‌شود.</returns>
    public static (StampKind Kind, EmbeddedImage Image)? DesignerStamp(
        License license, EmbeddedImage? companyStamp, EmbeddedImage? inspectorStamp)
    {
        var (kind, image) = license.DesignerKind == StampKind.Company
            ? (StampKind.Company, companyStamp)
            : (StampKind.Inspector, inspectorStamp);
        return image is not null && license.AllowsStamp(StampHash.Of(image), kind)
            ? (kind, image)
            : null;
    }

    /// <summary>
    /// گفتنی‌های ثبت که جلوی کار را نمی‌گیرند: مهر طراحی که نیست یا در لایسنس نیست.
    /// </summary>
    public static IReadOnlyList<string> RegistrationNotes(
        License license, EmbeddedImage? companyStamp, EmbeddedImage? inspectorStamp)
    {
        if (!license.CanDraw || DesignerStamp(license, companyStamp, inspectorStamp) is not null)
            return [];

        var kind = license.DesignerKind;
        var image = kind == StampKind.Company ? companyStamp : inspectorStamp;
        string name = StampRoles.Name(kind);
        string why = image is null || image.IsEmpty
            ? $"مهر {name} بارگذاری نشده است"
            : $"این مهر {name} در لایسنس شما ثبت نشده است";
        return [$"{why}؛ نقشه بدون مهر {name} ثبت می‌شود. بعداً می‌توانید آن را با «مشخصات ‹ زدن مهر…» " +
                "بزنید (بدون توکن تازه) — مهری که در لایسنس نیست با درخواست تمدید اضافه می‌شود."];
    }

    public const string UnverifiedReason =
        "گواهی ثبت یا یکی از مهرهای این نقشه تأیید نمی‌شود — فایل پس از ثبت " +
        "دستکاری شده است. فقط‌خواندنی باز شده است.";

    /// <summary>پیام لایسنسی که نقش طراح (شرکت یا بازرس) ندارد و نقشه می‌خواهد بکشد یا ثبت کند.</summary>
    public static string NoDrawRole(License license) =>
        $"لایسنس شما نقش «شرکت» یا «بازرس» ندارد (نقش‌ها: {StampRoles.Describe(license.Roles)}). " +
        "کشیدن و ثبت نقشه با نقش شرکت یا بازرس است؛ شما نقشه‌ای را که برایتان فرستاده‌اند " +
        "باز می‌کنید و مهر خودتان را می‌زنید.";
}
