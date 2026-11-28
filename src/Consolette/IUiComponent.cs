using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A component that can measure itself and render into a rectangle of a screen buffer.
/// Implemented by every visual component so containers (Pane, Columns) can hold anything.
/// </summary>
public interface IUiComponent
{
    /// <summary>
    /// Measures the size the component wants at the given maximum width.
    /// Returns (width, height) in characters; both are clamped to the available space.
    /// </summary>
    (int Width, int Height) Measure(int availableWidth);

    /// <summary>
    /// Renders the component into the buffer at (x, y), using at most (width, height).
    /// Returns the number of rows actually used.
    /// </summary>
    int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height);
}