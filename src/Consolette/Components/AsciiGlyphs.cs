using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Replaces line, block and symbol characters by ASCII ones. Letters of any language stay. Everything keeps its width,
/// because the rows are already laid out: a sign with two columns gets a blank behind its ASCII character.
/// </summary>
internal static class AsciiGlyphs
{
    // The end of a text that was cut is ">", as pagers show it. A dot would make a shorter number out of a long one.
    private const string From = "─━═╌┄╍┅▔▁▂▃▄▅▆▇█▉▊▋▌▍▎▏▐░▒▓│┃║╎┆┊┇•·∙●◉◆◇○◯◌◦■□▪▫▲△▼▽▶▷►▸▹◀◁◄◂✓✔✗✘✕×☐☑…«»‹›→←↑↓⚠ℹ★☆❯❮–—╸╺✅❌❎✖☒❗❕❓❔➕➖➗⛔⚪➜➡‖";
    private const string To__ = "--=-----_..-=+*###||||||.:%|||::::*..**ooo...##..^^vv>>>>><<<<vvxxxxov><><>><^v!i**><----vxxxx!!??+-/xo>>=";

    public static string Map(string text)
    {
        if (Ascii.IsValid(text)) return text;
        if (!CharacterWidth.IsSimple(text)) return MapWide(text);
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

    /// <summary>The same for a text with wide characters or marks. A sign goes away with all that belongs to it.</summary>
    private static string MapWide(string text)
    {
        var mapped = new StringBuilder(text.Length + 8);
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int columns);
            char sign = Map(text[i]);
            if (sign == text[i]) mapped.Append(text, i, length);
            else mapped.Append(sign).Append(' ', Math.Max(0, columns - 1));
            i += length;
        }

        return mapped.ToString();
    }
}
