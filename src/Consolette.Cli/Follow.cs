using System.Text;

namespace Consolette.Cli;

/// <summary>
/// A pager for a text that still grows. It stays at the end until somebody scrolls up, then the title says how many lines are
/// new, and End goes on. In a pipe the lines are passed on, as <c>tail -f</c> does it.
/// </summary>
internal sealed class Follow : UiPart
{
    /// <summary>So many lines stay in memory. A log can run for days.</summary>
    private const int Most = 5_000;

    /// <summary>A long file is not read from its beginning.</summary>
    private const int Tail = 1_000_000;

    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    private readonly Lock _gate = new();
    private readonly Queue<string> _lines = new();
    private string _rest = ""; // a line of a file that is not finished
    private long _count, _version;
    private volatile bool _stops;

    private Follow()
    {
    }

    /// <summary>Follows a file or the pipe. <paramref name="pager"/> makes the pager with its settings.</summary>
    public static void Run(string? file, string title, Func<UiComponent, Pager> pager)
    {
        bool isFile = file is not null and not "-";
        if (!isFile && !Pipe.IsThere) throw Source.Missing();
        var follow = new Follow();
        IEnumerable<string> lines = isFile ? follow.LinesOf(Source.Readable(file!)) : Pipe.Lines();
        // Without a keyboard nobody could end it.
        if (!UI.Output.IsInteractive || (!isFile && Console.IsInputRedirected))
        {
            PassOn(isFile ? lines : null);
            return;
        }

        // The pipe can wait for ever, so another thread reads it, and it ends with the program.
        new Thread(() => follow.Take(lines)) { IsBackground = true }.Start();
        UI.FullScreen(screen => follow.Show(screen, title, pager(follow)));
        follow._stops = true;
    }

    /// <summary>Passes the lines of a file on, or without lines the pipe as it is.</summary>
    private static void PassOn(IEnumerable<string>? lines)
    {
        NextProgram? next = NextProgram.Find();
        if (lines is null && next is not null)
        {
            foreach (var (bytes, _) in Pipe.Parts())
            {
                if (!next.Write(bytes.Span)) return;
            }

            return;
        }

        foreach (string line in lines ?? Pipe.Lines())
        {
            if (next is null) Program.Raw(line);
            else if (!next.Write(line)) return;
        }
    }

    protected override UiComponent Build()
    {
        lock (_gate) return UI.Ansi(string.Join('\n', _rest.Length > 0 ? _lines.Append(_rest) : _lines));
    }

    private void Take(IEnumerable<string> lines)
    {
        try
        {
            foreach (string line in lines)
            {
                lock (_gate)
                {
                    _lines.Enqueue(line);
                    if (_lines.Count > Most) _lines.Dequeue();
                    _count++;
                    _version++;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The file is gone. What was read stays on the screen.
        }
    }

    private void Show(UiScreen screen, string title, Pager pager)
    {
        bool follows = true;
        long shown = -1, seen = 0;
        while (true)
        {
            long version = Interlocked.Read(ref _version), count = Interlocked.Read(ref _count);
            if (follows && version != shown)
            {
                pager.StartAtEnd();
                (shown, seen) = (version, count);
            }

            pager.Title(follows ? UI.Line(title).Muted("  follows") : count == seen ? UI.Line(title).Muted("  End follows again") : UI.Line(title).Warning($"  {count - seen} new, End follows again"));
            screen.Show(pager);
            if (screen.ReadKey(Pause) is not { } key) continue;
            if (!pager.HandleKey(key)) return;
            if (key.Key == ConsoleKey.End || key.KeyChar == 'G') (follows, shown) = (true, -1);
            else if (key.Key is ConsoleKey.UpArrow or ConsoleKey.PageUp or ConsoleKey.Home || key.KeyChar is 'k' or 'b' or 'u' or 'g' or '/' or 'n' or 'N') follows = false;
        }
    }

    /// <summary>The last lines of a file, and then every line that is added.</summary>
    private IEnumerable<string> LinesOf(string file)
    {
        long at = Math.Max(0, new FileInfo(file).Length - Tail);
        bool cut = at > 0;
        while (!_stops)
        {
            foreach (string line in Added(file, ref at).AsSpan(cut ? 1 : 0).ToArray()) yield return line;
            cut = false;
            Thread.Sleep(Pause);
        }
    }

    /// <summary>The whole lines behind a place. The place moves behind them.</summary>
    private string[] Added(string file, ref long at)
    {
        // It is opened again every time: a log can be cut, or a new file takes its place.
        if (!File.Exists(file)) return [];
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < at) at = 0;
        var bytes = new byte[stream.Length - at];
        if (bytes.Length == 0) return [];
        stream.Position = at;
        ReadOnlySpan<byte> read = bytes.AsSpan(0, stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false));
        int end = read.LastIndexOf((byte)'\n') + 1; // a letter can have several bytes, a line end has only one
        string rest = Encoding.UTF8.GetString(read[end..]);
        if (rest != _rest)
        {
            lock (_gate) _rest = rest;
            Interlocked.Increment(ref _version);
        }

        at += end;
        return end == 0 ? [] : Encoding.UTF8.GetString(read[..(end - 1)]).Replace("\r", "", StringComparison.Ordinal).Split('\n');
    }
}
