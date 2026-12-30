using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>Names and values below each other, for settings and details. In a narrow window the value moves below its name.</summary>
public sealed class KeyValueList : UiBlock<KeyValueList>
{
    private readonly record struct Item(StyledLine Key, int KeyWidth, string Text, UiComponent? Block, Tone Tone, object? Value, string? Name, bool IsKey)
    {
        public int Width(int room) => Block?.Measure(room).Width ?? CharacterWidth.Width(Text);

        public List<Row> Rows(int width, UiStyle color) => Block switch
        {
            null => RowKit.Wrap(Text, color, width),
            { AsText: { } line } => line.Layout(width, color),
            _ => Block.RowsFor(width) is { Count: > 0 } rows ? rows : [[]],
        };
    }

    private readonly List<Item> _items = [];
    private KeyValueListStyle _style { get => UI.Plain ? KeyValueListStyles.Colon : field; set; } = KeyValueListStyles.Dots;

    /// <summary>
    /// Adds a line. The value can be a text, a number, a date and also any component, for example a badge or a bar.
    /// </summary>
    public KeyValueList Add(StyledLine key, object? value, Tone tone = Tone.Default) => Add(key, value, tone, null, isKey: false);

    private KeyValueList Add(StyledLine key, object? value, Tone tone, string? inProgram, bool isKey)
    {
        StyledLine name = key is null ? string.Empty : key.InOneRow();
        // A cell knows how every kind of value looks.
        TableCell? cell = value is UiComponent || UI.Values.Of(value) is not null ? new TableCell(value) : value as TableCell;
        if (tone == Tone.Default && cell is not null) tone = cell.Meaning;
        _items.Add(new Item(name, CharacterWidth.Width(name.PlainText), cell is null ? RowKit.Expand(RowKit.Text(value)) : cell.Text, cell?.Block, tone, value, inProgram, isKey));
        return this;
    }

    /// <summary>Adds a line with a text: <c>.Add("Free", $"&lt;b&gt;{size:bytes}&lt;/&gt;")</c>.</summary>
    public KeyValueList Add(StyledLine key, StyledLine? value, Tone tone = Tone.Default) => Add(key, value?.AsValue, tone);

    /// <summary>One line for every property of an object, with the same names as in a form, or for every entry of a dictionary.</summary>
    public static KeyValueList From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T item) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(item);
        var list = new KeyValueList();
        if (ObjectParts.KindOf(item.GetType()) == ObjectKind.Dictionary)
        {
            foreach ((string name, object? value) in ObjectParts.Entries(item)) list.Add(name, value, Tone.Default, name, isKey: true);
            return list;
        }

        // A variable of the type object says nothing, so the object itself is asked.
        foreach (ObjectProperty property in typeof(T) == typeof(object) ? ObjectParts.PropertiesOf(item) : ObjectParts.Properties(typeof(T))) list.Add(property.Label, property.Of(item), Tone.Default, property.Info.Name, isKey: false);
        return list;
    }

    /// <summary>Applies a preset from <see cref="KeyValueListStyles"/>.</summary>
    public KeyValueList Style(KeyValueListStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    internal override bool HasData => true;

    internal override void WriteData(DataWriter data) =>
        data.Object(_items, item => item.IsKey ? item.Name! : DataNames.Of(item.Name ?? item.Key.PlainText), item => data.Value(item.Value));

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
        int keys = _items.Max(i => i.KeyWidth);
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
            Tone tone = item.Tone;
            Row key = item.Key.Row(theme, theme.AccentStyle);
            if (rows.Count > 0 && _style.RowLines)
            {
                lines.Add(rows.Count);
                rows.Add([]);
            }

            UiStyle color = tone == Tone.Default ? theme.TextStyle : tone.Style(theme);
            if (!beside)
            {
                rows.Add(key);
                rows.AddRange(item.Rows(Math.Max(1, width - 2), color).Select(row => RowKit.Of("  ", default).Put(row)));
                continue;
            }

            int free = keys - item.KeyWidth;
            Row name = RowKit.Of(_style.KeysRight ? RowKit.Space(free) : "", default).Put(key);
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
