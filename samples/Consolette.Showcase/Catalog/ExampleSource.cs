using System.Reflection;
using System.Text;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Extracts the source of each example from the embedded Catalog/*.cs files.
/// Each example is wrapped in a pair of markers:
///   // &lt;example:Name&gt;  ...  // &lt;/example:Name&gt;
/// The code shown on the website is exactly the code that runs.
/// </summary>
public static class ExampleSource
{
    private const string OpenPrefix = "// <example:";
    private const string ClosePrefix = "// </example:";

    /// <summary>Source of one example, or null when the file has no markers for it.</summary>
    public static string? Get(Example example)
    {
        string fileName = SourceFileNameFor(example.Component);
        string? source = ReadResource(fileName);
        if (source is null) return null;

        // Hand-written examples are cut out between markers.
        string? marked = Extract(source, example.Name);
        if (marked is not null) return marked;

        // Generated examples show the method that renders them.
        if (!IsGenerated(example.Component)) return null;
        string marker = example.Component switch
        {
            "Charts" when IsBarPreset(example.Name) => "RenderBarWithStyle",
            "Charts" => "RenderShareOrFrom",
            "Table" => "RenderWithStyle",
            "Progress" => example.Frames is null ? "RenderWithStyle0" : "RenderAnimatedProgress",
            "Spinner" => example.Frames is null ? "RenderWithStyle1" : "RenderAnimatedSpinner",
            "Status" => "RenderWithStyle2",
            "Outline" => "RenderWithStyle",
            "Pane" => example.Name == "Titled pane" ? "RenderTitled" : "RenderPlain",
            "TabBar" => "RenderTabs",
            "Themes" => "RenderDashboard",
            _ => "RenderWithStyle",
        };
        string? method = Extract(source, marker);
        if (method is null) return null;
        return $"// Preset: {example.Name}\n{method}";
    }

    private static string SourceFileNameFor(string component) => component switch
    {
        "Text" => "TextExamples.cs",
        "Table" => "TableExamples.cs",
        "Charts" => "ChartExamples.cs",
        "Progress" => "ProgressExamples.cs",
        "Spinner" => "ProgressExamples.cs",
        "Status" => "ProgressExamples.cs",
        "Outline" => "TreePaneExamples.cs",
        "Pane" => "TreePaneExamples.cs",
        "TabBar" => "TreePaneExamples.cs",
        "Themes" => "ThemeDashboard.cs",
        _ => component + "Examples.cs",
    };

    /// <summary>True when the example is generated (reflection over presets or a fixed list),
    /// so its "source" is the rendering method rather than a marked block.</summary>
    private static bool IsGenerated(string component) =>
        component is not "Text";

    private static bool IsBarPreset(string name) =>
        name is "Default" or "Blocks" or "Heavy" or "Light" or "Medium" or "ByValue" or "Bare" or "Columns" or "Ascii" or "Minimal";

    private static string? ReadResource(string fileName)
    {
        Assembly assembly = typeof(Catalog).Assembly;
        foreach (string name in assembly.GetManifestResourceNames())
        {
            if (name.EndsWith(fileName, StringComparison.Ordinal))
            {
                using Stream stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
        }
        return null;
    }

    private static string? Extract(string source, string exampleName)
    {
        string open = OpenPrefix + exampleName + ">";
        string close = ClosePrefix + exampleName + ">";
        int start = source.IndexOf(open, StringComparison.Ordinal);
        if (start < 0) return null;
        int end = source.IndexOf(close, start, StringComparison.Ordinal);
        if (end < 0) return null;
        int contentStart = source.IndexOf('\n', start);
        if (contentStart < 0) return null;
        contentStart++;
        string code = source[contentStart..end];
        // De-indent by the marker indentation so the shown code is flush-left.
        string[] lines = code.Split('\n');
        int indent = int.MaxValue;
        foreach (string line in lines)
        {
            if (line.Trim().Length == 0) continue;
            int spaces = line.TakeWhile(c => c == ' ').Count();
            if (spaces < indent) indent = spaces;
        }
        if (indent == int.MaxValue || indent == 0) indent = 0;
        var result = new StringBuilder();
        foreach (string line in lines)
        {
            if (line.Length >= indent) result.Append(line.AsSpan(indent));
            else result.Append(line.AsSpan().TrimStart());
            result.Append('\n');
        }
        return result.ToString();
    }
}