namespace Consolette.Rendering;

/// <summary>An output that shows other colors than the one it writes to would choose.</summary>
internal sealed class RecoloredOutput(UiOutput inner, ColorMode colors) : UiOutput
{
    public UiOutput Below => inner;

    public override bool IsInteractive => inner.IsInteractive;

    internal override bool IsConsole => inner.IsConsole;

    internal override bool TakesCodes => inner.TakesCodes;

    internal override bool HasSigns => inner.HasSigns;

    internal override UiOutput ForPeople => inner.ForPeople is var people && ReferenceEquals(people, inner) ? this : people.WithColors(colors);

    internal override bool TakesData(UiComponent component) => inner.TakesData(component);

    internal override int Print(UiComponent component, bool wide = false) => TakesData(component) ? inner.Print(component, wide) : base.Print(component, wide);

    public override ColorMode Colors => colors;

    public override (int Width, int Height) Size => inner.Size;

    internal override bool HasCursor => inner.HasCursor;

    internal override bool HasPixels => inner.HasPixels;

    internal override void WriteText(string text) => inner.WriteText(text);

    public override TimeProvider Clock => inner.Clock;

    internal override string? Copied { get => inner.Copied; set => inner.Copied = value; }

    internal override bool CanCopy => inner.CanCopy;

    internal override WindowTitle? Title => inner.Title;

    internal override void WriteUnseen(ReadOnlySpan<byte> code) => inner.WriteUnseen(code);

    internal override LiveStage? OwnStage => inner.OwnStage;

    internal override void WriteRaw(ReadOnlySpan<byte> bytes) => inner.WriteRaw(bytes);

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => inner.WriteBytes(bytes);
}
