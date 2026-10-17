using GasISO.Domain.Geometry;
using GasISO.Domain.Model;

namespace GasISO.Domain.Commands;

/// <summary>افزودن یک پاره‌لوله، همراه با گره‌ی انتهایی تازه در صورت نیاز.</summary>
public sealed class AddPipeCommand : IUndoableCommand
{
    private readonly GasNetwork _network;
    private readonly Node? _newNode;
    private readonly Pipe _pipe;

    /// <param name="newNode">گره تازه‌ای که باید ساخته شود؛ اگر به گره‌ی موجود وصل می‌شویم null.</param>
    public AddPipeCommand(GasNetwork network, Node from, Node to, Node? newNode)
    {
        _network = network;
        _newNode = newNode;
        _pipe = new Pipe { From = from, To = to };
    }

    public string Title => "افزودن لوله";

    public void Execute()
    {
        if (_newNode is not null) _network.AddNode(_newNode);
        _network.Add(_pipe);
    }

    public void Undo()
    {
        _network.Remove(_pipe);
        if (_newNode is not null) _network.Remove(_newNode);
    }
}

/// <summary>حذف یک گره به‌همراه لوله‌های متصل به آن.</summary>
public sealed class DeleteNodeCommand(GasNetwork network, Node node) : IUndoableCommand
{
    private readonly List<Pipe> _removedPipes = [];

    public string Title => "حذف گره";

    public void Execute()
    {
        _removedPipes.Clear();
        _removedPipes.AddRange(network.PipesAt(node));
        network.Remove(node);
    }

    public void Undo()
    {
        network.AddNode(node);
        foreach (var pipe in _removedPipes) network.Add(pipe);
    }
}

/// <summary>حذف یک پاره‌لوله.</summary>
public sealed class DeletePipeCommand(GasNetwork network, Pipe pipe) : IUndoableCommand
{
    public string Title => "حذف لوله";
    public void Execute() => network.Remove(pipe);
    public void Undo() => network.Add(pipe);
}

/// <summary>تغییر نوع گره — مثلاً تبدیل یک اتصال ساده به کنتور یا مصرف‌کننده.</summary>
public sealed class SetNodeKindCommand : IUndoableCommand
{
    private readonly Node _node;
    private readonly NodeKind _newKind;
    private readonly ConsumerType? _newConsumer;
    private readonly string? _newTag;
    private readonly NodeKind _oldKind;
    private readonly ConsumerType? _oldConsumer;
    private readonly string? _oldTag;

    public SetNodeKindCommand(Node node, NodeKind kind, ConsumerType? consumer, string? tag)
    {
        _node = node;
        _newKind = kind; _newConsumer = consumer; _newTag = tag;
        _oldKind = node.Kind; _oldConsumer = node.Consumer; _oldTag = node.Tag;
    }

    public string Title => "تغییر نوع گره";

    public void Execute()
    {
        _node.Kind = _newKind;
        _node.Consumer = _newConsumer;
        _node.Tag = _newTag;
    }

    public void Undo()
    {
        _node.Kind = _oldKind;
        _node.Consumer = _oldConsumer;
        _node.Tag = _oldTag;
    }
}

/// <summary>جابه‌جایی یک گره.</summary>
public sealed class MoveNodeCommand(Node node, Point3 from, Point3 to) : IUndoableCommand
{
    public string Title => "جابه‌جایی گره";
    public void Execute() => node.Position = to;
    public void Undo() => node.Position = from;
}

/// <summary>جابه‌جایی برچسب یک گره نسبت به خودش.</summary>
public sealed class MoveNodeTagCommand(
    Node node, double fromX, double fromY, double toX, double toY) : IUndoableCommand
{
    public string Title => "جابه‌جایی برچسب";

    public void Execute()
    {
        node.TagOffsetX = toX;
        node.TagOffsetY = toY;
    }

    public void Undo()
    {
        node.TagOffsetX = fromX;
        node.TagOffsetY = fromY;
    }
}

/// <summary>
/// تعیین یا برداشتن سایز دستی یک لوله.
/// <c>null</c> یعنی بازگشت به سایز خودکارِ موتور سایزبندی.
/// </summary>
public sealed class SetPipeSizeCommand : IUndoableCommand
{
    private readonly Pipe _pipe;
    private readonly PipeSize? _newSize;
    private readonly PipeSize? _oldSize;

    public SetPipeSizeCommand(Pipe pipe, PipeSize? size)
    {
        _pipe = pipe;
        _newSize = size;
        _oldSize = pipe.OverrideSize;
    }

    public string Title => _newSize is null ? "بازگشت به سایز خودکار" : "تعیین سایز دستی";

    public void Execute() => _pipe.OverrideSize = _newSize;
    public void Undo() => _pipe.OverrideSize = _oldSize;
}
