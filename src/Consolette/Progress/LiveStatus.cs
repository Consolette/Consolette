namespace Consolette;

/// <summary>
/// A spinner with a text, for work of which nobody knows the end. <see cref="Ok"/>, <see cref="Error"/> or
/// <see cref="Warn"/> write one line that stays, with the time it took. A new <see cref="Text"/> after that begins the
/// next step. A question that is asked meanwhile takes the place of the spinner until it is answered.
/// </summary>
public sealed class LiveStatus : IDisposable
{
    private readonly UiOutput _output = UI.Output;
    private readonly LiveStage? _stage;
    private readonly Lock _lock = new();
    private readonly OutputLog _log = new();
    private readonly ChildWatch _others;
    private Part? _part;
    private StyledLine _text, _first; // _first: the one that the step began with
    private StyledLine? _last; // the word about how it went
    private SpinnerStyle _spinner = SpinnerStyles.Dots;
    private StatusStyle _look = StatusStyles.Letters;
    private EndSigns? _signs;
    private bool _showsTime = true, _said, _disposed, _leavesNothing, _hasFailed;
    private long _began;

    internal LiveStatus(StyledLine text)
    {
        _text = _first = text;
        _stage = _output.Stage;
        Begin();
        _others = ChildWatch.Begin();
    }

    // ------------------------------------------------------------------ while it runs

    /// <summary>
    /// Changes the text. After <see cref="Ok"/> or <see cref="Error"/> it begins the next step. <c>UI.Status("Restoring", s => …)</c> ends
    /// with its first text and the whole time, when the work did not say how it went.
    /// </summary>
    public LiveStatus Text(StyledLine text)
    {
        lock (_lock)
        {
            _text = text;
            if (_disposed) return this;
            if (_part is null) Begin();
            else if (_stage is null) WriteBegin(); // a pipe gets every text once
        }

        return this;
    }

    /// <summary>
    /// Adds a line of output. The last ones stand below the text in a quiet color. They go away when the work is done; after
    /// <see cref="Error"/> all of them are shown.
    /// </summary>
    public LiveStatus Log(StyledLine text)
    {
        _log.Add(text);
        return this;
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/> to the spinner.</summary>
    public LiveStatus Spinner(SpinnerStyle style)
    {
        _spinner = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>
    /// Shows your own icons one after the other: <c>status.Spinner("◐", "◓", "◑", "◒")</c>. They can be signs, emoji or words. For another
    /// speed or color there is <see cref="SpinnerStyle.From"/>.
    /// </summary>
    public LiveStatus Spinner(params string[] icons) => Spinner(SpinnerStyle.From(icons));

    /// <summary>
    /// Sets your own icons for the end: <c>status.Signs("🎉", "🚧", "💥")</c>. Leave out what should stay as it is:
    /// <c>status.Signs(error: "💥")</c>.
    /// </summary>
    public LiveStatus Signs(string? ok = null, string? warn = null, string? error = null)
    {
        _signs = new EndSigns(ok, warn, error);
        return this;
    }

    /// <summary>Applies a look from <see cref="StatusStyles"/> to the line at the end.</summary>
    public LiveStatus Style(StatusStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Shows or hides the time. It is shown when nothing is said.</summary>
    public LiveStatus ShowTime(bool show = true)
    {
        _showsTime = show;
        return this;
    }

    /// <summary>
    /// Removes the spinner at the end, also after <c>UI.Status("Loading", work)</c>. Without this a line says how it went. What
    /// <see cref="Ok"/>, <see cref="Error"/> and <see cref="Warn"/> write stays.
    /// </summary>
    public LiveStatus LeaveNothing(bool nothing = true)
    {
        _leavesNothing = nothing;
        return this;
    }

    /// <summary>Writes a text or a component above the spinner. <c>UI.Say</c> and <c>Console.WriteLine</c> go there too.</summary>
    public void Say(UiComponent component) => _output.Print(component ?? throw new ArgumentNullException(nameof(component)));

    /// <summary>Takes the spinner away until the result is disposed, for example to start another program.</summary>
    public IDisposable Pause() => _stage is null ? NoPause.Instance : Loan.Begin(_output);

    // ------------------------------------------------------------------ how it went

    /// <summary>Says that it went well. Without a text the last one stays.</summary>
    public void Ok(StyledLine? text = null) => End(text, StatusLevel.Success);

    /// <summary>Says that it went wrong.</summary>
    public void Error(StyledLine? text = null) => End(text, StatusLevel.Error);

    /// <summary>Says that something needs attention.</summary>
    public void Warn(StyledLine? text = null) => End(text, StatusLevel.Warning);

    /// <summary>Ends the spinner. Without a word about how it went nothing stays on the screen.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            if (_part is not null) _stage?.End(_part, _ => []);
            _part = null;
        }
    }

    /// <summary>The work is over: says how it went when the work did not do it.</summary>
    internal void Close(Exception? error)
    {
        _others.End();
        bool open;
        lock (_lock) open = (_part is not null || !_said) && !(_leavesNothing && _stage is not null); // a pipe keeps every line
        if (open)
        {
            (StyledLine text, StatusLevel level) = Ending(_first, _text, error);
            End(text, level);
        }

        Dispose();
    }

    /// <summary>The line at the end of work that did not say itself how it went. <paramref name="last"/> is its last text.</summary>
    internal static (StyledLine Text, StatusLevel Level) Ending(StyledLine first, StyledLine last, Exception? error) => error switch
    {
        null => (first, StatusLevel.Success), // the last text is only the end of the work, and the time is the one of all
        OperationCanceledException => (UI.Line(Said($"{last.PlainText} was cancelled")), StatusLevel.Warning),
        _ => (UI.Line(last).Text(": " + error.Message), StatusLevel.Error),
    };

    private void Begin()
    {
        _began = _output.Clock.GetTimestamp();
        (_first, _last, _hasFailed) = (_text, null, false);
        _part = new Part(this);
        if (_stage is null) WriteBegin();
        else _stage.Begin(_part, _output);
    }

    private void WriteBegin() => _output.Print(UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" ").Append(_text), wide: true);

    private TimeSpan Elapsed => _output.Clock.GetElapsedTime(_began);

    private void End(StyledLine? text, StatusLevel level)
    {
        lock (_lock)
        {
            if (_disposed) return;
            (_last, _hasFailed) = (text ?? _text, level == StatusLevel.Error);
            StyledLine line = _last.Copy();
            if (_showsTime && _part is not null) line.Muted("  " + WorkText.Took(Elapsed));
            UiComponent last = new StatusIndicator().Style(EndSigns.Put(_signs, _look, SignRoom)).Show(line, level);
            if (level == StatusLevel.Error && !_log.IsEmpty) last = new Stack(last, _log.Whole(indent: 2));
            if (_part is not null && _stage is not null) _stage.End(_part, last.RowsFor);
            else _output.Print(last, wide: true);
            _part = null;
            _said = true;
            _log.Clear();
        }
    }

    /// <summary>
    /// The columns of the sign at the end: as many as an emoji of the spinner had, so that the text does not jump. A word or a long bar
    /// leaves no gap behind.
    /// </summary>
    private int SignRoom => _stage is not null && !_spinner.IsLostIn(ThemeManager.Current) && _spinner.Room == 2 ? 2 : 0;

    private sealed class Part(LiveStatus status) : LivePart
    {
        internal override TabState Tab => new(TabState.Moving, 0);

        internal override string Doing => (status._last ?? status._text).PlainText;

        internal override bool HasFailed => status._hasFailed;

        internal override List<Row> Rows(int width, int height)
        {
            UiTheme theme = ThemeManager.Current;
            TimeSpan time = status.Elapsed;
            Row sign = status._spinner.Row(time, theme).Pad(status._signs?.Room ?? 0);
            int indent = sign.Columns() + 1;
            Row text = status._text.Row(theme, theme.TextStyle);
            // For short work a time is only noise.
            if (status._showsTime && time.TotalSeconds >= 2) text.Put("  " + WorkText.Clock(time), theme.MutedStyle);
            bool fits = width >= indent + 4;
            if (!fits && indent > 3) indent = 0; // the text says more than a word or a long bar that moves
            List<Row> rows = !fits && indent > 0 ? [sign.Cut(width)] : TextLayout.Wrap(text, width - indent);
            if (fits)
                rows = [.. rows.Select((row, i) => i == 0 ? new Row(sign).Put(" ", default).Put(row) : RowKit.Of(RowKit.Space(indent), default).Put(row))];
            rows.AddRange(status._log.Tail(Math.Min(OutputLog.Few, height - rows.Count), width - indent, theme).Indented(indent));
            return status._spinner.Ascii || theme.Glyphs == ThemeGlyphs.Ascii ? rows.ConvertAll(RowKit.ToAscii) : rows;
        }
    }
}
