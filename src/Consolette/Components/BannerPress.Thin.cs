namespace Consolette;

/// <summary>A letter of thin lines: three rows, and a mark above it.</summary>
internal sealed record ThinGlyph(string[] Rows, int Width, char Mark = ' ');

/// <summary>Draws letters of thin lines.</summary>
internal sealed class ThinPress(BannerSpacing spacing) : BannerPress
{
    private const int High = 3;
    private static readonly Lazy<Dictionary<char, ThinGlyph>> Letters = new(Read);

    // A line ends in the middle of its character, so the next line of letters can follow at once.
    public override bool Gap => false;

    private static Dictionary<char, ThinGlyph> Read()
    {
        var letters = new Dictionary<char, ThinGlyph> { [' '] = new([.. Enumerable.Repeat("  ", High)], 2) };
        foreach (string block in BannerLetters.Thin.ReplaceLineEndings("\n").Split("\n\n"))
        {
            string[] rows = block.Split('\n'), names = rows[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[][] parts = [.. rows.Skip(1).Select(r => r.Split('¦'))];
            for (int i = 0; i < names.Length; i++)
            {
                int width = parts.Max(p => p[i].Length);
                letters[names[i][0]] = new ThinGlyph([.. parts.Select(p => p[i].PadRight(width))], width);
            }
        }

        string marked = BannerLetters.Marked, same = BannerLetters.Same;
        for (int i = 0; i < marked.Length; i += 3) letters[marked[i]] = letters[marked[i + 1]] with { Mark = marked[i + 2] };
        for (int i = 0; i < same.Length; i += 2) letters.TryAdd(same[i], letters[same[i + 1]]);
        return letters;
    }

    private static ThinGlyph? Find(string character) => character.Length != 1 ? null
        : Letters.Value.TryGetValue(character[0], out ThinGlyph? glyph) || Letters.Value.TryGetValue(char.ToUpperInvariant(character[0]), out glyph) ? glyph : null;

    private int Space => spacing switch { BannerSpacing.Wide => 2, BannerSpacing.Close or BannerSpacing.Merged => 0, _ => 1 };

    public override int Width(string line)
    {
        int width = -Space;
        Each(line, (character, columns) => width += Space + (Find(character)?.Width ?? columns));
        return Math.Max(0, width);
    }

    public override BannerCell[][] Draw(string line)
    {
        bool marks = false;
        Each(line, (character, _) => marks |= Find(character) is { Mark: not ' ' });
        int top = marks ? 1 : 0, x = 0;
        BannerCell[][] cells = Empty(top + High, Math.Max(1, Width(line)));
        Each(line, (character, columns) =>
        {
            if (Find(character) is { } glyph)
            {
                if (glyph.Mark != ' ') cells[0][x + glyph.Width / 2] = new BannerCell(glyph.Mark.ToString(), BannerInk.Letter);
                for (int y = 0; y < High; y++)
                {
                    for (int i = 0; i < glyph.Width; i++)
                    {
                        if (glyph.Rows[y][i] != ' ') cells[top + y][x + i] = new BannerCell(glyph.Rows[y].Substring(i, 1), BannerInk.Letter);
                    }
                }

                x += glyph.Width + Space;
                return;
            }

            cells[top + 1][x] = new BannerCell(character, BannerInk.Plain);
            for (int i = 1; i < columns; i++) cells[top + 1][x + i] = new BannerCell(string.Empty, BannerInk.Plain);
            x += columns + Space;
        });
        return cells;
    }
}
