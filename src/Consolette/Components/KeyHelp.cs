namespace Consolette;

/// <summary>
/// One line that says which keys work: <c>new KeyHelp(("↑↓", "move"), ("Enter", "choose"))</c>. The most important keys
/// come first. In a narrow window the last ones go away and … stands for them.
/// </summary>
public sealed partial class KeyHelp : UiBlock<KeyHelp>
{
    private readonly List<(string Key, string Text)> _keys = [];
    private KeyHelpStyle _style = KeyHelpStyles.Plain;
    private bool _all;

    /// <summary>Keys and what they do.</summary>
    public KeyHelp(params (string Key, string Text)[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var (key, text) in keys) Add(key, text);
    }

    /// <summary>Adds a key and what it does.</summary>
    public KeyHelp Add(string key, string text)
    {
        _keys.Add((key ?? string.Empty, text ?? string.Empty));
        return this;
    }

    /// <summary>One key for every item of a list: <c>KeyHelp.From(commands, c => c.Key, c => c.Name)</c>.</summary>
    public static KeyHelp From<T>(IEnumerable<T> items, Func<T, string> key, Func<T, string> text)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        var help = new KeyHelp();
        foreach (T item in items) help.Add(key(item), text(item));
        return help;
    }

    /// <summary>Shows every key, in several rows and columns when one row is not enough.</summary>
    public KeyHelp ShowAll(bool all = true)
    {
        _all = all;
        return this;
    }

    /// <summary>Applies a preset from <see cref="KeyHelpStyles"/>.</summary>
    public KeyHelp Style(KeyHelpStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_keys.Count == 0) return [];
        Row[] keys = [.. _keys.Select(k => One(k.Key, k.Text, theme))];
        List<Row> rows = _all ? Several(keys, width, theme) : [OneRow(keys, width, theme)];
        if (_style.Band) rows = [.. rows.Select(r => new Row().Put(" ", default).Put(r).Cut(width).Pad(width).On(theme.Surface))];
        return rows;
    }

    private Row One(string key, string text, UiTheme theme)
    {
        var row = new Row();
        if (_style.KeyFilled)
        {
            UiColor back = theme.Selection;
            row.Put("▐", back).Put(key, theme.TextStyle.On(back).Bold()).Put("▌", back);
        }
        else
        {
            row.Put(_style.Open, theme.MutedStyle).Put(key, theme.AccentStyle).Put(_style.Close, theme.MutedStyle);
        }

        return text.Length == 0 ? row : row.Put(_style.AfterKey, theme.MutedStyle).Put(text, _style.Band ? theme.TextStyle : theme.MutedStyle);
    }

    /// <summary>All keys when they fit, else with less space, else as many as fit and "…".</summary>
    private Row OneRow(Row[] keys, int width, UiTheme theme)
    {
        int room = width - (_style.Band ? 2 : 0);
        string between = _style.Between;
        int words = keys.Sum(k => k.Columns());
        if (words + (keys.Length - 1) * CharacterWidth.Width(between) > room)
        {
            // Three spaces become two, " · " becomes a smaller sign with one space at each side.
            between = between.Trim().Length == 0 ? "  " : " " + between.Trim() + " ";
        }

        string more = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii ? " ..." : " …";
        int gap = CharacterWidth.Width(between), count = keys.Length;
        while (count > 1 && keys.Take(count).Sum(k => k.Columns()) + (count - 1) * gap + (count < keys.Length ? more.Length : 0) > room) count--;
        var row = new Row();
        for (int i = 0; i < count; i++)
        {
            if (i > 0) row.Put(between, theme.BorderStyle);
            row.Put(keys[i]);
        }

        // One key that is still too wide is cut and gets its … there.
        return count < keys.Length && row.Columns() + more.Length <= room ? row.Put(more, theme.MutedStyle) : row;
    }

    /// <summary>All keys in columns, read from top to bottom.</summary>
    private List<Row> Several(Row[] keys, int width, UiTheme theme)
    {
        const int Gap = 3;
        int room = Math.Max(1, width - (_style.Band ? 2 : 0));
        if (keys.Sum(k => k.Columns()) + (keys.Length - 1) * CharacterWidth.Width(_style.Between) <= room) return [OneRow(keys, width, theme)];
        // The texts begin in one column, so the keys get spaces behind them.
        int widest = _keys.Max(k => CharacterWidth.Width(k.Key));
        keys = [.. _keys.Select(k => Padded(k.Key, k.Text))];
        int[] widths = [];
        int rows = keys.Length;
        for (int count = Math.Min(keys.Length, 6); count >= 1; count--)
        {
            int high = (keys.Length + count - 1) / count;
            widths = [.. Enumerable.Range(0, (keys.Length + high - 1) / high).Select(c => keys.Skip(c * high).Take(high).Max(k => k.Columns()))];
            if (count > 1 && widths.Sum() + (widths.Length - 1) * Gap > room) continue;
            rows = high;
            break;
        }

        return [.. Enumerable.Range(0, rows).Select(y =>
        {
            var row = new Row();
            int column = 0;
            for (int c = 0; c < widths.Length && c * rows + y < keys.Length; c++)
            {
                row.Pad(column).Put(keys[c * rows + y]);
                column += widths[c] + Gap;
            }

            return row;
        })];

        Row Padded(string key, string text)
        {
            Row row = One(key, string.Empty, theme);
            row.Put(RowKit.Space(widest - CharacterWidth.Width(key)), default);
            return row.Put(_style.AfterKey, theme.MutedStyle).Put(text, _style.Band ? theme.TextStyle : theme.MutedStyle);
        }
    }
}

/// <summary>The look of a <see cref="KeyHelp"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record KeyHelpStyle
{
    /// <summary>The text before a key.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text behind a key.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>The text between a key and what it does.</summary>
    public string AfterKey { get; init; } = " ";

    /// <summary>The text between two keys.</summary>
    public string Between { get; init; } = "   ";

    /// <summary>Keys on a filled background, like on a keyboard.</summary>
    public bool KeyFilled { get; init; }

    /// <summary>A filled band over the whole width.</summary>
    public bool Band { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="KeyHelp"/>.</summary>
public static class KeyHelpStyles
{
    /// <summary>Colored keys and quiet texts. The default.</summary>
    public static KeyHelpStyle Plain { get; } = new();

    /// <summary>Dots between the keys.</summary>
    public static KeyHelpStyle Dots { get; } = new() { Between = "  ·  " };

    /// <summary>Lines between the keys.</summary>
    public static KeyHelpStyle Lines { get; } = new() { Between = "  │  " };

    /// <summary>Filled keys, like on a keyboard.</summary>
    public static KeyHelpStyle Caps { get; } = new() { KeyFilled = true };

    /// <summary>Keys between square brackets.</summary>
    public static KeyHelpStyle Brackets { get; } = new() { Open = "[", Close = "]", Between = "  " };

    /// <summary>A filled band over the whole width, for the last row of a screen.</summary>
    public static KeyHelpStyle Band { get; } = new() { Band = true };

    /// <summary>ASCII characters only.</summary>
    public static KeyHelpStyle Ascii { get; } = new() { Open = "<", Close = ">", Between = " | ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<KeyHelpStyle> All { get; } = [Plain, Dots, Lines, Caps, Brackets, Band, Ascii];
}
