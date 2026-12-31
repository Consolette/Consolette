using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A picture in a window. It is drawn with blocks, as in every terminal, and each of its cells gets a mark that says which part of the picture stands there. The
/// marks go through frames, panes, scrolled areas and dialogs like a link does. So in the finished frame it can be seen where the picture is and what of it is
/// covered or cut off, and only there the real pixels are shown.
/// </summary>
internal sealed class PictureMark
{
    private readonly LinkTarget?[] _marks;
    private readonly Lock _gate = new();
    private (Layers.Glass Glass, PictureMark Mark)? _behind;

    /// <param name="blocks">How it looks with characters, together with its texts.</param>
    /// <param name="texts">Only the texts that stand on it, without the blocks behind them. Null: it has none.</param>
    /// <param name="print">The same number for a picture that looks the same, see <see cref="PicturePrint"/>.</param>
    /// <param name="pixels">Makes the pixels in a width and a height, always in a new array: four bytes for each one, red, green, blue and how solid it is.</param>
    public PictureMark(ScreenBuffer blocks, ScreenBuffer? texts, ulong print, Func<int, int, byte[]> pixels)
    {
        (Blocks, Texts, Print, Pixels) = (blocks, texts, print, pixels);
        // One object for every column and one for every row, and not one for every cell: they alternate like the fields of a chessboard, so two cells
        // beside each other say both.
        _marks = new LinkTarget?[blocks.Width + blocks.Height];
        for (int i = 0; i < _marks.Length; i++) _marks[i] = LinkTarget.To(this, i);
        Marked = ScreenBuffer.Create(blocks.Width, blocks.Height);
        Marked.Start(blocks);
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                UiStyle style = blocks.ReadCell(column, row).Style;
                Marked.SetStyle(column, row, style.WithTarget(MarkOf((column + row) % 2 == 0 ? column : Columns + row, style.Target)));
            }
        }
    }

    public ScreenBuffer Blocks { get; }

    /// <summary>The same as <see cref="Blocks"/> with a mark in every cell.</summary>
    public ScreenBuffer Marked { get; }

    public ScreenBuffer? Texts { get; }

    public ulong Print { get; }

    public Func<int, int, byte[]> Pixels { get; }

    public int Columns => Blocks.Width;

    public int Rows => Blocks.Height;

    /// <summary>True when a character of a text stands in this cell. A blank only counts when something of it can be seen.</summary>
    public bool HasSign(int column, int row) => Texts?.ReadCell(column, row) is { } text && (text.IsContinuation || text.Rune.Value is not (0 or ' ') || text.ShowsBlank);

    /// <summary>The mark of a column or a row. <paramref name="below"/> is the link of a text that stands on the picture.</summary>
    public LinkTarget? MarkOf(int item, LinkTarget? below) => below is null ? _marks[item] : LinkTarget.To(this, item, below);

    /// <summary>
    /// The same picture on a page behind a question. Its colors are changed like all the others of the page, so for the terminal it is another picture, and it stays as
    /// sharp as before.
    /// </summary>
    public PictureMark Behind(Layers.Glass glass)
    {
        lock (_gate)
        {
            if (_behind is { } known && known.Glass == glass) return known.Mark;
            var blocks = ScreenBuffer.Create(Columns, Rows);
            blocks.Start(Blocks);
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    if (blocks.ReadCell(column, row) is not { IsEmpty: false } cell) continue;
                    UiStyle quiet = glass.Of(cell.Style);
                    // A text without a color has the one of its page, and here nobody knows which one that is.
                    blocks.SetStyle(column, row, cell.Style.Foreground.Kind == ColorKind.None ? quiet.Color(UiColor.None) : quiet);
                }
            }

            var print = new PicturePrint();
            print.Add(Print);
            print.Add(glass.Page);
            print.Add(glass.Amount);
            var mark = new PictureMark(blocks, Texts, print.Value, (width, height) => PixelsBehind(glass, Pixels(width, height)));
            _behind = (glass, mark);
            return mark;
        }
    }

    private static byte[] PixelsBehind(Layers.Glass glass, byte[] pixels)
    {
        var known = new Dictionary<int, UiColor>();
        for (int at = 0; at < pixels.Length; at += 4)
        {
            if (pixels[at + 3] == 0) continue;
            int color = pixels[at] << 16 | pixels[at + 1] << 8 | pixels[at + 2];
            if (!known.TryGetValue(color, out UiColor quiet)) known[color] = quiet = glass.Of(UiColor.Rgb(pixels[at], pixels[at + 1], pixels[at + 2]));
            (pixels[at], pixels[at + 1], pixels[at + 2]) = (quiet.R, quiet.G, quiet.B);
        }

        return pixels;
    }

    /// <summary>Which column a mark means, or null when it means a row.</summary>
    public int? ColumnOf(LinkTarget mark) => mark.Item < Columns ? mark.Item : null;

    /// <summary>Which row a mark means. Only for one that means no column.</summary>
    public int RowOf(LinkTarget mark) => mark.Item - Columns;

    /// <summary>True when a cell with a mark can be at this place: those of the columns stand on the white fields, those of the rows on the black ones.</summary>
    public bool Has(int column, int row, bool isColumn) => column >= 0 && row >= 0 && column < Columns && row < Rows && (column + row) % 2 == (isColumn ? 0 : 1);
}

/// <summary>
/// One number for everything that decides how a picture looks. A program often makes its pictures anew each time it draws, and the pixels are sent to the
/// terminal only when this number is another one.
/// </summary>
internal struct PicturePrint()
{
    private ulong _value = 14695981039346656037;

    public readonly ulong Value => _value;

    public void Add(ulong part)
    {
        _value = (_value ^ part) * 0x9E3779B97F4A7C15;
        _value ^= _value >> 29;
    }

    public void Add(double part) => Add(BitConverter.DoubleToUInt64Bits(part));

    public void Add(UiColor color)
    {
        var (r, g, b) = color.ToRgb();
        Add((color.Kind == ColorKind.None ? 0ul : 1ul << 24) | (uint)(r << 16 | g << 8 | b));
    }

    public void Add(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<ulong> parts = MemoryMarshal.Cast<byte, ulong>(bytes);
        foreach (ulong part in parts) Add(part);
        for (int i = parts.Length * 8; i < bytes.Length; i++) Add(bytes[i]);
        Add((ulong)bytes.Length);
    }

    /// <summary>What a page of a theme gives to a picture: the color behind it, and the ones that are used for it.</summary>
    public void Add(UiTheme theme)
    {
        Add(ScreenText.PageColor(theme));
        Add(theme.Text);
        Add(theme.Muted);
        foreach (UiColor color in theme.Series) Add(color);
    }
}
