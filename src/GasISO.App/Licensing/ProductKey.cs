namespace GasISO.App.Licensing;

/// <summary>
/// کلید عمومی صاحب نرم‌افزار — تنها کلیدی که برنامه برای سنجیدن لایسنس دارد.
/// </summary>
/// <remarks>
/// <b>این کلید محرمانه نیست.</b> با آن فقط می‌شود امضا را <i>سنجید</i>، نه ساخت.
/// کلید خصوصی متناظرش فقط روی رایانه‌ی صاحب نرم‌افزار است و هرگز به این مخزن
/// نمی‌آید.
/// <para>
/// <b>کلید تولید صاحب نرم‌افزار</b> — ساخته‌شده با <c>gasiso-issuer keygen</c> روی
/// رایانه‌ی مهندس همه‌خانی، ۱۴۰۵/۰۸/۱۴. برای آزمایش با کلید توسعه، کلید توسعه را
/// موقتاً اینجا بگذارید، <see cref="IsDevelopment"/> را درست کنید و نشانِ «کلید
/// توسعه» (HANDOVER بخش ۱۱) را برگردانید تا <c>installer\build.ps1</c> نصب‌کننده نسازد.
/// </para>
/// <para>
/// عوض کردن این کلید پس از انتشار یعنی <b>همه‌ی لایسنس‌های صادرشده باطل می‌شوند</b>.
/// </para>
/// </remarks>
internal static class ProductKey
{
    // (خاصیت، نه const: شرطِ روی const بولی کد غیرقابل‌دسترس می‌سازد و با
    //  TreatWarningsAsErrors ساخت را می‌شکند.)
    public static bool IsDevelopment => false;

    public const string PublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE+f0cCRTD2Nmgc2xkP/v+oxtz2D7q
        EemiLfJM3tJv+nqU7njPztpZARa3XG4AFYf8qWUEjGfmE5kSpNrc9s/iYQ==
        -----END PUBLIC KEY-----
        """;
}

/// <summary>
/// راز برنامه برای مشتق کردن کلیدهای MAC دفتر مصرف و مُهر نقشه‌ها.
/// </summary>
/// <remarks>
/// <b>⚠ هرگز عوض نشود — حتی بین نگارش‌ها.</b> کلید مُهر ثبت هر نقشه از همین راز
/// و شناسه‌ی مشتری ساخته می‌شود. اگر عوض شود، پس از به‌روزرسانی برنامه <b>همه‌ی
/// نقشه‌های ثبت‌شده‌ی همه‌ی مشتری‌ها</b> «تأییدنشده» و فقط‌خواندنی می‌شوند، و دفتر
/// مصرف هر دستگاه «دستکاری‌شده» به نظر می‌رسد.
/// <para>
/// برخلاف کلید عمومی، این مقدار در گام ۱ واقعاً محرمانه است — ولی چون داخل فایل
/// اجرایی است، با مهندسی معکوس پیدا می‌شود. این حدِ پذیرفته‌شده‌ی حالت آفلاین است
/// (مبهم‌سازی کد سدش را بالاتر می‌برد) و در گام ۲ مُهر را سرور می‌زند.
/// </para>
/// </remarks>
internal static class LicenseSecrets
{
    public static byte[] Secret =>
    [
        0xF4, 0x66, 0x64, 0x13, 0xC8, 0xFA, 0xC6, 0xDC, 0x30, 0x9C, 0x69, 0xCC, 0xE9, 0x16, 0x3C, 0xFB,
        0x18, 0x0C, 0xD1, 0xEA, 0x22, 0x66, 0x88, 0x7B, 0x0E, 0xD9, 0x94, 0xA4, 0xA8, 0xCA, 0x2F, 0x19
    ];
}
