using System.ComponentModel;
using System.Diagnostics;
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
/// where the picture stands: its cells stay empty and the pixels are written on top of them. A photo is at most as high as the
/// window, and a bit lower when other rows stand below it. When a part of the marks is missing, because something was cut off,
/// or when it is still too high, the whole frame is drawn again with blocks.
/// </summary>
internal sealed class PictureSheet
{
    private const int FirstMark = 0x10C000, MostPictures = 0x3000; // characters that no font uses
    private const int MostPixels = 4_000_000;

    [ThreadStatic] private static PictureSheet? _current;
    [ThreadStatic] private static bool _isOff;

    private static (PictureMode Mode, (double Width, double Height) Cell)? _found, _foundInWindow;

    private readonly List<Entry> _entries = [];
    private (PictureMode Mode, (double Width, double Height) Cell)? _way;
    private int _mostRows;

    // Only a picture sets this, so a native program without pictures carries nothing of the pixels.
    private Finisher? _finish;

    private delegate ScreenBuffer? Finisher(ScreenBuffer frame, int window, ColorMode colors, out byte[]? pixels);

    /// <summary>One picture: its size in cells, where its first mark is and how many marks it has.</summary>
    private sealed record Entry(int Columns, int Rows, int X, int Y, int Marks, Func<int, int, byte[]> Pixels);

    internal PictureSheet(PictureMode mode, (double Width, double Height) cell) => _way = mode == PictureMode.Auto ? null : (mode, cell);

    /// <summary>The way pictures are drawn in the terminal of the program. The answer is found once and kept.</summary>
    public static (PictureMode Mode, (double Width, double Height) Cell) Found
    {
        get
        {
            if (_found is { } known) return known;
            (PictureMode, (double, double)) found = Find(out bool sure);
            if (sure) _found = found;
            return found;
        }
    }

    internal static void Forget() => _found = _foundInWindow = null;

    /// <summary>For tests: the size of a character that the terminal of the program has.</summary>
    internal static (double Width, double Height)? TestCell { get; set; }

    private static (double Width, double Height) CellSize => TestCell ?? NativeTerminal.CellSize();

    /// <summary>So many whole pixels fit into some characters. One more would already stand in the next character.</summary>
    public static int PixelsIn(int characters, double size) => (int)Math.Floor(characters * size + 0.000_001);

    /// <summary>What the program or the user has chosen.</summary>
    private static PictureMode Wanted => UI.Pictures != PictureMode.Auto ? UI.Pictures : TerminalDetection.Env("CONSOLETTE_PICTURES")?.Trim().ToLowerInvariant() switch
    {
        "blocks" => PictureMode.Blocks,
        "kitty" => PictureMode.Kitty,
        "sixel" => PictureMode.Sixel,
        _ => PictureMode.Auto,
    };

    /// <summary>
    /// The same for a window, or null when nobody has asked the terminal yet. <see cref="UiScreen.AskPictures"/> does it, and gives the answer to
    /// <see cref="Answered"/>.
    /// </summary>
    public static (PictureMode Mode, (double Width, double Height) Cell)? InWindow
    {
        get
        {
            (double Width, double Height) cell = CellSize; // somebody can make the letters larger
            if (Wanted is not PictureMode.Auto and var wanted) return (wanted, cell);
            // tmux draws its windows by itself, and between two of them the pixels would stay. Through SSH a photo would hold up the keys.
            if (HasNone() || TerminalQuestion.IsFar || TerminalDetection.Env("TMUX") is not null) return (PictureMode.Blocks, cell);
            // For a printed picture nobody has asked whether the terminal keeps it.
            return (_foundInWindow ?? (_found is { Mode: not PictureMode.Kitty } ? _found : null)) is { } known ? (known.Mode, cell is { Width: > 0, Height: > 0 } ? cell : known.Cell) : null;
        }
    }

    /// <summary>How a picture is drawn now: below the last line, or in a window as far as the terminal has told it.</summary>
    public static PictureMode ModeIn(UiOutput output) =>
        output.ShowsPixels ? Found.Mode : TerminalSession.IsActive && output.HasPixels && InWindow is { } way ? way.Mode : PictureMode.Blocks;

    /// <summary>The terminal has said to a window what it can draw. Null: nobody could ask it.</summary>
    public static void Answered(TerminalAnswers? answers)
    {
        (double Width, double Height) cell = CellSize;
        _found ??= answers is null ? Named(cell) : WayOf(answers, cell);
        _foundInWindow ??= answers is null ? Named(cell) : WayOf(answers with { Kitty = answers.Kitty && !answers.Forgets }, cell);
    }

    /// <summary>Through SSH nobody can be asked, but these terminals say with their name what they can do.</summary>
    private static (PictureMode Mode, (double Width, double Height) Cell) Named((double Width, double Height) cell) =>
        (TerminalDetection.Env("TERM") is "xterm-kitty" or "xterm-ghostty" && TerminalDetection.Env("TMUX") is null ? PictureMode.Kitty : PictureMode.Blocks, cell);

    private static (PictureMode Mode, (double Width, double Height) Cell) WayOf(TerminalAnswers answers, (double Width, double Height) cell)
    {
        if (cell.Width < 1 || cell.Height < 1) cell = answers.Cell;
        if (answers.Kitty) return (PictureMode.Kitty, cell);
        // The size of a sixel picture is given in pixels, so without the size of a character it would not fit its place.
        bool sixel = answers.Sixel && cell is { Width: > 0, Height: > 0 } && (TerminalDetection.Env("TMUX") is null || PassesSixels(AskTmux()));
        return (sixel ? PictureMode.Sixel : PictureMode.Blocks, cell);
    }

    private static (PictureMode Mode, (double Width, double Height) Cell) Find(out bool sure)
    {
        sure = true;
        (double Width, double Height) cell = CellSize;
        if (Wanted is not PictureMode.Auto and var wanted) return (wanted, cell);
        if (HasNone()) return (PictureMode.Blocks, cell);
        if (!TerminalQuestion.IsPossible())
        {
            sure = !TerminalSession.IsActive && !PromptTerminal.IsBusy;
            return Named(cell);
        }

        return TerminalQuestion.AskPictures() is { } answers ? WayOf(answers, cell) : (PictureMode.Blocks, cell);
    }

    /// <summary>For tests: what tmux says about the terminal around it.</summary>
    internal static Func<string?>? TestTmux { get; set; }

    private static bool PassesSixels(string? features) => features is not null && Array.IndexOf(features.Trim().Split(','), "sixel") >= 0;

    /// <summary>
    /// What the terminal around tmux can do, or null without an answer. tmux says for itself that it knows sixels, whatever that terminal can
    /// do, and then shows only a frame with a text.
    /// </summary>
    private static string? AskTmux()
    {
        if (TestTmux is { } test) return test();
        try
        {
            // All three streams are pipes, so .NET leaves the settings of the terminal alone.
            var start = new ProcessStartInfo("tmux", ["display-message", "-p", "#{client_termfeatures}"]) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using Process? tmux = Process.Start(start);
            if (tmux is null) return null;
            Task<string> answer = tmux.StandardOutput.ReadToEndAsync();
            if (answer.Wait(TimeSpan.FromMilliseconds(Math.Max(500, TerminalQuestion.Limit.TotalMilliseconds)))) return answer.Result;
            tmux.Kill();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException or AggregateException)
        {
            // There is no tmux here, for example in a container.
        }

        return null;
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
        // The cursor stands below the frame and goes back to the first row of a picture: that one must still be in the window.
        _mostRows = Math.Max(1, window - 1);
        for (int most = 0; most != _mostRows;)
        {
            most = _mostRows;
            _entries.Clear();
            ScreenBuffer frame = Marked(draw);
            if (_entries.Count == 0) return frame;
            if (_finish!(frame, window, colors, out pixels) is { } done) return done;
        }

        return Without(draw);
    }

    private ScreenBuffer Marked(Func<ScreenBuffer> draw)
    {
        PictureSheet? before = _current;
        _current = this;
        try
        {
            return draw();
        }
        finally
        {
            _current = before;
        }
    }

    /// <summary>True while something is drawn that can have characters only.</summary>
    public static bool IsOff => _isOff;

    /// <summary>Draws something with characters only, for example a text that is made inside a component.</summary>
    public static T Without<T>(Func<T> draw)
    {
        (PictureSheet? before, bool wasOff) = (_current, _isOff);
        (_current, _isOff) = (null, true);
        try
        {
            return draw();
        }
        finally
        {
            (_current, _isOff) = (before, wasOff);
        }
    }

    /// <summary>The most rows of a picture with real pixels, so that it fits into the window. 0: only characters are possible here.</summary>
    public static int MostRows => _current is { } sheet && !PlainText.IsActive && sheet.Way.Mode is not (PictureMode.Auto or PictureMode.Blocks) ? sheet._mostRows : 0;

    /// <summary>
    /// The rows for a picture with real pixels, or null when only characters are possible here. <paramref name="pixels"/>
    /// makes the picture in a width and a height: four bytes for each pixel, red, green, blue and how solid it is.
    /// <paramref name="over"/> writes text on top of it.
    /// </summary>
    public static List<Row>? Place(int columns, int rows, Func<int, int, byte[]> pixels, Action<ScreenBuffer>? over = null)
    {
        if (_current is not { } sheet || PlainText.IsActive || sheet._entries.Count >= MostPictures) return null;
        (PictureMode mode, (double Width, double Height) cell) = sheet.Way;
        if (mode is PictureMode.Auto or PictureMode.Blocks || (mode == PictureMode.Sixel && columns * cell.Width * rows * cell.Height > MostPixels)) return null;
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
        sheet._finish = sheet.Finish;
        return RowKit.FromBuffer(buffer);
    }

    private (PictureMode Mode, (double Width, double Height) Cell) Way => _way ??= Found;

    /// <summary>
    /// Replaces the marks and makes the codes. Null: a picture is not whole or too high for the window. When it is only a bit too high,
    /// <see cref="_mostRows"/> becomes smaller, and the next try can fit.
    /// </summary>
    private ScreenBuffer? Finish(ScreenBuffer frame, int window, ColorMode colors, out byte[]? pixels)
    {
        pixels = null;
        (PictureMode mode, (double Width, double Height) cell) = Way;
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
        bool fits = true, text = false; // text: something stands on a picture
        int least = _mostRows;
        foreach ((int number, (int left, int top, int count)) in found)
        {
            Entry entry = _entries[number];
            if (count != entry.Marks || left < 0 || top < 0) return null;
            text |= entry.Marks < entry.Columns * entry.Rows;
            int missing = frame.Height - top - (window - 1);
            if (missing <= 0) continue;
            // A picture that would lose more than half of its height is better with blocks in its full size.
            if (entry.Rows - missing < (entry.Rows + 1) / 2) return null;
            (fits, least) = (false, Math.Min(least, entry.Rows - missing));
        }

        if (!fits)
        {
            _mostRows = least;
            return null;
        }

        if (text && frame.Height >= window) return null;
        var below = ScreenBuffer.Create(frame.Width, frame.Height); // the frame without the pictures and what stands on them
        var above = ScreenBuffer.Create(frame.Width, frame.Height);
        below.Start(frame);
        above.Start(frame);
        using var codes = new MemoryStream();
        codes.Write("\e7"u8);
        foreach ((int number, (int left, int top, _)) in found)
        {
            Entry entry = _entries[number];
            int up = frame.Height - top;
            for (int y = top; y < top + entry.Rows; y++)
            {
                for (int x = left; x < left + entry.Columns; x++)
                {
                    bool marked = frame.ReadCell(x, y).Rune.Value == FirstMark + number;
                    Cell empty = frame.ReadCell(x, y) with { Rune = default, IsContinuation = false, Cluster = 0 };
                    if (!marked) empty.Style = default;
                    below.Cells[y * below.Width + x] = empty;
                    if (marked) above.Cells[y * above.Width + x] = empty;
                }
            }

            (int width, int height) = (PixelsIn(entry.Columns, cell.Width), PixelsIn(entry.Rows, cell.Height));
            // This terminal makes a picture larger by itself, so a very large window does not need all of its pixels.
            if (mode == PictureMode.Kitty && (long)width * height is > MostPixels and var many)
            {
                double less = Math.Sqrt((double)MostPixels / many);
                (width, height) = ((int)(width * less), (int)(height * less));
            }

            Write(codes, $"\e8\e[{up}A\r{(left > 0 ? $"\e[{left}C" : "")}");
            if (mode == PictureMode.Kitty) KittyPicture.Write(codes, entry.Pixels(width, height), width, height, entry.Columns, entry.Rows, behind: entry.Marks < entry.Columns * entry.Rows);
            else SixelPicture.Write(codes, entry.Pixels(width, height), width, height);
        }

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
