using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Consolette.Rendering;

/// <summary>What a terminal said about itself.</summary>
internal sealed record TerminalAnswers
{
    /// <summary>The color behind the text. None: it did not say it.</summary>
    public UiColor Background { get; init; }

    /// <summary>It draws pictures that come as kitty graphics.</summary>
    public bool Kitty { get; init; }

    /// <summary>It loses a picture as soon as one of its places goes, so a window cannot move it.</summary>
    public bool Forgets { get; init; }

    /// <summary>It draws pictures that come as sixels.</summary>
    public bool Sixel { get; init; }

    /// <summary>The size of one character in pixels, or zero.</summary>
    public (int Width, int Height) Cell { get; init; }

    /// <summary>It wants to know what the program does, see <see cref="StateTeller"/>.</summary>
    public bool State { get; init; }

    /// <summary>True: the person looks at the window. Null: it did not say it.</summary>
    public bool? Focus { get; init; }

    /// <summary>The last answer is there. Every terminal gives this one.</summary>
    public bool Complete { get; init; }

    /// <summary>
    /// Reads the answers. Everything else in <paramref name="bytes"/> are keys that the user pressed in the same moment;
    /// they come back in <paramref name="typed"/>.
    /// </summary>
    public static TerminalAnswers Read(ReadOnlySpan<byte> bytes, out byte[] typed)
    {
        var answers = new TerminalAnswers();
        var keys = new List<byte>();
        for (int i = 0; i < bytes.Length;)
        {
            ReadOnlySpan<byte> rest = bytes[i..];
            int length = LengthOf(rest, out _);
            if (length == 0)
            {
                keys.Add(rest[0]);
                i++;
                continue;
            }

            string text = Encoding.ASCII.GetString(rest[..length]);
            if (Understood(ref answers, text)) i += length;
            else if (rest[1] == '[')
            {
                keys.AddRange(rest[..length]); // an arrow key
                i += length;
            }
            else i += length; // an answer that nobody asked for
        }

        typed = [.. keys];
        return answers;
    }

    /// <summary>True when the bytes end in the middle of an answer. A slow line cuts it anywhere, and the rest of it is on its way.</summary>
    public static bool IsCut(ReadOnlySpan<byte> bytes)
    {
        bool isCut = false;
        for (int i = 0; i < bytes.Length;) i += Math.Max(1, LengthOf(bytes[i..], out isCut));
        return isCut;
    }

    /// <summary>The bytes of the code at the start, or 0 for a key.</summary>
    private static int LengthOf(ReadOnlySpan<byte> bytes, out bool isCut)
    {
        isCut = false;
        if (bytes[0] != 0x1b || bytes.Length < 2) return 0;
        if (bytes[1] is (byte)']' or (byte)'_' or (byte)'P')
        {
            for (int i = 2; i < bytes.Length; i++)
            {
                if (bytes[i] == 7) return i + 1;
                if (bytes[i] == 0x1b && i + 1 < bytes.Length && bytes[i + 1] == '\\') return i + 2;
            }

            isCut = true; // the end did not come in time
            return bytes.Length;
        }

        if (bytes[1] != '[') return 0;
        for (int i = 2; i < bytes.Length; i++)
        {
            if (bytes[i] is >= 0x40 and <= 0x7e) return i + 1;
        }

        isCut = true;
        return bytes.Length;
    }

    private static bool Understood(ref TerminalAnswers answers, string text)
    {
        if (text.StartsWith("\x1b]11;", StringComparison.Ordinal))
        {
            answers = answers with { Background = ColorOf(text[5..].TrimEnd('\a', '\\', '\x1b')) };
            return true;
        }

        if (text.StartsWith("\x1b]7501;?", StringComparison.Ordinal))
        {
            answers = answers with { State = true };
            return true;
        }

        if (text is "\x1b[I" or "\x1b[O")
        {
            answers = answers with { Focus = text[^1] == 'I' };
            return true;
        }

        if (text.StartsWith("\x1b_G", StringComparison.Ordinal))
        {
            // The number of the trial comes from the number of the process, so it can begin with 31 too.
            bool isFirst = text.StartsWith("\x1b_Gi=31;", StringComparison.Ordinal) || text.StartsWith("\x1b_Gi=31,", StringComparison.Ordinal);
            if (text.Contains(";OK", StringComparison.Ordinal)) answers = answers with { Kitty = true };
            else if (!isFirst) answers = answers with { Forgets = true }; // the picture of the trial is gone
            return true;
        }

        if (text.StartsWith("\x1b[?", StringComparison.Ordinal) && text[^1] == 'c')
        {
            // The first number is the kind of the terminal, the others say what it can do. 4 means sixels.
            string[] numbers = text[3..^1].Split(';');
            answers = answers with { Complete = true, Sixel = Array.IndexOf(numbers, "4", 1) > 0 };
            return true;
        }

        if (text.StartsWith("\x1b[6;", StringComparison.Ordinal) && text[^1] == 't')
        {
            string[] numbers = text[4..^1].Split(';');
            if (numbers.Length == 2 && int.TryParse(numbers[0], out int height) && int.TryParse(numbers[1], out int width)) answers = answers with { Cell = (width, height) };
            return true;
        }

        return false;
    }

    /// <summary>Reads "rgb:1e1e/1e1e/2e2e", also with fewer digits, and "#1e1e2e".</summary>
    internal static UiColor ColorOf(string text)
    {
        string[] parts = text.StartsWith('#') && text.Length == 7 ? [text[1..3], text[3..5], text[5..7]]
            : text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase) && text.IndexOf(':') is > 0 and var at ? text[(at + 1)..].Split('/') : [];
        if (parts.Length < 3) return UiColor.None;
        Span<byte> color = stackalloc byte[3];
        for (int i = 0; i < 3; i++)
        {
            if (parts[i].Length is < 1 or > 4 || !int.TryParse(parts[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value)) return UiColor.None;
            color[i] = (byte)Math.Round(value * 255.0 / ((1 << (4 * parts[i].Length)) - 1));
        }

        return UiColor.Rgb(color[0], color[1], color[2]);
    }
}

/// <summary>
/// Asks the terminal about itself. A question is sent only when nobody can be harmed: a person sits in front of a real
/// terminal, no key waits to be read, and the program is not in the background. The last question is one that every
/// terminal answers, so a terminal that does not know the others does not cost any time. Nobody waits longer than
/// <see cref="Limit"/>. The variable CONSOLETTE_ASK changes that: 0 never asks, and a number of milliseconds is the
/// longest time to wait, for a slow terminal. With a number the library asks through SSH too.
/// </summary>
internal static class TerminalQuestion
{
    public static TimeSpan Limit => TimeSpan.FromMilliseconds(Wanted ?? 100);

    private static readonly int? Wanted = int.TryParse(TerminalDetection.Env("CONSOLETTE_ASK"), out int milliseconds) ? Math.Clamp(milliseconds, 0, 10_000) : null;

    private const string Background = "\x1b]11;?\a";
    private const string Pictures = "\x1b_Gi=31,s=1,v=1,a=q,t=d,f=24;AAAA\x1b\\\x1b[16t";
    private const string State = "\x1b]7501;?\x1b\\";

    /// <summary>
    /// For a window, which takes parts of its pictures away and shows them again. In some terminals the whole picture is lost then. So the terminal gets a
    /// transparent pixel, one of its places goes away, and only then it is shown: who does not have it any more says that. Had it been shown before, a pattern
    /// would stand in its cell there.
    /// </summary>
    private static string Trial
    {
        get
        {
            string start = $"\e_Gi={KittyPicture.NumberOf(0)},";
            return $"{start}a=t,f=32,s=1,v=1,q=2;AAAAAA==\e\\{start}p=1,a=d,d=i,q=2\e\\{start}p=1,a=p,C=1,q=1\e\\{start}a=d,d=I,q=2\e\\";
        }
    }

    private const string FocusOn = "\x1b[?1004h", FocusOff = "\x1b[?1004l"; // the first word comes at once, and no other one is wanted
    private const string Last = "\x1b[c";

    private static readonly Lock Gate = new();
    private static volatile int _missing; // so many questions have no last answer yet
    private static TerminalAnswers _late = new(); // what came for them so far
    private static Action<TerminalAnswers?>? _then;
    private static bool _hooked;
    private static long _asked;

    /// <summary>For tests: answers instead of a terminal.</summary>
    internal static Func<string, byte[]?>? Test
    {
        get;
        set => (field, _missing, _late, _then) = (value, 0, new(), null);
    }

    /// <summary>
    /// True when an answer did not come in time. It can still come at any moment, between the keys, and must not be read as something that the user has typed. So
    /// who reads the keys gives it to <see cref="Take"/>.
    /// </summary>
    public static bool IsMissing => _missing > 0;

    /// <summary>The same in the first seconds. Later it hardly comes any more, and the key Esc does not wait for it.</summary>
    public static bool IsExpected => IsMissing && Stopwatch.GetElapsedTime(Volatile.Read(ref _asked)).TotalSeconds < 10;

    /// <summary>Whether the terminal wants to know what the program does. Null: it could not be asked yet.</summary>
    public static bool? WantsState { get; internal set; }

    private static bool AsksForState => WantsState is null && UI.TellsState;

    /// <summary>The background of the terminal, or null when it cannot be asked.</summary>
    public static TerminalAnswers? AskBackground() => Ask(Background + (AsksForState ? State : string.Empty) + Last);

    /// <summary>
    /// Asks whether the terminal wants to know what the program does, when nobody has asked it together with the background: the program has chosen its
    /// theme by itself.
    /// </summary>
    public static void AskState()
    {
        if (AsksForState) Ask(State + Last);
    }

    /// <summary>Which pictures the terminal can draw, or null when it cannot be asked.</summary>
    public static TerminalAnswers? AskPictures() => Ask(Pictures + Last);

    /// <summary>
    /// The same for a window, and whether the terminal keeps them. It writes the returned codes, and whoever reads the keys then finds the answers.
    /// <paramref name="then"/> gets them, or null when the terminal can never be asked. The result is null when it cannot be asked now.
    /// </summary>
    /// <param name="isRead">Somebody waits for a key of the window.</param>
    /// <param name="then">What to do with the answers.</param>
    /// <param name="reader">When nobody does, the reader of .NET. It has to be given back after <see cref="ReadLate"/>, also when the result is null.</param>
    public static string? AskPictures(bool isRead, Action<TerminalAnswers?> then, out TextReader? reader)
    {
        reader = null;
        if (!IsPossible(hasKeys: true, isWindow: true) || Test is not null)
        {
            then(Test is null ? null : Ask(Pictures + Trial + Last, hasKeys: true));
            return string.Empty;
        }

        // Another thread of the program would get the answer, or we would get the keys that it is going to read.
        if (!isRead && ((reader = QuietKeys.TakeReader(waits: false)) is null || NativeTerminal.WaitingBytes(0) > 0)) return null;
        lock (Gate) _then += then;
        IsLate();
        return Pictures + Trial + Last;
    }

    /// <summary>
    /// Whether the person looks at the window. Null: the terminal does not say it, or it cannot be asked. <paramref name="hasKeys"/>: the one who asks
    /// reads the keys now.
    /// </summary>
    public static bool? AskFocus(bool hasKeys = false) => Ask(FocusOn + Last + FocusOff, hasKeys)?.Focus;

    /// <summary>
    /// Whether somebody may ask. Through SSH the answer can need longer than the time limit, and then it would stand
    /// in the window like something that the user has typed.
    /// </summary>
    /// <param name="hasKeys">The one who asks reads the keys now.</param>
    /// <param name="isWindow">It is the full window that has the terminal.</param>
    public static bool IsPossible(bool hasKeys = false, bool isWindow = false) =>
        Test is not null ||
        Wanted != 0 && (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD()) &&
        !Console.IsOutputRedirected && !Console.IsInputRedirected && !UI.Plain && (isWindow || !TerminalSession.IsActive) && (hasKeys || !PromptTerminal.IsBusy) &&
        TerminalDetection.Env("TERM") is not (null or "dumb" or "linux" or "unknown") && TerminalDetection.BuildServer() is null &&
        !IsFar && TerminalDetection.Env("INSIDE_EMACS") is null;

    /// <summary>The terminal is at the other end of a connection through SSH, and nobody has said how long an answer needs.</summary>
    public static bool IsFar => Wanted is null && (TerminalDetection.Env("SSH_CONNECTION") is not null || TerminalDetection.Env("SSH_TTY") is not null);

    private static TerminalAnswers? Ask(string question, bool hasKeys = false)
    {
        if (!IsPossible(hasKeys)) return null;
        byte[]? bytes;
        if (Test is { } test)
        {
            bytes = test(question);
        }
        else
        {
            try
            {
                bytes = UnixTerminal.Ask(question, Limit, sent => TerminalAnswers.Read(sent, out _).Complete);
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or IOException)
            {
                bytes = null;
            }
        }

        if (bytes is null) return null;
        TerminalAnswers answers = TerminalAnswers.Read(bytes, out byte[] typed);
        TypedAhead.Add(typed);
        if (question.Contains(State, StringComparison.Ordinal)) WantsState = answers.State || (!answers.Complete && TerminalDetection.WantsState());
        if (!answers.Complete) IsLate();
        return answers;
    }

    // A very slow terminal answers after the time is over. Its answer must not become the input of the next program.
    private static void IsLate()
    {
        Volatile.Write(ref _asked, Stopwatch.GetTimestamp());
        lock (Gate)
        {
            _missing++;
            if (_hooked) return;
            _hooked = true;
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) => ReadLate();
    }

    /// <summary>Takes answers that nobody has read out of the input. Only for a question that was asked a moment ago it waits, until its time is over.</summary>
    public static void ReadLate()
    {
        if (Test is not null) return;
        for (int before = int.MaxValue; _missing is > 0 and var missing && missing < before; before = missing)
        {
            TimeSpan rest = Limit - Stopwatch.GetElapsedTime(Volatile.Read(ref _asked));
            if (UnixTerminal.Ask("", rest > TimeSpan.Zero ? rest : TimeSpan.Zero, sent => TerminalAnswers.Read(sent, out _).Complete) is { } bytes) TypedAhead.Add(Take(bytes));
            else _missing = 0;
        }
    }

    /// <summary>Takes an answer that came too late, and returns what was typed at the same time.</summary>
    public static byte[] Take(ReadOnlySpan<byte> bytes)
    {
        TerminalAnswers answers = TerminalAnswers.Read(bytes, out byte[] typed);
        if (answers.State) WantsState = true;
        Action<TerminalAnswers?>? then = null;
        lock (Gate)
        {
            // They come one by one. The last one is the same for every question, but only one of them is about pictures.
            _late = _late with { Kitty = _late.Kitty || answers.Kitty, Forgets = _late.Forgets || answers.Forgets, Cell = answers.Cell == default ? _late.Cell : answers.Cell, Sixel = answers.Sixel };
            if (!answers.Complete) return typed;
            if (_missing > 0) _missing--;
            answers = _late;
            _late = new();
            if (answers.Kitty || answers.Cell != default || _missing == 0) (then, _then) = (_then, null);
        }

        then?.Invoke(answers);
        return typed;
    }
}

internal sealed unsafe partial class UnixTerminal
{
    private const int Interrupt = 2;

    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds(500); // so long the pieces of one answer can be apart

    /// <summary>
    /// Sends a question to the terminal and collects what comes back, until <paramref name="done"/> or until the time is
    /// over. An answer that has begun is read to its end. Returns null without asking when a key already waits, which would get lost, and when another thread
    /// of the program waits for one, which would get the answer. Who wants to wait for a key meanwhile begins with it after the answer.
    /// </summary>
    public static byte[]? Ask(string question, TimeSpan limit, Func<byte[], bool> done)
    {
        if (Open() is not { } terminal) return null;
        List<byte>? all = null;
        using (terminal)
        {
            // Changing the settings of the terminal stops a program that runs in the background.
            if (tcgetpgrp(terminal._in) != getpgrp()) return null;
            TextReader? reader = QuietKeys.TakeReader(waits: question.Length > 0);
            try
            {
                if (reader is not null || question.Length == 0) all = terminal.Answers(question, limit, done);
            }
            finally
            {
                terminal.Restore();
                if (reader is not null) QuietKeys.GiveReader(reader);
            }
        }

        if (all is null) return null;
        // Ctrl+C is only a byte while the terminal is asked. Now it does what it always does.
        if (all.Contains(3)) PassOnInterrupt();
        all.RemoveAll(b => b == 3);
        return [.. all];
    }

    private List<byte>? Answers(string question, TimeSpan limit, Func<byte[], bool> done)
    {
        MakeRaw();
        if (!_raw || (question.Length > 0 && NativeTerminal.WaitingBytes(_in) != 0)) return null;
        Write(Encoding.ASCII.GetBytes(question));
        var all = new List<byte>();
        long started = Stopwatch.GetTimestamp(), last = started;
        while (true)
        {
            int count;
            fixed (byte* buffer = _buffer) count = (int)read(_in, buffer, (nuint)_buffer.Length);
            if (count > 0)
            {
                all.AddRange(_buffer.AsSpan(0, count));
                last = Stopwatch.GetTimestamp();
                if (all.Contains(3) || done([.. all])) return all; // 3 is Ctrl+C
                continue;
            }

            if (count == 0 || (Stopwatch.GetElapsedTime(started) >= limit && (Stopwatch.GetElapsedTime(last) >= Rest || !TerminalAnswers.IsCut([.. all])))) return all;
            Thread.Sleep(1);
        }
    }

    /// <summary>
    /// Sends Ctrl+C to the program and gives it the time to end. Without that it would go on for a moment and could still
    /// print something. A program that handles Ctrl+C by itself goes on after that.
    /// </summary>
    private static void PassOnInterrupt()
    {
        var arrived = new ManualResetEventSlim();
        using PosixSignalRegistration registration = PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => arrived.Set());
        _ = kill(0, Interrupt);
        arrived.Wait(1000);
        Thread.Sleep(100);
    }

    [LibraryImport("libc")]
    private static partial int tcgetpgrp(int file);

    [LibraryImport("libc")]
    private static partial int getpgrp();

    [LibraryImport("libc")]
    private static partial int kill(int process, int signal);
}

internal static unsafe partial class NativeTerminal
{
    /// <summary>How many typed bytes wait to be read.</summary>
    public static int WaitingBytes(int file)
    {
        int count = 0;
        nuint request = OperatingSystem.IsLinux() ? 0x541Bu : 0x4004667Fu;
        bool behind = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        return (behind ? ioctl(file, request, 0, 0, 0, 0, 0, 0, &count) : ioctl(file, request, &count)) == 0 ? count : 0;
    }

    /// <summary>
    /// The size of one character in pixels, or zero when the terminal does not say it. In an editor it is not always a whole number. Others have whole ones,
    /// but some of them count the border of their window too, and there the rest of the division says nothing.
    /// </summary>
    public static (double Width, double Height) CellSize()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS() && !OperatingSystem.IsFreeBSD()) return (0, 0);
        WinSize size = default;
        bool behind = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        if ((behind ? ioctl(1, TIOCGWINSZ, 0, 0, 0, 0, 0, 0, &size) : ioctl(1, TIOCGWINSZ, &size)) != 0 || size.ws_col == 0 || size.ws_row == 0) return (0, 0);
        if (TerminalDetection.Env("TERM_PROGRAM") == "vscode") return ((double)size.ws_xpixel / size.ws_col, (double)size.ws_ypixel / size.ws_row);
        return (size.ws_xpixel / size.ws_col, size.ws_ypixel / size.ws_row);
    }

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, nuint request, int* count);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, nuint request, nint a, nint b, nint c, nint d, nint e, nint f, int* count);
}
