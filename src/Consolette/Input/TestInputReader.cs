using System.Text;

namespace Consolette.Input;

/// <summary>
/// In-memory input reader for testing. Feed key presses with <see cref="SendKey"/> and <see cref="SendText"/>.
/// </summary>
public sealed class TestInputReader : IInputReader
{
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private readonly object _lock = new();

    /// <summary>
    /// Sends a single key press.
    /// </summary>
    public void SendKey(ConsoleKey key, char keyChar = '\0', ConsoleModifiers modifiers = ConsoleModifiers.None)
    {
        lock (_lock)
        {
            bool shift = modifiers.HasFlag(ConsoleModifiers.Shift);
            bool alt = modifiers.HasFlag(ConsoleModifiers.Alt);
            bool control = modifiers.HasFlag(ConsoleModifiers.Control);
            _keys.Enqueue(new ConsoleKeyInfo(keyChar, key, shift, alt, control));
        }
    }

    /// <summary>
    /// Sends a sequence of keys for a string (character keys only).
    /// </summary>
    public void SendText(string text)
    {
        lock (_lock)
        {
            foreach (char c in text)
            {
                _keys.Enqueue(new ConsoleKeyInfo(c, char.ToUpper(c) switch
                {
                    ' ' => ConsoleKey.Spacebar,
                    >= 'A' and <= 'Z' => ConsoleKey.A + (c - 'A'),
                    _ => ConsoleKey.None
                }, false, false, false));
            }
        }
    }

    /// <summary>
    /// Sends the Enter key.
    /// </summary>
    public void SendEnter()
    {
        SendKey(ConsoleKey.Enter, '\r');
    }

    /// <summary>
    /// Sends the Escape key.
    /// </summary>
    public void SendEscape()
    {
        SendKey(ConsoleKey.Escape, '\x1b');
    }

    /// <summary>
    /// Sends the Backspace key.
    /// </summary>
    public void SendBackspace()
    {
        SendKey(ConsoleKey.Backspace, '\b');
    }

    /// <summary>
    /// Sends the Tab key.
    /// </summary>
    public void SendTab()
    {
        SendKey(ConsoleKey.Tab, '\t');
    }

    /// <summary>
    /// Sends the Up arrow key.
    /// </summary>
    public void SendUp()
    {
        SendKey(ConsoleKey.UpArrow);
    }

    /// <summary>
    /// Sends the Down arrow key.
    /// </summary>
    public void SendDown()
    {
        SendKey(ConsoleKey.DownArrow);
    }

    /// <summary>
    /// Sends the Left arrow key.
    /// </summary>
    public void SendLeft()
    {
        SendKey(ConsoleKey.LeftArrow);
    }

    /// <summary>
    /// Sends the Right arrow key.
    /// </summary>
    public void SendRight()
    {
        SendKey(ConsoleKey.RightArrow);
    }

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_keys.Count > 0)
            {
                key = _keys.Dequeue();
                return true;
            }
        }

        key = default;
        return false;
    }
}