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

    /// <summary>The keys that come from there.</summary>
    public StreamKeys Keys { get; } = new(keys);

    /// <summary>The terminal behind an output, also when a full screen or a guide lies on it. Null for every other output.</summary>
    public static RemoteTerminal? Of(UiOutput output) => output switch
    {
        RemoteTerminal remote => remote,
        GuideOutput guide => Of(guide.Below),
        UiScreen.Output screen => Of(screen.Below),
        _ => null,
    };

    public override bool IsInteractive => true;

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size
    {
        get
        {
            (int width, int height) = size?.Invoke() ?? (80, 24);
            return (Math.Max(1, width), Math.Max(1, height));
        }
    }

    internal override LiveStage? Stage => UI.Plain ? null : _stage;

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
            output.Write(bytes);
            output.Flush();
        }
    }
}
