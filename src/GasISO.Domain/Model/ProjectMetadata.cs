namespace GasISO.Domain.Model;

/// <summary>
/// اطلاعات پروژه که در کادر عنوان درج می‌شوند.
/// فقط فیلدهای دستی اینجا ذخیره می‌شوند؛ فیلدهای خودکار از خود نقشه محاسبه
/// می‌گردند و فیلدهای مجری از فرم مشخصات مجری می‌آیند.
/// شناسه‌ی هر فیلد با <c>data/titleblock-fields.json</c> مطابقت دارد.
/// </summary>
public sealed class ProjectMetadata
{
    /// <summary>فیلد ۱ — تعداد طبقات ساختمان.</summary>
    public int? FloorCount { get; set; }

    /// <summary>فیلد ۲ — تعداد واحد ساختمان؛ در محاسبه‌ی سایز کلکتور استفاده می‌شود.</summary>
    public int? UnitCount { get; set; }

    /// <summary>فیلد ۴ و ۱۱ — نام مالک.</summary>
    public string? OwnerName { get; set; }

    /// <summary>فیلد ۱۱ — آدرس ملک.</summary>
    public string? OwnerAddress { get; set; }

    /// <summary>شماره تماس مالک — در ستون «مشخصات مجری» زیر اطلاعات مالک چاپ می‌شود.</summary>
    /// <remarks>
    /// در ۲۹ فیلد فرم رسمی نیست و به‌درخواست کاربر اضافه شده — همان‌جایی که
    /// «مهر مالک» هم از آن آمد. قرینه‌ی «تلفن» شرکت مجری است: وقتی ناظر یا
    /// شرکت گاز روی برگه سؤالی دارد، باید بتواند با مالک هم تماس بگیرد.
    /// <para>
    /// کلید تازه‌ای در <c>metadata</c> است، پس نقشه‌های قدیمی بدون آن باز
    /// می‌شوند و <c>formatVersion</c> دست نمی‌خورد.
    /// </para>
    /// </remarks>
    public string? OwnerPhone { get; set; }

    /// <summary>فیلد ۱۶ — زیربنای حرارتی (U.S).</summary>
    public double? HeatedAreaM2 { get; set; }

    /// <summary>فیلد ۱۷ — زیربنای کل (T.S).</summary>
    public double? TotalAreaM2 { get; set; }

    /// <summary>فیلد ۹ — تعداد اتصالات، به تفکیک جوشی و دنده‌ای.</summary>
    public FittingCounts Fittings { get; set; } = new();

    /// <summary>فیلدهای ۶ و ۲۰ — مهر، امضا و اثر انگشت مالک، در یک تصویر.</summary>
    /// <remarks>
    /// <b>مهر و امضا عمداً یک جایگاه‌اند، نه دو تا.</b> پیش‌تر «مهر مالک» جدا از
    /// «امضای مالک» گرفته می‌شد، ولی روی کاغذ هر دو در یک کادر می‌نشینند و
    /// کاربر هم معمولاً یک تصویر اسکن‌شده دارد که هر دو در آن است. بدتر اینکه
    /// جایگاه «مهر مالک» هرگز روی برگه کشیده نمی‌شد — کاربر تصویر را بارگذاری
    /// می‌کرد و بی‌صدا هیچ‌جا چاپ نمی‌شد. با ادغام، همان یک تصویر در کادر
    /// فیلدهای ۶ و ۲۰ چاپ می‌گردد.
    /// <para>
    /// فرم رسمی هم «امضا و اثر انگشت مالک» را یک فیلد می‌داند؛ مهر افزوده‌ی
    /// خارج از ۲۹ فیلد بود که حالا داخل همین فیلد جا گرفته است.
    /// </para>
    /// </remarks>
    public EmbeddedImage OwnerSignature { get; set; } = new();

    /// <summary>
    /// جایگاه قدیمیِ «مهر مالک» — فقط برای خواندن فایل‌های پیش از ادغام.
    /// </summary>
    /// <remarks>
    /// نوعش nullable است تا پس از مهاجرت با <c>DefaultIgnoreCondition</c> از
    /// فایل بیرون بیفتد و نقشه‌های تازه کلید مرده نداشته باشند. نام کلید JSON
    /// صریح ثابت نگه داشته شده، وگرنه با تغییر نام خاصیت، تصویرِ فایل‌های
    /// قدیمی <b>بی‌صدا</b> دور ریخته می‌شد.
    /// <para>هرگز مستقیم استفاده نشود؛ <see cref="MergeLegacyImages"/> کارش را می‌کند.</para>
    /// </remarks>
    [System.Text.Json.Serialization.JsonPropertyName("ownerStamp")]
    public EmbeddedImage? LegacyOwnerStamp { get; set; }

    /// <summary>
    /// انتقال تصویرهای فایل‌های پیش از ادغام به جایگاه‌های تازه.
    /// </summary>
    /// <remarks>
    /// از <c>GisoFile.FromDto</c> صدا زده می‌شود، یعنی <b>هر</b> مسیر ورود سند —
    /// باز کردن، بازیابی خودکار و خط فرمان — از آن می‌گذرد.
    /// <para>
    /// اگر هر دو جایگاه پر باشند، جایگاه تازه برنده است و قدیمی دور ریخته
    /// می‌شود: مقدار تازه همان چیزی است که کاربر آخرین بار دیده و تأیید کرده.
    /// </para>
    /// </remarks>
    /// <returns>درست اگر چیزی واقعاً منتقل شد — برای اطلاع دادن به کاربر.</returns>
    public bool MergeLegacyImages()
    {
        bool moved = false;

        if (LegacyOwnerStamp is { } stamp && !stamp.IsEmpty && OwnerSignature.IsEmpty)
        {
            OwnerSignature = stamp;
            moved = true;
        }
        LegacyOwnerStamp = null;

        return moved;
    }

    /// <summary>فیلد ۷ — تصویر کروکی محل (معمولاً از گوگل‌مپ).</summary>
    public EmbeddedImage SiteSketch { get; set; } = new();

    /// <summary>
    /// فیلد ۷ — موقعیت جغرافیایی ملک، تا ناظر و شرکت گاز بتوانند همان نقطه را
    /// روی نقشه باز کنند. مکمل تصویر کروکی است نه جایگزینش.
    /// </summary>
    public SiteLocation Location { get; set; } = new();

    /// <summary>تصویر پلان ساختمان — برای نقشه‌های ساختمانی جدید.</summary>
    /// <remarks>
    /// همین تصویر در ویرایشگر پلان هم زیر بوم نمایش داده می‌شود تا کاربر
    /// دیوارها و مسیر لوله را رویش روگرفت کند؛ جای‌گذاری‌اش در
    /// <see cref="PlanBackdrop"/> ذخیره می‌گردد.
    /// </remarks>
    public EmbeddedImage PlanImage { get; set; } = new();

    /// <summary>جای‌گذاری <see cref="PlanImage"/> زیر بوم ویرایشگر پلان.</summary>
    public PlanBackdrop PlanBackdrop { get; set; } = new();

    /// <summary>
    /// بند ۳ توضیحات — آیا علمک شرکت ملی گاز نصب شده است؟
    /// </summary>
    /// <remarks>
    /// <c>null</c> یعنی کاربر هنوز تعیین نکرده؛ آن‌وقت هر دو مربع <b>خالی</b>
    /// چاپ می‌شوند تا روی کاغذ دستی تیک بخورند — همان رفتار جاهای خالی توضیحات.
    /// <para>
    /// کلید تازه‌ای در <c>metadata</c> است، پس نقشه‌های قدیمی بدون آن باز
    /// می‌شوند و <c>formatVersion</c> دست نمی‌خورد.
    /// </para>
    /// </remarks>
    public bool? ServiceLineInstalled { get; set; }

    /// <summary>
    /// بند ۳ تعهدات — الزامات دستگاه‌های گازسوز این ملک. <b>چندانتخابی</b>.
    /// </summary>
    /// <remarks>
    /// یک ملک می‌تواند هم‌زمان آبگرمکن فن‌دار و پکیج فن‌دار داشته باشد، پس
    /// برخلاف بند علمک اینجا چند گزینه با هم تیک می‌خورند.
    /// </remarks>
    public List<RequiredAppliance> RequiredAppliances { get; set; } = [];

    /// <summary>
    /// نوع کنتورِ انتخاب‌شده به‌دست کاربر — بر مقدار محاسبه‌شده اولویت دارد.
    /// </summary>
    /// <remarks>
    /// <c>null</c> یعنی «خودکار»، یعنی از <see cref="MeterCatalog.Select"/>
    /// بیاید. همان قاعده‌ی <c>Pipe.OverrideSize</c> و
    /// <c>PlanElement.ColorHex</c>: تصمیم صریح کاربر بر محاسبه مقدم است، و
    /// مقدار محاسبه‌شده هرگز ذخیره نمی‌شود چون هر بار دوباره در می‌آید.
    /// <para>
    /// نام کلاس ذخیره می‌شود نه اندیس آن، تا اگر روزی جدول ردیف تازه‌ای بگیرد
    /// نقشه‌های قدیمی بی‌صدا کنتورشان عوض نشود — همان دلیلی که enumها با نام
    /// ذخیره می‌شوند.
    /// </para>
    /// </remarks>
    public string? MeterTypeOverride { get; set; }

    /// <summary>فیلد ۲۲ — شماره نقشه.</summary>
    public string? DrawingNumber { get; set; }

    /// <summary>
    /// شماره‌ی نقشه قفل است — از لحظه‌ی اولین وارد کردن و تأیید، <b>بی هیچ راه
    /// بازکردنی</b>.
    /// </summary>
    /// <remarks>
    /// تصمیم صریح کارفرما: شماره‌ی دیگر یعنی نقشه‌ی تازه. پیش از ثبت قفل فقط در
    /// همین فایل است؛ از ثبت به بعد شماره زیر مُهر گواهی ثبت است. (در ۱٫۵ همین
    /// کلید قفل بازشدنیِ پس از PDF بود؛ آن فایل‌ها پیش از لایسنس‌اند و فقط‌خواندنی.)
    /// </remarks>
    public bool DrawingNumberLocked { get; set; }

    // ==================== لایسنس ====================

    /// <summary>
    /// گواهی ثبت این نقشه — همان توکنی که از لایسنس مصرف شده. <c>null</c> یعنی
    /// هنوز ثبت نشده.
    /// </summary>
    /// <remarks>
    /// پس از ثبت، شماره‌ی نقشه، آدرس ملک و مهرهای مجری منجمدند و خروجی‌های بعدی
    /// با خط مبنای همین گواهی سنجیده می‌شوند (حداکثر ۵۰٪ تغییر). مُهر ضد دستکاری
    /// دارد، پس عوض کردن فایل با ویرایشگر متن را می‌گیرد.
    /// </remarks>
    public Licensing.DrawingRegistration? Registration { get; set; }

    /// <summary>
    /// مشتری‌ای که این نقشه زیر لایسنسش ساخته شده.
    /// </summary>
    /// <remarks>
    /// تنها راه جدا کردن «نقشه‌ی تازه‌ای که هنوز ثبت نشده» از «نقشه‌ی پیش از
    /// لایسنس». هر دو گواهی ثبت ندارند، ولی دومی فقط‌خواندنی است. فایل‌های پیش
    /// از ۲٫۰ این کلید را ندارند، پس خودبه‌خود در دسته‌ی دوم می‌افتند.
    /// </remarks>
    public Guid? CreatedUnderCustomer { get; set; }

    /// <summary>
    /// رونوشت منجمد مشخصات و مهرهای مجری در لحظه‌ی ثبت.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم شد:</b> تا ۱٫۵ مشخصات مجری اصلاً داخل فایل نقشه نبود و هنگام
    /// خروجی از تنظیمات سراسری خوانده می‌شد. یعنی عوض کردن مهر در «مشخصات مجری»،
    /// مهر <b>همه‌ی</b> نقشه‌های قبلی را هم هنگام چاپ دوباره عوض می‌کرد. با قاعده‌ی
    /// «مهر شرکت پس از ثبت قابل تغییر نیست»، هر نقشه‌ی ثبت‌شده باید مهر خودش را
    /// داشته باشد.
    /// <para>
    /// به‌علاوه، فایل نقشه حالا واقعاً خودبسنده است: برگه‌ی ثبت‌شده سال‌ها بعد هم با
    /// همان مشخصات مجری چاپ می‌شود — همان اصلی که مشخصات مصرف‌کننده‌ها را داخل
    /// فایل آورد.
    /// </para>
    /// </remarks>
    public ContractorInfo? Contractor { get; set; }

    /// <summary>
    /// آنچه پس از ثبت منجمد است، آن‌طور که الان در سند هست — برای سنجیدن با
    /// گواهی ثبت و رکورد مهرها.
    /// </summary>
    public Licensing.DrawingIdentity Identity() =>
        new(DrawingNumber, OwnerAddress, Location, SiteSketch,
            Contractor?.Stamp, UnionStamp, InspectorStamp,
            Licensing.StampEndorsement.InspectorDetails(InspectorName, InspectorCode));

    /// <summary>
    /// مهر و امضای اتحادیه روی این نقشه — فقط دارنده‌ی نقش اتحادیه آن را می‌زند.
    /// </summary>
    /// <remarks>
    /// تا ۲٫۰ مهر اتحادیه جزو «مشخصات مجری» بود و شرکت خودش آن را می‌گذاشت. حالا
    /// اتحادیه فایل نقشه را می‌گیرد و مهر خودش را می‌زند، پس جایش در خود نقشه است؛
    /// <c>ContractorInfo.UnionStamp</c> فقط برای خواندن فایل‌های قدیمی مانده.
    /// </remarks>
    public EmbeddedImage UnionStamp { get; set; } = new();

    /// <summary>
    /// موقعیت و کروکی قفل‌اند — از لحظه‌ی اولین انتخاب و تأیید.
    /// </summary>
    /// <remarks>
    /// تصمیم کارفرما: کروکی تازه یعنی نقشه‌ی تازه. پیش از ثبت قفل فقط در همین
    /// فایل است؛ از ثبت به بعد موقعیت و هش کروکی زیر مُهر گواهی‌اند.
    /// </remarks>
    public bool LocationLocked { get; set; }

    /// <summary>
    /// متنی که در کد QR شماره‌ی نقشه کدگذاری می‌شود، یا <c>null</c> اگر
    /// شماره‌ای ثبت نشده باشد.
    /// </summary>
    /// <remarks>
    /// <b>محتوا دقیقاً همان شماره‌ای است که کاربر وارد کرده.</b> دو گزینه‌ی
    /// دیگر بررسی و رد شدند:
    /// <list type="bullet">
    /// <item>لینک به سامانه‌ی استعلام — مفیدترین حالت، ولی چنین سروری هنوز
    /// وجود ندارد و کدی که به هیچ‌جا نمی‌رسد بدتر از نبودنش است؛ همان قاعده‌ی
    /// «بوشن هرگز برآورد نمی‌شود».</item>
    /// <item>بسته‌ی چندفیلدی (شماره + تاریخ + متراژ) — همان اعداد را دو بار روی
    /// یک برگه می‌گذاشت، خلاف قاعده‌ی یک منبع حقیقت که جدول ظرفیت چاپی هم بر
    /// پایه‌ی آن ساخته شده.</item>
    /// </list>
    /// <para>
    /// <b>اینجا تنها جای این تصمیم است</b> — همان الگوی
    /// <see cref="SiteLocation.QrPayload"/>. روزی که سامانه‌ی استعلام ساخته شد،
    /// فقط همین متد عوض می‌شود و رندرر دست نمی‌خورد.
    /// </para>
    /// <para>
    /// <b>یکتایی:</b> شماره‌ی نقشه یک فیلد متنی دستی است؛ این کد آن را حمل
    /// می‌کند، یکتایی نمی‌سازد. دو پروژه می‌توانند شماره‌ی یکسان داشته باشند.
    /// </para>
    /// </remarks>
    public string? DrawingCodePayload() =>
        string.IsNullOrWhiteSpace(DrawingNumber) ? null : DrawingNumber.Trim();

    /// <summary>فیلد ۲۳ — تاریخ تأیید نقشه (شمسی، ورود دستی).</summary>
    public string? ApprovalDate { get; set; }

    /// <summary>فیلد ۲۴ — نام تأییدکننده.</summary>
    public string? ApproverName { get; set; }

    /// <summary>فیلد ۲۴ — تصویر مهر و امضای تأییدکننده.</summary>
    public EmbeddedImage ApproverStamp { get; set; } = new();

    /// <summary>فیلد ۲۶ — نام بازرس.</summary>
    public string? InspectorName { get; set; }

    /// <summary>کد بازرس — به‌درخواست کاربران، جدا از نام.</summary>
    public string? InspectorCode { get; set; }

    /// <summary>فیلد ۲۵ — تصویر مهر و امضای بازرس.</summary>
    public EmbeddedImage InspectorStamp { get; set; } = new();

    private List<InspectionRound> _inspections = InspectionRound.Normalize(null);

    /// <summary>
    /// صفحه‌ی دوم برگه — چهار نوبت «شرح اشکالات / تأییدیه» (۱۴۰۵/۰۸/۲۵).
    /// </summary>
    /// <remarks>
    /// همیشه دقیقاً چهار ردیف دارد (<see cref="InspectionRound.Normalize"/>). کلید
    /// تازه‌ای در <c>metadata</c> است، پس نقشه‌های قدیمی بی‌آن باز می‌شوند.
    /// </remarks>
    public List<InspectionRound> Inspections
    {
        get => _inspections;
        set => _inspections = InspectionRound.Normalize(value);
    }

    /// <summary>فیلد ۲۸ — شماره فیش بانکی.</summary>
    public string? BankReceiptNumber { get; set; }

    /// <summary>فیلد ۲۹ — نوع پروژه: توکار یا روکار.</summary>
    public InstallationType? Installation { get; set; }
}

/// <summary>نوع اجرای لوله‌کشی — فیلد ۲۹ کادر عنوان.</summary>
public enum InstallationType
{
    /// <summary>توکار</summary>
    Concealed,
    /// <summary>روکار</summary>
    Exposed
}
