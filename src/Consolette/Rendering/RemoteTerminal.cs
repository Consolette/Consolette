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

    internal override void WriteBytes(ReadOnlySpan<byte> bytes)
    {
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
