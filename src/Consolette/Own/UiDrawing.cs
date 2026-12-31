using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The base of your own component that draws its own characters. It has one method:
/// <code>
/// public sealed class Level(string name, double part) : UiDrawing
/// {
///     protected override void Draw(Pen pen) => pen
///         .Text(0, 0, name)
///         .Fill(10, 0, (int)(part * (pen.Width - 10)), 1, '■', Tone.Success);
/// }
/// </code>
/// Nobody has to say how big it is: it is as wide and as high as what was drawn, and never wider than the window.
/// For a component that is made of other components take <see cref="UiPart"/>.
/// </summary>
public abstract class UiDrawing : UiComponent
{
    /// <summary>
    /// Draws the picture. The pen knows the columns that there are (<see cref="Pen.Width"/>), and what is outside is left out.
    /// It is asked for every picture, so it shows the values of this moment.
    /// </summary>
    protected abstract void Draw(Pen pen);

    /// <summary>
    /// What <see cref="UI.Plain"/> says instead of the picture, for example "Load: 72%". Without it the texts of the picture are
    /// shown without lines and blocks.
    /// </summary>
    protected virtual string Words => string.Empty;

    /// <summary>The size of what is drawn.</summary>
    public sealed override (int Width, int Height) Measure(int availableWidth)
    {
        List<Row> rows = RowsFor(availableWidth);
        return (RowKit.Widest(rows), rows.Count);
    }

    /// <summary>Draws the picture into the rectangle and returns the rows used.</summary>
    public sealed override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, RowsFor(width), height);
    }

    internal sealed override List<Row> RowsFor(int width)
    {
        UiTheme theme = ThemeManager.Current;
        UiScreen.Meet(this);
        width = Math.Max(1, width);
        if (UI.Plain && Words is { Length: > 0 } words) return RowKit.Wrap(words, theme.TextStyle, width);
        var pen = new Pen(width, theme);
        Draw(pen);
        List<Row> rows = RowKit.FromBuffer(pen.Cells);
        if (UI.Plain) return PlainRows.Within(PlainRows.Of(rows), width);
        if (theme.Glyphs == ThemeGlyphs.Ascii) for (int i = 0; i < rows.Count; i++) rows[i] = RowKit.ToAscii(rows[i]);
        return ClickMap.Own(rows, this);
    }

    internal sealed override List<Row> Fill(int width, int height) => RowsFor(width);
}
