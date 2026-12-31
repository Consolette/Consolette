global using Row = System.Collections.Generic.List<Consolette.TextSegment>;

using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Helpers for components that are made of rows of styled text.</summary>
internal static class RowKit
{
    public static Row Of(string text, UiStyle style) => new Row().Put(text, style);

    public static Row Put(this Row row, string text, UiStyle style)
    {
        if (text.Length == 0) return row;
        if (text.AsSpan().IndexOfAny('\t', '\x1b') >= 0) text = Expand(text, row.Columns());
        row.Add(new TextSegment(text, style));
        return row;
    }

    public static Row Put(this Row row, Row other)
    {
        row.AddRange(other);
        return row;
    }

    public static int Columns(this Row row) => TextLayout.WidthOf(row);

    public static int Widest(IEnumerable<Row> rows)
    {
        int widest = 0;
        foreach (Row row in rows) widest = Math.Max(widest, row.Columns());
        return widest;
    }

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

    /// <summary>A copy of the row on this background. Parts that have their own background keep it.</summary>
    public static Row On(this Row row, UiColor background) =>
        row.ConvertAll(s => s.Style.Background.Kind == ColorKind.None ? new TextSegment(s.Text, s.Style.On(background)) : s);

    /// <summary>A copy of the row in one style, whatever its parts looked like.</summary>
    public static Row OnStyle(this Row row, UiStyle style) => row.ConvertAll(s => new TextSegment(s.Text, style));

    /// <summary>Text whose color flows through a gradient. <paramref name="start"/> and <paramref name="total"/> place
    /// it inside something wider, so several parts can share one gradient.</summary>
    public static Row Paint(string text, Gradient gradient, UiStyle style = default, int start = 0, int total = 0)
    {
        if (total <= 0) total = CharacterWidth.Width(text);
        var row = new Row();
        int column = start;
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int columns);
            row.Put(text.Substring(i, length), style.Color(gradient.At(total < 2 ? 0 : (double)column / (total - 1))));
            column += columns;
            i += length;
        }

        return row;
    }

    /// <summary>The row with ASCII characters instead of lines and signs.</summary>
    public static Row ToAscii(Row row) => UI.Plain ? PlainRows.Of(row) : row.ConvertAll(s => new TextSegment(AsciiGlyphs.Map(s.Text), s.Style));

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

    /// <summary>The part of the row from one column to another.</summary>
    public static Row Take(this Row row, int from, int to) => new RowCutter(row).Take(from, to);

    /// <summary>The text, shortened with … when it is wider than width. Never cuts a character in two.</summary>
    public static string Shorten(string text, int width)
    {
        if (width < 1) return string.Empty;
        if (CharacterWidth.Width(text) <= width) return text;
        int used = 0, end = 0;
        while (end < text.Length)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(end), out int columns);
            if (used + columns > width - 1) break;
            used += columns;
            end += length;
        }

        return text[..end].TrimEnd() + "…";
    }

    public static List<Row> Wrap(string text, UiStyle style, int width) => TextLayout.Wrap([new TextSegment(text, style)], width);

    /// <summary>The rows of a drawn buffer, without the empty cells at the end of each row.</summary>
    public static List<Row> FromBuffer(ScreenBuffer buffer)
    {
        var rows = new List<Row>(buffer.Height);
        var text = new System.Text.StringBuilder();
        for (int y = 0; y < buffer.Height; y++)
        {
            ReadOnlySpan<Cell> cells = buffer.Cells.AsSpan(y * buffer.Width, buffer.Width);
            int end = cells.Length;
            while (end > 0 && cells[end - 1].IsEmpty) end--;
            var row = new Row();
            for (int start = 0, next; start < end; start = next)
            {
                next = start;
                while (next < end && (cells[next].IsContinuation || cells[next].HasStyleOf(cells[start]))) cells[next++].AppendTo(text);
                row.Put(text.ToString(), cells[start].Style);
                text.Clear();
            }

            rows.Add(row);
        }

        GC.KeepAlive(buffer); // it holds the links of its cells
        return rows;
    }

    /// <summary>Draws a frame around the rows. Every row gets one space on each side.</summary>
    public static List<Row> Frame(List<Row> rows, int width, PaneStyle look, UiStyle? border, UiTheme theme, Row? title = null) =>
        new Frame(look, theme) { Border = border, Title = title ?? [] }.Around(rows, width);

    /// <summary>A number in a sentence: 12480 is "12,480", 41.5 is "41.5", 0.0042 stays 0.0042.</summary>
    public static string Number(double value) => ValueFormat.Number(value);

    /// <summary>Any value as text, in the way of <see cref="UI.Culture"/>.</summary>
    public static string Text(object? value) => value switch
    {
        null => "-",
        string text => text,
        _ when UI.Values.Of(value)?.Text(value) is { } own => own,
        bool yes => yes ? Said("yes") : Said("no"),
        DateTime { TimeOfDay.Ticks: 0 } day => ValueFormat.Day(DateOnly.FromDateTime(day)),
        DateTime time => ValueFormat.Minute(time),
        DateTimeOffset time => ValueFormat.Minute(time.DateTime),
        DateOnly day => ValueFormat.Day(day),
        TimeSpan time => ValueFormat.Duration(time),
        decimal exact => ValueFormat.Number(exact),
        double number => Number(number),
        float number => Number(number),
        Enum name => EnumNames.Of(name),
        IFormattable number => number.ToString(null, UI.Culture),
        System.Collections.IEnumerable list => Several(list),
        _ => value.ToString() ?? "-",
    };

    private static string Several(System.Collections.IEnumerable list)
    {
        var all = new List<string>();
        if (ObjectParts.IsDictionary(list))
        {
            foreach ((string name, object? value) in ObjectParts.Entries(list)) all.Add(name + ": " + Text(value));
        }
        else
        {
            foreach (object? value in list) all.Add(Text(value));
        }

        return string.Join(", ", all);
    }

    /// <summary>The same with a format of .NET or one of ours, see <see cref="ValueFormat.Of"/>.</summary>
    public static string Text(object? value, string? format) =>
        value is not null && format is not null && ValueFormat.Of(value, format) is { } text ? text : Text(value);

    /// <summary>The value of a table cell: 41.5 and 12.0 stand below each other, yes and no are marks.</summary>
    public static string CellText(object? value, string? format = null) => value switch
    {
        null => "–",
        _ when format is not null && ValueFormat.Of(value, format) is { } text => text,
        _ when UI.Values.Of(value)?.Text(value) is { } own => own,
        bool yes => UI.Plain ? Text(yes) : yes ? "✓" : "✗",
        double number => ValueFormat.Aligned(number, ValueFormat.Decimals(number)),
        float number => ValueFormat.Aligned(number, ValueFormat.Decimals(number)),
        decimal exact => ValueFormat.Aligned(exact, ValueFormat.Decimals(exact)),
        DateTime time => ValueFormat.Minute(time),
        _ => Text(value),
    };

    /// <summary>The text without escape codes, so that a value can never change colors or move the cursor.</summary>
    public static string Clean(string text)
    {
        int at = text.IndexOf('\x1b');
        if (at < 0) return text;
        var clean = new System.Text.StringBuilder(text.Length).Append(text, 0, at);
        while (at < text.Length)
        {
            if (text[at] == '\x1b') at += EscapeCodes.Length(text.AsSpan(at), out _);
            else clean.Append(text[at++]);
        }

        return clean.ToString();
    }

    /// <summary>
    /// The text without escape codes and with blanks for every tab, up to the next column that can be divided by four.
    /// <paramref name="column"/> is the place where the text begins.
    /// </summary>
    public static string Expand(string text, int column = 0)
    {
        text = Clean(text);
        if (!text.Contains('\t')) return text;
        var all = new System.Text.StringBuilder(text.Length + 8);
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] is not ('\t' or '\n')) continue;
            all.Append(text, start, i - start);
            column += CharacterWidth.Width(text[start..i]);
            start = i + 1;
            if (i == text.Length) break;
            if (text[i] == '\n')
            {
                all.Append('\n');
                column = 0;
                continue;
            }

            int blanks = 4 - column % 4;
            all.Append(' ', blanks);
            column += blanks;
        }

        return all.ToString();
    }

    /// <summary>A name or a label: no codes, no tabs, and one blank for a line break with everything empty around it.</summary>
    public static string OneRow(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        text = Expand(text).ReplaceLineEndings("\n");
        if (!text.Contains('\n')) return text;
        string[] lines = text.Split('\n');
        var row = new StringBuilder(lines[0].TrimEnd(' '));
        for (int i = 1; i < lines.Length; i++)
        {
            string line = i < lines.Length - 1 ? lines[i].Trim(' ') : lines[i].TrimStart(' ');
            if (line.Length > 0 || i == lines.Length - 1) row.Append(' ').Append(line);
        }

        return row.ToString();
    }

    /// <summary>What a component without data shows.</summary>
    public static List<Row> NoData(UiTheme theme) => [Of(Said("(no data)"), theme.MutedStyle)];

    public static UiColor Color(this Tone tone, UiTheme theme) => ToneResolver.Resolve(tone, theme).Foreground;

    public static UiStyle Style(this Tone tone, UiTheme theme) => ToneResolver.Resolve(tone, theme);

    /// <summary>Text on a filled background: white as long as it is easy to read, else black.</summary>
    public static UiStyle Filled(UiColor back)
    {
        UiColor white = UiColor.Rgb(255, 255, 255);
        return UiStyle.Plain.On(back).Color(UiTheme.Contrast(white, back) >= 3 ? white : UiColor.Rgb(0, 0, 0));
    }
}
