using Consolette.Rendering;
using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>One recipe: the picture and the code below it. Arrows go to the next recipe.</summary>
public sealed class RecipePage : ShowcasePage
{
    private readonly CatalogPage _inner;
    private readonly string _name;
    private readonly Example _recipe;

    public RecipePage(string name, int recipe)
    {
        _name = name;
        _recipe = RecipeExamples.All[recipe];
        _inner = new CatalogPage("Recipes", recipe);
    }

    public override string Name => _name;
    public override string Title => "How to: " + _recipe.Name;
    public override string Description => _recipe.Description;
    public override void Render(ScreenBuffer buffer, PageInput input) => _inner.Render(buffer, input);
    public override void HandleKey(ConsoleKeyInfo key) => _inner.HandleKey(key);
    public override bool IsAnimated => _inner.IsAnimated;
}
