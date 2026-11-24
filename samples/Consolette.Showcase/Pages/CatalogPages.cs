using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>Theme catalog page — delegates to the Themes CatalogPage (arrows, t, c).</summary>
public sealed class ThemePage : ShowcasePage
{
    private readonly CatalogPage _inner = new("Themes");
    public override string Name => "theme";
    public override string Title => _inner.Title;
    public override string Description => _inner.Description;
    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
    public override void HandleKey(ConsoleKeyInfo key) => _inner.HandleKey(key);
    public override bool IsAnimated => _inner.IsAnimated;
}

/// <summary>Table catalog page — delegates to the Tables CatalogPage (arrows, t, c).</summary>
public sealed class TablePage : ShowcasePage
{
    private readonly CatalogPage _inner = new("Table");
    public override string Name => "table";
    public override string Title => _inner.Title;
    public override string Description => _inner.Description;
    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
    public override void HandleKey(ConsoleKeyInfo key) => _inner.HandleKey(key);
    public override bool IsAnimated => _inner.IsAnimated;
}

/// <summary>Text & layout catalog page — delegates to the Text CatalogPage (arrows, t, c).</summary>
public sealed class TextAndLayoutPage : ShowcasePage
{
    private readonly CatalogPage _inner = new("Text");
    public override string Name => "text";
    public override string Title => _inner.Title;
    public override string Description => _inner.Description;
    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
    public override void HandleKey(ConsoleKeyInfo key) => _inner.HandleKey(key);
    public override bool IsAnimated => _inner.IsAnimated;
}