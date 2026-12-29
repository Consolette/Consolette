namespace Consolette;

/// <summary>
/// One line that says which keys work: <c>new KeyHelp(("↑↓", "move"), ("Enter", "choose"))</c>. The most important keys
/// come first. In a narrow window the last ones go away and … stands for them.
/// </summary>
public sealed partial class KeyHelp : UiBlock<KeyHelp>
{
    private readonly List<(StyledLine Key, StyledLine Text)> _keys = [];
    private KeyHelpStyle _style = KeyHelpStyles.Plain;
    private bool _all;

    /// <summary>Keys and what they do.</summary>
    public KeyHelp(params IEnumerable<(StyledLine Key, StyledLine Text)> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var (key, text) in keys) Add(key, text);
    }

    /// <summary>Adds a key and what it does.</summary>
    public KeyHelp Add(StyledLine key, StyledLine text)
    {
        _keys.Add((key.InOneRow(), text.InOneRow()));
        return this;
    }

    /// <summary>One key for every item of a list: <c>KeyHelp.From(commands, c => c.Key, c => c.Name)</c>.</summary>
    public static KeyHelp From<T>(IEnumerable<T> items, Func<T, StyledLine> key, Func<T, StyledLine> text)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        var help = new KeyHelp();
        foreach (T item in items) help.Add(key(item), text(item));
        return help;
    }

    /// <summary>The keys of the library, in its language. The words of a program are never translated.</summary>
    internal static KeyHelp Own((string Key, string Text)[] keys)
    {
        var help = new KeyHelp();
        foreach (var (key, text) in SaidKeys(keys)) help.Add(key, text);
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
        Row[] keys = [.. _keys.Select(k => ClickMap.Key(One(k.Key, k.Text, theme), k.Key.PlainText))];
        List<Row> rows = _all ? Several(keys, width, theme) : [OneRow(keys, width, theme)];
        if (_style.Band) rows = [.. rows.Select(r => new Row().Put(" ", default).Put(r).Cut(width).Pad(width).On(theme.Surface))];
        return rows;
    }

    private Row One(StyledLine key, StyledLine text, UiTheme theme)
    {
        var row = new Row();
        if (_style.KeyFilled)
        {
            UiColor back = theme.Selection;
            row.Put("▐", back).Put(key.Row(theme, theme.TextStyle.On(back).Bold())).Put("▌", back);
        }
        else
        {
            row.Put(_style.Open, theme.MutedStyle).Put(key.Row(theme, theme.AccentStyle)).Put(_style.Close, theme.MutedStyle);
        }

        return text.IsEmpty ? row : row.Put(_style.AfterKey, theme.MutedStyle).Put(text.Row(theme, _style.Band ? theme.TextStyle : theme.MutedStyle));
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
        int widest = _keys.Max(k => CharacterWidth.Width(k.Key.PlainText));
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

        Row Padded(StyledLine key, StyledLine text)
        {
            Row row = One(key, string.Empty, theme);
            row.Put(RowKit.Space(widest - CharacterWidth.Width(key.PlainText)), default);
            row.Put(_style.AfterKey, theme.MutedStyle).Put(text.Row(theme, _style.Band ? theme.TextStyle : theme.MutedStyle));
            return ClickMap.Key(row, key.PlainText);
        }
    }
}
