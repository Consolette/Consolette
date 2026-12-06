namespace Consolette.Rendering;

/// <summary>An output that shows other colors than the one it writes to would choose.</summary>
internal sealed class RecoloredOutput(UiOutput inner, ColorMode colors) : UiOutput
{
    public override bool IsInteractive => inner.IsInteractive;

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size => inner.Size;

    internal override void WriteText(string text) => inner.WriteText(text);

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => inner.WriteBytes(bytes);
}
