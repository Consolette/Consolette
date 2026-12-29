using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The place of a question that lies on the picture of a full screen: where the question wants to be, or on a sheet in the last rows of the
/// window. After the answer the picture is as before.
/// </summary>
internal sealed class LayerRegion : PromptRegion
{
    private static readonly OverlayStyle OnSheet = OverlayStyles.Focus with { Shadow = ShadowKind.None };

    private readonly UiScreen _screen;
    private readonly UiScreen.Layer _layer;
    private readonly bool _isSheet, _wide;

    public LayerRegion(UiScreen screen, (OverlayStyle Look, Spot Spot, bool Wide)? place) : base(screen.Writer)
    {
        (_screen, _isSheet) = (screen, place is null);
        (OverlayStyle look, Spot spot, _wide) = place ?? (OnSheet, Spot.Bottom, true);
        _layer = new UiScreen.Layer(look, spot, _wide);
    }

    public override bool IsOutdated => _screen.IsOutdated;

    public override (int Width, int Height) Room =>
        (_isSheet ? Math.Max(1, _screen.Width - Margin) : _wide ? _screen.Width : Overlay.Room(_screen.Width), Overlay.RoomDown(_screen.Height));

    public override bool KeepsLine => false;

    public override UiScreen? Window => _screen;

    private int Margin => _screen.Width >= 24 ? 2 : 0;

    public override void Show(List<Row> rows)
    {
        _layer.Rows = _isSheet ? Sheet(rows) : rows;
        _screen.Lay(_layer);
    }

    /// <summary>A line and the question below it, from side to side, so nothing of the picture stands beside the question.</summary>
    private List<Row> Sheet(List<Row> rows)
    {
        int width = _screen.Width, left = Margin / 2;
        var sheet = new List<Row>(rows.Count + 1);
        if (_screen.Height > rows.Count + 1)
        {
            UiTheme theme = ThemeManager.Current;
            bool ascii = theme.Glyphs == ThemeGlyphs.Ascii || UI.Prompts.Style.Ascii;
            sheet.Add(RowKit.Of(RowKit.Repeat(ascii ? '-' : '─', width), theme.AccentStyle.Bold(false)));
        }

        foreach (Row row in rows) sheet.Add(RowKit.Of(RowKit.Space(left), default).Put(row).Pad(width));
        return sheet;
    }

    public override void Erase() => _screen.Lift(_layer);

    /// <summary>The window has hidden the cursor already.</summary>
    public override void WriteCodes(string codes)
    {
    }
}
