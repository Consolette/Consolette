using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Page demonstrating Tree control.
/// </summary>
public sealed class TreePage : ShowcasePage
{
    public override string Name => "tree";
    public override string Title => "Tree";
    public override string Description => "Hierarchical data with expand/collapse nodes";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, Title, t.HeadingStyle);
        row++;

        // Basic tree
        if (row + 10 < buffer.Height)
        {
            buffer.WriteText(col, row++, "project structure", t.HeadingStyle);
            row++;

            var tree = new Tree();
            var root = tree.Add("src");
            root.Add("Consolette");
            root.Add("Consolette.Showcase");
            root.Add("Consolette.Tests");
            var lib = root.Add("lib");
            lib.Add("Rendering/");
            lib.Add("Input/");
            lib.Add("Progress/");

            row += tree.Render(buffer, col, row) + 2;
        }

        // Another tree
        if (row + 8 < buffer.Height)
        {
            buffer.WriteText(col, row++, "dependency tree", t.HeadingStyle);
            row++;

            var deps = new Tree();
            var app = deps.Add("my-app");
            var dep1 = app.Add("Consolette 1.0.0");
            dep1.Add("zero dependencies");
            var dep2 = app.Add("Logging 1.4.0");
            dep2.Add("zero dependencies");

            row += deps.Render(buffer, col, row) + 2;
        }

        WriteHints(buffer, "q quit  Esc back");
    }
}
