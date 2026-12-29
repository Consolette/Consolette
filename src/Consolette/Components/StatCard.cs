namespace Consolette;

/// <summary>One important number with its name, how it changed and how it moved. Put several into <see cref="Columns"/>.</summary>
public sealed partial class StatCard : UiBlock<StatCard>
{
    private readonly StyledLine _value;
    private readonly Func<UiTheme, Row>? _time; // only its picture, so that a card with a text does not carry a counter
    private readonly double? _number;
    private double? _change;
    private bool _downIsGood;
    private StyledLine? _unit;
    private double[] _trend = [];
    private StyledLine? _note;
    private bool _expand;
    private StatCardStyle _style = StatCardStyles.Boxed;

    /// <summary>A card with a name and a value.</summary>
    public StatCard(StyledLine name, StyledLine value)
    {
        Title(name);
        _value = value.InOneRow();
    }

    /// <summary>A card with a name and a number.</summary>
    public StatCard(StyledLine name, double value) : this(name, RowKit.Number(value), value)
    {
    }

    /// <summary>A card with a name and a time that runs: <c>new StatCard("Up", new TimeCounter())</c>.</summary>
    public StatCard(StyledLine name, TimeCounter time) : this(name, string.Empty) => _time = (time ?? throw new ArgumentNullException(nameof(time))).Value;

    private StatCard(StyledLine name, StyledLine value, double number) : this(name, value) => _number = number;

    /// <summary>Writes a unit behind the value: "%", " MB".</summary>
    public StatCard Unit(StyledLine unit)
    {
        _unit = unit?.InOneRow();
        return this;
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
    public StatCard Note(StyledLine text)
    {
        _note = text;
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

    /// <summary>Good, bad or neither. A change from nothing, such as 5 / 0, is not a number and says neither.</summary>
    private Tone ChangeTone(double change) =>
        change == 0 || !double.IsFinite(change) ? Tone.Muted : change > 0 != _downIsGood ? Tone.Success : Tone.Error;

    /// <summary>The value and the change beside it. A part of a number would be another number: a change without room goes below the value, or away.</summary>
    private List<Row> Numbers(int room, UiTheme theme)
    {
        Row value = Value(_value, theme);
        if (value.Columns() > room && _number is { } number) value = Value(RowKit.Text(number, "short"), theme);
        if (_change is not { } change) return [value];
        string arrow = change == 0 ? "" : change > 0 ? "▲ " : "▼ ";
        Row text = RowKit.Of(double.IsFinite(change) ? $"{arrow}{RowKit.Number(Math.Abs(change))}%" : "–", ChangeTone(change).Style(theme));
        if (value.Columns() + 2 + text.Columns() <= room) return [value.Put("  ", default).Put(text)];
        return text.Columns() <= room ? [value, text] : [value];
    }

    private Row Value(StyledLine value, UiTheme theme)
    {
        UiStyle style = theme.TextStyle.Bold();
        Row row = _time?.Invoke(theme) ?? value.Row(theme, style);
        return _unit is null ? row : row.Put(_unit.Row(theme, style));
    }

    /// <summary>What the frame needs beside the content.</summary>
    private int Around => _style.Frame is not null ? 4 : _style.Side is not null ? 2 : 0;

    /// <summary>The least width with the whole value.</summary>
    internal int ValueWidth => Value(_value, ThemeManager.Current).Columns() + Around;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        int room = Math.Max(1, width - Around);

        List<Row> numbers = Numbers(room, theme);
        List<Row> note = _note is null || _note.IsEmpty ? [] : _note.Layout(room, theme.MutedStyle);
        Row name = TitleRow(theme, _style.Frame is null ? theme.MutedStyle : theme.AccentStyle);
        // As wide as its content, but wide enough that a row of cards looks calm.
        int inner = _expand ? room : Math.Min(room, Math.Max(16, Math.Max(RowKit.Widest([.. numbers, .. note]), name.Columns() + (_style.Frame is null ? 0 : 2))));

        List<Row> rows = [.. numbers.Select(row => row.Cut(inner))];
        if (_trend.Length > 0) rows.AddRange(Sparkline.Draw(_trend, inner, _style.Ascii ? SparklineStyles.Ascii : SparklineStyles.Bars, theme));
        rows.AddRange(note);
        if (_style.Frame is { } frame)
        {
            UiStyle? border = _style.ColoredEdge ? theme.AccentStyle.Bold(false) : null;
            return RowKit.Frame(rows, inner + 4, frame, border, theme, name);
        }

        rows.Insert(0, name.Cut(inner));
        if (_style.Under is { } line) rows.Add(RowKit.Of(RowKit.Repeat(line, inner), theme.AccentStyle.Bold(false)));
        return _style.Side is { } side ? [.. rows.Select(row => RowKit.Of(side + " ", theme.AccentStyle).Put(row))] : rows;
    }
}
