using Consolette.Rendering;

namespace Consolette;

// What a component does in an area of a fixed size: a part of a Split, a cell of a Grid, the whole screen.
public partial class UiComponent
{
    /// <summary>True for a component that uses all the height it gets: a <see cref="Split"/>, and everything with one inside.</summary>
    internal virtual bool WantsHeight => false;

    /// <summary>
    /// True for a component that can also be higher or lower than it is alone: a chart without a height of its own, and everything with one
    /// inside. In an area it gets the rows that are left, when nothing there wants the height.
    /// </summary>
    internal virtual bool CanGrow => WantsHeight;

    /// <summary>
    /// The rows in an area of this size. A frame goes around all of it, a text stays as high as it is.
    /// There can be more rows than fit: the area cuts them and says so.
    /// </summary>
    internal virtual List<Row> Fill(int width, int height)
    {
        if (AsText is { } text) return text.Layout(width);
        UiScreen.Meet(this);
        var buffer = ScreenBuffer.Create(Math.Max(1, width), Math.Max(1, height));
        int used = RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        ClickMap.Own(buffer, 0, 0, buffer.Width, Math.Clamp(used, 0, buffer.Height), this);
        List<Row> rows = RowKit.FromBuffer(buffer);
        rows.RemoveRange(Math.Clamp(used, 0, rows.Count), rows.Count - Math.Clamp(used, 0, rows.Count));
        return rows;
    }

    /// <summary>Goes over several columns of a <see cref="Grid"/>.</summary>
    public Place Span(int columns) => new Place(this).Span(columns);
}

public sealed partial class Table
{
    // All rows, so the area can say how many do not fit.
    internal override List<Row> Fill(int width, int height) => RowsFor(width);
}
