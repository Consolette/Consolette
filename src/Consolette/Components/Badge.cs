namespace Consolette;

/// <summary>Short facts as small labels, for example "build passing". Several badges stand in one row.</summary>
public sealed partial class Badge : UiBlock<Badge>
{
    private readonly List<(string Label, string Value, Tone Tone)> _items = [];
    private BadgeStyle _style = BadgeStyles.Solid;

    /// <summary>A badge without a text, for <see cref="Add(string, Tone)"/>.</summary>
    public Badge()
    {
    }

    /// <summary>One badge with a text and a tone.</summary>
    public Badge(string text, Tone tone = Tone.Accent) => Add(text, tone);

    /// <summary>A badge with a name and a value: <c>new Badge("build", "passed", Tone.Success)</c>.</summary>
    public Badge(string label, string value, Tone tone = Tone.Accent) => Add(label, value, tone);

    /// <summary>Adds a badge with one text.</summary>
    public Badge Add(string text, Tone tone = Tone.Accent) => Add(string.Empty, text, tone);

    /// <summary>Adds a badge with a name and a value.</summary>
    public Badge Add(string label, string value, Tone tone = Tone.Accent)
    {
        _items.Add((RowKit.OneRow(label), RowKit.OneRow(value), tone));
        return this;
    }

    /// <summary>One badge for every item of a list.</summary>
    public static Badge From<T>(IEnumerable<T> items, Func<T, string> text, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        var badge = new Badge();
        foreach (T item in items) badge.Add(text(item), tone?.Invoke(item) ?? Tone.Accent);
        return badge;
    }

    /// <summary>Applies a preset from <see cref="BadgeStyles"/>.</summary>
    public Badge Style(BadgeStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (var (label, value, tone) in _items)
        {
            Row badge = One(label, value, tone, theme).Cut(width);
            if (rows.Count > 0 && rows[^1].Columns() + 1 + badge.Columns() <= width) rows[^1].Put(" ", default).Put(badge);
            else rows.Add(badge);
        }

        return rows;
    }

    private Row One(string label, string value, Tone tone, UiTheme theme)
    {
        UiStyle color = tone.Style(theme);
        UiStyle quiet = theme.MutedStyle;
        var row = new Row();
        if (_style.Filled)
        {
            UiStyle name = RowKit.Filled(theme.IsLight ? UiColor.Rgb(208, 215, 222) : UiColor.Rgb(60, 66, 76));
            if (label.Length > 0) row.Put($" {label} ", name);
            return row.Put($" {value} ", RowKit.Filled(color.Foreground).WithBold());
        }

        row.Put(_style.Open, _style.ColoredEdge ? color : quiet);
        if (label.Length > 0) row.Put(label, theme.TextStyle).Put(_style.Between, quiet);
        return row.Put(value, color).Put(_style.Close, _style.ColoredEdge ? color : quiet);
    }
}
