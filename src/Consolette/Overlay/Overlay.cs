using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// One component on top of another one: <c>new Overlay(dashboard).Show(box)</c>. The upper one stands in the middle or at a
/// <see cref="Spot"/>, is as big as its content and gets a shadow. It works in a still picture, in <see cref="UI.Live(UiComponent)"/>
/// and in a full screen, and both parts follow the size of the window.
/// </summary>
public sealed class Overlay : UiBlock<Overlay>
{
    private readonly UiComponent _below;
    private readonly List<(UiComponent Part, Spot Spot)> _parts = [];
    private OverlayStyle _style = OverlayStyles.Soft;
    private bool? _dims;

    /// <summary>Starts with the component that lies below.</summary>
    public Overlay(UiComponent below) => _below = below ?? throw new ArgumentNullException(nameof(below));

    /// <summary>Puts a component on top, in the middle or at another place. The next one lies on top of this one.</summary>
    public Overlay Show(UiComponent part, Spot spot = Spot.Center)
    {
        _parts.Add((part ?? throw new ArgumentNullException(nameof(part)), spot));
        return this;
    }

    /// <summary>Takes away what was put on top last.</summary>
    public Overlay Hide()
    {
        if (_parts.Count > 0) _parts.RemoveAt(_parts.Count - 1);
        return this;
    }

    /// <summary>True when something lies on top.</summary>
    public bool IsCovered => _parts.Count > 0;

    /// <summary>Takes the colors away from the part below, so that the eye goes to the upper one.</summary>
    public Overlay Dim(bool dim = true)
    {
        _dims = dim;
        return this;
    }

    /// <summary>Applies a preset from <see cref="OverlayStyles"/>.</summary>
    public Overlay Style(OverlayStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    internal override IEnumerable<UiComponent> Nested => [_below, .. _parts.Select(part => part.Part)];

    internal override bool WantsHeight => _below.WantsHeight;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        // A still picture is as big as it has to be: the part below, or the upper one when that is bigger.
        List<Row> rows = _below.RowsFor(width);
        int wide = RowKit.Widest(rows), high = rows.Count;
        foreach (var (part, _) in _parts)
        {
            List<Row> box = part.RowsFor(Room(width));
            int columns = RowKit.Widest(box);
            if (columns > wide) wide = columns + 4; // with room for the shadow
            if (box.Count > high) high = box.Count + 2;
        }

        return Compose(rows, Math.Clamp(wide, 1, width), Math.Max(1, high), theme);
    }

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => Compose(_below.Fill(width, height), width, height, theme);

    /// <summary>The columns for the upper part. In a narrow window it gets all of them.</summary>
    internal static int Room(int width) => width >= 24 ? width - 4 : width;

    /// <summary>The rows for the upper part.</summary>
    internal static int RoomDown(int height) => height >= 8 ? height - 2 : height;

    private List<Row> Compose(List<Row> rows, int width, int height, UiTheme theme)
    {
        if (_parts.Count == 0) return rows;
        var page = ScreenBuffer.Create(width, height);
        TextLayout.Draw(page, 0, 0, rows, height);
        for (int i = 0; i < _parts.Count; i++)
        {
            // Only the last one dims: what lies below three boxes must not become invisible.
            bool last = i == _parts.Count - 1;
            OverlayStyle look = _style with { Dims = last && (_dims ?? _style.Dims), Veil = i == 0 ? _style.Veil : null };
            Layers.Put(page, Sized(_parts[i].Part, Room(width), RoomDown(height)), _parts[i].Spot, look, theme, sides: 2, above: 1);
        }

        return RowKit.FromBuffer(page);
    }

    /// <summary>A component in its own size. When it is too high it has to live with less: it scrolls, or says what is missing.</summary>
    internal static List<Row> Sized(UiComponent part, int width, int height)
    {
        List<Row> rows = part.RowsFor(width);
        if (rows.Count <= height) return rows;
        rows = part.Fill(Math.Max(1, RowKit.Widest(rows)), height);
        Areas.Limit(rows, width, height, ThemeManager.Current);
        return rows;
    }
}
