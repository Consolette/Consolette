using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>
/// Renders the same example table in every <see cref="TableStyles"/> preset and
/// fails when two presets produce the same screen (text plus per-cell colors).
/// </summary>
public sealed class TableStyleTests
{
    private static Table BuildTable(TableStyle? style = null)
    {
        var table = new Table("Name", "CPU", "Status");
        if (style is { } s) table = table.Style(s);
        table.Row("web-01", "42.0", "online");
        table.Row("db-01", "91.5", "online");
        table.Row("cache-01", "8.2", "offline");
        return table;
    }

    private static (string text, List<int[]> styles) Render(TableStyle style)
    {
        var buffer = ScreenBuffer.Create(80, 24);
        BuildTable(style).Render(buffer, 0, 0, UiThemes.Aurora);
        var rows = new List<string>();
        var styles = new List<int[]>();
        for (int r = 0; r < 24; r++)
        {
            var line = new char[80];
            var lineStyles = new int[80];
            for (int c = 0; c < 80; c++)
            {
                var cell = buffer.ReadCell(c, r);
                line[c] = cell.Rune.Value == 0 ? ' ' : (char)cell.Rune.Value;
                UiStyle st = cell.Style;
                // Fold style into a comparable key: fg + bg + bold.
                lineStyles[c] = st.GetHashCode();
            }
            rows.Add(new string(line).TrimEnd());
            styles.Add(lineStyles);
        }
        return (string.Join('\n', rows), styles);
    }

    // A full dump including style hashes — SequenceEqual on
    // List<int[]> compares int[] by REFERENCE, so the old distinctness test
    // could never fail. This compares by VALUE.
    private static string RenderDump(TableStyle style)
    {
        var buffer = ScreenBuffer.Create(80, 24);
        BuildTable(style).Render(buffer, 0, 0, UiThemes.Aurora);
        var sb = new System.Text.StringBuilder();
        for (int r = 0; r < 24; r++)
        {
            for (int c = 0; c < 80; c++)
            {
                var cell = buffer.ReadCell(c, r);
                sb.Append(cell.Rune.Value);
                sb.Append('|');
                sb.Append(cell.Style.GetHashCode().ToString("x8"));
                sb.Append(';');
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    [Fact]
    public void Every_preset_renders_distinctly()
    {
        // Compares dumps BY VALUE (rune + style hash), not by array reference.
        // Use reflection to get preset names from TableStyles
        var allProps = typeof(TableStyles).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        var namedPresets = new List<(string name, TableStyle style)>();
        foreach (var prop in allProps)
        {
            if (prop.PropertyType == typeof(TableStyle) && prop.GetValue(null) is TableStyle ts)
            {
                namedPresets.Add((prop.Name, ts));
            }
        }

        var dumps = new List<(string name, TableStyle style, string dump)>();
        foreach (var (name, preset) in namedPresets)
        {
            dumps.Add((name, preset, RenderDump(preset)));
        }

        for (int i = 0; i < dumps.Count; i++)
        {
            for (int j = i + 1; j < dumps.Count; j++)
            {
                if (dumps[i].dump == dumps[j].dump)
                {
                    Console.Error.WriteLine($"DUP: [{i}]={dumps[i].name} == [{j}]={dumps[j].name}");
                    Assert.Fail($"Presets [{i}]=TableStyle and [{j}]=TableStyle render identically (text AND styles match).");
                }
            }
        }
    }

    [Fact]
    public void At_least_twenty_presets_exist()
    {
        Assert.True(TableStyles.All.Count >= 20, $"Expected >= 20 Table presets, found {TableStyles.All.Count}");
    }

    [Fact]
    public void With_expression_creates_custom_variant()
    {
        TableStyle custom = TableStyles.Rounded with { RowLines = true, Zebra = true };
        var buffer = ScreenBuffer.Create(80, 24);
        BuildTable(custom).Render(buffer, 0, 0, UiThemes.Aurora);
        string text = string.Join('\n', Enumerable.Range(0, 24).Select(r =>
        {
            var line = new char[80];
            for (int c = 0; c < 80; c++)
            {
                var cell = buffer.ReadCell(c, r);
                line[c] = cell.Rune.Value == 0 ? ' ' : (char)cell.Rune.Value;
            }
            return new string(line).TrimEnd();
        }));
        Assert.Contains('╭', text); // rounded frame still there
        Assert.Contains("─", text); // row lines / rules drawn
    }

    [Fact]
    public void TreeStyles_All_Presets_Render_Distinctly()
    {
        var results = new Dictionary<string, string>();
        foreach (TreeStyle style in TreeStyles.All)
        {
            var tree = new Tree().Style(style);
            tree.Add("root").Add("child1").Add("child2").Add("grandchild");
            tree.Add("root2").Add("leaf");
            var buffer = ScreenBuffer.Create(80, 24);
            tree.Render(buffer, 0, 0, UiThemes.Aurora);
            string text = RenderTreeText(buffer);
            Assert.False(string.IsNullOrWhiteSpace(text), $"{StyleName(style)} rendered empty");
            Assert.True(results.All(kv => kv.Value != text), $"{StyleName(style)} renders identically to another preset");
            results[StyleName(style)] = text;
        }
    }

    private static string StyleName(TreeStyle style) => style switch
    {
        _ when ReferenceEquals(style, TreeStyles.Rounded) => "Rounded",
        _ when ReferenceEquals(style, TreeStyles.Rainbow) => "Rainbow",
        _ when ReferenceEquals(style, TreeStyles.Folders) => "Folders",
        _ when ReferenceEquals(style, TreeStyles.Stations) => "Stations",
        _ when ReferenceEquals(style, TreeStyles.Numbered) => "Numbered",
        _ when ReferenceEquals(style, TreeStyles.Heavy) => "Heavy",
        _ when ReferenceEquals(style, TreeStyles.Double) => "Double",
        _ when ReferenceEquals(style, TreeStyles.Dotted) => "Dotted",
        _ when ReferenceEquals(style, TreeStyles.Guides) => "Guides",
        _ when ReferenceEquals(style, TreeStyles.Arrows) => "Arrows",
        _ when ReferenceEquals(style, TreeStyles.Flat) => "Flat",
        _ when ReferenceEquals(style, TreeStyles.Ascii) => "Ascii",
        _ => "Unknown",
    };

    private static string RenderTreeText(ScreenBuffer buffer)
    {
        var sb = new System.Text.StringBuilder();
        for (int row = 0; row < buffer.Height; row++)
        {
            string line = "";
            for (int col = 0; col < buffer.Width; col++)
            {
                var cell = buffer.ReadCell(col, row);
                line += cell.Rune.ToString();

                // Include style identity so preset-only differences (bold/accent/muted) count.
                line += cell.Style.GetHashCode().ToString("x8");
            }
            sb.AppendLine(line.TrimEnd());
        }
        return sb.ToString();
    }

    private static string RenderTreePlain(ScreenBuffer buffer)
    {
        var sb = new System.Text.StringBuilder();
        for (int row = 0; row < buffer.Height; row++)
        {
            string line = "";
            for (int col = 0; col < buffer.Width; col++)
            {
                line += buffer.ReadCell(col, row).Rune.ToString();
            }
            sb.AppendLine(line.TrimEnd());
        }
        return sb.ToString();
    }

    [Fact]
    public void Tree_From_Binds_Hierarchical_Data()
    {
        var root = new Folder { Name = "root", Children = [new Folder { Name = "sub", Children = [] }] };
        Tree tree = Tree.From(root, f => f.Name, f => f.Children);
        var buffer = ScreenBuffer.Create(80, 24);
        tree.Render(buffer, 0, 0, UiThemes.Aurora);
        string text = RenderTreePlain(buffer);
        Assert.Contains("root", text);
        Assert.Contains("sub", text);
    }

    private sealed class Folder
    {
        public required string Name { get; init; }
        public required IReadOnlyList<Folder> Children { get; init; }
    }

    [Fact]
    public void Ascii_preset_uses_ascii_glyphs()
    {
        var buffer = ScreenBuffer.Create(80, 24);
        BuildTable(TableStyles.Ascii).Render(buffer, 0, 0, UiThemes.Aurora);
        string text = string.Join('\n', Enumerable.Range(0, 24).Select(r =>
        {
            var line = new char[80];
            for (int c = 0; c < 80; c++)
            {
                var cell = buffer.ReadCell(c, r);
                line[c] = cell.Rune.Value == 0 ? ' ' : (char)cell.Rune.Value;
            }
            return new string(line);
        }));
        Assert.DoesNotContain('╭', text);
        Assert.DoesNotContain('│', text);
        Assert.Contains("+--", text);
    }

    [Fact]
    public void Rounded_frame_is_exact()
    {
        var table = new Table("Service", "CPU").Style(TableStyles.Rounded);
        table.Row("api-1", "41.5");
        table.Row("worker-1", "12.0");
        var buffer = ScreenBuffer.Create(40, 8);
        Assert.Equal(6, table.Render(buffer));
        string[] expected =
        [
            "╭──────────┬──────╮",
            "│ Service  │ CPU  │",
            "├──────────┼──────┤",
            "│ api-1    │ 41.5 │",
            "│ worker-1 │ 12.0 │",
            "╰──────────┴──────╯",
        ];
        for (int y = 0; y < expected.Length; y++)
        {
            var line = new System.Text.StringBuilder();
            for (int x = 0; x < 40; x++) { var r = buffer.ReadCell(x, y).Rune; line.Append(r.Value == 0 ? " " : r.ToString()); }
            Assert.Equal(expected[y], line.ToString().TrimEnd());
        }
    }
}
