namespace Consolette;

/// <summary>Short facts as small labels, for example "build passing". Several badges stand in one row.</summary>
public sealed partial class Badge : UiBlock<Badge>
{
    private readonly List<(StyledLine? Label, StyledLine Value, Tone Tone)> _items = [];
    private BadgeStyle _style = BadgeStyles.Solid;

    /// <summary>A badge without a text, for <see cref="Add(StyledLine, Tone)"/>.</summary>
    public Badge()
    {
    }

    /// <summary>One badge with a text and a tone.</summary>
    public Badge(StyledLine text, Tone tone = Tone.Accent) => Add(text, tone);

    /// <summary>A badge with a name and a value: <c>new Badge("build", "passed", Tone.Success)</c>.</summary>
    public Badge(StyledLine label, StyledLine value, Tone tone = Tone.Accent) => Add(label, value, tone);

    /// <summary>Adds a badge with one text.</summary>
    public Badge Add(StyledLine text, Tone tone = Tone.Accent)
    {
        _items.Add((null, text.InOneRow(), tone));
        return this;
    }

    /// <summary>Adds a badge with a name and a value.</summary>
    public Badge Add(StyledLine label, StyledLine value, Tone tone = Tone.Accent)
    {
        _items.Add((label.IsEmpty ? null : label.InOneRow(), value.InOneRow(), tone));
        return this;
    }

    /// <summary>One badge for every item of a list.</summary>
    public static Badge From<T>(IEnumerable<T> items, Func<T, StyledLine> text, Func<T, Tone>? tone = null)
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

    internal override void WriteData(DataWriter data)
    {
        if (_items is [var only]) Write(only);
        else data.List(_items, Write);

        void Write((StyledLine? Label, StyledLine Value, Tone Tone) item) =>
            data.Text(item.Label is null ? item.Value.PlainText : $"{item.Label.PlainText}: {item.Value.PlainText}");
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

    private Row One(StyledLine? label, StyledLine value, Tone tone, UiTheme theme)
    {
        UiStyle color = tone.Style(theme);
        UiStyle quiet = theme.MutedStyle;
        var row = new Row();
        if (_style.Filled)
        {
            UiStyle name = RowKit.Filled(theme.IsLight ? UiColor.Rgb(208, 215, 222) : UiColor.Rgb(60, 66, 76));
            UiStyle filled = RowKit.Filled(color.Foreground).Bold();
            if (label is not null) row.Put(" ", name).Put(label.Row(theme, name)).Put(" ", name);
            return row.Put(" ", filled).Put(value.Row(theme, filled)).Put(" ", filled);
        }

        row.Put(_style.Open, _style.ColoredEdge ? color : quiet);
        if (label is not null) row.Put(label.Row(theme, theme.TextStyle)).Put(_style.Between, quiet);
        return row.Put(value.Row(theme, color)).Put(_style.Close, _style.ColoredEdge ? color : quiet);
    }
}
