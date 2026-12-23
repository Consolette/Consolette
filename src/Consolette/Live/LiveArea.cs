namespace Consolette;

/// <summary>
/// A picture that is drawn again and again at the same place: <c>UI.Live(live => live.Show(...))</c>. It follows the
/// size of the window, and everything else that is written meanwhile goes above it.
/// </summary>
public sealed class LiveArea : IDisposable
{
    private readonly UiOutput _output = UI.Output;
    private readonly LiveStage? _stage;
    private readonly Part _part;
    private volatile UiComponent? _shown;
    private bool _leavesNothing, _ended;

    internal LiveArea(UiComponent? first = null)
    {
        _shown = first;
        _part = new Part(this);
        _stage = _output.Stage;
        _stage?.Begin(_part, _output);
    }

    /// <summary>
    /// Shows this component instead of the one before. Can be called from any thread and as often as you like, it
    /// never waits for the terminal.
    /// </summary>
    public void Show(UiComponent component) => _shown = component ?? throw new ArgumentNullException(nameof(component));

    /// <summary>Writes a line with tags above the picture. <c>UI.Say</c> and <c>Console.WriteLine</c> go there too.</summary>
    public void Say(MarkupText text) => _output.Print(UI.Markup(text));

    /// <summary>Writes a line with tags above the picture.</summary>
    public void Say(string text) => _output.Print(UI.Markup(text));

    /// <summary>Writes a component above the picture.</summary>
    public void Say(UiComponent component) => _output.Print(component ?? throw new ArgumentNullException(nameof(component)));

    /// <summary>Takes the picture away until the result is disposed, for example to start another program.</summary>
    public IDisposable Pause() => _stage?.Pause() ?? NoPause.Instance;

    /// <summary>Removes the picture at the end. Without this the last one stays.</summary>
    public LiveArea LeaveNothing()
    {
        _leavesNothing = true;
        return this;
    }

    /// <summary>Ends it. The last picture stays on the screen; a pipe or a file gets only this one.</summary>
    public void Dispose()
    {
        if (_ended) return;
        _ended = true;
        UiComponent? last = _leavesNothing ? null : _shown;
        if (_stage is not null) _stage.End(_part, width => Part.Draw(last, width, Math.Max(1, _output.Size.Height - 1)));
        else if (last is not null) _output.Print(last);
    }

    /// <summary>
    /// True while a picture between the lines of the program asks if it gets the whole window. A log takes the height of its area, but alone it
    /// does not need a window.
    /// </summary>
    [field: ThreadStatic]
    internal static bool IsAsking { get; private set; }

    private sealed class Part(LiveArea area) : LivePart
    {
        internal override List<Row> Rows(int width, int height)
        {
            List<Row> rows = Draw(area._shown, width, height);
            int hidden = rows.Count - height + 1;
            if (hidden <= 1) return rows;
            // The window is too low. At the end all of it is written, and then the user can go up to the first rows.
            rows.RemoveRange(height - 1, hidden);
            if (height > 1) rows.Add(RowKit.Of($"… {hidden} more rows", ThemeManager.Current.MutedStyle).Cut(width));
            return rows;
        }

        /// <summary>A screen layout gets the window, everything else is as high as it needs.</summary>
        public static List<Row> Draw(UiComponent? shown, int width, int room) =>
            shown is null ? [] : WantsWindow(shown) ? shown.Fill(width, room) : shown.RowsFor(width);

        private static bool WantsWindow(UiComponent shown)
        {
            try
            {
                IsAsking = true;
                return shown.WantsHeight;
            }
            finally
            {
                IsAsking = false;
            }
        }
    }
}

/// <summary>What Pause returns when nothing moves anyway.</summary>
internal sealed class NoPause : IDisposable
{
    public static NoPause Instance { get; } = new();

    public void Dispose()
    {
    }
}
