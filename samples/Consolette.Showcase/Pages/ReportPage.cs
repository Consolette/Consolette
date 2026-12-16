using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>A whole report made of tables, charts and cards. In a wide window it has two columns.</summary>
public sealed class ReportPage : ShowcasePage
{
    private sealed record Month(string Name, double Sales, double Returns);
    private sealed record Product(string Name, string Group, int Sold, double Price)
    {
        public double Total => Sold * Price;
    }

    private static readonly Month[] Months =
    [
        new("Jan", 18.2, 1.1), new("Feb", 16.9, 0.9), new("Mar", 21.4, 1.4), new("Apr", 24.8, 1.2), new("May", 29.1, 1.9), new("Jun", 27.5, 1.6),
        new("Jul", 22.3, 1.3), new("Aug", 20.7, 1.0), new("Sep", 28.6, 1.5), new("Oct", 33.9, 2.1), new("Nov", 41.2, 3.0), new("Dec", 46.8, 3.4),
    ];

    private static readonly Product[] Products =
    [
        new("Lamp Nova", "Light", 1840, 39.90), new("Desk Alba", "Furniture", 412, 219.00), new("Chair Luna", "Furniture", 655, 129.00),
        new("Lamp Mini", "Light", 2210, 14.50), new("Shelf Rio", "Furniture", 298, 89.00), new("Rug Terra", "Textile", 517, 64.00),
    ];

    private int _scroll;

    public override string Name => "report";
    public override string Title => "Sales report";
    public override string Description => "Cards, charts and a table, put together from normal components.";

    public override void HandleKey(ConsoleKeyInfo key) => _scroll += key.Key switch
    {
        ConsoleKey.UpArrow => -1,
        ConsoleKey.DownArrow => 1,
        ConsoleKey.PageUp => -10,
        ConsoleKey.PageDown or ConsoleKey.Spacebar => 10,
        ConsoleKey.Home => -_scroll,
        _ => 0,
    };

    public override UiComponent Draw(int width, int height)
    {
        ScreenBuffer report = BufferView.Draw(Report(width - 2), width - 2);
        int rows = Math.Max(1, height - 1);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, report.Height - rows));
        return new Split("page", "foot").Style(SplitStyles.None)
            .Area("foot", foot => foot.Size(1))
            .Show("page", new BufferView(report, _scroll, rows).Pad(1, 0))
            .Show("foot", report.Height > rows
                ? Keys(width, ("Esc", "back"), ("↑/↓", "scroll"), ("t", "theme"), (":", "go to"), ("q", "quit"))
                : Keys(width, ("Esc", "back"), ("t", "theme"), (":", "go to"), ("q", "quit")))
            .Height(height);
    }

    public override UiComponent Preview(int width, int height) => new BufferView(BufferView.Draw(Report(width), width), 0, height);

    private static Stack Report(int width)
    {
        double[] sales = [.. Months.Select(m => m.Sales)];
        var cards = new UiComponent[]
        {
            new StatCard("Sales", "331,400 €").Change(12.4).Trend(sales).Expand(),
            new StatCard("Orders", "5,932").Change(8.1).Trend(3, 4, 4, 5, 6, 6, 5, 5, 6, 7, 8, 9).Expand(),
            new StatCard("Returns", "6.2 %").Change(-0.8, downIsGood: true).Trend([.. Months.Select(m => m.Returns)]).Expand(),
            new StatCard("Rating", "4.7 of 5").Change(0.2).Trend(4, 4, 5, 5, 6, 6, 7, 7, 7, 8, 8, 8).Expand(),
        };

        var months = ColumnChart.From(Months, m => m.Name, m => m.Sales).Height(8)
            .Style(ColumnChartStyles.Gradient).InPane("Sales by month, in thousand €").Expand();
        var groups = new ShareChart();
        foreach (var group in Products.GroupBy(p => p.Group)) groups.Add(group.Key, group.Sum(p => p.Total));
        var products = Table.From(Products.OrderByDescending(p => p.Total))
            .Column("Product", p => p.Name)
            .Column("Sold", p => p.Sold)
            .Column("Price", p => p.Price, c => c.Format("0.00").NoTotal())
            .Column("Total", p => p.Total, c => c.Format("#,0"))
            .Totals().Style(TableStyles.Airy).Expand();
        var week = Heatmap.From(Catalog.SampleData.visits, v => v.Day, v => v.Hour, v => v.Count).Style(HeatmapStyles.Shades);

        var report = new Stack(UI.Line().Gradient("Sales 2026").Muted("   Lumina, lamps and furniture"), "");
        if (width >= 96)
            return report
                .Add(new Grid().Columns("*", "*", "*", "*").Row(cards))
                .Add(new Grid().Columns("3*", "2*").Row(months, groups.InPane("Share of the groups").Expand()))
                .Add(new Grid().Columns("3*", "2*").Row(products.InPane("Products").Expand(), week.InPane("Orders by hour").Expand()));
        return report
            .Add(width >= 44 ? new Grid().Columns("*", "*").Row(cards[..2]).Row(cards[2..]) : new Stack(cards))
            .Add(months).Add(groups.InPane("Share of the groups").Expand()).Add(products.InPane("Products").Expand()).Add(week.InPane("Orders by hour").Expand());
    }
}
