using Consolette.Rendering;
using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>One page of the showcase: it draws itself as a component and gets the keys while it is open.</summary>
public abstract class ShowcasePage
{
    /// <summary>The word for <c>--page</c>, also found by the search of the menu.</summary>
    public abstract string Name { get; }

    /// <summary>The title in the menu.</summary>
    public abstract string Title { get; }

    /// <summary>One sentence for the menu.</summary>
    public abstract string Description { get; }

    /// <summary>The heading above this page in the menu.</summary>
    public virtual string Group => "Screens";

    /// <summary>The page in a window of this size.</summary>
    public abstract UiComponent Draw(int width, int height);

    /// <summary>What the menu shows beside the list: normally the page itself, only smaller.</summary>
    public virtual UiComponent Preview(int width, int height) => Draw(width, height);

    /// <summary>The user opens the page.</summary>
    public virtual void Open()
    {
    }

    /// <summary>Handles a key. The app itself knows Esc, q and t.</summary>
    public virtual void HandleKey(ConsoleKeyInfo key)
    {
    }

    /// <summary>True while the page moves, so it is drawn again without a key.</summary>
    public virtual bool IsAnimated => false;

    /// <summary>True while letters are text, so q does not quit.</summary>
    public virtual bool IsTyping => false;

    /// <summary>True while a text is marked that the page copies with Ctrl+C. Then this key does not end the program.</summary>
    public virtual bool HasMark => false;

    /// <summary>True when Esc first closes something in the page. The page says with <see cref="TakeClosed"/> when it is done.</summary>
    public virtual bool HandlesEscape => false;

    /// <summary>True once after the user has closed the page with a key of the page itself.</summary>
    public virtual bool TakeClosed() => false;

    /// <summary>The whole window: the page on the background of the theme.</summary>
    public UiComponent View(int width, int height) =>
        new Place(Draw(width, height)).Height(height).Fill(UI.Theme.Background);

    /// <summary>Draws the page into a buffer, for <c>--page</c> and the tests.</summary>
    public void Render(ScreenBuffer buffer, PageInput input) =>
        View(buffer.Width, buffer.Height).RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);

    /// <summary>The last line: as many keys as fit.</summary>
    protected static UiComponent Keys(int width, params (string Key, string Text)[] keys)
    {
        var line = new KeyHelp();
        int used = 1;
        foreach ((string key, string text) in keys)
        {
            used += key.Length + 1 + text.Length;
            if (used > width) break;
            line.Add(key, text);
            used += 3;
        }

        return line.Pad(1);
    }
}

/// <summary>The size for <see cref="ShowcasePage.Render"/>.</summary>
public sealed class PageInput
{
    public int Width { get; set; } = 80;
    public int Height { get; set; } = 24;
}

/// <summary>All pages.</summary>
public static class Pages
{
    /// <summary>The components that have another page name here.</summary>
    private static readonly Dictionary<string, string> Names = new() { ["Themes"] = "theme" };

    private static readonly ShowcasePage[] Shared = New();
    private static readonly AsyncLocal<ShowcasePage[]?> Own = new();

    /// <summary>Every page in the order of the menu.</summary>
    public static IReadOnlyList<ShowcasePage> All => Own.Value ?? Shared;

    /// <summary>From now on this run of the program has pages of its own. In a browser several people use it at the same time.</summary>
    public static void Renew() => Own.Value = New();

    /// <summary>Dashboards, other whole screens, one page per component, the recipes.</summary>
    private static ShowcasePage[] New() =>
    [
        .. DashboardPage.All,
        new ReportPage(),
        new DeployPage(),
        new InputPage(),
        new GridPage(),
        new ColorModePage(),
        .. Catalog.Catalog.Entries
            .Where(entry => entry.Name != "Recipes")
            .Select(entry => new CatalogPage(entry, Names.GetValueOrDefault(entry.Name))),
        new RecipePage("howto-table", 0),
        new RecipePage("howto-prompt", 1),
        new RecipePage("howto-progress", 2),
        new RecipePage("howto-live", 3),
        new RecipePage("howto-chart", 4),
        new RecipePage("howto-theme", 5),
        new RecipePage("howto-layout", 6),
    ];

    public static ShowcasePage? Find(string name) =>
        All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}
