using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Output that is kept in memory: <c>var log = UiOutput.Record(); … log.Text</c>.</summary>
public sealed class UiRecorder : UiOutput
{
    private readonly StringBuilder _text = new();
    private readonly int _width;

    internal UiRecorder(int width, ColorMode colors)
    {
        _width = Math.Max(1, width);
        Colors = colors;
    }

    /// <summary>Everything that was written so far.</summary>
    public string Text
    {
        get
        {
            lock (_text) return _text.ToString().Replace("\r\n", "\n");
        }
    }

    /// <inheritdoc/>
    public override bool IsInteractive => false;

    /// <inheritdoc/>
    public override ColorMode Colors { get; }

    /// <inheritdoc/>
    public override (int Width, int Height) Size => (_width, 24);

    internal override void WriteText(string text)
    {
        lock (_text) _text.Append(text);
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => WriteText(Encoding.UTF8.GetString(bytes));

    /// <summary>The recorded text.</summary>
    public override string ToString() => Text;
}
