using Consolette.Rendering;

namespace Consolette;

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
