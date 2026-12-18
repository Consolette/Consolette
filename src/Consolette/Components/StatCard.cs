
namespace Consolette;

/// <summary>One important number with its name, how it changed and how it moved. Put several into <see cref="Columns"/>.</summary>
public sealed partial class StatCard : UiBlock<StatCard>
{
    private readonly string _value;
    private double? _change;
    private bool _downIsGood;
    private double[] _trend = [];
    private string _note = string.Empty;
    private bool _expand;
    private StatCardStyle _style = StatCardStyles.Boxed;

    /// <summary>A card with a name and a value.</summary>
    public StatCard(string name, string value)
    {
        Title(name);
        _value = value ?? string.Empty;
    }

    /// <summary>A card with a name and a number.</summary>
    public StatCard(string name, double value) : this(name, RowKit.Number(value))
    {
    }

    /// <summary>The change in percent. Up is green and down is red, or the other way round, for example for errors.</summary>
    public StatCard Change(double percent, bool downIsGood = false)
    {
        (_change, _downIsGood) = (percent, downIsGood);
        return this;
    }

    /// <summary>The last values, drawn as a small line of bars.</summary>
    public StatCard Trend(params double[] values)
    {
        _trend = values ?? [];
        return this;
    }

    /// <summary>A short text at the bottom.</summary>
    public StatCard Note(string text)
    {
        _note = text ?? string.Empty;
        return this;
    }

    /// <summary>Applies a preset from <see cref="StatCardStyles"/>.</summary>
    public StatCard Style(StatCardStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Uses all the width it gets, for example in the cells of a <see cref="Grid"/>.</summary>
    public StatCard Expand(bool expand = true)
    {
        _expand = expand;
        return this;
    }

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        int around = _style.Frame is not null ? 4 : _style.Side is not null ? 2 : 0;
        int room = Math.Max(1, width - around);

        Row number = RowKit.Of(_value, theme.TextStyle.WithBold());
        if (_change is { } change)
        {
            Tone tone = change == 0 ? Tone.Muted : change > 0 != _downIsGood ? Tone.Success : Tone.Error;
            string arrow = change == 0 ? "" : change > 0 ? "▲ " : "▼ ";
            number.Put("  ", default).Put($"{arrow}{RowKit.Number(Math.Abs(change))}%", tone.Style(theme));
        }

        List<Row> note = _note.Length == 0 ? [] : RowKit.Wrap(_note, theme.MutedStyle, room);
        Row name = RowKit.Of(TitleText, _style.Frame is null ? theme.MutedStyle : theme.AccentStyle);
        // As wide as its content, but wide enough that a row of cards looks calm.
        int inner = _expand ? room : Math.Min(room, Math.Max(16, Math.Max(RowKit.Widest([number, .. note]), name.Columns() + (_style.Frame is null ? 0 : 2))));

        List<Row> rows = [number.Cut(inner)];
        if (_trend.Length > 0) rows.AddRange(Sparkline.Draw(_trend, inner, _style.Ascii ? SparklineStyles.Ascii : SparklineStyles.Bars, theme));
        rows.AddRange(note);
        if (_style.Frame is { } frame)
        {
            UiStyle? border = _style.ColoredEdge ? theme.AccentStyle.WithBold(false) : null;
            return RowKit.Frame(rows, inner + 4, frame, border, theme, name);
        }

        rows.Insert(0, name.Cut(inner));
        if (_style.Under is { } line) rows.Add(RowKit.Of(RowKit.Repeat(line, inner), theme.AccentStyle.WithBold(false)));
        return _style.Side is { } side ? [.. rows.Select(row => RowKit.Of(side + " ", theme.AccentStyle).Put(row))] : rows;
    }
}

/// <summary>The look of a <see cref="StatCard"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record StatCardStyle
{
    /// <summary>A frame around the card, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>The frame has the accent color.</summary>
    public bool ColoredEdge { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Side { get; init; }

    /// <summary>A line below the card, or null.</summary>
    public char? Under { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="StatCard"/>.</summary>
public static class StatCardStyles
{
    /// <summary>A rounded frame. The default.</summary>
    public static StatCardStyle Boxed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A heavy frame in the accent color.</summary>
    public static StatCardStyle Heavy { get; } = new() { Frame = PaneStyles.Heavy, ColoredEdge = true };

    /// <summary>A double frame.</summary>
    public static StatCardStyle Double { get; } = new() { Frame = PaneStyles.Double };

    /// <summary>A bar on the left.</summary>
    public static StatCardStyle Bar { get; } = new() { Side = '┃' };

    /// <summary>Only text.</summary>
    public static StatCardStyle Plain { get; } = new();

    /// <summary>A line below.</summary>
    public static StatCardStyle Underline { get; } = new() { Under = '━' };

    /// <summary>ASCII characters only.</summary>
    public static StatCardStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StatCardStyle> All { get; } = [Boxed, Heavy, Double, Bar, Plain, Underline, Ascii];
}
