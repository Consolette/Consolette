using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Short words beside each other, such as tags, topics or filters. What does not fit goes into the next row.
/// <code>
/// Chips.From(articles, a => a.Topic).Selected("Travel").Print();
/// </code>
/// </summary>
public sealed partial class Chips : UiBlock<Chips>
{
    private readonly List<(StyledLine Text, Tone Tone)> _items = [];
    private readonly HashSet<string> _selected = [];
    private ChipsStyle _style = ChipsStyles.Soft;
    private int _maxRows;

    /// <summary>One chip for every text.</summary>
    [OverloadResolutionPriority(1)]
    public Chips(params StyledLine[] texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        foreach (StyledLine text in texts) Add(text);
    }

    /// <summary>One chip for every text of a list.</summary>
    public Chips(IEnumerable<string> texts) : this([.. texts])
    {
    }

    /// <summary>One chip for every item of a list. Without a tone every chip has a color of its own.</summary>
    public static Chips From<T>(IEnumerable<T> items, Func<T, StyledLine> text, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        var chips = new Chips();
        foreach (T item in items) chips.Add(text(item), tone?.Invoke(item) ?? Tone.Default);
        return chips;
    }

    /// <summary>Adds a chip. Without a tone it gets the next color of the theme.</summary>
    public Chips Add(StyledLine text, Tone tone = Tone.Default)
    {
        _items.Add((text.IsPlain ? CodeText.Clean(text.PlainText).Replace('\n', ' ').Trim() : text.InOneRow(), tone));
        return this;
    }

    /// <summary>Marks the chips that are switched on. All others become quiet.</summary>
    public Chips Selected(params IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _selected.UnionWith(texts);
        return this;
    }

    /// <summary>Shows only the chips that fit into this many rows, and how many there are more.</summary>
    public Chips MaxRows(int rows)
    {
        _maxRows = Math.Max(1, rows);
        return this;
    }

    /// <summary>Applies a preset from <see cref="ChipsStyles"/>.</summary>
    public Chips Style(ChipsStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    internal override void WriteData(DataWriter data) => data.List(_items, item => data.Text(item.Text.PlainText));

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_items.Count == 0) return RowKit.NoData(theme);
        bool ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        var lines = new List<List<Row[]>> { new() };
        int used = 0, between = CharacterWidth.Width(_style.Between);
        for (int i = 0; i < _items.Count; i++)
        {
            Row[] chip = Chip(_items[i].Text, ColorOf(i, theme), _selected.Contains(_items[i].Text.PlainText), width, theme, ascii);
            int size = chip[0].Columns();
            if (lines[^1].Count > 0 && used + between + size > width)
            {
                if (lines.Count == _maxRows)
                {
                    More(lines[^1], i, used, between, width, theme);
                    break;
                }

                lines.Add([]);
                used = 0;
            }

            used += (lines[^1].Count > 0 ? between : 0) + size;
            lines[^1].Add(chip);
        }

        return Join(lines, theme);
    }

    private UiStyle ColorOf(int index, UiTheme theme) =>
        (_items[index].Tone == Tone.Default ? UiStyle.Plain.Color(theme.SeriesColor(index)) : _items[index].Tone.Style(theme)).Bold(false);

    /// <summary>"+3 more" at the end of the last row. It takes the place of chips when there is no room.</summary>
    private void More(List<Row[]> line, int shown, int used, int between, int width, UiTheme theme)
    {
        while (true)
        {
            string text = Said($"+{_items.Count - shown} more");
            if (line.Count == 0) text = RowKit.Shorten(text, width);
            if (line.Count == 0 || used + between + text.Length <= width)
            {
                line.Add(Lined(RowKit.Of(text, theme.MutedStyle), _style.Rows, _style.Frame is null ? 0 : 1));
                return;
            }

            used -= line[^1][0].Columns() + (line.Count > 1 ? between : 0);
            line.RemoveAt(line.Count - 1);
            shown--;
        }
    }

    private List<Row> Join(List<List<Row[]>> lines, UiTheme theme)
    {
        var rows = new List<Row>(lines.Count * _style.Rows);
        foreach (List<Row[]> line in lines)
        {
            if (rows.Count > 0)
                for (int i = 0; i < _style.Gap; i++) rows.Add([]);
            for (int y = 0; y < _style.Rows; y++)
            {
                var row = new Row();
                for (int i = 0; i < line.Count; i++)
                {
                    if (i > 0) row.Put(y == 0 || _style.Rows == 1 ? _style.Between : RowKit.Space(CharacterWidth.Width(_style.Between)), theme.MutedStyle);
                    row.Put(line[i][y]);
                }

                rows.Add(row);
            }
        }

        return rows;
    }

    // ------------------------------------------------------------------ one chip

    private Row[] Chip(StyledLine text, UiStyle color, bool on, int width, UiTheme theme, bool ascii)
    {
        bool quiet = _selected.Count > 0 && !on;
        if (quiet) color = theme.MutedStyle;
        Row words = text.Row(theme, default);
        // The sign says it without colors too. "#" stays at its word.
        string sign = !on ? string.Empty : ascii ? "x " : "✓ ", open = _style.Open;
        if (_style.Frame is null && _style.Close.Length == 0) open = sign + open;
        else words.Insert(0, new TextSegment(sign, default));
        int around = CharacterWidth.Width(open) + CharacterWidth.Width(_style.Close) + (_style.Frame is null ? 0 : 4);
        words = words.Cut(Math.Max(1, width - around));

        UiColor page = Rendering.ScreenText.PageColor(theme);
        UiStyle inside = _style.Fill switch
        {
            ChipFill.Strong when quiet => theme.TextStyle.On(page.Mix(theme.Muted, 0.5)),
            ChipFill.Strong => RowKit.Filled(color.Foreground).Bold(),
            ChipFill.None => on ? color.Bold() : color,
            _ => on ? RowKit.Filled(color.Foreground).Bold() : color.On(page.Mix(color.Foreground, theme.IsLight ? 0.14 : 0.24)),
        };
        if (_style.Frame is { } frame) return [.. RowKit.Frame([In(on ? color.Bold() : quiet ? color : theme.TextStyle)], words.Columns() + 4, frame, color, theme)];

        // Half blocks at both ends have the color of the inside.
        UiStyle edge = _style.Fill == ChipFill.None ? color : UiStyle.Plain.Color(inside.Background);
        Row row = RowKit.Of(open, edge).Put(In(inside)).Put(_style.Close, edge);
        if (width < around + 1) row = In(inside);
        return Below(row, _style.Fill == ChipFill.None ? color : UiStyle.Plain.Color(inside.Background.Mix(theme.IsLight ? theme.Text : page, 0.45)));

        Row In(UiStyle under) => [.. words.Select(part => part with { Style = part.Style.Over(under) })];
    }

    private Row[] Below(Row row, UiStyle color) => _style.Under is { } line ? [row, RowKit.Of(RowKit.Repeat(line, row.Columns()), color)] : [row];

    /// <summary>A text among chips that are several rows high.</summary>
    private static Row[] Lined(Row text, int rows, int at)
    {
        var all = new Row[rows];
        for (int i = 0; i < rows; i++) all[i] = i == at ? text : RowKit.Of(RowKit.Space(text.Columns()), default);
        return all;
    }
}
