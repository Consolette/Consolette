using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>Shows how much of a task is done.</summary>
public sealed class ProgressBar : UiBlock<ProgressBar>
{
    private const string Eighths = "▏▎▍▌▋▊▉█";

    private ProgressBarStyle _style = ProgressBarStyles.Default;
    private string _label = string.Empty;
    private double _progress;
    private double _max = 100;

    // Null: the preset decides.
    private char? _fillChar;
    private char? _emptyChar;
    private bool? _showPercentage;
    private UiStyle? _fillStyle;
    private UiStyle? _emptyStyle;
    private UiStyle? _labelStyle;

    public double Progress { get => _progress; set => _progress = Math.Clamp(value, 0, Max); }
    public double Max { get => _max; set => _max = Math.Max(1, value); }
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public char FillChar { get => _fillChar ?? _style.FillChar ?? '█'; set => _fillChar = value; }
    public char EmptyChar { get => _emptyChar ?? _style.EmptyChar ?? '░'; set => _emptyChar = value; }
    public bool ShowPercentage { get => _showPercentage ?? _style.ShowPercentage; set => _showPercentage = value; }

    /// <summary>Where the bar is when it does not use the whole width.</summary>
    public TextAlignment Alignment { get; private set; } = TextAlignment.Left;

    /// <summary>Applies a preset from <see cref="ProgressBarStyles"/>. What is set by a With method still wins.</summary>
    public ProgressBar Style(ProgressBarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    public ProgressBar Align(TextAlignment alignment)
    {
        Alignment = alignment;
        return this;
    }

    public ProgressBar WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public ProgressBar WithMax(double max)
    {
        Max = max;
        return this;
    }

    public ProgressBar WithFillChar(char fillChar)
    {
        FillChar = fillChar;
        return this;
    }

    public ProgressBar WithEmptyChar(char emptyChar)
    {
        EmptyChar = emptyChar;
        return this;
    }

    public ProgressBar WithFillStyle(UiStyle style)
    {
        _fillStyle = style;
        return this;
    }

    public ProgressBar WithEmptyStyle(UiStyle style)
    {
        _emptyStyle = style;
        return this;
    }

    public ProgressBar WithLabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return this;
    }

    public ProgressBar WithShowPercentage(bool showPercentage)
    {
        ShowPercentage = showPercentage;
        return this;
    }

    public void Advance(double amount = 1) => Progress += amount;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        double part = Math.Clamp(Progress / Max, 0, 1);
        UiStyle text = _labelStyle ?? theme.TextStyle;

        // The bar needs a few columns. In a very narrow window first the label gets shorter, then the number goes.
        string percent = ShowPercentage && width >= 9 ? $"{Math.Floor(part * 100):0}%".PadLeft(5) : "";
        int room = width - percent.Length - 5;
        string label = _label.Length == 0 || room < Math.Min(3, _label.Length) ? "" : Rows.Shorten(_label, room);
        Row row = Rows.Of(label.Length == 0 ? "" : label + " ", text);
        AddBar(row, width - row.Columns() - percent.Length, part, theme);
        return [row.Put(percent, text).Aligned(width, Alignment)];
    }

    private void AddBar(Row row, int columns, double part, UiTheme theme)
    {
        UiStyle fill = _fillStyle ?? FillFor(theme);
        UiStyle empty = _emptyStyle ?? theme.MutedStyle.WithForeground(_style.EmptyColor ?? theme.Muted);
        if (!_style.Smooth || _fillChar is not null)
        {
            int filled = (int)(columns * part);
            row.Put(Rows.Repeat(FillChar, filled), fill).Put(Rows.Repeat(EmptyChar, columns - filled), empty);
            return;
        }

        int eighths = (int)(columns * 8 * part);
        string bar = Rows.Repeat('█', eighths / 8) + (eighths % 8 > 0 ? Eighths[eighths % 8 - 1] : "");
        row.Put(bar, fill).Put(Rows.Repeat(EmptyChar, columns - bar.Length), empty);
    }

    private UiStyle FillFor(UiTheme theme)
    {
        UiColor color = _style.FillColor ?? (_style.Tone == Tone.Default ? theme.Accent : _style.Tone.Color(theme));
        return UiStyle.Plain.WithForeground(color).WithBold(_style.Bold).WithDim(_style.Dim);
    }

    /// <summary>Draws the bar into one row of the buffer.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, 1);
}
