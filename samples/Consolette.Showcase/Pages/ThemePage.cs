using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Theme switcher page — shows all available themes and their color palettes.
/// </summary>
public sealed class ThemePage : ShowcasePage
{
    /// <summary>Delegates to the catalog page so --page theme shows all 10 themes.</summary>
    private readonly CatalogPage _inner = new("Themes");

    public override string Name => "theme";
    public override string Title => "Themes";
    public override string Description => "All 10 built-in themes, from the catalog";

    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
}
