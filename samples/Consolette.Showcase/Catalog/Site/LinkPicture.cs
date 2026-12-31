using System.Buffers.Binary;
using System.IO.Compression;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// The picture that a chat or a network shows beside a link to the website: the name above a curve, as the library draws them in a terminal
/// with 75 columns. An SVG is not shown there, so it is a PNG. The drawing has only blocks and double lines, and they need no font.
/// </summary>
internal static class LinkPicture
{
    public const string Name = "link.png", Text = "The name Consolette in large letters above a curve, as the library draws them in a terminal";

    /// <summary>The size that the networks ask for.</summary>
    public const int Width = 1200, Height = 630;

    private const int CellWidth = 16, CellHeight = 32, Columns = Width / CellWidth, Rows = 20, CurveRows = 9;

    /// <summary>A cell has five parts in each direction. The second and the fourth are the lines.</summary>
    private static readonly int[] Across = [0, 4, 6, 10, 12, CellWidth], Down = [0, 12, 14, 18, 20, CellHeight];

    private static readonly Dictionary<char, string[]> Lines = new()
    {
        ['║'] = [".#.#.", ".#.#.", ".#.#.", ".#.#.", ".#.#."],
        ['═'] = [".....", "#####", ".....", "#####", "....."],
        ['╔'] = [".....", ".####", ".#...", ".#.##", ".#.#."],
        ['╗'] = [".....", "####.", "...#.", "##.#.", ".#.#."],
        ['╚'] = [".#.#.", ".#.##", ".#...", ".####", "....."],
        ['╝'] = [".#.#.", "##.#.", "...#.", "####.", "....."],
    };

    /// <summary>What the library draws for it. The last rows of the curve stand on the lower edge.</summary>
    internal static ScreenBuffer Draw(UiTheme theme)
    {
        using IDisposable scope = ThemeManager.Use(theme);
        var buffer = ScreenBuffer.Create(Columns, Rows);
        Banner name = new Banner(ReadmeLogo.Text).Style(BannerStyles.Depth with { Gradient = true });
        (int columns, int rows) = name.Measure(Columns);
        name.RenderComponent(buffer, (Columns - columns) / 2, 3, columns, rows);
        ThemeSample.Chart(Columns, CurveRows).RenderComponent(buffer, 0, Rows - CurveRows, Columns, CurveRows + 1);
        return buffer;
    }

    /// <summary>The picture as a file.</summary>
    public static byte[] Png() => Pack(Dots());

    /// <summary>The color of every dot, row after row.</summary>
    internal static UiColor[] Dots()
    {
        UiTheme theme = UiThemes.Aurora;
        ScreenBuffer drawing = Draw(theme);
        var dots = new UiColor[Width * Height];
        Array.Fill(dots, theme.Background);
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++) Paint(drawing.ReadCell(column, row), column * CellWidth, Height - (Rows - row) * CellHeight);
        }

        return dots;

        void Paint(Cell cell, int x, int y)
        {
            char shape = (char)cell.Rune.Value;
            if (cell.Style.Background.Kind != ColorKind.None) Box(x, y, CellWidth, CellHeight, cell.Style.Background);
            if (shape is >= '▁' and <= '█')
            {
                int high = (shape - '▁' + 1) * CellHeight / 8;
                Box(x, y + CellHeight - high, CellWidth, high, cell.Style.Foreground);
            }
            else if (Lines.TryGetValue(shape, out string[]? parts))
            {
                for (int i = 0; i < 25; i++)
                {
                    if (parts[i / 5][i % 5] == '#')
                        Box(x + Across[i % 5], y + Down[i / 5], Across[i % 5 + 1] - Across[i % 5], Down[i / 5 + 1] - Down[i / 5], cell.Style.Foreground);
                }
            }
            else if (shape is not (' ' or '\0')) throw new NotSupportedException($"'{shape}' has no shape in the picture for links.");
        }

        void Box(int left, int top, int width, int height, UiColor color)
        {
            for (int y = Math.Max(0, top); y < top + height; y++) Array.Fill(dots, color, y * Width + left, width);
        }
    }

    /// <summary>A PNG with one color for every dot. A row holds only what is different from the row above it.</summary>
    private static byte[] Pack(UiColor[] dots)
    {
        using var file = new MemoryStream();
        file.Write([0x89, .. "PNG\r\n\u001a\n"u8]);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, Width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), Height);
        (head[8], head[9]) = (8, 2); // eight bits each for red, green and blue
        Add("IHDR"u8, head);

        using var packed = new MemoryStream();
        using (var pack = new ZLibStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (int at = 0; at < dots.Length; at++)
            {
                if (at % Width == 0) pack.WriteByte(2);
                (UiColor dot, UiColor above) = (dots[at], at < Width ? default : dots[at - Width]);
                pack.Write([(byte)(dot.R - above.R), (byte)(dot.G - above.G), (byte)(dot.B - above.B)]);
            }
        }

        Add("IDAT"u8, packed.ToArray());
        Add("IEND"u8, []);
        return file.ToArray();

        void Add(ReadOnlySpan<byte> name, ReadOnlySpan<byte> data)
        {
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            file.Write(number);
            byte[] part = [.. name, .. data];
            file.Write(part);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc(part));
            file.Write(number);
        }
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) == 0 ? crc >> 1 : crc >> 1 ^ 0xEDB88320;
        }

        return ~crc;
    }
}
