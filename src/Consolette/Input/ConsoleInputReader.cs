namespace Consolette.Input;

/// <summary>
/// Reads keys from the real console. Also supports peeking: PeekKey reports
/// whether a key is waiting without consuming it, which the showcase uses to
/// drive animated pages between key presses.
/// </summary>
public sealed class ConsoleInputReader : IInputReader
{
    private readonly TextReader? _stdin;

    public ConsoleInputReader()
    {
        _stdin = null;
    }

    /// <summary>Test constructor: reads from an explicit TextReader.</summary>
    public ConsoleInputReader(TextReader stdin)
    {
        _stdin = stdin;
    }

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        if (_stdin is null)
        {
            if (Console.KeyAvailable)
            {
                key = Console.ReadKey(intercept: true);
                return true;
            }

            // Poll every 16ms
            while (!cancellationToken.IsCancellationRequested)
            {
                Thread.Sleep(16);
                if (Console.KeyAvailable)
                {
                    key = Console.ReadKey(intercept: true);
                    return true;
                }
            }

            key = default;
            return false;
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

    /// <summary>True when a key is waiting to be read (non-blocking).</summary>
    public bool PeekKey() => _stdin is null ? Console.KeyAvailable : _stdin.Peek() >= 0;
}