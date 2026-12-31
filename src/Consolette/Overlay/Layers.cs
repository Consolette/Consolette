using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Puts rows on top of a finished picture: overlays, dialogs, the palette and toasts all come through here. It knows what
/// happens when an edge cuts a wide character in two, and which background belongs to the page below.
/// </summary>
internal static class Layers
{
    /// <summary>Puts a box on the page. The part of it that does not fit is cut.</summary>
    public static void Put(ScreenBuffer page, List<Row> rows, Spot spot, OverlayStyle look, UiTheme theme, int sides = 0, int above = 0)
    {
        int width = Math.Min(page.Width, RowKit.Widest(rows)), height = Math.Min(page.Height, rows.Count);
        if (width < 1 || height < 1) return;
        UiColor paper = Paper(page);
        if (look.Veil is { } veil) Cover(page, veil, theme);
        else if (look.Dims) Dim(page, new Glass(theme.Text, paper.Kind == ColorKind.None ? Ground(theme) : paper, 0.62));

        int x = Column(page.Width, width, spot, sides);
        int y = Along(page.Height, height, spot is Spot.TopLeft or Spot.Top or Spot.TopRight, spot is Spot.BottomLeft or Spot.Bottom or Spot.BottomRight, above);
        Surround(page, look, theme, paper, x, y, width, height);
        PutAt(page, rows, x, y);
    }

    /// <summary>
    /// Puts a box directly below a cell, where a menu opens, or above it when there is no room, so the row of the cell can still be read. In a window that
    /// is too low for both it stands beside the cell. All of it is always inside of the page.
    /// </summary>
    public static void PutBeside(ScreenBuffer page, List<Row> rows, (int Column, int Row) cell, OverlayStyle look, UiTheme theme)
    {
        int width = Math.Min(page.Width, RowKit.Widest(rows)), height = Math.Min(page.Height, rows.Count), below = page.Height - cell.Row - 1;
        if (width < 1 || height < 1) return;
        bool covers = height > below && height > cell.Row;
        int x = !covers || cell.Column + 1 + width <= page.Width ? cell.Column + (covers ? 1 : 0) : cell.Column - width;
        int y = height <= below ? cell.Row + 1 : covers ? page.Height - height : cell.Row - height;
        (x, y) = (Math.Clamp(x, 0, page.Width - width), Math.Clamp(y, 0, page.Height - height));
        Surround(page, look, theme, Paper(page), x, y, width, height);
        PutAt(page, rows, x, y);
    }

    /// <summary>The first column of something that stands at this spot.</summary>
    public static int Column(int room, int width, Spot spot, int margin) =>
        Along(room, width, spot is Spot.TopLeft or Spot.Left or Spot.BottomLeft, spot is Spot.TopRight or Spot.Right or Spot.BottomRight, margin);

    /// <summary>Puts rows at an exact place. Nothing of the page shines through.</summary>
    public static void PutAt(ScreenBuffer page, List<Row> rows, int x, int y)
    {
        int width = Math.Min(page.Width - x, RowKit.Widest(rows)), height = Math.Min(page.Height - y, rows.Count);
        if (width < 1 || height < 1) return;
        UiColor paper = Paper(page);
        var box = ScreenBuffer.Create(width, height);
        TextLayout.Draw(box, 0, 0, rows, height);
        for (int row = 0; row < height; row++)
        {
            Separate(page, x, y + row);
            Separate(page, x + width, y + row);
            for (int column = 0; column < width; column++)
            {
                Cell cell = box.ReadCell(column, row);
                if (cell.IsEmpty) cell.Rune = new Rune(' '); // hides what is below
                if (cell.Style.Background.Kind == ColorKind.None) cell.Style = cell.Style.On(paper);
                page.Put(x + column, y + row, cell);
            }
        }

        GC.KeepAlive(box); // it holds the links of its cells
    }

    /// <summary>The columns or rows before the box: at the start, at the end or in the middle.</summary>
    private static int Along(int room, int size, bool start, bool end, int margin)
    {
        int free = Math.Max(0, room - size);
        return start ? Math.Min(margin, free) : end ? Math.Max(0, free - margin) : free / 2;
    }

    /// <summary>The background of the page, when a program paints one: the color of its first corner.</summary>
    private static UiColor Paper(ScreenBuffer page) => page.ReadCell(0, 0).Style.Background is var first && first == page.ReadCell(page.Width - 1, page.Height - 1).Style.Background
        ? first : UiColor.None;

    /// <summary>An edge goes through this column. A wide character that would lose one half becomes two blanks.</summary>
    private static void Separate(ScreenBuffer page, int x, int y)
    {
        if (!page.ReadCell(x, y).IsContinuation) return;
        for (int column = x - 1; column <= x; column++)
            page.WriteCell(column, y, ' ', UiStyle.Plain.On(page.ReadCell(column, y).Style.Background));
    }

    // ------------------------------------------------------------------ the page below

    private static UiColor Ground(UiTheme theme) =>
        theme.Background.Kind != ColorKind.None ? theme.Background : theme.IsLight ? UiColor.Rgb(250, 250, 250) : UiColor.Rgb(16, 18, 22);

    /// <summary>
    /// Lies between a page and the question in front of it. Every color goes most of the way to the one of the page: the texts, and also what is painted, such as a
    /// marked row, the cells of a heatmap or a picture.
    /// </summary>
    /// <param name="Text">The color of a text that has none.</param>
    /// <param name="Page">The color of the page.</param>
    /// <param name="Amount">0 shows everything as it is, 1 hides all of it.</param>
    internal readonly record struct Glass(UiColor Text, UiColor Page, double Amount)
    {
        public UiColor Of(UiColor color) => color.Kind == ColorKind.None ? color : color.Mix(Page, Amount);

        public UiStyle Of(UiStyle style)
        {
            UiStyle quiet = style.Bold(false).Color(Of(style.Foreground.Kind == ColorKind.None ? Text : style.Foreground)).On(Of(style.Background));
            return style.Target is { Picture: { } picture } mark ? quiet.WithTarget(picture.Behind(this).MarkOf(mark.Item, mark.Below)) : quiet;
        }
    }

    private static void Dim(ScreenBuffer page, Glass glass) => Recolor(page, 0, 0, page.Width, page.Height, glass.Of);

    /// <summary>One style on its way to the background: 0 is the style itself, 1 cannot be seen any more.</summary>
    public static UiStyle Dimmed(UiStyle style, UiTheme theme, double amount) =>
        Faded(style, theme, style.Background.Kind == ColorKind.None ? Ground(theme) : style.Background, amount);

    private static UiStyle Faded(UiStyle style, UiTheme theme, UiColor to, double amount) =>
        style.Bold(false).Color((style.Foreground.Kind == ColorKind.None ? theme.Text : style.Foreground).Mix(to, amount));

    /// <summary>Another color for the cells of a rectangle. A page has few different styles, so each one is worked out once.</summary>
    private static void Recolor(ScreenBuffer page, int x, int y, int width, int height, Func<UiStyle, UiStyle> change)
    {
        var known = new Dictionary<UiStyle, UiStyle>();
        for (int row = Math.Max(0, y); row < Math.Min(page.Height, y + height); row++)
        {
            for (int column = Math.Max(0, x); column < Math.Min(page.Width, x + width); column++)
            {
                Cell cell = page.ReadCell(column, row);
                // Both halves of a wide character always have one style: the one of its first half.
                if (cell.IsContinuation && column == x) continue;
                Change(cell, column);
                if (column == x + width - 1 && page.ReadCell(column + 1, row) is { IsContinuation: true } half) Change(half, column + 1);

                void Change(Cell one, int at)
                {
                    if (!known.TryGetValue(one.Style, out UiStyle style)) known[one.Style] = style = change(one.Style);
                    if (one.IsEmpty && style.Background.Kind == ColorKind.None) return;
                    one.Style = style;
                    if (one.Rune.Value == 0) one.Rune = new Rune(' ');
                    page.Put(at, row, one);
                }
            }
        }
    }

    private static void Cover(ScreenBuffer page, char veil, UiTheme theme)
    {
        UiStyle style = theme.BorderStyle.Color(theme.Border.Mix(Ground(theme), 0.45));
        for (int y = 0; y < page.Height; y++)
        {
            for (int x = 0; x < page.Width; x++) page.WriteCell(x, y, veil, style.On(page.ReadCell(x, y).Style.Background));
        }
    }

    // ------------------------------------------------------------------ around the box

    private static UiColor Shade(UiTheme theme) => theme.IsLight ? UiColor.Rgb(176, 180, 190) : UiColor.Rgb(72, 76, 88);

    private static void Surround(ScreenBuffer page, OverlayStyle look, UiTheme theme, UiColor paper, int x, int y, int width, int height)
    {
        switch (look.Shadow)
        {
            case ShadowKind.Soft:
                // Darker than the page when the page is painted, else a quiet gray that can be seen on every terminal.
                UiColor dark = theme.IsLight ? Ground(theme).Mix(UiColor.Rgb(60, 64, 80), 0.2) : Ground(theme).Mix(theme.Border, 0.4);
                UiStyle InShadow(UiStyle style) => Faded(style, theme, dark, 0.5).On(dark);
                Recolor(page, x + width, y + 1, 2, height, InShadow);
                Recolor(page, x + 2, y + height, width - 2, 1, InShadow);
                break;
            case ShadowKind.Solid:
                UiStyle solid = Shade(theme);
                Char(page, x + width, y, '▄', solid);
                for (int row = 1; row < height; row++) Char(page, x + width, y + row, '█', solid);
                for (int column = 1; column <= width; column++) Char(page, x + column, y + height, '▀', solid);
                break;
            case ShadowKind.Pattern:
                UiStyle dots = Shade(theme);
                for (int row = 1; row < height; row++)
                {
                    Char(page, x + width, y + row, look.Pattern, dots);
                    Char(page, x + width + 1, y + row, look.Pattern, dots);
                }

                for (int column = 2; column < width + 2; column++) Char(page, x + column, y + height, look.Pattern, dots);
                break;
            case ShadowKind.Glow:
                UiStyle light = theme.Accent.Mix(Ground(theme), 0.55);
                for (int column = 0; column < width; column++)
                {
                    Char(page, x + column, y - 1, '▄', light);
                    Char(page, x + column, y + height, '▀', light);
                }

                for (int row = 0; row < height; row++)
                {
                    Char(page, x - 1, y + row, '▐', light);
                    Char(page, x + width, y + row, '▌', light);
                }

                Char(page, x - 1, y - 1, '▗', light);
                Char(page, x + width, y - 1, '▖', light);
                Char(page, x - 1, y + height, '▝', light);
                Char(page, x + width, y + height, '▘', light);
                break;
            case ShadowKind.Space:
                for (int row = -1; row <= height; row++)
                {
                    for (int column = -2; column < width + 2; column++) Char(page, x + column, y + row, ' ', default);
                }

                break;
        }

        void Char(ScreenBuffer buffer, int column, int row, char glyph, UiStyle style)
        {
            if (column < 0 || column >= buffer.Width || row < 0 || row >= buffer.Height) return;
            Separate(buffer, column, row);
            if (buffer.ReadCell(column + 1, row).IsContinuation) Separate(buffer, column + 1, row);
            UiColor back = buffer.ReadCell(column, row).Style.Background;
            buffer.WriteCell(column, row, glyph, style.On(look.Shadow == ShadowKind.Space ? paper : back));
        }
    }
}
