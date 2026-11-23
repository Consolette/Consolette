using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Batch 4 page: tables with headers, footers, alignment, width policies, wrapping and frames.
/// </summary>
public sealed class TablePage : ShowcasePage
{
    /// <summary>Delegates to the catalog page so --page table shows every preset.</summary>
    private readonly CatalogPage _inner = new("Table");

    public override string Name => "table";
    public override string Title => "Table";
    public override string Description => "All 23 table presets, from the catalog";

    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
}
