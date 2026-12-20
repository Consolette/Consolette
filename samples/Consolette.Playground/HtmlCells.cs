using System.Globalization;
using System.Net;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Playground;

/// <summary>
/// Writes the text of a picture into a web page. Characters that many fonts take from another font get a cell of their own, an
/// <c>i</c> element that is one or two columns wide, so the columns stay straight.
/// </summary>
public static class HtmlCells
{
    /// <summary>Adds a text to the HTML.</summary>
    public static void Append(StringBuilder html, string text)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(text);
        int start = 0;
        while (start < text.Length)
        {
            int end = start;
            while (end < text.Length && IsInEveryFont(text[end]) && (end + 1 == text.Length || IsInEveryFont(text[end + 1]))) end++;
            if (end > start)
            {
                html.Append(Escape(text[start..end]));
                start = end;
                continue;
            }

            int length = StringInfo.GetNextTextElementLength(text, start);
            string element = text.Substring(start, length);
            html.Append(CharacterWidth.Width(element) switch
            {
                1 when length == 1 && IsInEveryFont(element[0]) => Escape(element),
                > 1 => $"<i class=\"w\">{Escape(element)}</i>",
                _ => $"<i>{Escape(element)}</i>",
            });
            start += length;
        }
    }

    /// <summary>
    /// The same for HTML that the library has written, for example <see cref="PlaySession.Html"/>. Blocks are drawn here with a color
    /// behind them and not by the font, because in most fonts they do not touch the row above. play.css has the classes.
    /// </summary>
    public static string Straight(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var straight = new StringBuilder(html.Length + html.Length / 4);
        int at = 0;
        while (at < html.Length)
        {
            int tag = html.IndexOf('<', at);
            if (tag < 0) tag = html.Length;
            if (tag > at) AppendWithBlocks(straight, WebUtility.HtmlDecode(html[at..tag]));
            if (tag == html.Length) break;
            at = html.IndexOf('>', tag) + 1;
            straight.Append(html, tag, at - tag);
        }

        return straight.ToString();
    }

    private static void AppendWithBlocks(StringBuilder html, string text)
    {
        int start = 0;
        while (start < text.Length)
        {
            int block = text.AsSpan(start).IndexOfAnyInRange(FirstBlock, LastBlock);
            if (block < 0) block = text.Length - start;
            if (block > 0) Append(html, text.Substring(start, block));
            start += block;
            if (start == text.Length) break;
            int end = start + 1;
            while (end < text.Length && text[end] == text[start]) end++;
            html.Append(ClassOf(text[start])).Append(text, start, end - start).Append("</b>");
            start = end;
        }
    }

    private const char FirstBlock = '▀', LastBlock = '▐';

    /// <summary>"--e" is the size in eighths of a cell.</summary>
    private static string ClassOf(char block) => block switch
    {
        '▀' => "<b class=\"up\">",
        '▐' => "<b class=\"right\">",
        <= '█' => $"<b class=\"low\" style=\"--e:{block - FirstBlock}\">",
        _ => $"<b class=\"left\" style=\"--e:{8 - (block - '█')}\">",
    };

    /// <summary>Letters, signs, lines and blocks: every font for terminals has them.</summary>
    private static bool IsInEveryFont(char c) => c < 0x300 || c is >= '\u0370' and < '\u0530' or >= '\u2010' and <= '\u2026' or '€' or >= '\u2500' and <= '\u259f';

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
