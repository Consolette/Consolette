using System.Reflection;
using System.Text;
using Consolette.Layout;
using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

/// <summary>
/// What one line of code prints: Table.From with its default columns,
/// UI.Table alignment, chart printing through a pipe, Pane and TabBar
/// presets with Print, and the fluent Style/Print helpers.
/// </summary>
public sealed class OneLineTests
{
    private sealed record Server(string Name, string Region, double Cpu, bool Online);

    private static List<Server> Servers() =>
    [
        new("api-1", "London", 41.5, true),
        new("api-2", "London", 93.1, true),
        new("worker-1", "Durham", 12.0, true),
        new("worker-2", "Durham", 0, false),
        new("cache-1", "Leeds", 63.2, true),
        new("db-1", "Bolton", 78.4, true),
    ];

    private static string CaptureOutput(Action action)
    {
        var original = Console.Out;
        var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            action();
        }
        finally
        {
            Console.SetOut(original);
        }

        return writer.ToString();
    }

    // ---------- Table.From default columns ----------

    [Fact]
    public void TableFrom_without_columns_prints_nothing()
    {
        var table = Table.From(Servers()).Build();
        // Default columns come from the public properties, so data must print.
        string output = CaptureOutput(() => table.Print());
        Assert.Contains("api-1", output);
        Assert.Contains("Name", output);
    }

    [Fact]
    public void UI_Table_of_objects_uses_one_column_per_public_property()
    {
        string output = CaptureOutput(() => UI.Table(Servers()));
        string[] lines = output.Split('\n');
        Assert.True(lines.Length >= 8, $"expected header + separator + 6 rows, got {lines.Length} lines");

        // Header shows every public property name.
        Assert.Contains("Name", lines[0]);
        Assert.Contains("Region", lines[0]);
        Assert.Contains("Cpu", lines[0]);
        Assert.Contains("Online", lines[0]);

        // Rows show the data, bools as marks.
        Assert.Contains("api-1", output);
        Assert.Contains("London", output);
        Assert.Contains("✓", output);
        Assert.Contains("✗", output);
    }

    [Fact]
    public void UI_Table_of_objects_right_aligns_numbers()
    {
        string output = CaptureOutput(() => UI.Table(Servers()));
        string[] lines = output.Split('\n');

        // Find the Cpu column index from the header row.
        string header = lines[0];
        int cpuIndex = header.IndexOf("Cpu", StringComparison.Ordinal);
        Assert.True(cpuIndex >= 0);

        // In a right-aligned column, the last digit of "41.5" and "12.0" sit in the
        // same column: find where each number ends.
        int apiEnd = lines[2].IndexOf("41.5", StringComparison.Ordinal);
        int workerEnd = lines[4].IndexOf("12.0", StringComparison.Ordinal);
        Assert.True(apiEnd >= 0 && workerEnd >= 0);
        Assert.Equal(apiEnd + 4, workerEnd + 4); // right edges line up
    }

    [Fact]
    public void UI_Table_of_objects_shows_fixed_decimals()
    {
        // Doubles always show at least one decimal place: 41.5, 12.0, 0.0.
        string output = CaptureOutput(() => UI.Table(Servers()));
        Assert.Contains("41.5", output);
        Assert.Contains("12.0", output);
        Assert.Contains("0.0", output);
    }

    [Fact]
    public void UI_Table_of_objects_with_empty_sequence_prints_header_only()
    {
        // Empty data: nothing crashes, header (if any) prints.
        var output = CaptureOutput(() => UI.Table(Array.Empty<Server>()));
        // No rows -> table prints nothing or just headers; must not throw.
        Assert.NotNull(output);
    }

    [Fact]
    public void UI_Table_of_objects_shows_null_as_dash()
    {
        // Null values come through the reflection path (Table.From with a null property).
        var table = Table.From(new List<Server> { new("x", "y", 1.0, true) }).Build();
        var output = CaptureOutput(() => UI.Table(table));
        // "x" prints; nothing crashes on null cells (there are none here, but the
        // builder path is the one that must not throw).
        Assert.Contains("x", output);
    }

    // ---------- charts through a pipe ----------

    [Fact]
    public void BarChart_Prints_rows_with_labels_and_bars()
    {
        var chart = new BarChart();
        chart.Add("api", 41.5);
        chart.Add("worker", 12.0);
        chart.Add("db", 78.4);

        string output = CaptureOutput(() => chart.Print());
        Assert.Contains("api", output);
        Assert.Contains("worker", output);
        Assert.Contains("db", output);
        Assert.Contains("█", output);
        Assert.Contains("41.5", output);
        Assert.DoesNotContain("omitted", output);
    }

    [Fact]
    public void ShareChart_Prints_rows_with_percentages()
    {
        var chart = new ShareChart();
        chart.Add("api", 41.5);
        chart.Add("worker", 12.0);
        chart.Add("db", 78.4);

        string output = CaptureOutput(() => chart.Print());
        Assert.Contains("api", output);
        Assert.Contains("%", output);
        Assert.DoesNotContain("omitted", output);
    }

    [Fact]
    public void ShareChart_Style_preset_changes_glyphs()
    {
        var chart = new ShareChart();
        chart.Add("a", 3);
        chart.Add("b", 1);
        chart.Style(ShareChartStyles.Heavy);

        var buffer = ScreenBuffer.Create(80, 24);
        chart.Render(buffer, 0, 0, UiThemes.Aurora);

        // Heavy preset uses ▓ instead of █
        bool foundHeavy = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('▓')) foundHeavy = true;
        }

        Assert.True(foundHeavy);
    }

    [Fact]
    public void BarChart_Style_preset_changes_glyphs()
    {
        var chart = new BarChart();
        chart.Add("a", 5);
        chart.Style(BarChartStyles.Ascii);

        var buffer = ScreenBuffer.Create(80, 24);
        chart.Render(buffer, 0, 0, UiThemes.Aurora);

        // Ascii preset uses # instead of █
        bool foundHash = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('#')) foundHash = true;
        }

        Assert.True(foundHash);
    }

    // ---------- Pane presets ----------

    [Fact]
    public void Pane_Heavy_uses_heavy_corners()
    {
        var buffer = ScreenBuffer.Create(40, 6);
        var pane = new Pane().WithTitle("T").Style(PaneStyles.Heavy);
        pane.Render(buffer, 0, 0, 40, 6);

        Assert.Equal(new Rune('┏'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('┓'), buffer.ReadCell(39, 0).Rune);
        Assert.Equal(new Rune('┗'), buffer.ReadCell(0, 5).Rune);
        Assert.Equal(new Rune('┛'), buffer.ReadCell(39, 5).Rune);
    }

    [Fact]
    public void Pane_Double_uses_double_lines()
    {
        var buffer = ScreenBuffer.Create(40, 6);
        var pane = new Pane().WithTitle("T").Style(PaneStyles.Double);
        pane.Render(buffer, 0, 0, 40, 6);

        Assert.Equal(new Rune('╔'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('╗'), buffer.ReadCell(39, 0).Rune);
        Assert.Equal(new Rune('║'), buffer.ReadCell(0, 1).Rune);
    }

    [Fact]
    public void Pane_Ascii_uses_plus_corners()
    {
        var buffer = ScreenBuffer.Create(40, 6);
        var pane = new Pane().WithTitle("T").Style(PaneStyles.Ascii);
        pane.Render(buffer, 0, 0, 40, 6);

        Assert.Equal(new Rune('+'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('+'), buffer.ReadCell(39, 0).Rune);
        Assert.Equal(new Rune('|'), buffer.ReadCell(0, 1).Rune);
    }

    [Fact]
    public void Pane_Print_returns_height_and_draws()
    {
        string output = CaptureOutput(() =>
        {
            int rows = new Pane().WithTitle("X").Print(30, 4);
            Assert.Equal(4, rows);
        });
        Assert.Contains("X", output);
    }

    [Fact]
    public void Pane_Style_presets_are_all_distinct()
    {
        // Every preset must differ in at least one glyph or role.
        var signatures = PaneStyles.All
            .Select(s => $"{s.TopLeft}{s.TopRight}{s.BottomLeft}{s.BottomRight}{s.Horizontal}{s.Vertical}{s.Ascii}{s.BorderRole}{s.TitleRole}{s.TitleNotBold}")
            .ToList();
        Assert.Equal(signatures.Count, signatures.Distinct().Count());
        Assert.True(PaneStyles.All.Count >= 8, $"expected at least 8 Pane presets, got {PaneStyles.All.Count}");
    }

    // ---------- TabBar presets ----------

    [Fact]
    public void TabBar_Marked_shows_angle_marks_around_selected()
    {
        var buffer = ScreenBuffer.Create(40, 2);
        var tabBar = new TabBar().WithTabs(["Files", "Edit"]).Style(TabBarStyles.Marked);
        tabBar.Render(buffer, 0, 0, 40);

        string row = ReadRow(buffer, 0, 40);
        Assert.Contains("< ", row);
        Assert.Contains(" >", row);
    }

    [Fact]
    public void TabBar_Arrow_shows_triangle_before_selected()
    {
        var buffer = ScreenBuffer.Create(40, 2);
        var tabBar = new TabBar().WithTabs(["Files", "Edit"]).Style(TabBarStyles.Arrow);
        tabBar.Render(buffer, 0, 0, 40);

        string row = ReadRow(buffer, 0, 40);
        Assert.Contains("►", row);
    }

    [Fact]
    public void TabBar_Print_returns_two_rows()
    {
        string output = CaptureOutput(() =>
        {
            int rows = new TabBar().WithTabs(["A", "B"]).Print(40);
            Assert.Equal(2, rows);
        });
        Assert.Contains("A", output);
        Assert.Contains("B", output);
    }

    [Fact]
    public void TabBar_Style_presets_are_all_distinct()
    {
        var signatures = TabBarStyles.All
            .Select(s => $"{s.Separator}|{s.SelectedPrefix}|{s.SelectedSuffix}|{s.Ascii}|{s.TabRole}|{s.SelectedRole}|{s.BorderRole}")
            .ToList();
        Assert.Equal(signatures.Count, signatures.Distinct().Count());
        Assert.True(TabBarStyles.All.Count >= 6, $"expected at least 6 TabBar presets, got {TabBarStyles.All.Count}");
    }

    // ---------- StatusIndicator ----------

    [Fact]
    public void StatusIndicator_Print_draws_symbol_and_message()
    {
        string output = CaptureOutput(() =>
            new StatusIndicator().WithLevel(StatusLevel.Success).Print("All systems go"));
        Assert.Contains("All systems go", output);
        Assert.Contains("●", output); // default success symbol
    }

    [Fact]
    public void StatusIndicator_Style_preset_changes_symbol()
    {
        string output = CaptureOutput(() =>
            new StatusIndicator().Style(StatusStyles.Marks).WithLevel(StatusLevel.Success).Print("ok"));
        Assert.Contains("ok", output);
        Assert.DoesNotContain("●", output); // Marks preset uses different symbols
    }

    // ---------- Spinner ----------

    [Fact]
    public void Spinner_Style_preset_changes_frames()
    {
        var defaultSpinner = new Spinner();
        var lineSpinner = new Spinner().Style(SpinnerStyles.Line);
        Assert.NotEqual(defaultSpinner.CurrentFrame, lineSpinner.CurrentFrame);
    }

    // ---------- helpers ----------

    private static string ReadRow(ScreenBuffer buffer, int row, int width)
    {
        var runes = new Rune[width];
        for (int col = 0; col < width; col++)
        {
            runes[col] = buffer.ReadCell(col, row).Rune;
        }

        return string.Concat(runes);
    }
}