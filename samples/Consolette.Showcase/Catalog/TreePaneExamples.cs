using System.Reflection;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Outlines: one example per preset.</summary>
public static class TreeExamples
{
    public static IReadOnlyList<Example> All { get; } = BuildStyleExamples();

    private static List<Example> BuildStyleExamples()
    {
        var examples = new List<Example>();
        foreach (PropertyInfo property in typeof(TreeStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(TreeStyle) || property.Name == "All") continue;
            TreeStyle style = (TreeStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Outline",
                Name = name,
                NameMarker = "RenderWithStyle",
                Description = $"TreeStyles.{name}",
                Build = _ => Sample().Style(style),
                Code = $$"""
                    var tree = new Tree();
                    tree.Add("src").Add("Button.cs");
                    tree.Add("docs").Add("README.md");

                    UI.Print(tree.Style(TreeStyles.{{name}}));
                    """,
            });
        }
        return examples;
    }

    private static Tree Sample()
    {
        var tree = new Tree();
        tree.Add("src").Add("Button.cs");
        tree.Add("docs").Add("README.md");
        return tree;
    }

    // <example:RenderWithStyle>
    private static ScreenBuffer RenderWithStyle(TreeStyle style, UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(40, 8);
        var tree = new Tree();
        TreeNode src = tree.Add("src");
        TreeNode controls = src.Add("Controls");
        controls.Add("Button.cs");
        controls.Add("Table.cs");
        src.Add("Program.cs");
        tree.Add("docs").Add("README.md");
        tree.Style(style);
        tree.Render(buffer, 0, 0, theme);
        return buffer;
    }

    // </example:RenderWithStyle>
}

/// <summary>Panes: bordered regions with a title.</summary>
public static class PaneExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Pane",
            Name = "Titled pane",
            Description = "A title in the border and two lines of text.",
            Build = _ => new Pane { Title = "Logs" }
                .WithContent("request completed\n200 GET /health"),
            Code = """
                UI.Print(new Pane { Title = "Logs" }
                    .WithContent("request completed\n200 GET /health"));
                """,
        },
        new() { Component = "Pane", Name = "Plain border", Description = "A pane without a title.", Render = RenderPlain },
        new() { Component = "Pane", Name = "Styled title", Description = "Pane.WithTitleStyle colors the title (error tone here).", Render = RenderStyledTitle },
        new() { Component = "Pane", Name = "No border", Description = "Pane.WithBorder(false) keeps the layout without drawing lines.", Render = RenderNoBorder },
        new() { Component = "Pane", Name = "Nested panes", Description = "Panes inside a pane's content area.", Render = RenderNested },
    ];

    // <example:RenderTitled>
    // <example:Titled>
    private static ScreenBuffer RenderTitled(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(44, 6);
        var pane = new Pane().WithTitle("Logs");
        var (cx, cy, cw, ch) = pane.GetContentArea(0, 0, 44, 6);
        buffer.WriteText(cx, cy, "request completed", theme.TextStyle);
        buffer.WriteText(cx, cy + 1, "200 GET /health", theme.MutedStyle);
        pane.Render(buffer, 0, 0, 44, 6);
        return buffer;
    }
    // </example:Titled>
    // </example:RenderTitled>

    // <example:RenderPlain>
    // <example:Plain>
    private static ScreenBuffer RenderPlain(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(44, 5);
        var pane = new Pane();
        var (cx, cy, _, _) = pane.GetContentArea(0, 0, 44, 5);
        buffer.WriteText(cx, cy, "content area", theme.TextStyle);
        pane.Render(buffer, 0, 0, 44, 5);
        return buffer;
    }
    // </example:Plain>
    // </example:RenderPlain>

    // <example:Styled title>
    private static ScreenBuffer RenderStyledTitle(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(44, 5);
        var pane = new Pane()
            .WithTitle("Errors")
            .WithTitleStyle(UiStyle.Plain.WithForeground(theme.Error).WithBold());
        var (cx, cy, _, _) = pane.GetContentArea(0, 0, 44, 5);
        buffer.WriteText(cx, cy, "db-02 unreachable", theme.TextStyle);
        pane.Render(buffer, 0, 0, 44, 5);
        return buffer;
    }
    // </example:Styled title>

    // <example:No border>
    private static ScreenBuffer RenderNoBorder(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(40, 4);
        var pane = new Pane().WithTitle("Section").WithBorder(false);
        var (cx, cy, _, _) = pane.GetContentArea(0, 0, 40, 4);
        buffer.WriteText(cx, cy, "title only, no frame", theme.TextStyle);
        buffer.WriteText(cx, cy + 1, "muted second line", theme.MutedStyle);
        pane.Render(buffer, 0, 0, 40, 4);
        return buffer;
    }
    // </example:No border>

    // <example:Nested panes>
    private static ScreenBuffer RenderNested(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 9);
        var outer = new Pane().WithTitle("Dashboard");
        var (cx, cy, cw, ch) = outer.GetContentArea(0, 0, 48, 9);
        var inner = new Pane().WithTitle("CPU");
        inner.Render(buffer, cx, cy, cw, 4);
        var inner2 = new Pane().WithTitle("Memory");
        inner2.Render(buffer, cx, cy + 4, cw, Math.Max(1, ch - 4));
        outer.Render(buffer, 0, 0, 48, 9);
        return buffer;
    }
    // </example:Nested panes>
}

/// <summary>Tab bars.</summary>
public static class TabBarExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "TabBar",
            Name = "Tabs",
            Description = "TabBar shows selectable tabs; arrows move the selection.",
            Build = _ => new TabBar().WithTabs(["Overview", "Logs", "Settings"]),
            Code = """
                UI.Print(new TabBar().WithTabs(["Overview", "Logs", "Settings"]));
                """,
        },
        new()
        {
            Component = "TabBar",
            Name = "Selected tab",
            Description = "A selected tab rendered with the selected style.",
            Build = _ => new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Select(1),
            Code = """
                UI.Print(new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Select(1));
                """,
        },
        new()
        {
            Component = "TabBar",
            Name = "Borderless tabs",
            Description = "Many tabs in a compact strip without a border.",
            Build = _ => new TabBar().WithTabs(["File", "Edit", "View", "Run", "Terminal", "Help"]),
            Code = """
                UI.Print(new TabBar().WithTabs(["File", "Edit", "View", "Run", "Terminal", "Help"]));
                """,
        },
        new()
        {
            Component = "TabBar",
            Name = "Styled selection",
            Description = "Custom selected style (accent background).",
            Build = theme => new TabBar()
                .WithTabs(["Dev", "Staging", "Prod"])
                .WithSelectedStyle(UiStyle.Plain.WithForeground(UiColor.Ansi16(15)).WithBackground(theme.Accent).WithBold())
                .Select(2),
            Code = """
                UI.Print(new TabBar()
                    .WithTabs(["Dev", "Staging", "Prod"])
                    .WithSelectedStyle(UiStyle.Plain.WithForeground(UiColor.BrightWhite).WithBackground(UiColor.Blue).WithBold())
                    .Select(2));
                """,
        },
        new()
        {
            Component = "TabBar",
            Name = "Muted border",
            Description = "TabBar.WithBorderStyle tones the strip border down.",
            Build = theme => new TabBar()
                .WithTabs(["Info", "Warn"])
                .WithBorderStyle(UiStyle.Plain.WithForeground(theme.Muted).WithDim())
                .Select(0),
            Code = """
                UI.Print(new TabBar()
                    .WithTabs(["Info", "Warn"])
                    .WithBorderStyle(UiStyle.Plain.WithForeground(UiColor.Gray).WithDim())
                    .Select(0));
                """,
        },
    ];

    // <example:RenderTabs>
    // <example:Tabs>
    private static ScreenBuffer RenderTabs(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 2);
        var tabs = new TabBar()
            .WithTabs(["Overview", "Logs", "Settings"]);
        tabs.Render(buffer, 0, 0, 48);
        return buffer;
    }
    // </example:Tabs>
    // </example:RenderTabs>

    // <example:Selected tab>
    private static ScreenBuffer RenderSelected(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 2);
        var tabs = new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Select(1);
        tabs.Render(buffer, 0, 0, 48);
        return buffer;
    }
    // </example:Selected tab>

    // <example:Borderless tabs>
    private static ScreenBuffer RenderMany(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 2);
        var tabs = new TabBar().WithTabs(["File", "Edit", "View", "Run", "Terminal", "Help"]);
        tabs.Render(buffer, 0, 0, 60);
        return buffer;
    }
    // </example:Borderless tabs>

    // <example:Styled selection>
    private static ScreenBuffer RenderStyledSelection(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 2);
        var tabs = new TabBar()
            .WithTabs(["Dev", "Staging", "Prod"])
            .WithSelectedStyle(UiStyle.Plain.WithForeground(UiColor.Ansi16(15)).WithBackground(theme.Accent).WithBold());
        tabs.Select(2);
        tabs.Render(buffer, 0, 0, 48);
        return buffer;
    }
    // </example:Styled selection>

    // <example:Muted border>
    private static ScreenBuffer RenderMutedBorder(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 3);
        var tabs = new TabBar()
            .WithTabs(["Info", "Warn"])
            .WithBorderStyle(UiStyle.Plain.WithForeground(theme.Muted).WithDim());
        tabs.Select(0);
        tabs.Render(buffer, 0, 0, 48);
        return buffer;
    }
    // </example:Muted border>
}

/// <summary>Built-in themes.</summary>
public static class ThemeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        .. ThemeNames.All.Select(t => new Example
        {
            Component = "Themes",
            Name = t.Name,
            Description = $"The {t.Name} theme.",
            Render = theme => RenderSwatch(t.Theme),
            Code = $$"""
                ThemeManager.Use(ThemeNames.{{t.Name}});
                UI.Print(new Pane { Title = "{{t.Name}} theme" }
                    .WithContent("This is how the {{t.Name}} theme looks."));
                """,
        }),
    ];

    private static ScreenBuffer RenderSwatch(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 5);
        buffer.WriteText(0, 0, "Accent", UiStyle.Plain.WithForeground(theme.Accent).WithBold());
        buffer.WriteText(0, 1, "Success", UiStyle.Plain.WithForeground(theme.Success));
        buffer.WriteText(0, 2, "Warning", UiStyle.Plain.WithForeground(theme.Warning));
        buffer.WriteText(0, 3, "Error", UiStyle.Plain.WithForeground(theme.Error));
        buffer.WriteText(0, 4, "Text", UiStyle.Plain.WithForeground(theme.Text));
        return buffer;
    }
}