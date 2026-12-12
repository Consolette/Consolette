using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The output of a program, kept as a picture: <c>UI.Record(() => Report()).Save("report.svg")</c>. It is a component, so it
/// can stand in a pane or beside something else.
/// </summary>
public sealed class Recording : UiComponent
{
    private readonly ScreenBuffer _picture;

    internal Recording(ScreenBuffer picture) => _picture = picture;

    /// <summary>The columns of the recorded window.</summary>
    public int Width => _picture.Width;

    /// <summary>The recorded rows.</summary>
    public int Height => _picture.Height;

    /// <summary>The plain text, without spaces at the end of the rows.</summary>
    public string Text => ToText();

    /// <summary>The last picture of a program that ran in <see cref="UI.FullScreen(Action{UiScreen})"/>, or null.</summary>
    public Recording? FullScreen { get; internal init; }

    /// <summary>The recording as plain text.</summary>
    public string ToText() => ToText(Width);

    /// <summary>The recording as text with color codes.</summary>
    public string ToAnsi() => ToAnsi(Width);

    /// <summary>The recording as HTML.</summary>
    public string ToHtml() => ToHtml(Width);

    /// <summary>The recording as an SVG picture. A title adds a title bar.</summary>
    public string ToSvg(string? title = null) => ToSvg(Width, title);

    /// <summary>Saves the recording as .svg, .html, .md, .txt or .ansi. The ending of the file says which one.</summary>
    public void Save(string path, string? title = null) => Save(path, Width, title);

    /// <summary>True when the text is somewhere in the recording.</summary>
    public bool Contains(string text) => Text.Contains(text, StringComparison.Ordinal);

    /// <summary>The plain text.</summary>
    public override string ToString() => Text;

    /// <inheritdoc/>
    public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(Width, Math.Max(1, availableWidth)), Height);

    /// <inheritdoc/>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        int columns = Math.Min(Math.Min(Width, width), buffer.Width - x), rows = Math.Min(Math.Min(Height, height), buffer.Height - y);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                Cell cell = _picture.ReadCell(column, row);
                // Half of a wide character at the edge is left out.
                if (column == columns - 1 && column + 1 < Width && _picture.ReadCell(column + 1, row).IsContinuation) continue;
                if (!cell.IsEmpty) buffer.Put(x + column, y + row, cell);
            }
        }

        return Math.Max(0, rows);
    }
}

/// <summary>
/// The keys that a test presses: <c>keys => keys.Type("Ann").Enter().Down(2).Enter()</c>. The program gets the next one each time
/// it waits for a key.
/// </summary>
public sealed class UiKeys : IInputReader
{
    // A key, or a look at the screen between two keys.
    private readonly Queue<(ConsoleKeyInfo Key, Action<Recording>? Look)> _steps = new();
    private readonly MemoryOutput _screen;
    private readonly UiOutput? _outside;
    private ExceptionDispatchInfo? _failed;

    internal UiKeys(MemoryOutput screen, UiOutput? outside) => (_screen, _outside) = (screen, outside);

    /// <summary>Types a text.</summary>
    public UiKeys Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (char c in text)
        {
            ConsoleKey key = c switch
            {
                ' ' => ConsoleKey.Spacebar,
                '\r' or '\n' => ConsoleKey.Enter,
                '\t' => ConsoleKey.Tab,
                >= '0' and <= '9' => ConsoleKey.D0 + (c - '0'),
                _ when char.IsAsciiLetter(c) => ConsoleKey.A + (char.ToUpperInvariant(c) - 'A'),
                _ => ConsoleKey.None,
            };
            _steps.Enqueue((new ConsoleKeyInfo(c, key, char.IsAsciiLetterUpper(c), alt: false, control: false), null));
        }

        return this;
    }

    /// <summary>Presses a key, several times if you like.</summary>
    public UiKeys Press(ConsoleKey key, int times = 1, ConsoleModifiers with = ConsoleModifiers.None)
    {
        char typed = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Escape => '\x1b',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Spacebar => ' ',
            >= ConsoleKey.A and <= ConsoleKey.Z when with.HasFlag(ConsoleModifiers.Control) => (char)(key - ConsoleKey.A + 1),
            >= ConsoleKey.A and <= ConsoleKey.Z => (char)(key - ConsoleKey.A + (with.HasFlag(ConsoleModifiers.Shift) ? 'A' : 'a')),
            >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)(key - ConsoleKey.D0 + '0'),
            _ => '\0',
        };
        var info = new ConsoleKeyInfo(typed, key, with.HasFlag(ConsoleModifiers.Shift), with.HasFlag(ConsoleModifiers.Alt), with.HasFlag(ConsoleModifiers.Control));
        for (int i = 0; i < times; i++) _steps.Enqueue((info, null));
        return this;
    }

    /// <summary>Presses Enter.</summary>
    public UiKeys Enter() => Press(ConsoleKey.Enter);

    /// <summary>Presses Escape.</summary>
    public UiKeys Escape() => Press(ConsoleKey.Escape);

    /// <summary>Presses the space bar.</summary>
    public UiKeys Space() => Press(ConsoleKey.Spacebar);

    /// <summary>Presses Tab.</summary>
    public UiKeys Tab(int times = 1) => Press(ConsoleKey.Tab, times);

    /// <summary>Presses Backspace.</summary>
    public UiKeys Backspace(int times = 1) => Press(ConsoleKey.Backspace, times);

    /// <summary>Presses the arrow up.</summary>
    public UiKeys Up(int times = 1) => Press(ConsoleKey.UpArrow, times);

    /// <summary>Presses the arrow down.</summary>
    public UiKeys Down(int times = 1) => Press(ConsoleKey.DownArrow, times);

    /// <summary>Presses the arrow to the left.</summary>
    public UiKeys Left(int times = 1) => Press(ConsoleKey.LeftArrow, times);

    /// <summary>Presses the arrow to the right.</summary>
    public UiKeys Right(int times = 1) => Press(ConsoleKey.RightArrow, times);

    /// <summary>Looks at the window at this moment, for a check between two keys.</summary>
    public UiKeys Look(Action<Recording> look)
    {
        ArgumentNullException.ThrowIfNull(look);
        _steps.Enqueue((default, look));
        return this;
    }

    /// <summary>Checks that the window shows this text at this moment. If not, the test ends with a message that shows the window.</summary>
    public UiKeys See(string text) => Look(window =>
    {
        if (!window.Contains(text)) throw new InvalidOperationException($"\"{text}\" is not on the screen.{Shown(window)}");
    });

    /// <summary>The next key for the program.</summary>
    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LookNow();
        if (_steps.Count == 0) Fail(new InvalidOperationException($"The program waits for a key, but the test has no more keys.{Shown(_screen.Window())}"));
        key = _steps.Dequeue().Key;
        return true;
    }

    /// <summary>Does the looks that stand before the next key.</summary>
    internal void LookNow()
    {
        _failed?.Throw();
        _screen.Tick();
        while (_steps.TryPeek(out var step) && step.Look is { } look)
        {
            _steps.Dequeue();
            // What a test writes here belongs to the test, not to the program.
            try
            {
                UI.With(_outside, () => look(_screen.Window()));
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }
    }

    // A program may catch every error and go on, as UiApp does. The test fails with this one all the same.
    [DoesNotReturn]
    private void Fail(Exception e)
    {
        _failed = ExceptionDispatchInfo.Capture(e);
        _failed.Throw();
    }

    /// <summary>Says when the program ended although the test still has keys for it.</summary>
    internal void End()
    {
        LookNow();
        if (_steps.Count > 0)
            throw new InvalidOperationException($"The program ended, but the test has {_steps.Count} more {(_steps.Count == 1 ? "key" : "keys")} for it.{Shown(_screen.All())}");
    }

    private static string Shown(Recording window) => $" The screen shows:\n\n{(window.Height == 0 ? "(nothing)" : window.Text)}\n";
}
