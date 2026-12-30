namespace Consolette.Rendering;

/// <summary>An output that shows other colors than the one it writes to would choose.</summary>
internal sealed class RecoloredOutput(UiOutput inner, ColorMode colors) : UiOutput
{
    public override bool IsInteractive => inner.IsInteractive;

    internal override bool TakesCodes => inner.TakesCodes;

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size => inner.Size;

    internal override bool HasCursor => inner.HasCursor;

    internal override void WriteText(string text) => inner.WriteText(text);

    public override TimeProvider Clock => inner.Clock;

    internal override string? Copied { get => inner.Copied; set => inner.Copied = value; }

    internal override bool CanCopy => inner.CanCopy;

    internal override void WriteUnseen(ReadOnlySpan<byte> code) => inner.WriteUnseen(code);

    internal override LiveStage? OwnStage => inner.OwnStage;

    internal override void WriteRaw(ReadOnlySpan<byte> bytes) => inner.WriteRaw(bytes);

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => inner.WriteBytes(bytes);
}
