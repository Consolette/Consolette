using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>One recipe. The arrows go to the next one.</summary>
public sealed class RecipePage(string name, int recipe) : ShowcasePage
{
    private static readonly Entry Recipes = Catalog.Catalog.Entries.First(e => e.Name == "Recipes");

    private readonly CatalogPage _inner = new(Recipes, selected: recipe);
    private readonly Example _recipe = Recipes.Examples[recipe];

    public override string Name => name;
    public override string Title => _recipe.Name;
    public override string Description => _recipe.Description;
    public override string Group => "How do I …";
    public override UiComponent Draw(int width, int height) => _inner.Draw(width, height);
    public override UiComponent Preview(int width, int height) => _inner.PreviewOf(_recipe, width, height);
    public override void HandleKey(ConsoleKeyInfo key) => _inner.HandleKey(key);
    public override bool IsAnimated => _inner.IsAnimated;
}
