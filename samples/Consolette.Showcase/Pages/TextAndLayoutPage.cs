using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Batch 3 page: styled text, wrapping, alignment and spacing.
/// Demonstrates the text/layout primitives of the library.
/// </summary>
public sealed class TextAndLayoutPage : ShowcasePage
{
    /// <summary>Delegates to the catalog page so --page text shows every text example.</summary>
    private readonly CatalogPage _inner = new("Text");

    public override string Name => "text";
    public override string Title => "Text";
    public override string Description => "Text styles, colors and layout helpers, from the catalog";

    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
}
