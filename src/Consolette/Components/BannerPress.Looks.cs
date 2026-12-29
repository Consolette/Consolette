namespace Consolette;

// The looks that need more than one dot after the other: letters that lean, that stand in front of something or have a shadow.
internal sealed partial class DotPress
{
    /// <summary>Where the shadow falls, in dots.</summary>
    public int ShadowRight { get; init; }

    /// <summary>Where the shadow falls, in dots. A row has two of them.</summary>
    public int ShadowDown { get; init; }

    /// <summary>The whole rows that the shadow needs, below zero when it falls up.</summary>
    private int ShadowRows => Math.Sign(ShadowDown) * ((Math.Abs(ShadowDown) + 1) / 2);

    /// <summary>The rows above the letters that only the shadow needs.</summary>
    private int RowsAbove => Math.Max(0, -ShadowRows);

    /// <summary>The letters lean to the right by one quarter of a character for every half row.</summary>
    private static BannerCell[][] Slant(Picture dots, BannerCell[][] cells)
    {
        bool Has(int quarter, int y)
        {
            int x = quarter - (dots.Height - 1 - y);
            return x >= 0 && dots.Has(x / 2, y);
        }

        for (int y = 0; y < cells.Length; y++)
        {
            for (int x = 0; x < cells[y].Length; x++)
            {
                int quarters = (Has(x * 2, y * 2) ? 1 : 0) + (Has(x * 2 + 1, y * 2) ? 2 : 0) + (Has(x * 2, y * 2 + 1) ? 4 : 0) + (Has(x * 2 + 1, y * 2 + 1) ? 8 : 0);
                if (quarters != 0) cells[y][x] = new BannerCell(" ▘▝▀▖▌▞▛▗▚▐▜▄▙▟█".Substring(quarters, 1), BannerInk.Letter);
            }
        }

        return cells;
    }

    /// <summary>A double line runs around the right and the lower side of every letter.</summary>
    private static BannerCell[][] Depth(Picture dots, BannerCell[][] cells)
    {
        for (int y = 0; y < cells.Length; y++)
        {
            for (int x = 0; x < cells[y].Length; x++)
            {
                if (dots.Has(x, y))
                {
                    cells[y][x] = new BannerCell("█", BannerInk.Letter);
                    continue;
                }

                string? line = (dots.Has(x - 1, y), dots.Has(x, y - 1), dots.Has(x - 1, y - 1)) switch
                {
                    (true, true, _) => "╔",
                    (true, false, true) => "║",
                    (true, false, false) => "╗",
                    (false, true, true) => "═",
                    (false, true, false) => "╚",
                    (false, false, true) => "╝",
                    _ => null,
                };
                if (line is not null) cells[y][x] = new BannerCell(line, BannerInk.Edge);
            }
        }

        return cells;
    }

    /// <summary>
    /// With colors the shadow is as fine as the letters: half a character can be a letter and the other half its shadow. Without colors both would
    /// look the same, so the shadow is made of dots there.
    /// </summary>
    private BannerCell[][] Shadow(Picture dots, BannerCell[][] cells)
    {
        bool plain = PlainText.IsActive;
        int right = ShadowRight, down = plain ? ShadowRows : ShadowDown, steps = Math.Max(Math.Abs(right), Math.Abs(down));
        int left = Math.Max(0, -right), above = RowsAbove * 2;

        bool Letter(int x, int y) => dots.Has(x - left, y - above);
        bool Cell(int x, int y) => Letter(x, y * 2) || Letter(x, y * 2 + 1);
        bool Behind(int x, int y, Func<int, int, bool> has)
        {
            for (int i = 1; i <= steps; i++)
            {
                if (has(x - (int)Math.Round((double)right * i / steps), y - (int)Math.Round((double)down * i / steps))) return true;
            }

            return false;
        }

        BannerInk Ink(int x, int y) => Letter(x, y) ? BannerInk.Letter : !plain && Behind(x, y, Letter) ? BannerInk.Shadow : BannerInk.None;
        for (int y = 0; y < cells.Length; y++)
        {
            for (int x = 0; x < cells[y].Length; x++)
            {
                (BannerInk upper, BannerInk lower) = (Ink(x, y * 2), Ink(x, y * 2 + 1));
                if (upper != BannerInk.None || lower != BannerInk.None)
                {
                    cells[y][x] = upper == lower ? new BannerCell("█", upper)
                        : lower == BannerInk.None || upper == BannerInk.Letter ? new BannerCell("▀", upper, lower) : new BannerCell("▄", lower, upper);
                }
                else if (plain && Behind(x, y, Cell)) cells[y][x] = new BannerCell("░", BannerInk.Shadow);
            }
        }

        return cells;
    }
}
