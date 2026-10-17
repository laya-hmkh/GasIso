namespace GasISO.Domain.Commands;

/// <summary>یک تغییر برگشت‌پذیر روی سند.</summary>
public interface IUndoableCommand
{
    /// <summary>عنوان نمایشی برای منوی Undo/Redo.</summary>
    string Title { get; }
    void Execute();
    void Undo();
}

/// <summary>
/// پشته‌ی Undo/Redo. <b>هر</b> تغییر روی سند باید از این مسیر عبور کند.
/// </summary>
public sealed class UndoRedoStack
{
    private readonly Stack<IUndoableCommand> _undo = new();
    private readonly Stack<IUndoableCommand> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>
    /// تعداد فرمان‌های انجام‌شده. برای تشخیص «تغییر ذخیره‌نشده» کافی نیست که
    /// تنها یک پرچم نگه داریم، چون واگرد تا نقطه‌ی ذخیره باید سند را دوباره
    /// «ذخیره‌شده» بشمارد.
    /// </summary>
    public int Depth => _undo.Count;

    public string? NextUndoTitle => CanUndo ? _undo.Peek().Title : null;
    public string? NextRedoTitle => CanRedo ? _redo.Peek().Title : null;

    /// <summary>رویدادی برای تازه‌سازی UI و علامت‌گذاری سند به‌عنوان تغییریافته.</summary>
    public event EventHandler? Changed;

    public void Do(IUndoableCommand command)
    {
        command.Execute();
        _undo.Push(command);
        _redo.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var command = _undo.Pop();
        command.Undo();
        _redo.Push(command);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var command = _redo.Pop();
        command.Execute();
        _undo.Push(command);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// چند فرمان که با هم یک گام واگرد می‌سازند.
/// </summary>
/// <remarks>
/// <b>چرا لازم شد:</b> پاک‌کنِ کشیدنی و «پاک کردن همه» هرکدام ده‌ها حذف پشت سر
/// هم انجام می‌دهند. اگر هر حذف یک گام جدا در پشته بگذارد، کاربر باید ده‌ها بار
/// <c>Ctrl+Z</c> بزند تا یک حرکت ماوس را برگرداند — که عملاً یعنی برنگرداندن.
/// همان استدلالی که باعث شد فرمان جابه‌جایی در <b>پایان</b> کشیدن ثبت شود.
/// <para>
/// بازگردانی به ترتیب <b>وارونه</b> انجام می‌شود. برای حذف‌های مستقل فرقی
/// نمی‌کند، ولی برای فرمان‌های وابسته تنها ترتیب درست همین است و نباید به
/// استقلالِ امروزِ فرمان‌ها تکیه کرد.
/// </para>
/// </remarks>
public sealed class CompositeCommand : IUndoableCommand
{
    private readonly IReadOnlyList<IUndoableCommand> _steps;

    public CompositeCommand(string title, IEnumerable<IUndoableCommand> steps)
    {
        Title = title;
        _steps = steps.ToList();
    }

    public string Title { get; }

    /// <summary>تعداد گام‌ها — صفر یعنی چیزی برای انجام نیست.</summary>
    public int Count => _steps.Count;

    public void Execute()
    {
        foreach (var step in _steps) step.Execute();
    }

    public void Undo()
    {
        for (int i = _steps.Count - 1; i >= 0; i--) _steps[i].Undo();
    }
}

/// <summary>فرمان عمومی مبتنی بر دو عمل انجام و بازگردانی.</summary>
public sealed class DelegateCommand(string title, Action execute, Action undo) : IUndoableCommand
{
    public string Title { get; } = title;
    public void Execute() => execute();
    public void Undo() => undo();
}
