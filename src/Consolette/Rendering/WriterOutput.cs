using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// An output that ends in a writer or a stream of the program. It is no terminal: nothing moves, and every line stays. Several threads can
/// use it, each text goes out whole and at once.
/// </summary>
internal sealed class WriterOutput(TextWriter writer, int width, ColorMode colors) : UiOutput
{
    /// <summary>A stream gets UTF-8 and stays open, it belongs to the program.</summary>
    public WriterOutput(Stream stream, int width, ColorMode colors)
        : this(new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true), width, colors)
    {
    }

    public override bool IsInteractive => false;

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size { get; } = (Math.Max(1, width), 24);

    internal override void WriteText(string text)
    {
        lock (writer)
        {
            writer.Write(text);
            writer.Flush();
        }
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => WriteText(Encoding.UTF8.GetString(bytes));

    /// <summary>A picture goes out in one piece, so that two threads never mix their rows.</summary>
    internal override void WriteFrame(ScreenBuffer frame, string before = "", byte[]? after = null) =>
        WriteText(ScreenText.Ansi(frame, Colors).Replace("\n", Environment.NewLine, StringComparison.Ordinal) + Environment.NewLine);
}
