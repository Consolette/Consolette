using System.Text;

namespace Consolette.Rendering;

/// <summary>Nobody is at the other end any more. It ends the program there, as a closed terminal does.</summary>
internal sealed class TerminalGoneException() : IOException("The connection to the terminal is closed.");

/// <summary>
/// A terminal at the other end of a connection. It has a stage of its own, so what moves in it has nothing to do with the console of this
/// program or with another connection.
/// </summary>
internal sealed class RemoteTerminal : UiOutput
{
    private readonly Stream _output;
    private readonly Func<(int Width, int Height)>? _size;
    private readonly Lock _gate = new();
    private readonly LiveStage _stage;
    private volatile Tuple<int, int>? _seen; // the last size
    private WindowTitle? _title;
    private bool _goesOn; // the last text of Console.Write has begun a line

    public RemoteTerminal(Stream output, StreamKeys keys, Func<(int Width, int Height)>? size, ColorMode colors, TerminalInfo? info = null, string? speaks = null)
    {
        (_output, Keys, _size, Colors, Info) = (output, keys, size, colors, info);
        _stage = new LiveStage(drawsByItself: true, isConsole: false, keys: keys);
        IsUsed = true;
        Person = new Visitor(this) { Speaks = speaks };
    }

    /// <summary>True since the first of them was made. Until then nobody has to look for one.</summary>
    public static bool IsUsed { get; private set; }

    /// <summary>The terminal of the person for whom this code runs. Null: it is the console of the program.</summary>
    public static RemoteTerminal? Now => !IsUsed ? null : Visitor.Now?.Terminal ?? Of(UI.Output);

    /// <summary>The keys that come from there.</summary>
    public StreamKeys Keys { get; }

    /// <summary>Who sits there, with everything that the program has set for them.</summary>
    public Visitor Person { get; }

    /// <summary>What the connection knows about the terminal. Null: nothing.</summary>
    public TerminalInfo? Info { get; }

    /// <summary>Gives a page the colors of a theme. Its older text takes them too, or nobody could read it after a change from dark to light.</summary>
    public void ShowTheme(UiTheme theme)
    {
        TellPage($"\e]10;{Hex(theme.Text)}\e\\\e]11;{Hex(ScreenText.PageColor(theme))}\e\\\e]12;{Hex(theme.Accent)}\e\\\e]777;colors;{Hex(theme.Muted)};{Hex(theme.Secondary)}"
            + $";{Hex(theme.Success)};{Hex(theme.Warning)};{Hex(theme.Error)};{Hex(theme.Info)};{Hex(theme.Border)}\e\\");

        string Hex(UiColor color) => ScreenText.Hex(color, theme);
    }

    /// <summary>Sends codes that only our own page understands. Every other terminal gets nothing.</summary>
    public void TellPage(string codes)
    {
        if (Info is not { IsPage: true }) return;
        try
        {
            WriteRaw(Encoding.UTF8.GetBytes(codes));
        }
        catch (IOException)
        {
            // The page is gone. It needs nothing any more.
        }
    }

    /// <summary>The program of this person is over, but this process goes on. So what still moves ends here, and nobody waits for a key any more.</summary>
    public void End()
    {
        _stage.EndAll();
        Keys.End();
        Person.End();
    }

    /// <summary>The terminal behind an output, also when a full screen, a guide or other colors lie on it. Null for every other output.</summary>
    public static RemoteTerminal? Of(UiOutput output) => output switch
    {
        RemoteTerminal remote => remote,
        GuideOutput guide => Of(guide.Below),
        DataOutput data => Of(data.Result),
        UiScreen.Output screen => Of(screen.Below),
        RecoloredOutput other => Of(other.Below),
        _ => null,
    };

    public override bool IsInteractive => true;

    public override ColorMode Colors { get; }

    public override (int Width, int Height) Size
    {
        get
        {
            if (_size is null) return (80, 24);
            try
            {
                (int width, int height) = _size();
                (width, height) = (Math.Max(1, width), Math.Max(1, height));
                if (_seen is not { } seen || seen.Item1 != width || seen.Item2 != height) _seen = Tuple.Create(width, height);
            }
            catch (Exception) when (_seen is not null)
            {
                // The connection may be closed, so nobody knows it any more. What is drawn has to end in a good way.
            }

            return (_seen.Item1, _seen.Item2);
        }
    }

    internal override LiveStage? OwnStage => UI.Plain ? null : _stage;

    internal override WindowTitle? Title => UI.Plain ? null : LazyInitializer.EnsureInitialized(ref _title, () => new WindowTitle(() => this));

    // Nobody changes the ends of the lines on the way, as the system does it for a console.
    internal override void WriteText(string text) => WriteBytes(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n")));

    /// <summary>
    /// Writes text of <c>Console.Write</c>. .NET lets only one thread at a time into the console, for the programs of all people together, so nobody
    /// may stand there and wait for one slow page. This thread waits before, outside of it.
    /// </summary>
    /// <param name="output">This terminal, or what lies on it.</param>
    /// <param name="text">What the program writes.</param>
    /// <param name="console">The writer of the console in which this thread is.</param>
    public void WriteOfConsole(UiOutput output, string text, TextWriter console)
    {
        if (_output is not PageStream page)
        {
            output.WriteText(text);
            return;
        }

        // .NET writes a line often in two parts. The second one goes with the first, or another thread could come between them.
        bool begins = !_goesOn;
        while (begins && page.IsFull) ConsoleWriters.WaitOutside(console, page.WaitForRoom);
        _goesOn = begins && !text.EndsWith('\n');
        page.Hurry(true);
        try
        {
            output.WriteText(text);
        }
        finally
        {
            page.Hurry(false);
        }
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        (_output as PageStream)?.Expect();
        if (!_stage.Take(this, bytes)) WriteRaw(bytes);
    }

    internal override void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        lock (_gate)
        {
            try
            {
                _output.Write(bytes);
                _output.Flush();
            }
            catch (Exception e) when (e is not IOException)
            {
                // A stream that was closed at this side says it with another error. Everywhere else an IOException means "the terminal is gone".
                throw new IOException("The connection to the terminal is closed.", e);
            }
        }
    }
}
