global using Row = System.Collections.Generic.List<Consolette.Text.TextSegment>;

using System.Globalization;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>Helpers for components that are made of rows of styled text.</summary>
internal static class Rows
{
    public static Row Of(string text, UiStyle style) => new Row().Put(text, style);

    public static Row Put(this Row row, string text, UiStyle style)
    {
        if (text.Length > 0) row.Add(new TextSegment(text, style));
        return row;
    }

    public static Row Put(this Row row, Row other)
    {
        row.AddRange(other);
        return row;
    }

    public static int Columns(this Row row) => TextLayout.WidthOf(row);

    public static int Widest(IEnumerable<Row> rows) => rows.Select(Columns).DefaultIfEmpty(0).Max();

    /// <summary>Fills the row with spaces to the right.</summary>
    public static Row Pad(this Row row, int width, UiStyle style = default) => row.Put(Space(width - row.Columns()), style);

    /// <summary>A copy of the row with the spaces that the alignment needs, not wider than width.</summary>
    public static Row Aligned(this Row row, int width, TextAlignment alignment)
    {
        row = row.Cut(width);
        int free = width - row.Columns();
        int left = alignment switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };
        return new Row().Put(Space(left), default).Put(row).Put(Space(free - left), default);
    }

    public static string Space(int count) => count > 0 ? new string(' ', count) : string.Empty;

    /// <summary>Repeats a glyph. Never throws for a negative count.</summary>
    public static string Repeat(char glyph, int count) => count > 0 ? new string(glyph, count) : string.Empty;

    /// <summary>The row, shortened with … when it is wider than width.</summary>
    public static Row Cut(this Row row, int width)
    {
        if (row.Columns() <= width) return row;
        var cut = new Row();
        int used = 0;
        foreach (TextSegment segment in row)
        {
            int columns = CharacterWidth.Width(segment.Text);
            if (used + columns < width)
            {
                cut.Add(segment);
                used += columns;
                continue;
            }

            cut.Put(Shorten(segment.Text + "…", width - used), segment.Style);
            break;
        }

        return cut;
    }

    /// <summary>The text, shortened with … when it is wider than width. Never cuts a character in two.</summary>
    public static string Shorten(string text, int width)
    {
        if (width < 1) return string.Empty;
        if (CharacterWidth.Width(text) <= width) return text;
        int used = 0, end = 0;
        foreach (System.Text.Rune rune in text.EnumerateRunes())
        {
            int columns = CharacterWidth.Width(rune);
            if (used + columns > width - 1) break;
            used += columns;
            end += rune.Utf16SequenceLength;
        }

        return text[..end].TrimEnd() + "…";
    }

    public static List<Row> Wrap(string text, UiStyle style, int width) => TextLayout.Wrap([new TextSegment(text, style)], width);

    /// <summary>The rows of any component at this width.</summary>
    public static List<Row> From(IUiComponent component, int width)
    {
        if (component is IRowSource source) return source.RowsFor(width);
        if (component is StyledLine line) return line.Layout(width);
        width = Math.Max(1, width);
        int height = component.Measure(width).Height;
        if (height < 1) return [];
        var buffer = ScreenBuffer.Create(width, height);
        component.RenderComponent(buffer, 0, 0, width, height);
        return From(buffer);
    }

    /// <summary>The rows of a drawn buffer, without the empty cells at the end of each row.</summary>
    public static List<Row> From(ScreenBuffer buffer)
    {
        var rows = new List<Row>(buffer.Height);
        var text = new System.Text.StringBuilder();
        for (int y = 0; y < buffer.Height; y++)
        {
            int end = buffer.Width;
            while (end > 0 && buffer.ReadCell(end - 1, y) is { IsEmpty: true, IsContinuation: false }) end--;
            var row = new Row();
            UiStyle style = default;
            text.Clear();
            for (int x = 0; x < end; x++)
            {
                Cell cell = buffer.ReadCell(x, y);
                if (cell.IsContinuation) continue;
                if (text.Length > 0 && cell.Style != style)
                {
                    row.Put(text.ToString(), style);
                    text.Clear();
                }

                style = cell.Style;
                text.Append(cell.Rune.Value == 0 ? " " : cell.Rune.ToString());
            }

            rows.Add(row.Put(text.ToString(), style));
        }

        return rows;
    }

    /// <summary>Draws a frame around the rows. Every row gets one space on each side.</summary>
    public static List<Row> Frame(List<Row> rows, int width, PaneStyle look, UiStyle border, Row? title = null)
    {
        int inner = Math.Max(1, width - 4);
        var framed = new List<Row>(rows.Count + 2);
        var top = new Row().Put($"{look.TopLeft}{look.Horizontal}", border);
        if (title is { Count: > 0 }) top.Put(" ", border).Put(title.Cut(Math.Max(1, width - 6))).Put(" ", border);
        framed.Add(top.Put(Repeat(look.Horizontal, width - 1 - top.Columns()) + look.TopRight, border));
        foreach (Row row in rows)
        {
            framed.Add(new Row().Put($"{look.Vertical} ", border).Put(row.Cut(inner)).Pad(width - 2).Put($" {look.Vertical}", border));
        }

        framed.Add(Of(look.BottomLeft + Repeat(look.Horizontal, width - 2) + look.BottomRight, border));
        return framed;
    }

    /// <summary>A number the same way on every computer: 12480 is "12,480", 41.5 is "41.5".</summary>
    public static string Number(double value) => value.ToString("#,0.##", CultureInfo.InvariantCulture);

    /// <summary>Any value as text, the same way on every computer.</summary>
    public static string Text(object? value) => value switch
    {
        null => "-",
        string text => text,
        bool yes => yes ? "yes" : "no",
        DateTime { TimeOfDay.Ticks: 0 } day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime time => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateTimeOffset time => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        float or double or decimal => Number(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
        Enum => value.ToString()!,
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        System.Collections.IEnumerable list => string.Join(", ", list.Cast<object?>().Select(Text)),
        _ => value.ToString() ?? "-",
    };

    /// <summary>What a component without data shows.</summary>
    public static List<Row> NoData(UiTheme theme) => [Of("(no data)", theme.MutedStyle)];

    public static UiColor Color(this Tone tone, UiTheme theme) => ToneResolver.Resolve(tone, theme).Foreground;

    public static UiStyle Style(this Tone tone, UiTheme theme) => ToneResolver.Resolve(tone, theme);

    /// <summary>Text on a filled background: black or white, whichever is easier to read.</summary>
    public static UiStyle Filled(UiColor back)
    {
        bool dark = back.Kind == ColorKind.Rgb
            ? back.R * 0.299 + back.G * 0.587 + back.B * 0.114 < 140
            : back.Index is < 7 or 8;
        return UiStyle.Plain.WithBackground(back).WithForeground(dark ? UiColor.Rgb(255, 255, 255) : UiColor.Rgb(0, 0, 0));
    }
}

/// <summary>A component that can give its rows directly, without drawing into a buffer first.</summary>
internal interface IRowSource
{
    List<Row> RowsFor(int width);
}

/// <summary>Replaces line, block and symbol characters by ASCII ones. Letters of any language stay.</summary>
internal static class AsciiGlyphs
{
    private const string From = "─━═╌┄╍┅▔▁▂▃▄▅▆▇█▉▊▋▌▍▎▏▐░▒▓│┃║╎┆┊┇•·∙●◉◆◇○◯◌◦■□▪▫▲△▼▽▶▷►▸▹◀◁◄◂✓✔✗✘✕×☐☑…«»‹›→←↑↓⚠ℹ★☆❯❮–—╸╺";
    private const string To__ = "--=-----_..-=+*###||||||.:%|||::::*..**ooo...##..^^vv>>>>><<<<vvxxxxox.<><>><^v!i**><----";

    public static string Map(string text)
    {
        if (System.Text.Ascii.IsValid(text)) return text;
        return string.Create(text.Length, text, static (span, source) =>
        {
            for (int i = 0; i < source.Length; i++) span[i] = Map(source[i]);
        });
    }

    public static char Map(char c)
    {
        if (c < 0x80) return c;
        int i = From.IndexOf(c);
        if (i >= 0) return To__[i];
        return c switch
        {
            >= '\u2500' and <= '\u257f' => '+', // corners and crossings
            '\u2800' => ' ',
            > '\u2800' and <= '\u28ff' => '*',
            >= '\u2580' and <= '\u259f' => '#',
            >= '\u2190' and <= '\u21ff' => '>',
            >= '\u25a0' and <= '\u27bf' => '*',
            _ => c,
        };
    }
}
