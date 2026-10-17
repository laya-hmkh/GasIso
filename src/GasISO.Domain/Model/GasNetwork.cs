namespace GasISO.Domain.Model;

/// <summary>
/// شبکه‌ی لوله‌کشی گاز به‌صورت یک درخت با ریشه‌ی علمک.
/// مسئول استخراج <c>L</c> (دورترین نقطه مصرف) و <c>Q</c> تجمعی هر پاره‌لوله.
/// </summary>
public sealed class GasNetwork
{
    private readonly List<Node> _nodes = [];
    private readonly List<Pipe> _pipes = [];

    public IReadOnlyList<Node> Nodes => _nodes;
    public IReadOnlyList<Pipe> Pipes => _pipes;

    /// <summary>گره علمک — ریشه‌ی درخت. اگر بیش از یکی باشد، اولی.</summary>
    public Node? ServiceInlet => _nodes.FirstOrDefault(n => n.Kind == NodeKind.ServiceInlet);

    /// <summary>
    /// شمار علمک‌های نقشه. بیشتر از یکی یعنی نقشه بیش از یک ریشه دارد.
    /// </summary>
    /// <remarks>
    /// یک نقشه‌ی گاز ساختمانی دقیقاً یک انشعاب از شبکه‌ی شهری دارد. اگر کاربر
    /// دو علمک بگذارد، اولی ریشه می‌شود و کل شاخه‌ی دومی <b>جدا افتاده</b> شمرده
    /// می‌شود و بی‌سایز می‌ماند. اخطارِ «گره جدا افتاده» درست است ولی علت را
    /// نمی‌گوید، و کاربر دنبال گره‌ی سرگردانی می‌گردد که وجود ندارد.
    /// </remarks>
    public int ServiceInletCount => _nodes.Count(n => n.Kind == NodeKind.ServiceInlet);

    public Node AddNode(Node node) { _nodes.Add(node); return node; }

    public Pipe AddPipe(Node from, Node to)
    {
        var pipe = new Pipe { From = from, To = to };
        _pipes.Add(pipe);
        return pipe;
    }

    /// <summary>افزودن یک لوله‌ی موجود — برای بازگردانی (Undo/Redo) که باید هویت شیء حفظ شود.</summary>
    public void Add(Pipe pipe)
    {
        if (!_pipes.Contains(pipe)) _pipes.Add(pipe);
    }

    public void Remove(Pipe pipe) => _pipes.Remove(pipe);

    /// <summary>حذف گره به‌همراه همه‌ی لوله‌های متصل به آن.</summary>
    public void Remove(Node node)
    {
        _pipes.RemoveAll(p => p.From == node || p.To == node);
        _nodes.Remove(node);
    }

    /// <summary>لوله‌های متصل به یک گره.</summary>
    public IEnumerable<Pipe> PipesAt(Node node) =>
        _pipes.Where(p => p.From == node || p.To == node);

    /// <summary>آیا شبکه خالی است؟</summary>
    public bool IsEmpty => _nodes.Count == 0;

    public void Clear() { _pipes.Clear(); _nodes.Clear(); }

    /// <summary>
    /// نمایه‌ی مجاورت: برای هر گره، لوله‌های متصل به آن و سرِ دیگرشان.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم شد:</b> نسخه‌ی پیشین برای هر گره کل فهرست لوله‌ها را
    /// می‌پیماید، پس هر پیمایش کامل <c>O(گره × لوله)</c> می‌شود. تا وقتی
    /// پیمایش بازگشتی بود و در حدود ۳۰۰۰ لوله پشته سرریز می‌کرد، این هزینه
    /// هیچ‌وقت دیده نمی‌شد. با حلقه‌ای شدن پیمایش، سقف پشته برداشته شد و همین
    /// هزینه‌ی درجه‌دوم جای آن نشست — یعنی کرش با قفل شدن رابط کاربری عوض می‌شد،
    /// که برای کاربر بدتر است.
    /// <para>
    /// یک بار ساخته می‌شود و در همان پیمایش استفاده می‌شود؛ نگه داشته نمی‌شود تا
    /// با تغییر شبکه کهنه نشود. ساختش <c>O(لوله)</c> است.
    /// </para>
    /// </remarks>
    private Dictionary<Guid, List<(Pipe Pipe, Node Other)>> BuildAdjacency()
    {
        var map = new Dictionary<Guid, List<(Pipe, Node)>>(_nodes.Count);

        foreach (var node in _nodes) map[node.Id] = [];

        foreach (var pipe in _pipes)
        {
            if (map.TryGetValue(pipe.From.Id, out var fromList))
                fromList.Add((pipe, pipe.To));

            // لوله‌ی خودحلقه نباید دو بار شمرده شود.
            if (pipe.From.Id != pipe.To.Id && map.TryGetValue(pipe.To.Id, out var toList))
                toList.Add((pipe, pipe.From));
        }
        return map;
    }

    /// <summary>
    /// طول مسیر از علمک تا دورترین نقطه‌ی مصرف، به سانتی‌متر.
    /// این همان <c>L</c> است که برای <b>همه‌ی شاخه‌ها</b> استفاده می‌شود.
    /// </summary>
    /// <remarks>
    /// <b>روی همان درخت پوشایی راه می‌رود که بار از آن عبور می‌کند</b> — یعنی
    /// لوله‌های حلقه‌بند کنار گذاشته می‌شوند، دقیقاً مثل
    /// <see cref="ComputeCumulativeDemands"/>.
    /// <para>
    /// پیش‌تر این پیمایش گراف <b>کامل</b> را می‌دید. روی نقشه‌ی حلقه‌دار یعنی
    /// <c>L</c> از میان‌بری حساب می‌شد که بار هرگز از آن رد نمی‌شود: در یک حلقه‌ی
    /// دور ساختمان، <c>L</c> برابر ۱۱ متر گزارش می‌شد در حالی که بار ۳۱٫۵ متر راه
    /// می‌رفت. ردیف جدول کوتاه‌تر انتخاب می‌شد، ظرفیت‌های آن ردیف بزرگ‌ترند، و
    /// <b>کل نقشه یک سایز کوچک‌تر</b> چاپ می‌شد — یعنی در جهت ناایمن، خلاف
    /// تضمینی که روش طولانی‌ترین مسیر قرار است بدهد. فیلد ۱۵ کادر عنوان هم
    /// همین عدد را چاپ می‌کند، پس غلط بودنش روی سند مهرشده می‌نشست.
    /// </para>
    /// <para>
    /// تست نگهبان: <c>CycleDetectionTests.LongestRun_IgnoresTheCycleShortcut</c>.
    /// </para>
    /// </remarks>
    public double LongestRunCm()
    {
        var root = ServiceInlet ?? throw new InvalidOperationException(
            "شبکه علمک ندارد؛ نقطه‌ی شروع (ServiceInlet) تعریف نشده است.");

        // لوله‌های حلقه‌بند همان‌طور که در ComputeCumulativeDemands کنار گذاشته
        // می‌شوند، اینجا هم کنار می‌روند — وگرنه L از میان‌بری حساب می‌شود که
        // بار هرگز از آن عبور نمی‌کند.
        var cycleIds = PipesFormingCycles().Select(p => p.Id).ToHashSet();

        var adjacency = BuildAdjacency();
        double farthest = 0;
        var visited = new HashSet<Guid> { root.Id };
        var stack = new Stack<(Node Node, double Dist)>();
        stack.Push((root, 0));

        while (stack.Count > 0)
        {
            var (node, dist) = stack.Pop();
            if (node.Kind == NodeKind.Consumer && dist > farthest) farthest = dist;

            foreach (var (pipe, next) in adjacency[node.Id])
            {
                if (cycleIds.Contains(pipe.Id)) continue;
                if (!visited.Add(next.Id)) continue;
                stack.Push((next, dist + pipe.LengthCm));
            }
        }
        return farthest;
    }

    /// <summary>
    /// محاسبه‌ی بار تجمعی پایین‌دست هر پاره‌لوله و ثبت آن در
    /// <see cref="Pipe.CumulativeDemand"/>. بدون ضریب هم‌زمانی — جمع ساده.
    /// هم‌زمان مشخص می‌کند کدام لوله‌ها روی مسیر علمک تا کنتورند
    /// (<see cref="Pipe.IsServiceLine"/>): لوله‌ای که در زیردرختِ پایین‌دستش
    /// کنتور باشد، یعنی کنتور بعد از آن می‌آید.
    /// </summary>
    /// <remarks>
    /// <b>چرا حلقه‌ای است و نه بازگشتی:</b> نسخه‌ی پیشین بازگشتی بود و به ازای هر
    /// لوله یک قاب پشته می‌گرفت. روی نقشه‌ی زنجیره‌ای، جایی بین ۲۹۳۷ و ۳۰۰۰ لوله
    /// پشته سرریز می‌کرد. <c>StackOverflowException</c> در دات‌نت قابل گرفتن
    /// نیست: نه <c>try/catch</c> جلویش را می‌گیرد، نه <c>CrashHandler</c> فرصت
    /// نوشتن لاگ دارد، نه ذخیره‌ی خودکار اجرا می‌شود — پنجره بی‌هیچ پیامی ناپدید
    /// می‌شود و کار ذخیره‌نشده‌ی کاربر می‌رود. حالا مصرف پشته ثابت است و فقط
    /// حافظه‌ی هیپ با اندازه‌ی شبکه بالا می‌رود.
    /// <para>
    /// <b>روش:</b> دو گذر. گذر اول شبکه را از علمک کشف می‌کند و برای هر گره
    /// «لوله‌ی بالادست»ش را نگه می‌دارد. چون گره‌ی پدر همیشه پیش از فرزندانش وارد
    /// فهرست کشف می‌شود، پیمودن همان فهرست <b>از آخر به اول</b> تضمین می‌کند هر
    /// گره پس از همه‌ی فرزندانش پردازش شود — همان ترتیبی که بازگشتِ post-order
    /// می‌داد، بدون پشته‌ی فراخوانی.
    /// </para>
    /// </remarks>
    public void ComputeCumulativeDemands()
    {
        var root = ServiceInlet ?? throw new InvalidOperationException(
            "شبکه علمک ندارد؛ نقطه‌ی شروع (ServiceInlet) تعریف نشده است.");

        foreach (var pipe in _pipes)
        {
            pipe.CumulativeDemand = 0;
            pipe.IsServiceLine = false;
        }

        // لوله‌های حلقه‌بند از پیمایش کنار گذاشته می‌شوند تا آنچه می‌ماند دقیقاً
        // یک درخت باشد.
        //
        // <b>این کنار گذاشتن عمدی و لازم است.</b> اگر حلقه را «هرجا که پیمایش
        // رسید» ببریم، لوله‌ای که بار نمی‌گیرد به ترتیب کشف بستگی پیدا می‌کند و
        // با لوله‌ای که SizeNetwork بی‌سایز می‌گذارد یکی نمی‌ماند. آن‌وقت یک لوله
        // بی‌دلیل بی‌سایز می‌شود و لوله‌ی دیگری با Q=۰ سایز می‌گیرد — یعنی همان
        // ½ اینچ دروغین، فقط روی لوله‌ای دیگر. هر دو سمت باید از یک درخت پوشا
        // استفاده کنند، و مرجعش همین است.
        var cycleIds = PipesFormingCycles().Select(p => p.Id).ToHashSet();

        // ---- گذر اول: کشف ----
        var adjacency = BuildAdjacency();
        var visited = new HashSet<Guid> { root.Id };
        var order = new List<Node>(_nodes.Count);
        var upstream = new Dictionary<Guid, Pipe>(_nodes.Count);
        var stack = new Stack<Node>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            order.Add(node);

            foreach (var (pipe, child) in adjacency[node.Id])
            {
                if (cycleIds.Contains(pipe.Id)) continue;
                if (!visited.Add(child.Id)) continue;
                upstream[child.Id] = pipe;
                stack.Push(child);
            }
        }

        // ---- گذر دوم: جمع از برگ به سمت ریشه ----
        var demand = new Dictionary<Guid, double>(order.Count);
        var hasMeter = new Dictionary<Guid, bool>(order.Count);
        foreach (var node in order)
        {
            demand[node.Id] = node.Kind == NodeKind.Consumer ? node.Consumer?.Demand ?? 0 : 0;
            hasMeter[node.Id] = node.Kind == NodeKind.Meter;
        }

        for (int i = order.Count - 1; i >= 0; i--)
        {
            var node = order[i];
            if (!upstream.TryGetValue(node.Id, out var pipe)) continue;   // ریشه

            pipe.CumulativeDemand = demand[node.Id];
            pipe.IsServiceLine = hasMeter[node.Id];

            var parent = pipe.From == node ? pipe.To : pipe.From;
            demand[parent.Id] += demand[node.Id];
            hasMeter[parent.Id] |= hasMeter[node.Id];
        }
    }

    /// <summary>
    /// گره‌هایی که از علمک قابل دسترسی نیستند.
    /// </summary>
    /// <remarks>
    /// یک شاخه‌ی جدا افتاده خرابی خاموش می‌سازد: پیمایش بار از علمک به آن نمی‌رسد،
    /// پس <see cref="Pipe.CumulativeDemand"/> صفر می‌ماند و همه‌ی لوله‌هایش
    /// کوچک‌ترین سایز را می‌گیرند. نقشه سایزخورده به نظر می‌رسد ولی غلط است، و
    /// چون گره‌ی سرگردان معمولاً روی نقطه‌ی موجود می‌افتد، با چشم دیده نمی‌شود.
    /// معمول‌ترین راه ساخته شدنش، لغزیدن کلیکِ شروعِ ترسیم از گره‌ی مقصد است.
    /// </remarks>
    public IReadOnlyList<Node> NodesDisconnectedFromInlet()
    {
        var reachable = ReachableFromInlet();
        if (reachable is null) return [];
        return _nodes.Where(n => !reachable.Contains(n.Id)).ToList();
    }

    /// <summary>
    /// لوله‌هایی که شبکه را از حالت درخت خارج می‌کنند — یعنی حلقه می‌سازند.
    /// </summary>
    /// <remarks>
    /// <b>چرا این لازم است:</b> پیمایش بار (<see cref="Walk"/>) با یک مجموعه‌ی
    /// <c>visited</c> کار می‌کند و فرض می‌گیرد شبکه درخت است. اگر حلقه‌ای بسته شود،
    /// لوله‌ای که دوم کشف می‌شود هرگز بار نمی‌گیرد و <c>Q = ۰</c> می‌ماند؛ بعد
    /// کوچک‌ترین سایز جدول را می‌گیرد و با رنگ استاندارد ½ اینچ روی برگه‌ی A3
    /// چاپ می‌شود. <b>یک عدد غلط که کاملاً درست به نظر می‌رسد</b> — بدترین دسته‌ی
    /// خرابی برای نقشه‌ای که مهر و امضا می‌شود.
    /// <para>
    /// و حلقه اتفاق نادری نیست: هر دو ابزار ترسیم عمداً می‌سازندش. در
    /// <c>MainWindow.Precise</c> اگر انتهای لوله زیر نیم سانتی‌متر به گره‌ای برسد
    /// به همان گره وصل می‌شود، و در <c>PipeTool</c> چسبیدن ۱۸ پیکسلی همین کار را
    /// می‌کند. پس تشخیص لازم است، نه جلوگیری.
    /// </para>
    /// <para>
    /// <b>روش:</b> در جنگلِ متصل به علمک، درخت یعنی <c>لوله = گره − ۱</c>. هر لوله‌ای
    /// که دو سرش از قبل در یک مؤلفه باشند، حلقه می‌بندد. با union-find ساده و در
    /// یک گذر پیدا می‌شوند. لوله‌های خودحلقه (دو سرِ یک گره) هم همین‌جا می‌افتند.
    /// </para>
    /// </remarks>
    public IReadOnlyList<Pipe> PipesFormingCycles()
    {
        var parent = new Dictionary<Guid, Guid>();

        Guid Find(Guid id)
        {
            if (!parent.TryGetValue(id, out var p)) { parent[id] = id; return id; }
            while (p != parent[p]) p = parent[p];
            parent[id] = p;   // فشرده‌سازی مسیر
            return p;
        }

        var cycles = new List<Pipe>();
        foreach (var pipe in _pipes)
        {
            var a = Find(pipe.From.Id);
            var b = Find(pipe.To.Id);
            if (a == b) cycles.Add(pipe);   // هر دو سر از قبل به هم وصل بودند
            else parent[a] = b;
        }
        return cycles;
    }

    /// <summary>آیا شبکه حلقه دارد؟</summary>
    public bool HasCycle => PipesFormingCycles().Count > 0;

    /// <summary>
    /// <b>همه‌ی</b> لوله‌هایی که روی یک حلقه می‌افتند — نه فقط لوله‌ای که آن را می‌بندد.
    /// </summary>
    /// <remarks>
    /// <b>چرا این جدا از <see cref="PipesFormingCycles"/> لازم شد:</b> union-find
    /// از هر حلقه فقط <b>یک</b> لوله را علامت می‌زند؛ بقیه‌ی لوله‌های همان حلقه
    /// وارد درخت پوشا می‌شوند. اگر گره‌ای از حلقه مصرف‌کننده‌ای زیرش نداشته باشد،
    /// در درخت به شاخه‌ی بن‌بست تبدیل می‌شود و لوله‌هایش <c>Q = ۰</c> می‌گیرند —
    /// آن‌وقت کوچک‌ترین ستون جدول را برمی‌دارند و <b>½ اینچِ مشکی</b> روی برگه‌ی
    /// A3 چاپ می‌شود، در حالی که فیزیکاً گاز همان مصرف‌کننده از آن‌ها می‌گذرد.
    /// همان «عدد غلطی که کاملاً درست به نظر می‌رسد» که این پروژه از آن پرهیز دارد.
    /// <para>
    /// <b>روش:</b> هر لوله‌ی غیردرختی (همان خروجی <see cref="PipesFormingCycles"/>)
    /// با مسیر درختی میان دو سرش یک <i>حلقه‌ی بنیادی</i> می‌سازد. با بالا رفتن از
    /// دو سر تا نیای مشترک، همه‌ی لوله‌های آن مسیر علامت می‌خورند. اجتماع این
    /// حلقه‌ها دقیقاً همان یال‌های غیرِ پُل گراف است.
    /// </para>
    /// <para>
    /// پیمایش <b>حلقه‌ای</b> است نه بازگشتی — همان قاعده‌ای که پس از سرریز پشته در
    /// <see cref="ComputeCumulativeDemands"/> برای کل این کلاس برقرار شد.
    /// </para>
    /// </remarks>
    public IReadOnlyList<Pipe> PipesOnCycles()
    {
        var closing = PipesFormingCycles();
        if (closing.Count == 0) return [];

        var closingIds = closing.Select(p => p.Id).ToHashSet();
        var adjacency = BuildAdjacency();

        // جنگل پوشا روی همه‌ی گره‌ها — نه فقط بخش متصل به علمک، چون شاخه‌ی جدا
        // افتاده هم می‌تواند حلقه داشته باشد.
        var parentPipe = new Dictionary<Guid, Pipe>(_nodes.Count);
        var parentNode = new Dictionary<Guid, Node>(_nodes.Count);
        var depth = new Dictionary<Guid, int>(_nodes.Count);
        var visited = new HashSet<Guid>();
        var stack = new Stack<Node>();

        foreach (var seed in _nodes)
        {
            if (!visited.Add(seed.Id)) continue;
            depth[seed.Id] = 0;
            stack.Push(seed);

            while (stack.Count > 0)
            {
                var node = stack.Pop();
                foreach (var (pipe, next) in adjacency[node.Id])
                {
                    if (closingIds.Contains(pipe.Id)) continue;
                    if (!visited.Add(next.Id)) continue;
                    parentPipe[next.Id] = pipe;
                    parentNode[next.Id] = node;
                    depth[next.Id] = depth[node.Id] + 1;
                    stack.Push(next);
                }
            }
        }

        var onCycle = new HashSet<Guid>(closingIds);
        var result = new List<Pipe>(closing);

        foreach (var pipe in closing)
        {
            // خودحلقه مسیری ندارد؛ خودش تنها عضو حلقه‌اش است.
            if (pipe.From.Id == pipe.To.Id) continue;

            var u = pipe.From;
            var v = pipe.To;

            // دو سر را تا هم‌عمق شدن بالا می‌بریم، بعد با هم تا نیای مشترک.
            while (depth[u.Id] > depth[v.Id]) Climb(ref u);
            while (depth[v.Id] > depth[u.Id]) Climb(ref v);
            while (u.Id != v.Id) { Climb(ref u); Climb(ref v); }
        }

        return result;

        void Climb(ref Node node)
        {
            if (!parentPipe.TryGetValue(node.Id, out var up)) return;
            if (onCycle.Add(up.Id)) result.Add(up);
            node = parentNode[node.Id];
        }
    }

    /// <summary>
    /// شناسه‌ی گره‌هایی که از علمک قابل دسترسی‌اند، یا <c>null</c> اگر علمکی نیست.
    /// </summary>
    public HashSet<Guid>? ReachableFromInlet()
    {
        var root = ServiceInlet;
        if (root is null) return null;

        var adjacency = BuildAdjacency();
        var reachable = new HashSet<Guid> { root.Id };
        var stack = new Stack<Node>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            foreach (var (_, next) in adjacency[stack.Pop().Id])
                if (reachable.Add(next.Id)) stack.Push(next);
        }
        return reachable;
    }

    /// <summary>آیا شبکه کنتوری دارد؟ بدون کنتور، قید حداقل ۱ اینچ قابل اعمال نیست.</summary>
    public bool HasMeter => _nodes.Any(n => n.Kind == NodeKind.Meter);

    /// <summary>
    /// مجموع طول لوله‌ها به تفکیک سایز، <b>به ترتیب صعودی سایز</b> —
    /// ورودی فیلد ۸ کادر عنوان و لیست متریال.
    /// </summary>
    /// <remarks>
    /// <b>چرا فهرست مرتب و نه فرهنگ:</b> پیش‌تر خروجی یک
    /// <c>IReadOnlyDictionary&lt;string, double&gt;</c> بود و رندرر کادر عنوان
    /// با <c>OrderBy(kv =&gt; kv.Key)</c> مرتبش می‌کرد — یعنی مرتب‌سازی
    /// <b>الفبایی روی رشته</b>، نه بر حسب اینچ. ترتیب چاپ‌شده روی هر برگه این
    /// می‌شد:
    /// <c>1 1/2" · 1 1/4" · 1" · 1/2" · 2 1/2" · 2" · 3" · 3/4" · 4"</c> —
    /// نیم‌اینچ وسط جدول و سه‌چهارم نزدیک آخر.
    /// <para>
    /// حالا ترتیب از <see cref="PipeSize.Order"/> می‌آید، یعنی از همان کاتالوگ
    /// <c>data/pipe-sizes.json</c> که موتور سایزبندی از آن ستون انتخاب می‌کند.
    /// خودِ <see cref="PipeSize"/> برگردانده می‌شود نه فقط کلیدش، تا رندرر برای
    /// نوار رنگ هم به جدول جداگانه‌ای نیاز نداشته باشد.
    /// </para>
    /// </remarks>
    public IReadOnlyList<(PipeSize Size, double LengthCm)> TotalLengthBySizeCm() =>
        _pipes.Where(p => p.EffectiveSize is not null)
              .GroupBy(p => p.EffectiveSize!)
              .OrderBy(g => g.Key.Order)
              .Select(g => (g.Key, g.Sum(p => p.LengthCm)))
              .ToList();

    /// <summary>مجموع کل متراژ لوله‌کشی به سانتی‌متر — فیلد ۳ کادر عنوان.</summary>
    public double TotalLengthCm() => _pipes.Sum(p => p.LengthCm);

    /// <summary>تعداد هر نوع مصرف‌کننده — ورودی فیلد ۱۸ کادر عنوان.</summary>
    public IReadOnlyDictionary<string, int> ConsumerCounts() =>
        _nodes.Where(n => n.Kind == NodeKind.Consumer && n.Consumer is not null)
              .GroupBy(n => n.Consumer!.Code)
              .ToDictionary(g => g.Key, g => g.Count());
}
