using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette;

/// <summary>Names and values below each other, for settings and details. In a narrow window the value moves below its name.</summary>
public sealed class KeyValueList : UiBlock<KeyValueList>
{
    private readonly record struct Item(string Key, string Text, UiComponent? Block, Tone Tone)
    {
        public int Width(int room) => Block?.Measure(room).Width ?? CharacterWidth.Width(Text);

        public List<Row> Rows(int width, UiStyle color) => Block switch
        {
            null => RowKit.Wrap(Text, color, width),
            StyledLine line => line.Layout(width, color),
            _ => Block.RowsFor(width) is { Count: > 0 } rows ? rows : [[]],
        };
    }

    private readonly List<Item> _items = [];
    private KeyValueListStyle _style { get => UI.Plain ? KeyValueListStyles.Colon : field; set; } = KeyValueListStyles.Dots;

    /// <summary>
    /// Adds a line. The value can be a text, a number, a date and also any component, for example a badge or a bar.
    /// </summary>
    public KeyValueList Add(string key, object? value, Tone tone = Tone.Default)
    {
        // A cell knows how every kind of value looks.
        TableCell? cell = value is UiComponent || UI.Values.Of(value) is not null ? new TableCell(value) : value as TableCell;
        if (tone == Tone.Default && cell is not null) tone = cell.Meaning;
        _items.Add(new Item(RowKit.OneRow(key), cell is null ? RowKit.Expand(RowKit.Text(value)) : cell.Text, cell?.Block, tone));
        return this;
    }

    /// <summary>One line for every property of an object, or for every entry of a dictionary.</summary>
    public static KeyValueList From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T item) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(item);
        var list = new KeyValueList();
        if (item is IDictionary entries)
        {
            foreach (DictionaryEntry entry in entries) list.Add(RowKit.Text(entry.Key), entry.Value);
            return list;
        }

        foreach (PropertyInfo property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.CanRead && property.GetIndexParameters().Length == 0) list.Add(property.Name, TableDefaults.Read(property, item));
        }

        return list;
    }

    /// <summary>Applies a preset from <see cref="KeyValueListStyles"/>.</summary>
    public KeyValueList Style(KeyValueListStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        int inner = _style.Frame is null ? width : Math.Max(1, width - 4);
        List<Row> rows = _items.Count == 0 ? RowKit.NoData(theme) : Lines(inner, theme);
        if (_style.Frame is not { } frame) return rows;
        Row title = TitleRow(theme, theme.HeadingStyle);
        int needed = Math.Max(RowKit.Widest(rows) + 4, TitleText.Length == 0 ? 0 : title.Columns() + 6);
        return RowKit.Frame(rows, Math.Min(width, needed), frame, null, theme, title);
    }

    private List<Row> Lines(int width, UiTheme theme)
    {
        int keys = _items.Max(i => CharacterWidth.Width(i.Key));
        // The value stands beside its name when it gets at least 12 columns, or all it needs.
        int between = _style.Leader is null ? _style.Separator.Length : 5;
        int room = width - keys - between;
        bool beside = room >= 12 || (room > 0 && room >= _items.Max(i => i.Width(room + 1)));

        // In the second line of a long value, a line between the columns goes on.
        Row below = RowKit.Of(RowKit.Space(keys), default)
            .Put(_style.Leader is null && _style.KeysRight ? _style.Separator : RowKit.Space(between), theme.MutedStyle);
        var rows = new List<Row>();
        var lines = new List<int>();
        foreach (Item item in _items)
        {
            (string key, Tone tone) = (item.Key, item.Tone);
            if (rows.Count > 0 && _style.RowLines)
            {
                lines.Add(rows.Count);
                rows.Add([]);
            }

            UiStyle color = tone == Tone.Default ? theme.TextStyle : tone.Style(theme);
            if (!beside)
            {
                rows.Add(RowKit.Of(key, theme.AccentStyle));
                rows.AddRange(item.Rows(Math.Max(1, width - 2), color).Select(row => RowKit.Of("  ", default).Put(row)));
                continue;
            }

            int free = keys - CharacterWidth.Width(key);
            Row name = RowKit.Of(_style.KeysRight ? RowKit.Space(free) : "", default).Put(key, theme.AccentStyle);
            if (_style.Leader is { } dot) name.Put(" " + RowKit.Repeat(dot, free + between - 2) + " ", theme.MutedStyle);
            else name.Put(_style.Separator, theme.MutedStyle).Put(_style.KeysRight ? "" : RowKit.Space(free), default);
            foreach (Row line in item.Rows(room, color))
            {
                rows.Add(name.Put(line));
                name = [.. below];
            }
        }

        int widest = RowKit.Widest(rows);
        foreach (int i in lines) rows[i].Put(RowKit.Repeat('─', widest), theme.MutedStyle);
        return rows;
    }
}

/// <summary>The look of a <see cref="KeyValueList"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record KeyValueListStyle
{
    /// <summary>The text between name and value, when there is no leader.</summary>
    public string Separator { get; init; } = "  ";

    /// <summary>The character that leads the eye from the name to the value, or null.</summary>
    public char? Leader { get; init; }

    /// <summary>The names end at the same column.</summary>
    public bool KeysRight { get; init; }

    /// <summary>A line between two rows.</summary>
    public bool RowLines { get; init; }

    /// <summary>A frame around the list, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="KeyValueList"/>.</summary>
public static class KeyValueListStyles
{
    /// <summary>Dots lead from the name to the value. The default.</summary>
    public static KeyValueListStyle Dots { get; } = new() { Leader = '·' };

    /// <summary>A colon after the name.</summary>
    public static KeyValueListStyle Colon { get; } = new() { Separator = ": " };

    /// <summary>Two columns, nothing else.</summary>
    public static KeyValueListStyle Plain { get; } = new() { Separator = "   " };

    /// <summary>A thin line between the rows.</summary>
    public static KeyValueListStyle Lines { get; } = new() { Separator = "   ", RowLines = true };

    /// <summary>A rounded frame.</summary>
    public static KeyValueListStyle Boxed { get; } = new() { Separator = "   ", Frame = PaneStyles.Rounded };

    /// <summary>The names on the right side of their column, a line before the values.</summary>
    public static KeyValueListStyle Right { get; } = new() { Separator = " │ ", KeysRight = true };

    /// <summary>ASCII characters only.</summary>
    public static KeyValueListStyle Ascii { get; } = new() { Leader = '.', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<KeyValueListStyle> All { get; } = [Dots, Colon, Plain, Lines, Boxed, Right, Ascii];
}
