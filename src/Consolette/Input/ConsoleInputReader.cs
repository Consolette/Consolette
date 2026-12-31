namespace Consolette;

/// <summary>
/// Reads keys from the real console. Also supports peeking: PeekKey reports
/// whether a key is waiting without consuming it, which the showcase uses to
/// drive animated pages between key presses.
/// </summary>
public sealed class ConsoleInputReader : IInputReader, IKeySource
{
    private readonly TextReader? _stdin;

    /// <summary>Reads the keys of this console.</summary>
    public ConsoleInputReader()
    {
        _stdin = null;
        Rendering.LastMoment.KeepTerminal();
    }

    /// <summary>Test constructor: reads from an explicit TextReader.</summary>
    public ConsoleInputReader(TextReader stdin)
    {
        _stdin = stdin;
    }

    /// <summary>Waits for a key. Returns false when the terminal was closed or the wait was cancelled.</summary>
    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        if (_stdin is null)
        {
            if (TypedAhead.TryTake(out key)) return true;

            // Look for a key every 16 ms
            while (!IsWaiting())
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    key = default;
                    return false;
                }

                Thread.Sleep(16);
            }

            // When the terminal was closed, .NET says that a key waits and then gives back the sign for the end of a file
            // without the name of a key, again and again. A real Ctrl+D has a name, so it is not mistaken for this.
            key = Read();
            for (int i = 0; IsEnd(key) && IsWaiting(); i++)
            {
                if (i == 2) return false;
                key = Read();
            }

            // Windows gives whole keys. Everywhere else a key is a code of the terminal, and .NET does not know all of them.
            if (!OperatingSystem.IsWindows()) key = KeyCodes.Whole(key, IsWaiting, Read);
            return true;
        }

        // Explicit-reader mode: non-blocking.
        if (_stdin.Peek() >= 0)
        {
            char c = (char)_stdin.Read();
            key = new ConsoleKeyInfo(c, char.IsAsciiLetterOrDigit(c) ? (ConsoleKey)char.ToUpperInvariant(c) : (ConsoleKey)c, false, false, false);
            return true;
        }

        key = default;
        return false;
    }

    void IKeySource.GiveBack(IReadOnlyList<ConsoleKeyInfo> early)
    {
        if (_stdin is null) TypedAhead.PutBack(early);
    }

    /// <summary>
    /// Takes the answers of the terminal that .NET has read together with the last key, because it reads all that waits at once. Else they would be in the next
    /// line that somebody reads. The keys behind them are for the next question.
    /// </summary>
    internal static void TakeAnswers()
    {
        if (!Rendering.TerminalQuestion.IsMissing || QuietKeys.TakeReader(waits: false) is not { } reader) return;
        try
        {
            while (Rendering.TerminalQuestion.IsMissing && IsWaiting() && Read() is var key && !IsEnd(key))
            {
                key = KeyCodes.Whole(key, IsWaiting, Read);
                if (key != default) TypedAhead.Add(key);
            }
        }
        finally
        {
            QuietKeys.GiveReader(reader);
        }
    }

    private static bool IsWaiting() => OperatingSystem.IsWindows() && WindowsKeys.Console is { } keys ? keys.Any() : Console.KeyAvailable;

    private static ConsoleKeyInfo Read() => OperatingSystem.IsWindows() && WindowsKeys.Console is { } keys ? keys.Next() : Console.ReadKey(intercept: true);

    private static bool IsEnd(ConsoleKeyInfo key) => key is { Key: ConsoleKey.None, Modifiers: 0, KeyChar: '\0' or '\x04' };

    /// <summary>True when a key is waiting to be read (non-blocking).</summary>
    public bool PeekKey() => _stdin is null ? TypedAhead.Any || IsWaiting() : _stdin.Peek() >= 0;
}
