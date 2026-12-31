using System.Buffers;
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
    /// The same for HTML that the library has written, for example <see cref="PlaySession.Html"/>, with a tag around every block, see
    /// <see cref="BlockClass"/>.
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
            int block = text.AsSpan(start).IndexOfAny(Blocks);
            if (block < 0) block = text.Length - start;
            if (block > 0) Append(html, text.Substring(start, block));
            start += block;
            if (start == text.Length) break;
            int end = start + 1;
            while (end < text.Length && text[end] == text[start]) end++;
            html.Append("<b class=").Append(BlockClass(text[start])).Append('>').Append(text, start, end - start).Append("</b>");
            start = end;
        }
    }

    /// <summary>
    /// The characters that are a part of a filled cell. The page fills this part itself and does not draw the character: the blocks of most
    /// fonts do not touch each other.
    /// </summary>
    public static SearchValues<char> Blocks { get; } = SearchValues.Create("▀▁▂▃▄▅▆▇█▉▊▋▌▍▎▏▐▔▕▖▗▘▙▚▛▜▝▞▟");

    /// <summary>
    /// The class of a block in site.css, or an empty text for every other character: "u4" is the lower half, "u8" the whole cell, "l3" three
    /// eighths at the left, "o4" the upper half, "r4" the right one.
    /// </summary>
    public static string BlockClass(char block) => !Blocks.Contains(block) ? "" : block switch
    {
        '▀' => "o4",
        '▔' => "o1",
        '▐' => "r4",
        '▕' => "r1",
        <= '█' => $"u{block - '▀'}",
        <= '▏' => $"l{'▐' - block}",
        _ => $"q{(int)block & 15:x}", // some quarters of a cell, by the last digit of the character
    };

    /// <summary>Letters, signs, lines and blocks: every font for terminals has them.</summary>
    private static bool IsInEveryFont(char c) => c < 0x300 || c is >= '\u0370' and < '\u0530' or >= '\u2010' and <= '\u2026' or '€' or >= '\u2500' and <= '\u259f';

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
