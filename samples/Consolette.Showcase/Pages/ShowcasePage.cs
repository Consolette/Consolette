using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// One showcase page. Pages render themselves into a ScreenBuffer. In
/// interactive mode (App) a page may also handle keys; in batch mode
/// (--page / --all) pages are rendered once and printed.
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

    /// <summary>
    /// True when the page is interactive: the app keeps it open and routes
    /// keys to <see cref="HandleKey"/> until the user presses Esc.
    /// </summary>
    public virtual bool IsInteractive => true;

    /// <summary>
    /// Handles one key press while the page is open. Pages that do not
    /// override this show their keys as static hints.
    /// </summary>
    public virtual void HandleKey(ConsoleKeyInfo key)
    {
    }

    /// <summary>
    /// True while the page animates on its own (progress bars, spinners, live
    /// data). The app redraws such pages without a key press.
    /// </summary>
    public virtual bool IsAnimated => false;

    /// <summary>
    /// Renders <paramref name="render"/> into a fresh screen-sized buffer and
    /// then blits it into <paramref name="buffer"/> at (0, 0), clipping to
    /// (buffer.Width, buffer.Height - 1). Use this instead of rendering
    /// directly into <paramref name="buffer"/> when the content is taller than
    /// the page can show, so the last row stays free for the hint line.
    /// </summary>
    protected static void RenderClipped(ScreenBuffer buffer, Action<ScreenBuffer> render)
    {
        int width = Math.Max(20, buffer.Width);
        int height = Math.Max(8, buffer.Height);
        var scratch = ScreenBuffer.Create(width, height);
        render(scratch);
        int rows = Math.Min(height - 1, scratch.Height);
        int cols = Math.Min(width, scratch.Width);
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                Cell cell = scratch.ReadCell(c, r);
                if (cell.IsEmpty) continue;
                buffer.WriteCell(c, r, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }
    }

    /// <summary>Key hints for the last line of the page (static pages).</summary>
    protected static void WriteHints(ScreenBuffer buffer, string hints)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        if (hints.Length > width - 2) hints = hints[..(width - 2)];
        buffer.WriteText(1, buffer.Height - 1, hints, t.MutedStyle.WithDim());
    }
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

    /// <summary>
    /// Same pages plus the component catalogs that only the interactive app
    /// can show (the batch printers already cover Text, Tables and Themes).
    /// </summary>
    public static IReadOnlyList<ShowcasePage> ForInteractiveApp()
    {
        var all = new List<ShowcasePage>(_pages);
        foreach (string component in new[] { "Spinner", "Status", "Pane", "TabBar" })
        {
            all.Add(new CatalogPage(component));
        }
        return all;
    }

    public static IReadOnlyList<ShowcasePage> All => _pages;

    public static ShowcasePage? Find(string name) =>
        _pages.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}