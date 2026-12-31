using System.Runtime.CompilerServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The base of your own component that is made of other components. It has one method:
/// <code>
/// public sealed class ServerCard(Server server) : UiPart
/// {
///     protected override UiComponent Build() => new Pane(new Gauge("CPU", server.Cpu)).Title(server.Name);
/// }
/// </code>
/// It can stand everywhere, follows the theme and has <c>Print()</c>, <c>ToText()</c> and all the rest.
/// For a component that draws its own characters take <see cref="UiDrawing"/>.
/// </summary>
public abstract class UiPart : UiComponent
{
    /// <summary>The columns that there are now, for a part that looks different in a narrow window. For <see cref="Build"/>.</summary>
    protected int Width { get; private set; } = 80;

    /// <summary>
    /// The content. It is asked for every picture, so it always shows the values of this moment and the colors of the
    /// theme. It can be asked several times for one picture, so it only builds and changes nothing.
    /// </summary>
    protected abstract UiComponent Build();

    /// <summary>The content for a picture, and not only for a question about its size.</summary>
    private UiComponent Shown(int width)
    {
        UiScreen.Meet(this);
        return Content(width);
    }

    private UiComponent Content(int width)
    {
        // A part that contains itself ends with an error that says where, and not with the whole program.
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Width = Math.Max(1, width);
        UiComponent? content = Build();
        return content is null || ReferenceEquals(content, this)
            ? throw new InvalidOperationException($"{GetType().Name}.Build() has to return another component, and it returned {(content is null ? "null" : "itself")}.")
            : content;
    }

    /// <summary>The size of the content.</summary>
    public sealed override (int Width, int Height) Measure(int availableWidth) => Content(availableWidth).Measure(availableWidth);

    /// <summary>Draws the content into the rectangle and returns the rows used.</summary>
    public sealed override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (width < 1 || height < 1) return 0;
        int used = Shown(width).RenderComponent(buffer, x, y, width, height);
        ClickMap.Own(buffer, x, y, width, used, this);
        return used;
    }

    internal sealed override IEnumerable<UiComponent> Nested => [Content(Width)];

    internal sealed override List<Row> RowsFor(int width) => ClickMap.Own(Shown(width).RowsFor(width), this);

    internal sealed override ScreenBuffer Draw(int width)
    {
        ScreenBuffer buffer = Shown(width).Draw(width);
        ClickMap.Own(buffer, 0, 0, buffer.Width, buffer.Height, this);
        return buffer;
    }

    internal sealed override List<Row> Fill(int width, int height) => ClickMap.Own(Shown(width).Fill(width, height), this);

    internal sealed override bool WantsHeight => Content(Width).WantsHeight;

    internal sealed override bool CanGrow => Content(Width).CanGrow;

    internal sealed override bool IsWide => Content(Width).IsWide;

    internal sealed override int HeadRows(int width) => Content(width).HeadRows(width);
}
