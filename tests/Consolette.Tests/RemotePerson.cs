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

    public RemotePerson(int width = 50, int height = 10)
    {
        (_width, _height) = (width, height);
        (_screen, _window) = (new TestTerminal(width, height), new MemoryOutput(width, height, interactive: true));
        Keys = new AnonymousPipeClientStream(PipeDirection.In, _type.ClientSafePipeHandle);
        Screen = new AnonymousPipeClientStream(PipeDirection.Out, _see.ClientSafePipeHandle);
        _reads = new Thread(Read) { IsBackground = true };
        _reads.Start();
    }

    public Stream Keys { get; }

    public Stream Screen { get; }

    public string Text => _window.Window().Text;

    public bool CursorVisible => _screen.CursorVisible;

    private void Read()
    {
        var buffer = new byte[4096];
        while (_see.Read(buffer) is > 0 and var count)
        {
            _screen.Write(Encoding.Latin1.GetString(buffer, 0, count));
            _window.WriteRaw(buffer.AsSpan(0, count));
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
    public Task Runs(Action program) =>
        Task.Run(() => UI.WriteTo(UiOutput.Terminal(Screen, Keys, () => (_width, _height)), program));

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
