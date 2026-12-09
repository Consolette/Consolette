using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>
/// A component of our own: a picture that is already drawn, or some rows of it.
/// Two methods are enough to work together with everything else.
/// </summary>
public sealed class BufferView(ScreenBuffer picture, int firstRow = 0, int rows = int.MaxValue) : UiComponent
{
    private int Rows => Math.Clamp(picture.Height - firstRow, 0, rows);

    public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(picture.Width, availableWidth), Rows);

    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        int shown = Math.Min(Rows, height);
        buffer.Copy(picture, x, y, firstRow, shown);
        return shown;
    }

    /// <summary>Draws a component as high as it wants to be.</summary>
    public static ScreenBuffer Draw(UiComponent component, int width)
    {
        width = Math.Max(1, width);
        var buffer = ScreenBuffer.Create(width, Math.Max(1, component.Measure(width).Height));
        component.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        return buffer;
    }
}
