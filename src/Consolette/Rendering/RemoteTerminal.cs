using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// A terminal at the other end of a connection. It has a stage of its own, so what moves in it has nothing to do with the console of this
/// program or with another connection.
/// </summary>
internal sealed class RemoteTerminal(Stream output, Stream keys, Func<(int Width, int Height)>? size, ColorMode colors) : UiOutput
{
    private readonly Lock _gate = new();
    private readonly LiveStage _stage = new(drawsByItself: true, isConsole: false);
    private volatile Tuple<int, int>? _seen; // the last size
    private WindowTitle? _title;

    /// <summary>The keys that come from there.</summary>
    public StreamKeys Keys { get; } = new(keys);

    /// <summary>The terminal behind an output, also when a full screen or a guide lies on it. Null for every other output.</summary>
    public static RemoteTerminal? Of(UiOutput output) => output switch
    {
        RemoteTerminal remote => remote,
        GuideOutput guide => Of(guide.Below),
        DataOutput data => Of(data.Result),
        UiScreen.Output screen => Of(screen.Below),
        _ => null,
    };

    public override bool IsInteractive => true;

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size
    {
        get
        {
            if (size is null) return (80, 24);
            try
            {
                (int width, int height) = size();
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
                output.Write(bytes);
                output.Flush();
            }
            catch (Exception e) when (e is not IOException)
            {
                // A stream that was closed at this side says it with another error. Everywhere else an IOException means "the terminal is gone".
                throw new IOException("The connection to the terminal is closed.", e);
            }
        }
    }
}
