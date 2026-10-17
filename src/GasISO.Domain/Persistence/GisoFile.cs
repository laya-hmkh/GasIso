using System.Text.Json;
using System.Text.Json.Serialization;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;

namespace GasISO.Domain.Persistence;

/// <summary>خطای خواندن یا نوشتن فایل نقشه — پیام آن مستقیماً به کاربر نمایش داده می‌شود.</summary>
public sealed class GisoFileException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>
/// خواندن و نوشتن فایل نقشه با پسوند <c>.giso</c>.
/// </summary>
/// <remarks>
/// قالب، JSON خوانا با شماره‌ی نسخه است تا نقشه‌های قدیمی همیشه قابل باز شدن بمانند.
/// <para>
/// <b>فایل مرجع خودش است:</b> مشخصات مصرف‌کننده‌ها (کد، نام، ظرفیت) داخل فایل ذخیره
/// می‌شوند، نه فقط ارجاع به کاتالوگ. دلیلش این است که نقشه‌ی تأییدشده باید سال‌ها بعد
/// هم دقیقاً همان سایزها را بازتولید کند، حتی اگر کاتالوگ استاندارد بعداً اصلاح شود.
/// </para>
/// </remarks>
public static class GisoFile
{
    /// <summary>پسوند استاندارد فایل نقشه.</summary>
    public const string Extension = ".giso";

    /// <summary>فیلتر گفتگوی باز/ذخیره در ویندوز.</summary>
    public const string DialogFilter = "نقشه‌ی GasISO (*.giso)|*.giso|همه‌ی فایل‌ها (*.*)|*.*";

    /// <summary>نسخه‌ی قالب فایل که این نگارش می‌نویسد.</summary>
    public const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // فارسی بدون escape ذخیره شود تا فایل با چشم خوانا بماند.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        // مقادیر enum به‌صورت نام ذخیره می‌شوند نه عدد؛ در غیر این صورت
        // جابه‌جا شدن ترتیب اعضا، فایل‌های قدیمی را بی‌صدا خراب می‌کند.
        Converters = { new JsonStringEnumConverter() }
    };

    // ==================== نوشتن ====================

    /// <summary>نوشتن سند روی دیسک.</summary>
    /// <remarks>
    /// <b>هر شکستی اینجا به <see cref="GisoFileException"/> تبدیل می‌شود.</b>
    /// پیش‌تر فقط خطاهای ورودی/خروجی گرفته می‌شدند و خطای سریال‌سازی از لای دست
    /// رد می‌شد: یک گره با مختصات <c>NaN</c> کافی بود تا
    /// <c>System.Text.Json</c> یک <c>ArgumentException</c> بدهد که هیچ‌کس
    /// نمی‌گرفت، و چون ذخیره‌ی خودکار روی تایمر است، دیالوگ کرش هر دو دقیقه
    /// یک بار بالا می‌آمد. ذخیره‌ی فایل نباید هیچ استثنای ناشناخته‌ای بیرون بدهد.
    /// </remarks>
    public static void Save(string path, GisoDocument document)
    {
        var temp = path + ".tmp";
        try
        {
            var dto = ToDto(document);
            // نوشتن در فایل موقت و سپس جابه‌جایی، تا قطع برق وسط ذخیره
            // نقشه‌ی قبلی را خراب نکند.
            File.WriteAllText(temp, JsonSerializer.Serialize(dto, Options));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CleanUp(temp);
            throw new GisoFileException($"ذخیره‌ی فایل ناموفق بود:\n{ex.Message}", ex);
        }
        catch (Exception ex)
        {
            CleanUp(temp);
            throw new GisoFileException(
                "ذخیره‌ی فایل ناموفق بود: نقشه مقداری دارد که در فایل جا نمی‌شود.\n" +
                "معمولاً یعنی طول یا مساحتی نامعتبر وارد شده است.\n" +
                $"جزئیات فنی: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// برداشتن فایل موقت پس از شکست، تا کنار نقشه‌ی کاربر زباله نماند.
    /// خودِ این پاک‌سازی هرگز نباید خطای اصلی را بپوشاند.
    /// </summary>
    private static void CleanUp(string temp)
    {
        try { if (File.Exists(temp)) File.Delete(temp); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static DocumentDto ToDto(GisoDocument doc) => new()
    {
        FormatVersion = CurrentFormatVersion,
        SavedAtUtc = DateTime.UtcNow,
        Metadata = doc.Metadata,
        View = doc.View,
        Nodes = doc.Network.Nodes.Select(n => new NodeDto
        {
            Id = n.Id,
            X = n.Position.X,
            Y = n.Position.Y,
            Z = n.Position.Z,
            Kind = n.Kind,
            Tag = n.Tag,
            // صفر نوشته نمی‌شود تا فایل‌های بدون جابه‌جایی برچسب شلوغ نشوند.
            TagOffsetX = n.TagOffsetX == 0 ? null : n.TagOffsetX,
            TagOffsetY = n.TagOffsetY == 0 ? null : n.TagOffsetY,
            Consumer = n.Consumer is null ? null : new ConsumerDto
            {
                Code = n.Consumer.Code,
                NameFa = n.Consumer.NameFa,
                Demand = n.Consumer.Demand
            }
        }).ToList(),
        PlanElements = doc.Plan.Elements.Select(e => new PlanElementDto
        {
            Id = e.Id,
            Kind = e.Kind,
            X1 = e.Start.X, Y1 = e.Start.Y,
            X2 = e.End.X, Y2 = e.End.Y,
            // null نوشته نمی‌شود (DefaultIgnoreCondition)، پس خطوطی که رنگ
            // دلخواه ندارند فایل را شلوغ نمی‌کنند.
            ColorHex = e.ColorHex
        }).ToList(),
        PlanLabels = doc.Plan.Labels.Select(l => new PlanLabelDto
        {
            Id = l.Id,
            X = l.Position.X, Y = l.Position.Y,
            Text = l.Text
        }).ToList(),
        PlanSymbols = doc.Plan.Symbols.Select(y => new PlanSymbolDto
        {
            Id = y.Id,
            Kind = y.Kind,
            X = y.Position.X, Y = y.Position.Y
        }).ToList(),
        Pipes = doc.Network.Pipes.Select(p => new PipeDto
        {
            Id = p.Id,
            FromId = p.From.Id,
            ToId = p.To.Id,
            OverrideSize = p.OverrideSize?.Key
        }).ToList()
    };

    // ==================== خواندن ====================

    /// <param name="sizeCatalog">
    /// کاتالوگ سایزها، برای بازسازی سایز دستی کاربر. سایزهای محاسبه‌شده ذخیره
    /// نمی‌شوند و پس از بارگذاری باید دوباره محاسبه گردند.
    /// </param>
    public static GisoDocument Load(string path, IReadOnlyList<PipeSize> sizeCatalog)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GisoFileException($"خواندن فایل ناموفق بود:\n{ex.Message}", ex);
        }

        DocumentDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<DocumentDto>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new GisoFileException(
                $"فایل معتبر نیست یا آسیب دیده است:\n{ex.Message}", ex);
        }

        if (dto is null)
            throw new GisoFileException("فایل خالی است.");

        // JSON معتبر ولی بی‌ربط (مثلاً خروجی یک ابزار دیگر) پیش‌تر به‌صورت یک
        // نقشه‌ی خالی باز می‌شد و کاربر فکر می‌کرد محتوای فایلش پریده است.
        // هر فایل GasISO دست‌کم نسخه‌ی قالب دارد؛ نبودش یعنی فایل مال ما نیست.
        if (dto.FormatVersion < 1)
            throw new GisoFileException(
                "این فایل، نقشه‌ی GasISO نیست.\n" +
                "ساختارش خوانده شد ولی نسخه‌ی قالب ندارد.");

        if (dto.FormatVersion > CurrentFormatVersion)
            throw new GisoFileException(
                $"این فایل با نگارش تازه‌تری از GasISO ساخته شده " +
                $"(نسخه‌ی قالب {dto.FormatVersion}، این نگارش تا {CurrentFormatVersion}).\n" +
                "لطفاً برنامه را به‌روزرسانی کنید.");

        return FromDto(dto, sizeCatalog);
    }

    private static GisoDocument FromDto(DocumentDto dto, IReadOnlyList<PipeSize> sizeCatalog)
    {
        var network = new GasNetwork();
        var byId = new Dictionary<Guid, Node>();
        var warnings = new List<string>();

        foreach (var n in dto.Nodes)
        {
            var node = new Node
            {
                Id = n.Id,
                Position = new Point3(n.X, n.Y, n.Z),
                Kind = n.Kind,
                Tag = n.Tag,
                TagOffsetX = n.TagOffsetX ?? 0,
                TagOffsetY = n.TagOffsetY ?? 0,
                Consumer = n.Consumer is null
                    ? null
                    : new ConsumerType(n.Consumer.Code, n.Consumer.NameFa, n.Consumer.Demand)
            };

            // شناسه‌ی تکراری، لوله‌ها را به گره‌ی اشتباه وصل می‌کند: فرهنگ byId
            // فقط آخرین گره با آن شناسه را نگه می‌دارد، پس نقشه بی‌صدا کج می‌شود.
            // چنین فایلی دستکاری‌شده یا خروجی یک ابزار ثالث است و باز کردنش
            // نتیجه‌ی قابل اعتمادی نمی‌دهد.
            if (!byId.TryAdd(node.Id, node))
                throw new GisoFileException(
                    "فایل ناسازگار است: دو گره شناسه‌ی یکسان دارند " +
                    $"({node.Id}).\nلوله‌ها به گره‌ی درست وصل نمی‌شوند.");

            network.AddNode(node);
        }

        var unknownSizes = new HashSet<string>();
        foreach (var p in dto.Pipes)
        {
            if (!byId.TryGetValue(p.FromId, out var from) ||
                !byId.TryGetValue(p.ToId, out var to))
                throw new GisoFileException(
                    "فایل ناسازگار است: لوله‌ای به گره‌ای اشاره دارد که وجود ندارد.");

            // شناسه‌ی اصلی لوله حفظ می‌شود، نه اینکه شناسه‌ی تازه ساخته شود.
            var pipe = new Pipe { Id = p.Id, From = from, To = to };
            if (p.OverrideSize is not null)
            {
                pipe.OverrideSize = sizeCatalog.FirstOrDefault(s => s.Key == p.OverrideSize);

                // سایز دستی، تصمیم آگاهانه‌ی مهندس است. اگر کلیدش را نشناسیم
                // نمی‌توانیم بازسازی‌اش کنیم، ولی نباید بی‌صدا دورش بیندازیم.
                if (pipe.OverrideSize is null) unknownSizes.Add(p.OverrideSize);
            }
            network.Add(pipe);
        }

        if (unknownSizes.Count > 0)
            warnings.Add(
                $"سایز دستی {unknownSizes.Count} لوله شناخته نشد " +
                $"({string.Join("، ", unknownSizes.Order())}) و به سایز محاسبه‌شده برگشت.");

        var plan = new BuildingPlan();
        foreach (var e in dto.PlanElements)
            plan.Add(new PlanElement
            {
                Id = e.Id,
                Kind = e.Kind,
                Start = new Point2(e.X1, e.Y1),
                End = new Point2(e.X2, e.Y2),
                ColorHex = e.ColorHex
            });
        foreach (var l in dto.PlanLabels)
            plan.Add(new PlanLabel
            {
                Id = l.Id,
                Position = new Point2(l.X, l.Y),
                Text = l.Text
            });
        foreach (var y in dto.PlanSymbols)
            plan.Add(new PlanSymbol
            {
                Id = y.Id,
                Kind = y.Kind,
                Position = new Point2(y.X, y.Y)
            });

        // وضعیت نما تنها بخشی از فایل بود که هیچ نگهبانی نداشت؛ scale صفر یا
        // NaN مختصات بوم را به بی‌نهایت می‌برد و کرش دوره‌ای می‌ساخت.
        var view = dto.View ?? new ViewState();
        view.Sanitize();

        var metadata = dto.Metadata ?? new ProjectMetadata();

        // نقشه‌های ساخته‌شده پیش از ادغام، «مهر مالک» را در کلید جداگانه دارند.
        // اینجا تنها قیف ورود سند است، پس مهاجرت همین یک جا کافی است و باز
        // کردن، بازیابی خودکار و خط فرمان همگی از آن می‌گذرند.
        metadata.MergeLegacyImages();

        return new GisoDocument
        {
            Network = network,
            Plan = plan,
            Metadata = metadata,
            View = view,
            Warnings = warnings
        };
    }

    // ==================== قالب روی دیسک ====================
    // این DTOها قالب فایل را از مدل دامنه جدا نگه می‌دارند، تا تغییر مدل
    // به‌صورت ناخواسته فایل‌های قدیمی را از کار نیندازد.

    private sealed class DocumentDto
    {
        public int FormatVersion { get; set; }
        public DateTime SavedAtUtc { get; set; }
        public ProjectMetadata? Metadata { get; set; }
        public ViewState? View { get; set; }
        public List<NodeDto> Nodes { get; set; } = [];
        public List<PipeDto> Pipes { get; set; } = [];
        public List<PlanElementDto> PlanElements { get; set; } = [];
        public List<PlanLabelDto> PlanLabels { get; set; } = [];

        // نمادهای پلان پس از نسخه‌ی اول اضافه شدند. فهرست خالیِ پیش‌فرض یعنی
        // نقشه‌های قدیمی که این کلید را ندارند بدون تغییر رفتار باز می‌شوند و
        // formatVersion دست نمی‌خورد — همان قاعده‌ی TagOffset و ColorHex.
        public List<PlanSymbolDto> PlanSymbols { get; set; } = [];
    }

    private sealed class PlanSymbolDto
    {
        public Guid Id { get; set; }

        // با نام ذخیره می‌شود نه عدد (JsonStringEnumConverter)، پس جابه‌جا شدن
        // ترتیب اعضای PlanSymbolKind نقشه‌های قدیمی را خراب نمی‌کند.
        public PlanSymbolKind Kind { get; set; }

        public double X { get; set; }
        public double Y { get; set; }
    }

    private sealed class PlanElementDto
    {
        public Guid Id { get; set; }
        public PlanElementKind Kind { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }

        // رنگ دلخواه خط پس از نسخه‌ی اول اضافه شد. چون nullable است، فایل‌های
        // قدیمی که این کلید را ندارند بدون تغییر رفتار باز می‌شوند و خطوطشان
        // رنگ پیش‌فرض نوعشان را می‌گیرند — همان قاعده‌ی TagOffset.
        public string? ColorHex { get; set; }
    }

    private sealed class PlanLabelDto
    {
        public Guid Id { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; } = "";
    }

    private sealed class NodeDto
    {
        public Guid Id { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public NodeKind Kind { get; set; }
        public string? Tag { get; set; }

        // آفست برچسب پس از نسخه‌ی اول اضافه شد. چون نوعش nullable است، فایل‌های
        // قدیمی که این کلید را ندارند بدون تغییر رفتار باز می‌شوند.
        public double? TagOffsetX { get; set; }
        public double? TagOffsetY { get; set; }

        public ConsumerDto? Consumer { get; set; }
    }

    private sealed class ConsumerDto
    {
        public string Code { get; set; } = "";
        public string NameFa { get; set; } = "";
        public double Demand { get; set; }
    }

    private sealed class PipeDto
    {
        public Guid Id { get; set; }
        public Guid FromId { get; set; }
        public Guid ToId { get; set; }
        public string? OverrideSize { get; set; }
    }
}
