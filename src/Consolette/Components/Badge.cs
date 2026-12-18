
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
        _items.Add((label ?? string.Empty, value ?? string.Empty, tone));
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

/// <summary>The look of a <see cref="Badge"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record BadgeStyle
{
    /// <summary>Text on a filled background. The other settings are then not used.</summary>
    public bool Filled { get; init; }

    /// <summary>The text before the badge.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text between the name and the value.</summary>
    public string Between { get; init; } = " ";

    /// <summary>The text after the badge.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>Open and Close have the color of the value.</summary>
    public bool ColoredEdge { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Badge"/>.</summary>
public static class BadgeStyles
{
    /// <summary>Filled with the color of the value. The default.</summary>
    public static BadgeStyle Solid { get; } = new() { Filled = true };

    /// <summary>Between square brackets.</summary>
    public static BadgeStyle Bracket { get; } = new() { Open = "[", Between = ": ", Close = "]" };

    /// <summary>Between round brackets.</summary>
    public static BadgeStyle Round { get; } = new() { Open = "(", Close = ")", ColoredEdge = true };

    /// <summary>A dot in front.</summary>
    public static BadgeStyle Dot { get; } = new() { Open = "● ", Close = " ", ColoredEdge = true };

    /// <summary>A bar in front.</summary>
    public static BadgeStyle Bar { get; } = new() { Open = "▌", Close = " ", ColoredEdge = true };

    /// <summary>Between thin lines.</summary>
    public static BadgeStyle Outline { get; } = new() { Open = "│ ", Between = " │ ", Close = " │" };

    /// <summary>ASCII characters only.</summary>
    public static BadgeStyle Ascii { get; } = new() { Open = "<", Between = "=", Close = ">", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BadgeStyle> All { get; } = [Solid, Bracket, Round, Dot, Bar, Outline, Ascii];
}
