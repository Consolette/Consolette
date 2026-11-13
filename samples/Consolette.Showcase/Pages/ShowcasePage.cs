using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// One showcase page. Pages render themselves into a ScreenBuffer and may be
/// interactive (full-screen mode) or static (batch mode: --page / --all).
/// </summary>
public abstract class ShowcasePage
{
    /// <summary>Unique identifier used by --page &lt;name&gt;.</summary>
    public abstract string Name { get; }

    /// <summary>Title shown in the menu and on the page.</summary>
    public abstract string Title { get; }

    /// <summary>One-line description shown in the menu.</summary>
    public virtual string Description => string.Empty;

    /// <summary>
    /// Renders the page into <paramref name="buffer"/> (full width x full
    /// height). Static pages ignore <paramref name="input"/>.
    /// </summary>
    public abstract void Render(ScreenBuffer buffer, PageInput input);
}

/// <summary>Keyboard state passed to interactive pages.</summary>
public sealed class PageInput
{
    public ConsoleKeyInfo LastKey { get; set; }
    public int Width { get; set; } = 80;
    public int Height { get; set; } = 24;
}

/// <summary>Registry of all showcase pages.</summary>
public static class Pages
{
    private static readonly List<ShowcasePage> _pages =
    [
        new TextAndLayoutPage(),
        new TablePage(),
        new ChartsPage(),
        new LiveDemoPage(),
        new InputPage(),
        new ProgressPage(),
        new LayoutPage(),
        new TreePage(),
        new ThemePage(),
        new ColorModePage(),
        new DashboardPage(),
        new HowToTablePage(),
        new HowToPromptPage(),
        new HowToProgressPage(),
        new HowToLivePage(),
        new HowToChartPage(),
        new HowToThemePage(),
        new HowToLayoutPage(),
    ];

    public static IReadOnlyList<ShowcasePage> All => _pages;

    public static ShowcasePage? Find(string name) =>
        _pages.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}