using System.IO.Pipes;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Somebody at the other end: sees the screen, and presses keys when it shows something.</summary>
internal sealed class RemotePerson : IDisposable
{
    private readonly AnonymousPipeServerStream _type = new(PipeDirection.Out), _see = new(PipeDirection.In);
    private readonly int _width, _height;
    private readonly TestTerminal _screen; // knows the cursor
    private readonly MemoryOutput _window; // knows the full screen
    private readonly Thread _reads;
    private readonly StringBuilder _codes = new();
    private readonly Lazy<UiOutput> _terminal;

    /// <param name="width">The columns of the window.</param>
    /// <param name="height">Its rows.</param>
    /// <param name="info">What the connection says about the terminal. Null: nothing, as in <see cref="UiOutput.Terminal"/>.</param>
    /// <param name="speaks">The language of the person.</param>
    public RemotePerson(int width = 50, int height = 10, TerminalInfo? info = null, string? speaks = null)
    {
        (_width, _height) = (width, height);
        _terminal = new Lazy<UiOutput>(() => info is null && speaks is null ? UiOutput.Terminal(Screen!, Keys!, () => (_width, _height))
            : new RemoteTerminal(Screen!, new StreamKeys(Keys), () => (_width, _height), ColorMode.TrueColor, info, speaks));
        (_screen, _window) = (new TestTerminal(width, height), new MemoryOutput(width, height, interactive: true));
        Keys = new AnonymousPipeClientStream(PipeDirection.In, _type.ClientSafePipeHandle);
        Screen = new AnonymousPipeClientStream(PipeDirection.Out, _see.ClientSafePipeHandle);
        _reads = new Thread(Read) { IsBackground = true };
        _reads.Start();
    }

    public Stream Keys { get; }

    public Stream Screen { get; }

    public string Text => _window.Window().Text;

    /// <summary>Everything that has come, with all codes.</summary>
    public string Codes
    {
        get { lock (_codes) return _codes.ToString(); }
    }

    /// <summary>The terminal of this person, the same one for everything.</summary>
    public UiOutput Terminal => _terminal.Value;

    public bool CursorVisible => _screen.CursorVisible;

    private void Read()
    {
        var buffer = new byte[4096];
        while (_see.Read(buffer) is > 0 and var count)
        {
            _screen.Write(Encoding.Latin1.GetString(buffer, 0, count));
            _window.WriteRaw(buffer.AsSpan(0, count));
            lock (_codes) _codes.Append(Encoding.UTF8.GetString(buffer, 0, count));
        }
    }

    /// <summary>Waits until the screen shows this.</summary>
    public RemotePerson Sees(string text)
    {
        for (long end = Environment.TickCount64 + 20_000; !Text.Contains(text); Thread.Sleep(5))
            Assert.True(Environment.TickCount64 < end, $"\"{text}\" does not come. The screen shows:\n{Text}");
        return this;
    }

    public RemotePerson Types(string keys)
    {
        _type.Write(Encoding.UTF8.GetBytes(keys));
        return this;
    }

    /// <summary>Waits until the screen does not show this any more.</summary>
    public RemotePerson Misses(string text)
    {
        for (long end = Environment.TickCount64 + 20_000; Text.Contains(text); Thread.Sleep(5))
            Assert.True(Environment.TickCount64 < end, $"\"{text}\" stays. The screen shows:\n{Text}");
        return this;
    }

    /// <summary>Runs a program in this terminal.</summary>
    public Task Runs(Action program) => Task.Run(() => UI.WriteTo(Terminal, program));

    /// <summary>The rows of the window, also the empty ones.</summary>
    public string[] Rows => [.. (Text + new string('\n', _height)).Split('\n').Take(_height)];

    public void HangsUp() => _type.Dispose();

    /// <summary>Waits until everything has arrived.</summary>
    public string End()
    {
        Screen.Dispose();
        Assert.True(_reads.Join(20_000));
        return Text;
    }

    public void Dispose()
    {
        Screen.Dispose();
        _type.Dispose();
        _reads.Join(20_000);
        _see.Dispose();
        Keys.Dispose();
    }
}
