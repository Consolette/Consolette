using Consolette.Rendering;
using Consolette.Text;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

public class TableDataTests
{
    private sealed record Server(string Name, double Cpu, bool Online, int Port);

    private sealed record NullRow(string? Name);

    private static readonly List<Server> Servers =
    [
        new("alpha", 12.5, true, 80),
        new("bravo", 91.2, true, 443),
        new("charlie", 4.0, false, 22),
    ];

    private static string RenderTable(Table table, int width = 80, int height = 24)
    {
        var buffer = ScreenBuffer.Create(width, height);
        var theme = UiThemes.Aurora;
        table.Render(buffer, 0, 0, theme);
        var lines = new List<string>();
        for (int row = 0; row < height; row++)
        {
            var line = new System.Text.StringBuilder();
            for (int col = 0; col < width; col++)
            {
                line.Append(buffer.ReadCell(col, row).Rune.ToString());
            }
            lines.Add(line.ToString().TrimEnd());
        }
        return string.Join("\n", lines);
    }

    [Fact]
    public void From_With_Fluent_Columns_Renders_Sorted_Formatted_Table()
    {
        // The exact spec example must compile and render.
        var table = Table.From(Servers)
            .Title("Servers")
            .Style(TableStyles.Rounded)
            .Column("Name", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0"))
            .Column("Status", s => s.Online, c => c.Show(s => s.Online ? "● online" : "○ offline"))
            .SortBy(s => s.Name)
            .Build();

        string output = RenderTable(table);

        Assert.Contains("Servers", output);
        Assert.Contains("alpha", output);
        Assert.Contains("bravo", output);
        Assert.Contains("charlie", output);
        Assert.Contains("12.5", output);   // formatted 0.0
        Assert.Contains("● online", output);
        Assert.Contains("○ offline", output);

        // Sorted by name: alpha row appears before charlie row.
        int alphaIdx = output.IndexOf("alpha", StringComparison.Ordinal);
        int charlieIdx = output.IndexOf("charlie", StringComparison.Ordinal);
        Assert.True(alphaIdx >= 0 && charlieIdx > alphaIdx);
    }

    [Fact]
    public void From_With_MaxRows_Shows_More_Rows_Message()
    {
        var many = Enumerable.Range(1, 20).Select(i => new Server($"srv{i:00}", i * 5, true, 8000 + i)).ToList();
        var table = Table.From(many)
            .Column("Name", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0"))
            .MaxRows(3)
            .Build();

        string output = RenderTable(table);
        Assert.Contains("and 17 more rows", output);
    }

    [Fact]
    public void From_With_Totals_Sums_Numeric_Columns()
    {
        var table = Table.From(Servers)
            .Column("Name", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0"))
            .Totals()
            .Build();

        string output = RenderTable(table);
        // 12.5 + 91.2 + 4.0 = 107.7
        Assert.Contains("107.7", output);
    }

    [Fact]
    public void From_With_GroupBy_Renders_Group_Headers()
    {
        var table = Table.From(Servers)
            .Column("Name", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0"))
            .GroupBy(s => s.Online)
            .Build();

        string output = RenderTable(table);
        Assert.Contains("True", output);
        Assert.Contains("False", output);
    }

    [Fact]
    public void From_With_Null_Value_Shows_Dash()
    {
        var rows = new List<NullRow> { new("alpha"), new(null) };
        var table = Table.From(rows)
            .Column("Name", r => r.Name)
            .Build();
        string output = RenderTable(table);
        Assert.Contains("–", output);
    }

    [Fact]
    public void From_With_ToneWhen_Colors_Matching_Cells()
    {
        var table = Table.From(Servers)
            .Column("Name", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0").ToneWhen(s => s.Cpu > 90, Tone.Error))
            .Build();

        var buffer = ScreenBuffer.Create(80, 24);
        table.Render(buffer, 0, 0, UiThemes.Aurora);

        // Find the row containing "bravo" (CPU 91.2 > 90 → error tone) and one with "alpha" (12.5 → default).
        int bravoRow = -1, alphaRow = -1;
        for (int row = 0; row < 24; row++)
        {
            string text = GetRowText(buffer, row);
            if (text.Contains("bravo")) bravoRow = row;
            if (text.Contains("alpha")) alphaRow = row;
        }
        Assert.True(bravoRow >= 0 && alphaRow >= 0);

        // The CPU cell of bravo should use the error color; alpha's should not.
        var errorStyle = UiThemes.Aurora.ErrorStyle;
        int bravoCpuCol = FindText(buffer, bravoRow, "91.2");
        int alphaCpuCol = FindText(buffer, alphaRow, "12.5");
        Assert.True(bravoCpuCol >= 0 && alphaCpuCol >= 0);
        Assert.Equal(errorStyle, buffer.ReadCell(bravoCpuCol, bravoRow).Style);
        Assert.NotEqual(errorStyle, buffer.ReadCell(alphaCpuCol, alphaRow).Style);
    }

    private static string GetRowText(ScreenBuffer buffer, int row)
    {
        var sb = new System.Text.StringBuilder();
        for (int col = 0; col < buffer.Width; col++) sb.Append(buffer.ReadCell(col, row).Rune.ToString());
        return sb.ToString();
    }

    private static int FindText(ScreenBuffer buffer, int row, string text)
    {
        string line = GetRowText(buffer, row);
        int idx = line.IndexOf(text, StringComparison.Ordinal);
        return idx >= 0 ? idx : -1;
    }

    [Fact]
    public void UI_Table_Reflection_Overload_Does_Not_Throw()
    {
        // UI.Table<T> writes to the console; in tests the console is a no-op. Just ensure no exception.
        int rows = UI.Table(Servers);
        Assert.True(rows > 0);
    }
}