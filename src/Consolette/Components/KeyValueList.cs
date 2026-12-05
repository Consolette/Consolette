using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>Names and values below each other, for settings and details. In a narrow window the value moves below its name.</summary>
public sealed class KeyValueList : UiBlock<KeyValueList>
{
    private readonly List<(string Key, string Value, Tone Tone)> _items = [];
    private KeyValueListStyle _style = KeyValueListStyles.Dots;

    /// <summary>Adds a line. Numbers and dates look the same on every computer.</summary>
    public KeyValueList Add(string key, object? value, Tone tone = Tone.Default)
    {
        _items.Add((key ?? string.Empty, Rows.Text(value), tone));
        return this;
    }

    /// <summary>One line for every property of an object, or for every entry of a dictionary.</summary>
    public static KeyValueList From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T item) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(item);
        var list = new KeyValueList();
        if (item is IDictionary entries)
        {
            foreach (DictionaryEntry entry in entries) list.Add(Rows.Text(entry.Key), entry.Value);
            return list;
        }

        foreach (PropertyInfo property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.CanRead && property.GetIndexParameters().Length == 0) list.Add(property.Name, property.GetValue(item));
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
        List<Row> rows = _items.Count == 0 ? Rows.NoData(theme) : Lines(inner, theme);
        if (_style.Frame is not { } frame) return rows;
        Row title = Rows.Of(TitleText, theme.HeadingStyle);
        int needed = Math.Max(Rows.Widest(rows) + 4, TitleText.Length == 0 ? 0 : title.Columns() + 6);
        return Rows.Frame(rows, Math.Min(width, needed), frame, theme.MutedStyle, title);
    }

    private List<Row> Lines(int width, UiTheme theme)
    {
        int keys = _items.Max(i => CharacterWidth.Width(i.Key));
        // The value stands beside its name when it gets at least 12 columns, or all it needs.
        int between = _style.Leader is null ? _style.Separator.Length : 5;
        int room = width - keys - between;
        bool beside = room >= Math.Min(12, _items.Max(i => CharacterWidth.Width(i.Value)));

        // In the second line of a long value, a line between the columns goes on.
        Row below = Rows.Of(Rows.Space(keys), default)
            .Put(_style.Leader is null && _style.KeysRight ? _style.Separator : Rows.Space(between), theme.MutedStyle);
        var rows = new List<Row>();
        var lines = new List<int>();
        foreach (var (key, value, tone) in _items)
        {
            if (rows.Count > 0 && _style.RowLines)
            {
                lines.Add(rows.Count);
                rows.Add([]);
            }

            UiStyle color = tone == Tone.Default ? theme.TextStyle : tone.Style(theme);
            if (!beside)
            {
                rows.Add(Rows.Of(key, theme.AccentStyle));
                rows.AddRange(Rows.Wrap(value, color, Math.Max(1, width - 2)).Select(row => Rows.Of("  ", default).Put(row)));
                continue;
            }

            int free = keys - CharacterWidth.Width(key);
            Row name = Rows.Of(_style.KeysRight ? Rows.Space(free) : "", default).Put(key, theme.AccentStyle);
            if (_style.Leader is { } dot) name.Put(" " + Rows.Repeat(dot, free + between - 2) + " ", theme.MutedStyle);
            else name.Put(_style.Separator, theme.MutedStyle).Put(_style.KeysRight ? "" : Rows.Space(free), default);
            foreach (Row line in Rows.Wrap(value, color, room))
            {
                rows.Add(name.Put(line));
                name = [.. below];
            }
        }

        int widest = Rows.Widest(rows);
        foreach (int i in lines) rows[i].Put(Rows.Repeat('─', widest), theme.MutedStyle);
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
