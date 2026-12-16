using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>How a <see cref="Picture"/> and a <see cref="Canvas"/> are drawn in the terminal.</summary>
public enum PictureMode
{
    /// <summary>With real pixels when the terminal can draw them, else with blocks.</summary>
    Auto,

    /// <summary>Always with characters. Every terminal can do that.</summary>
    Blocks,

    /// <summary>With the graphics codes of kitty. Ghostty, WezTerm and Konsole know them too.</summary>
    Kitty,

    /// <summary>With sixels, an old standard: Windows Terminal, foot, xterm, mlterm and others.</summary>
    Sixel,
}

/// <summary>
/// The pictures with real pixels in one printed frame. A component only knows its rows, and other components put these rows
/// into frames and columns. So a picture first fills its cells with a mark of its own. When the frame is done, the marks say
/// where the picture stands: its cells stay empty and the pixels are written on top of them. When a part of the marks is
/// missing, because something was cut off, the whole frame is drawn again with blocks.
/// </summary>
internal sealed class PictureSheet
{
    private const int FirstMark = 0x10C000, MostPictures = 0x3000; // characters that no font uses
    private const int MostPixels = 4_000_000;

    [ThreadStatic] private static PictureSheet? _current;

    private static (PictureMode Mode, (int Width, int Height) Cell)? _found;

    private readonly PictureMode _mode;
    private readonly (int Width, int Height) _cell;
    private readonly List<Entry> _entries = [];

    /// <summary>One picture: its size in cells, where its first mark is and how many marks it has.</summary>
    private sealed record Entry(int Columns, int Rows, int X, int Y, int Marks, Func<int, int, byte[]> Pixels);

    internal PictureSheet(PictureMode mode, (int Width, int Height) cell) => (_mode, _cell) = (mode, cell);

    /// <summary>The way pictures are drawn in the terminal of the program. The answer is found once and kept.</summary>
    public static (PictureMode Mode, (int Width, int Height) Cell) Found
    {
        get
        {
            if (_found is { } known) return known;
            (PictureMode, (int, int)) found = Find(out bool sure);
            if (sure) _found = found;
            return found;
        }
    }

    internal static void Forget() => _found = null;

    private static (PictureMode Mode, (int Width, int Height) Cell) Find(out bool sure)
    {
        sure = true;
        (int Width, int Height) cell = NativeTerminal.CellSize();
        PictureMode wanted = UI.Pictures;
        if (wanted == PictureMode.Auto && Enum.TryParse(TerminalDetection.Env("CONSOLETTE_PICTURES"), ignoreCase: true, out PictureMode chosen)) wanted = chosen;
        if (wanted != PictureMode.Auto) return (wanted, cell);
        if (HasNone()) return (PictureMode.Blocks, cell);

        // Through SSH nobody can be asked, but these terminals say with their name what they can do.
        if (!TerminalQuestion.IsPossible())
        {
            sure = !TerminalSession.IsActive && !PromptTerminal.IsBusy;
            bool known = TerminalDetection.Env("TERM") is "xterm-kitty" or "xterm-ghostty" && TerminalDetection.Env("TMUX") is null;
            return (known ? PictureMode.Kitty : PictureMode.Blocks, cell);
        }

        if (TerminalQuestion.AskPictures() is not { } answers) return (PictureMode.Blocks, cell);
        if (cell.Width < 1 || cell.Height < 1) cell = answers.Cell;
        if (answers.Kitty) return (PictureMode.Kitty, cell);
        // The size of a sixel picture is given in pixels, so without the size of a character it would not fit its place.
        return (answers.Sixel && cell is { Width: > 0, Height: > 0 } ? PictureMode.Sixel : PictureMode.Blocks, cell);
    }

    /// <summary>Terminals without pictures. Some of them would show the question as text.</summary>
    private static bool HasNone() =>
        TerminalDetection.Env("TERM_PROGRAM") is "Apple_Terminal" or "Hyper" ||
        TerminalDetection.Env("TERM") is null or "linux" or "dumb" or "alacritty" ||
        TerminalDetection.Env("STY") is not null && TerminalDetection.Env("TMUX") is null ||
        TerminalDetection.Env("TERMINAL_EMULATOR") is not null;

    /// <summary>
    /// Draws a frame. <paramref name="pixels"/> are the codes that put the pictures on it, for the cursor below the frame.
    /// </summary>
    public static ScreenBuffer Draw(UiOutput output, Func<ScreenBuffer> draw, out byte[]? pixels)
    {
        pixels = null;
        if (!output.ShowsPixels || UI.Pictures == PictureMode.Blocks) return draw();
        return new PictureSheet(PictureMode.Auto, default).Draw(draw, output.Size.Height, output.Colors, out pixels);
    }

    internal ScreenBuffer Draw(Func<ScreenBuffer> draw, int window, ColorMode colors, out byte[]? pixels)
    {
        pixels = null;
        ScreenBuffer frame;
        PictureSheet? before = _current;
        _current = this;
        try
        {
            frame = draw();
        }
        finally
        {
            _current = before;
        }

        if (_entries.Count == 0) return frame;
        if (Finish(frame, window, colors, out pixels) is { } done) return done;
        return Without(draw);
    }

    /// <summary>Draws something with characters only, for example a text that is made inside a component.</summary>
    public static T Without<T>(Func<T> draw)
    {
        PictureSheet? before = _current;
        _current = null;
        try
        {
            return draw();
        }
        finally
        {
            _current = before;
        }
    }

    /// <summary>
    /// The rows for a picture with real pixels, or null when only characters are possible here. <paramref name="pixels"/>
    /// makes the picture in a width and a height: four bytes for each pixel, red, green, blue and how solid it is.
    /// <paramref name="over"/> writes text on top of it.
    /// </summary>
    public static List<Row>? Place(int columns, int rows, Func<int, int, byte[]> pixels, Action<ScreenBuffer>? over = null)
    {
        if (_current is not { } sheet || PlainText.IsActive || sheet._entries.Count >= MostPictures) return null;
        (PictureMode mode, (int Width, int Height) cell) = sheet.Mode;
        if (mode is PictureMode.Auto or PictureMode.Blocks || (long)columns * cell.Width * rows * cell.Height > MostPixels) return null;
        var mark = new Rune(FirstMark + sheet._entries.Count);
        var buffer = ScreenBuffer.Create(columns, rows);
        buffer.Fill(0, 0, columns, rows, mark, UiStyle.Plain);
        over?.Invoke(buffer);
        (int x, int y, int count) = (-1, -1, 0);
        for (int i = 0; i < columns * rows; i++)
        {
            if (buffer.ReadCell(i % columns, i / columns).Rune != mark) continue;
            if (count++ == 0) (x, y) = (i % columns, i / columns);
        }

        if (count == 0) return null; // nothing but text
        sheet._entries.Add(new Entry(columns, rows, x, y, count, pixels));
        return RowKit.FromBuffer(buffer);
    }

    private (PictureMode Mode, (int Width, int Height) Cell) Mode => _mode == PictureMode.Auto ? Found : (_mode, _cell);

    /// <summary>Replaces the marks and makes the codes. Null: a picture is not whole or too high for the window.</summary>
    private ScreenBuffer? Finish(ScreenBuffer frame, int window, ColorMode colors, out byte[]? pixels)
    {
        pixels = null;
        (PictureMode mode, (int Width, int Height) cell) = Mode;
        if (cell.Width < 1 || cell.Height < 1) cell = (10, 20);
        var found = new Dictionary<int, (int X, int Y, int Count)>();
        for (int y = 0; y < frame.Height; y++)
        {
            for (int x = 0; x < frame.Width; x++)
            {
                int number = frame.ReadCell(x, y).Rune.Value - FirstMark;
                if (number < 0 || number >= _entries.Count) continue;
                Entry entry = _entries[number];
                if (!found.TryGetValue(number, out var place)) place = (x - entry.X, y - entry.Y, 0);
                if (x < place.X || y < place.Y || x >= place.X + entry.Columns || y >= place.Y + entry.Rows) return null;
                found[number] = place with { Count = place.Count + 1 };
            }
        }

        if (found.Count == 0) return frame;
        var below = ScreenBuffer.Create(frame.Width, frame.Height); // the frame without the pictures and what stands on them
        var above = ScreenBuffer.Create(frame.Width, frame.Height);
        Array.Copy(frame.Cells, below.Cells, frame.Capacity);
        Array.Copy(frame.Cells, above.Cells, frame.Capacity);
        bool text = false;
        using var codes = new MemoryStream();
        codes.Write("\e7"u8);
        foreach ((int number, (int left, int top, int count)) in found)
        {
            Entry entry = _entries[number];
            int up = frame.Height - top;
            if (count != entry.Marks || left < 0 || top < 0 || up >= window) return null;
            for (int y = top; y < top + entry.Rows; y++)
            {
                for (int x = left; x < left + entry.Columns; x++)
                {
                    bool marked = frame.ReadCell(x, y).Rune.Value == FirstMark + number;
                    text |= !marked;
                    Cell empty = frame.ReadCell(x, y) with { Rune = default, IsContinuation = false, Cluster = 0 };
                    if (!marked) empty.Style = default;
                    below.Cells[y * below.Width + x] = empty;
                    if (marked) above.Cells[y * above.Width + x] = empty;
                }
            }

            (int width, int height) = (entry.Columns * cell.Width, entry.Rows * cell.Height);
            Write(codes, $"\e8\e[{up}A\r{(left > 0 ? $"\e[{left}C" : "")}");
            if (mode == PictureMode.Kitty) KittyPicture.Write(codes, entry.Pixels(width, height), width, height, entry.Columns, entry.Rows, behind: entry.Marks < entry.Columns * entry.Rows);
            else SixelPicture.Write(codes, entry.Pixels(width, height), width, height);
        }

        if (text && frame.Height >= window) return null;
        if (text)
        {
            // Sixels cover the text that stands on them, so it is written once more.
            var diff = new FrameDiff();
            diff.Compute(below, above, colors);
            Write(codes, $"\e8\e[{frame.Height}A\r");
            codes.Write(diff.Bytes);
        }

        codes.Write("\e8"u8);
        pixels = codes.ToArray();
        return below;
    }

    private static void Write(Stream stream, string text) => stream.Write(Encoding.ASCII.GetBytes(text));
}

/// <summary>A picture for terminals that know the graphics codes of kitty.</summary>
internal static class KittyPicture
{
    private const int Part = 4096; // a longer code is not allowed

    public static void Write(Stream to, byte[] pixels, int width, int height, int columns, int rows, bool behind)
    {
        using var small = new MemoryStream();
        using (var pack = new ZLibStream(small, CompressionLevel.Fastest, leaveOpen: true)) pack.Write(pixels);
        byte[] text = new byte[Base64.GetMaxEncodedToUtf8Length((int)small.Length)];
        Base64.EncodeToUtf8(small.GetBuffer().AsSpan(0, (int)small.Length), text, out _, out int length);

        // T: show it now. o=z: packed. C=1: the cursor stays. q=2: no answer. z=-1: text can stand on it.
        string start = $"a=T,f=32,s={width},v={height},o=z,c={columns},r={rows},C=1,q=2{(behind ? ",z=-1" : "")},";
        for (int at = 0; at < length; at += Part)
        {
            int size = Math.Min(Part, length - at);
            to.Write(Encoding.ASCII.GetBytes($"\e_G{(at == 0 ? start : "")}m={(at + size < length ? 1 : 0)};"));
            to.Write(text.AsSpan(at, size));
            to.Write("\e\\"u8);
        }
    }
}
