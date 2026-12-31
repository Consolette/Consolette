using System.Net;
using System.Text;

namespace Consolette.Rendering;

/// <summary>A drawn buffer as text: plain, with color codes, or as HTML.</summary>
public static partial class ScreenText
{
    /// <summary>The characters without colors. Spaces at the end of rows are cut; rows are separated by "\n".</summary>
    public static string Plain(ScreenBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var rows = new string[buffer.Height];
        for (int row = 0; row < rows.Length; row++) rows[row] = PlainRow(buffer, row);
        return string.Join('\n', rows);
    }

    /// <summary>A text for a code of the terminal: in one line, without signs that nobody sees, and with whole signs in at most <paramref name="mostBytes"/>.</summary>
    internal static string OneLine(string? text, int mostBytes)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        char[] signs = RowKit.Clean(text).ToCharArray();
        for (int i = 0; i < signs.Length; i++)
        {
            if (char.IsControl(signs[i]) || signs[i] is '\u2028' or '\u2029') signs[i] = ' ';
        }

        string line = new string(signs).Trim();
        int end = 0;
        for (int bytes = 0; end < line.Length;)
        {
            int length = CharacterWidth.NextCluster(line.AsSpan(end), out _);
            bytes += Encoding.UTF8.GetByteCount(line.AsSpan(end, length));
            if (bytes > mostBytes) break;
            end += length;
        }

        return line[..end];
    }

    internal static string PlainRow(ScreenBuffer buffer, int row)
    {
        var text = new StringBuilder(buffer.Width);
        for (int column = 0; column < buffer.Width; column++)
        {
            buffer.ReadCell(column, row).AppendTo(text);
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>The characters with color codes. Every row starts and ends without a color, so rows can be used one by one.</summary>
    public static string Ansi(ScreenBuffer buffer, ColorMode colors)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (colors == ColorMode.None) return Plain(buffer);
        using var text = new RentedText(buffer.Capacity + buffer.Height);
        for (int row = 0; row < buffer.Height; row++)
        {
            if (row > 0) text.Append('\n');
            UiStyle style = default;
            ReadOnlySpan<Cell> cells = buffer.Cells.AsSpan(row * buffer.Width, End(buffer, row));
            for (int start = 0; start < cells.Length;)
            {
                int end = start;
                while (end < cells.Length && (cells[end].IsContinuation || cells[end].HasStyleOf(cells[start]))) end++;
                Change(text, style, style = cells[start].Style, colors);
                text.Append(cells[start..end]);
                start = end;
            }

            Change(text, style, default, colors);
        }

        GC.KeepAlive(buffer); // it holds the links of its cells
        return text.ToString();
    }

    /// <summary>A row with color codes and with the blanks at its end.</summary>
    internal static string Ansi(Row row, ColorMode colors)
    {
        using var text = new RentedText(row.Columns() + 16);
        UiStyle style = default;
        foreach (TextSegment part in row)
        {
            Change(text, style, style = part.Style, colors);
            text.Append(Visible(part.Text));
        }

        Change(text, style, default, colors);
        return text.ToString();
    }

    /// <summary>
    /// The characters of a text that a picture would show, with its line ends and tabs. Codes and signs without a width stay out: a name that
    /// comes from outside must not give a command to the terminal or turn the direction of the text around.
    /// </summary>
    internal static string Visible(string text)
    {
        if (CharacterWidth.IsSimple(text)) return text;
        var seen = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            if (c is '\n' or '\r' or '\t' or '\f' or '\u0085' or '\0')
            {
                seen.Append(c is '\0' ? ' ' : c is '\f' or '\u0085' ? '\n' : c); // two rare line ends, and a zero is an empty place
                i++;
                continue;
            }

            int width = 0, length = c == '\x1b' ? EscapeCodes.Length(text.AsSpan(i), out _) : CharacterWidth.NextCluster(text.AsSpan(i), out width);
            if (width > 0) seen.Append(text, i, length);
            i += length;
        }

        return seen.ToString();
    }

    /// <summary>The codes from one style to the next. Every sequence starts from nothing, so only the end of all colors needs a reset.</summary>
    private static void Change(RentedText text, UiStyle from, UiStyle to, ColorMode colors)
    {
        if (from == to) return;
        if (from.Target != to.Target) text.Append(to.Target?.Code ?? LinkTarget.End);
        if (!to.IsEmpty) text.Append(StyleSequence.For(to, colors).Sequence);
        else if (!from.IsEmpty) text.Append("\x1b[0m");
    }

    /// <summary>One <c>pre</c> element with a <c>span</c> for every run of cells in one style.</summary>
    public static string Html(ScreenBuffer buffer, UiTheme theme)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        int rows = buffer.Height;
        while (rows > 0 && End(buffer, rows - 1) == 0) rows--;

        string page = Hex(PageColor(theme), theme);
        var html = new StringBuilder($"<pre class=\"term\" style=\"--term-bg:{page};background:{page};color:{Hex(theme.Text, theme)};\">");
        for (int row = 0; row < rows; row++)
        {
            if (row > 0) html.Append('\n');
            foreach (TextSegment run in Runs(buffer, row))
            {
                string text = WebUtility.HtmlEncode(run.Text);
                string css = Css(run.Style, theme, run.Text.Any(char.IsLetterOrDigit));
                string span = css.Length == 0 ? text : $"<span style=\"{css}\">{text}</span>";
                html.Append(run.Style.LinkAddress is { } link && IsWebAddress(link)
                    ? $"<a href=\"{WebUtility.HtmlEncode(link)}\" style=\"color:inherit\">{span}</a>"
                    : span);
            }
        }

        return html.Append("</pre>").ToString();
    }

    /// <summary>Only addresses that open a page or a mail: a "javascript:" link must never get into a page.</summary>
    private static bool IsWebAddress(string link) =>
        Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https" or "mailto";

    /// <summary>The column behind the last cell of a row that shows something.</summary>
    private static int End(ScreenBuffer buffer, int row)
    {
        ReadOnlySpan<Cell> cells = buffer.Cells.AsSpan(row * buffer.Width, buffer.Width);
        int end = cells.Length;
        while (end > 0 && cells[end - 1] is { IsContinuation: false, Rune.Value: 0 or ' ', ShowsBlank: false }) end--;
        return end;
    }

    /// <summary>The runs of a row: neighbours with the same style together, without the empty cells at the end.</summary>
    internal static List<TextSegment> Runs(ScreenBuffer buffer, int row)
    {
        ReadOnlySpan<Cell> cells = buffer.Cells.AsSpan(row * buffer.Width, End(buffer, row));
        var runs = new List<TextSegment>();
        var text = new StringBuilder();
        for (int start = 0; start < cells.Length;)
        {
            int end = start;
            while (end < cells.Length && (cells[end].IsContinuation || cells[end].HasStyleOf(cells[start]))) cells[end++].AppendTo(text);
            runs.Add(new TextSegment(text.ToString(), cells[start].Style));
            text.Clear();
            start = end;
        }

        GC.KeepAlive(buffer); // it holds the links of its cells
        return runs;
    }

    /// <summary>The CSS of a style. The color of words moves to the text color until they can be read on their background.</summary>
    internal static string Css(UiStyle style, UiTheme theme, bool words = true)
    {
        if (style.WithoutLink.IsEmpty) return string.Empty;
        (UiColor front, UiColor back) = Colors(style, theme, words);
        var css = new StringBuilder($"color:{Hex(front, theme)};");
        if (back.Kind != ColorKind.None) css.Append($"background:{Hex(back, theme)};");
        if (style.IsBold) css.Append("font-weight:700;");
        if (style.IsDim) css.Append("opacity:.65;");
        if (style.IsItalic) css.Append("font-style:italic;");
        string lines = LinesOf(style);
        if (lines.Length > 0) css.Append($"text-decoration:{lines};");
        return css.ToString();
    }

    private static string LinesOf(UiStyle style) =>
        ((style.IsUnderline ? " underline" : "") + (style.IsOverline ? " overline" : "") + (style.IsStrike ? " line-through" : "")).TrimStart();

    /// <summary>The two colors of a style on a page. The second one is empty when the background of the page can be seen.</summary>
    private static (UiColor Front, UiColor Back) Colors(UiStyle style, UiTheme theme, bool words)
    {
        UiColor front = style.Foreground.Kind == ColorKind.None ? theme.Text : style.Foreground;
        UiColor back = style.Background;
        if (style.IsReverse) (front, back) = (back.Kind == ColorKind.None ? PageColor(theme) : back, front);

        UiColor behind = back.Kind == ColorKind.None ? PageColor(theme) : back;
        if (words)
        {
            // The page shows the basic colors of a terminal in its own tones, so these are compared.
            (front, behind) = (UiColor.FromHex(Hex(front, theme)), UiColor.FromHex(Hex(behind, theme)));
            front = UiTheme.Readable(front, behind, UiTheme.Contrast(theme.Text, behind) >= 3 ? theme.Text : RowKit.Filled(behind).Foreground, 3);
        }

        return (front, back);
    }

    internal static UiColor PageColor(UiTheme theme) =>
        theme.Background.Kind != ColorKind.None ? theme.Background : theme.IsLight ? UiColor.Rgb(0xfb, 0xfb, 0xfd) : UiColor.Rgb(0x0d, 0x11, 0x17);

    // How terminals usually show the 16 basic colors; on a light page the darker variant.
    private static readonly string[] Basic =
        ["#000000", "#cd3131", "#0dbc79", "#c5a21a", "#2f7de0", "#bc3fbc", "#11a8cd", "#cccccc",
         "#7f8790", "#ff6b63", "#4fe08c", "#f5e663", "#5ca8ff", "#e07ce0", "#4fd8ee", "#ffffff"];

    /// <summary>The 16 basic colors on a page.</summary>
    internal static string[] BasicColors(bool onLight) => onLight ? BasicOnLight : Basic;

    private static readonly string[] BasicOnLight =
        ["#000000", "#b3261e", "#0b7a3e", "#8a6500", "#0b57c2", "#8e2a9a", "#0a7285", "#4b5563",
         "#6b7280", "#c62828", "#1b8a4b", "#8f6b00", "#1a66d9", "#a13bb0", "#0d7f94", "#1f2328"];

    internal static string Hex(UiColor color, UiTheme theme)
    {
        if (color.Kind == ColorKind.None) color = theme.Text;
        if (color.Kind != ColorKind.Rgb && color.Index < 16) return (theme.IsLight ? BasicOnLight : Basic)[color.Index];
        var (r, g, b) = color.ToRgb();
        return $"#{r:x2}{g:x2}{b:x2}";
    }
}
