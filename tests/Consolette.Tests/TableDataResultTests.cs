using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>What the data API must print. Compares the visible result, not the internals.</summary>
public class TableDataResultTests
{
    private sealed record Server(string Name, string Region, double Cpu, decimal Cost, long Requests);

    private static readonly Server[] Servers =
    [
        new("api-1", "London", 41.5, 10.25m, 1200),
        new("api-2", "London", 93.2, 20.50m, 3400),
        new("worker-1", "Leeds", 78.4, 5.00m, 90),
        new("cache-1", "Durham", 12.0, 7.25m, 15000),
    ];

    private static readonly UiTheme Theme = UiThemes.Aurora;

    private static (ScreenBuffer Buffer, string[] Lines) Render(DataTable<Server> builder)
    {
        using var _ = ThemeManager.Use(Theme);
        var buffer = ScreenBuffer.Create(100, 24);
        builder.Style(TableStyles.Rounded).Build().Render(buffer, 0, 0, Theme);
        var lines = new List<string>();
        for (int y = 0; y < buffer.Height; y++)
        {
            string line = string.Concat(Enumerable.Range(0, buffer.Width)
                .Select(x => buffer.ReadCell(x, y).Rune)
                .Select(r => r.Value == 0 ? " " : r.ToString())).TrimEnd();
            if (line.Length > 0) lines.Add(line);
        }
        return (buffer, lines.ToArray());
    }

    private static int Count(string[] lines, string text) =>
        lines.Sum(l => l.Split(text).Length - 1);

    [Fact]
    public void ToneWhen_first_matching_rule_wins()
    {
        var (buffer, lines) = Render(Table.From(Servers).Column("Service", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().ToneWhen(s => s.Cpu > 90, Tone.Error).ToneWhen(s => s.Cpu > 70, Tone.Warning)));

        Assert.Equal(Theme.ErrorStyle.Foreground, ForegroundAt(buffer, lines, "93.2"));
        Assert.Equal(Theme.WarningStyle.Foreground, ForegroundAt(buffer, lines, "78.4"));
        Assert.Equal(Theme.TextStyle.Foreground, ForegroundAt(buffer, lines, "41.5"));
    }

    [Fact]
    public void GroupBy_shows_each_group_name_once()
    {
        var (_, lines) = Render(Table.From(Servers).Column("Service", s => s.Name)
            .Column("CPU", s => s.Cpu).Column("Requests", s => s.Requests).GroupBy(s => s.Region));

        Assert.Equal(1, Count(lines, "London"));
        Assert.Equal(1, Count(lines, "Leeds"));
        Assert.Equal(1, Count(lines, "Durham"));
    }

    [Fact]
    public void MaxRows_note_appears_once_and_keeps_the_column_widths()
    {
        var (_, all) = Render(Table.From(Servers).Column("Name", s => s.Name).Column("CPU", s => s.Cpu));
        var (_, cut) = Render(Table.From(Servers).Column("Name", s => s.Name).Column("CPU", s => s.Cpu).MaxRows(3));

        Assert.Equal(1, Count(cut, "1 more row"));
        Assert.Equal(all[0], cut[0]); // same top border, so the same widths
    }

    [Fact]
    public void MaxRows_works_together_with_GroupBy()
    {
        var (_, lines) = Render(Table.From(Servers).Column("Service", s => s.Name).Column("CPU", s => s.Cpu)
            .GroupBy(s => s.Region).MaxRows(2));

        Assert.Equal(1, Count(lines, "2 more rows"));
        Assert.Equal(0, Count(lines, "cache-1"));
    }

    [Fact]
    public void Totals_use_the_column_format_and_add_every_number_type()
    {
        var (_, lines) = Render(Table.From(Servers).Column("Service", s => s.Name)
            .Column("CPU", s => s.Cpu, c => c.Right().Format("F2"))
            .Column("Cost", s => s.Cost, c => c.Right().Format("F2"))
            .Column("Requests", s => s.Requests, c => c.Right())
            .Totals());

        string total = Assert.Single(lines, l => l.Contains("Total"));
        Assert.Contains("225.10", total);
        Assert.Contains("43.00", total);
        Assert.Contains("19690", total);
    }

    [Fact]
    public void Numbers_are_right_aligned_on_the_first_print()
    {
        var (_, lines) = Render(Table.From(Servers).Column("Service", s => s.Name).Column("Requests", s => s.Requests));

        string small = Assert.Single(lines, l => l.Contains("worker-1"));
        string large = Assert.Single(lines, l => l.Contains("cache-1"));
        Assert.Equal(large.IndexOf("15000") + 5, small.IndexOf("90") + 2);
    }

    private static object? ForegroundAt(ScreenBuffer buffer, string[] lines, string text)
    {
        for (int y = 0; y < buffer.Height; y++)
        {
            string line = string.Concat(Enumerable.Range(0, buffer.Width)
                .Select(x => buffer.ReadCell(x, y).Rune).Select(r => r.Value is 0 or > 0xFFFF ? " " : r.ToString()));
            int x0 = line.IndexOf(text, StringComparison.Ordinal);
            if (x0 >= 0) return buffer.ReadCell(x0, y).Style.Foreground;
        }
        throw new Xunit.Sdk.XunitException($"'{text}' is not in the table:\n{string.Join('\n', lines)}");
    }

    [Fact]
    public void A_column_can_stay_out_of_the_totals()
    {
        string text = Table.From(new[] { ("Lamp", 2, 10.0), ("Desk", 3, 20.0) })
            .Column("Name", p => p.Item1).Column("Sold", p => p.Item2).Column("Price", p => p.Item3, c => c.NoTotal()).Totals().ToText();
        string last = text.Split('\n').Last(l => l.Contains("Total"));
        Assert.Contains("5", last);
        Assert.DoesNotContain("30", last);
    }
}
