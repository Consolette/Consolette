using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;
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
        if (style is { } s) table = table.WithStyle(s);
        table.AddRow("web-01", "42.0", "online");
        table.AddRow("db-01", "91.5", "online");
        table.AddRow("cache-01", "8.2", "offline");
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

    [Fact]
    public void Every_preset_renders_distinctly()
    {
        var rendered = new List<(TableStyle style, string text, List<int[]> styles)>();
        foreach (TableStyle preset in TableStyles.All)
        {
            rendered.Add((preset, Render(preset).text, Render(preset).styles));
        }

        for (int i = 0; i < rendered.Count; i++)
        {
            for (int j = i + 1; j < rendered.Count; j++)
            {
                bool sameText = rendered[i].text == rendered[j].text;
                bool sameStyles = rendered[i].styles.SequenceEqual(rendered[j].styles);
                if (sameText && sameStyles)
                {
                    Assert.Fail($"Presets {rendered[i].style.GetType()}[{i}] and [{j}] render identically (text AND styles match).");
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
    public void Ascii_preset_uses_ascii_glyphs()
    {
        var buffer = ScreenBuffer.Create(80, 24);
        BuildTable(TableStyles.AsciiBox).Render(buffer, 0, 0, UiThemes.Aurora);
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
}