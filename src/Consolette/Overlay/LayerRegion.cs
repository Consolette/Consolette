using Consolette.Rendering;

namespace Consolette;

/// <summary>The place of a question that lies on the picture of a full screen. After the answer the picture is as before.</summary>
internal sealed class LayerRegion : PromptRegion
{
    private readonly UiScreen _screen;
    private readonly UiScreen.Layer _layer;
    private readonly bool _wide;

    public LayerRegion(UiScreen screen, (OverlayStyle Look, Spot Spot, bool Wide) place) : base(screen.Writer)
    {
        (_screen, _wide) = (screen, place.Wide);
        _layer = new UiScreen.Layer(place.Look, place.Spot, place.Wide);
    }

    public override bool IsOutdated => _screen.IsOutdated;

    public override (int Width, int Height) Room =>
        (_wide ? _screen.Width : Overlay.Room(_screen.Width), Overlay.RoomDown(_screen.Height));

    public override bool KeepsLine => false;

    public override void Show(List<Row> rows)
    {
        _layer.Rows = rows;
        _screen.Lay(_layer);
    }

    public override void Erase() => _screen.Lift(_layer);

    /// <summary>The window has hidden the cursor already.</summary>
    public override void WriteCodes(string codes)
    {
    }
}
