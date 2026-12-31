using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Shows how much of a task is done: <c>new ProgressBar("Copying", 60).Style(ProgressBarStyles.Gradient).Print()</c>.
/// For a bar that moves use <c>UI.Progress</c>.
/// </summary>
public sealed partial class ProgressBar : UiBlock<ProgressBar>
{
    private ProgressBarStyle _style = ProgressBarStyles.Solid;
    private string _label;
    private double _progress; // what somebody said. It can be more than Total, because Max can come later.
    private TextAlignment _alignment = TextAlignment.Left;
    private bool _noEnd;

    // Null: the look decides.
    private char? _fill, _empty;
    private bool? _showPercentage;
    private UiStyle? _fillStyle, _emptyStyle, _labelStyle;

    /// <summary>A bar with a text in front of it.</summary>
    public ProgressBar(StyledLine? label = null, double value = 0)
    {
        _label = label.Plain();
        Progress = value;
    }

    /// <summary>What is done, from 0 to <see cref="Total"/>.</summary>
    public double Progress
    {
        get => Math.Min(_progress, Total);
        set
        {
            _progress = double.IsNaN(value) ? 0 : Math.Clamp(value, 0, double.MaxValue);
            Wake();
        }
    }

    private protected override Lock Gate { get; } = new();

    /// <summary>The value of a full bar. 100, if you do not change it.</summary>
    public double Total { get; private set; } = 100;

    /// <summary>Sets what is done.</summary>
    public ProgressBar Value(double value)
    {
        Progress = value;
        return this;
    }

    /// <summary>Sets the value of a full bar.</summary>
    public ProgressBar Max(double total)
    {
        Total = total > 0 ? total : 1;
        return Redrawn();
    }

    /// <summary>For work of which nobody knows the end: a piece of the bar moves from side to side in a live picture and in a window.</summary>
    public ProgressBar NoEnd(bool unknown = true)
    {
        _noEnd = unknown;
        return Redrawn();
    }

    /// <summary>Adds finished work.</summary>
    public ProgressBar Advance(double amount = 1)
    {
        lock (Gate) Progress = _progress + amount; // several threads can do a part of the work
        return this;
    }

    /// <summary>Sets the text in front of the bar.</summary>
    public ProgressBar Label(StyledLine label)
    {
        _label = label.Plain();
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="ProgressBarStyles"/>. What is set one by one still wins.</summary>
    public ProgressBar Style(ProgressBarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Says where the text and the bar stand when they do not need the whole width.</summary>
    public ProgressBar Align(TextAlignment alignment)
    {
        _alignment = alignment;
        return Redrawn();
    }

    /// <summary>Sets the character of the finished part.</summary>
    public ProgressBar Fill(char glyph)
    {
        _fill = glyph;
        return Redrawn();
    }

    /// <summary>Sets the character of the open part.</summary>
    public ProgressBar Empty(char glyph)
    {
        _empty = glyph;
        return Redrawn();
    }

    /// <summary>Sets the style of the finished part.</summary>
    public ProgressBar FillStyle(UiStyle style)
    {
        _fillStyle = style;
        return Redrawn();
    }

    /// <summary>Sets the style of the open part.</summary>
    public ProgressBar EmptyStyle(UiStyle style)
    {
        _emptyStyle = style;
        return Redrawn();
    }

    /// <summary>Sets the style of the text.</summary>
    public ProgressBar LabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return Redrawn();
    }

    /// <summary>Shows or hides the percent number.</summary>
    public ProgressBar Percent(bool show = true)
    {
        _showPercentage = show;
        return Redrawn();
    }

    internal override void WriteData(DataWriter data) => data.Value(_noEnd ? null : Progress);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        double part = Math.Clamp(Progress / Total, 0, 1);
        UiStyle text = _labelStyle ?? theme.TextStyle;

        // The bar needs a few columns. In a very narrow window first the label gets shorter, then the number goes.
        string percent = (_showPercentage ?? _style.ShowPercentage) && !_noEnd && width >= 9 ? $"{Math.Floor(part * 100 + 1e-9):0}%".PadLeft(5) : "";
        int room = width - percent.Length - 5;
        string label = _label.Length == 0 || room < Math.Min(3, _label.Length) ? "" : RowKit.Shorten(_label, room);
        Row row = RowKit.Of(label.Length == 0 ? "" : label + " ", text);
        row.Put(BarRow(width - row.Columns() - percent.Length, _noEnd ? null : part, _noEnd ? Motion.Time() ?? default : default, theme));
        return [row.Put(percent, _style.Quiet ? theme.MutedStyle : text).Aligned(width, _alignment)];
    }

    /// <summary>Only the bar with its ends. Without a part it is a piece that moves with the time.</summary>
    internal Row BarRow(int columns, double? part, TimeSpan time, UiTheme theme, double failed = 0, double skipped = 0)
    {
        int ends = columns >= 6 ? _style.Open.Length + _style.Close.Length : 0;
        var row = new Row();
        if (ends > 0) row.Put(_style.Open, theme.MutedStyle);
        row.Put(part is { } known ? Bar(columns - ends, known, theme, failed, skipped) : Moving(columns - ends, time, theme));
        if (ends > 0) row.Put(_style.Close, theme.MutedStyle);
        return row;
    }

    /// <summary>A piece as long as a quarter of the bar goes from left to right, again and again.</summary>
    private Row Moving(int columns, TimeSpan time, UiTheme theme)
    {
        int length = Math.Max(1, columns / 4), way = columns + length;
        int end = (int)((time.TotalSeconds / 1.6 * way + length) % way);
        int from = Math.Max(0, end - length), to = Math.Min(columns, Math.Max(end, from));
        string full = RowKit.Repeat(_fill ?? _style.Fill, columns);
        UiColor color = _style.Tone == Tone.Default ? theme.Accent : _style.Tone.Color(theme);
        Row piece = _style.Paint == ChartPaint.Gradient && _fillStyle is null
            ? RowKit.Paint(full[from..to], theme.Gradient, default, from, columns)
            : RowKit.Of(full[from..to], _fillStyle ?? UiStyle.Plain.Color(color).Dim(_style.Quiet));
        UiStyle open = _emptyStyle ?? (_style.Trough ? UiStyle.Plain.On(theme.Surface) : theme.BorderStyle);
        char empty = _empty ?? _style.Empty;
        return RowKit.Of(RowKit.Repeat(empty, from), open)
            .Put(_style.Trough && _emptyStyle is null ? piece.On(theme.Surface) : piece)
            .Put(RowKit.Repeat(empty, columns - to), open);
    }

    private Row Bar(int columns, double part, UiTheme theme, double failed, double skipped)
    {
        string full = (_fill ?? _style.Fill).ToString();
        string ends = _fill is null ? _style.Ends : string.Empty;
        // Only a finished task shows a full bar, so the length is rounded down.
        double length = Math.Floor(part * columns * (ends.Length + 1) + 1e-9) / (ends.Length + 1);
        string done = BarChart.Fill(length, full, ends, part < 1 ? _style.Tip : string.Empty, atLeastOne: false);
        (int left, int bad) = (0, 0);
        if (failed > 0 || skipped > 0)
        {
            // Every piece that is not zero has at least one cell, and the good ones get the rest.
            int cells = (int)length;
            bad = Math.Min(Cells(failed), cells);
            left = Math.Min(Cells(skipped), cells - bad);
            done = RowKit.Repeat(full[0], cells - bad - left);
        }

        Row row;
        if (_style.Paint == ChartPaint.Gradient && _fillStyle is null) row = RowKit.Paint(done, theme.Gradient, default, 0, columns);
        else
        {
            UiColor color = _style.Paint == ChartPaint.ByValue ? Gradient.Traffic.Reversed().At(part)
                : _style.Tone == Tone.Default ? theme.Accent : _style.Tone.Color(theme);
            UiStyle style = _fillStyle ?? UiStyle.Plain.Color(color).Dim(_style.Quiet);
            row = RowKit.Of(done, style);
        }

        if (left + bad > 0)
        {
            // Without colors the pieces have signs of their own.
            bool signs = PlainText.IsActive, ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
            row.Put(RowKit.Repeat(signs ? '~' : full[0], left), theme.MutedStyle);
            row.Put(RowKit.Repeat(!signs ? full[0] : ascii ? 'x' : '×', bad), UiStyle.Plain.Color(theme.Error));
        }

        int free = columns - CharacterWidth.Width(done) - left - bad;
        UiStyle open = _emptyStyle ?? (_style.Trough ? UiStyle.Plain.On(theme.Surface) : theme.BorderStyle);
        if (_style.Trough && _emptyStyle is null) row = row.On(theme.Surface);
        return row.Put(RowKit.Repeat(_empty ?? _style.Empty, free), open);

        int Cells(double piece) => piece <= 0 ? 0 : Math.Max(1, (int)Math.Round(piece * columns));
    }

    /// <summary>Draws the bar into one row of the buffer.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, 1);
}
