namespace Consolette;

/// <summary>What <see cref="UI.Time(StyledLine, Action)"/> shows: a counter while the work runs, then one line with the time.</summary>
internal sealed class TimedWork
{
    private readonly UiOutput _output = UI.Output;
    private readonly LiveStage? _stage;
    private readonly StyledLine _text;
    private readonly Part _part;
    private readonly ChildWatch _others;
    private StyledLine? _last;
    private bool _ended, _hasFailed;

    public TimedWork(StyledLine text)
    {
        _text = text ?? string.Empty;
        Counter = new TimeCounter(_text);
        _part = new Part(this);
        _stage = _output.Stage;
        if (_stage is null) _output.Print(UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" ").Append(_text), wide: true);
        else _stage.Begin(_part, _output);
        _others = ChildWatch.Begin();
    }

    public TimeCounter Counter { get; }

    /// <summary>The work is over. The line looks like the one of every other work, whatever look the counter has.</summary>
    public void End(Exception? error)
    {
        if (_ended) return;
        _others.End();
        _ended = true;
        Counter.Stop();
        (StyledLine text, StatusLevel level) = LiveStatus.Ending(_text, _text, error);
        (_last, _hasFailed) = (text, level == StatusLevel.Error);
        UiComponent last = new StatusIndicator().Style(StatusStyles.Letters).Show(text.Copy().Muted((text.IsEmpty ? "" : "  ") + WorkText.Took(Counter.Elapsed)), level);
        if (Counter.LapList() is { } laps) last = new Stack(last, laps);
        if (_stage is null) _output.Print(last, wide: true);
        else _stage.End(_part, last.RowsFor);
    }

    private sealed class Part(TimedWork work) : LivePart
    {
        internal override TabState Tab => new(TabState.Moving, 0);

        internal override string Doing => (work._last ?? work._text).PlainText;

        internal override bool HasFailed => work._hasFailed;

        internal override List<Row> Rows(int width, int height)
        {
            TimeCounter counter = work.Counter;
            List<Row> rows = counter.RowsFor(width);
            // The window is too low for all laps. The last ones say most, and at the end all of them are written.
            int laps = counter.Laps.Count, over = Math.Min(rows.Count - height, laps);
            if (over > 0) rows.RemoveRange(Math.Max(0, rows.Count - laps), over); // another thread may add a lap in this moment
            return rows;
        }
    }
}
