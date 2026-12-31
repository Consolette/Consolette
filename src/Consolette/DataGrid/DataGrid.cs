using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>
/// A table on the whole window that the user moves in, filters by typing and sorts with Ctrl+S. <see cref="Browse"/> only shows it,
/// <c>Ask()</c> returns the row that the user takes with Enter. The short ways are <c>UI.Browse(servers)</c> and <c>UI.Pick(servers)</c>.
/// <code>
/// Server server = new DataGrid&lt;Server&gt;(servers)
///     .Column("Name", s => s.Name)
///     .Column("CPU", s => s.Cpu, c => c.Format("0.0 '%'").ToneWhen(s => s.Cpu > 90, Tone.Error))
///     .Style(TableStyles.Rounded)
///     .Ask();
/// </code>
/// </summary>
public sealed class DataGrid<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> : GridPrompt<DataGrid<T>, T, T>
{
    private bool _browses, _viewOnly;

    /// <summary>A grid with one row for every item. Without <c>.Column(...)</c> it has a column for every public property.</summary>
    public DataGrid(IEnumerable<T> items, IInputReader? reader = null) : base(items, null, reader)
    {
    }

    /// <summary>A grid with a question or a title above it: <c>new DataGrid&lt;Server&gt;("Servers", servers)</c>.</summary>
    public DataGrid(StyledLine label, IEnumerable<T> items, IInputReader? reader = null) : base(items, label, reader)
    {
    }

    /// <summary>
    /// Nothing can be taken: Enter shows the details of the row, and there is no question mark. <see cref="Browse"/> does this by
    /// itself, so it is only for a grid on your own screen.
    /// </summary>
    public DataGrid<T> ViewOnly(bool viewOnly = true)
    {
        _viewOnly = viewOnly;
        return this;
    }

    /// <summary>
    /// Shows the data until the user presses q or Esc. Nothing is chosen. In a pipe, in a file and in a very simple terminal
    /// it prints a normal table.
    /// </summary>
    public void Browse(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using PromptTerminal? terminal = UI.Output.IsInteractive ? PromptTerminal.Open(Reader, pipeIsData: true, LabelText, cancellationToken) : null;
        if (terminal is null)
        {
            UI.Print(ToTable());
            return;
        }

        _browses = true;
        try
        {
            ((IQuestion)this).Restart();
            PromptLoop.Ask(this, terminal, cancellationToken);
        }
        finally
        {
            _browses = false;
        }
    }

    private bool IsLooking => _browses || _viewOnly;

    private protected override bool LeavesLine => base.LeavesLine && !IsLooking;

    // Somebody who only looks at data is not asked anything, so there is no question mark.
    private protected override PromptStyle OwnLook => IsLooking ? base.OwnLook with { Mark = string.Empty } : base.OwnLook;

    private protected override bool ClosesWithQ => IsLooking || base.ClosesWithQ;

    private protected override bool TakesWhileFiltering => !IsLooking || base.TakesWhileFiltering;

    private protected override string? NothingToAsk() => IsLooking ? null : base.NothingToAsk();

    private protected override void Take()
    {
        if (IsLooking) ToggleDetails();
        else base.Take();
    }

    private protected override bool EnterAnswers => !IsLooking && base.EnterAnswers;

    private protected override bool EnterShowsDetails => IsLooking;

    private protected override (string Key, string What)[] MainKeys =>
        IsLooking ? [("Enter", DetailsName), ("q", "close")] : [("Enter", "take"), ("Esc", "cancel")];

    private protected override int StartRow(Grown<T> items)
    {
        int row = HasDefault ? 0 : items.Length;
        IEqualityComparer<ValueTuple<T>> ids = Ids ?? EqualityComparer<ValueTuple<T>>.Default;
        while (row < items.Length && !ids.Equals(new(items[row]), new(DefaultValue!))) row++;
        return row < items.Length ? row : -1;
    }

    private protected override void DefaultChanged(T value) => Changed();

    private protected override bool TryRead([MaybeNullWhen(false)] out T answer, out string problem)
    {
        View view = Seen;
        int row = view.Current;
        answer = row < 0 ? default : view.Rows.Items[row];
        problem = row >= 0 ? string.Empty : view.Rows.Items.Length == 0 ? NoData : Said("Press Esc to see all rows");
        return row >= 0;
    }

    private protected override Row Describe(T answer, UiTheme theme) => RowKit.Of(NameOf(answer), theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        string? problem = Find(line, out int row);
        if (problem is null) GoToRow(row);
        return problem;
    }
}
