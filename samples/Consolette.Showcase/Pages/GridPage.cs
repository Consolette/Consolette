using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>A few hundred sales in a grid that the user really moves in: sort, filter, details, all columns.</summary>
public sealed class GridPage : ShowcasePage
{
    private readonly DataGrid<Sale> _grid;
    private bool _hasRoom;

    public GridPage() => _grid = new DataGrid<Sale>("Sales of this year", SampleData.sales)
        .Column("No.", s => s.Number)
        .Column("Customer", s => s.Customer)
        .Column("Day", s => s.Day)
        .Column("City", s => s.City)
        .Column("Product", s => s.Product)
        .Column("Amount", s => s.Amount)
        .Column("Total", s => s.Total, c => c.Format("#,0.00 €").ToneWhen(s => s.Total >= 1000, Tone.Success))
        .Column("Paid", s => s.Paid)
        .RowTone(s => !s.Paid, Tone.Warning)
        .Details(About)
        .Style(TableStyles.Zebra)
        .ViewOnly()
        .ShowKeys(false); // the last line of the page has them

    public override string Name => "sales";
    public override string Title => "Sales";
    public override string Description => "480 rows in a table: move, type to filter, sort with Ctrl+S.";

    // The grid takes every key, also letters. Esc first takes the filter away, and at last it closes the page.
    public override bool IsTyping => true;
    public override bool HandlesEscape => true;

    public override void HandleKey(ConsoleKeyInfo key) => _grid.Press(key);

    public override bool TakeClosed()
    {
        if (!_grid.IsCancelled) return false;
        _grid.Reset();
        return true;
    }

    public override UiComponent Draw(int width, int height)
    {
        _hasRoom = width >= 120 && height >= 16; // for the big chart
        var screen = new Split("grid", "keys").Style(SplitStyles.None).Area("keys", a => a.Size(1));
        screen["grid"].Show(_grid);
        screen["keys"].Show(Keys(width, ("Esc", "back"), ("type", "to filter"), ("Ctrl+S", "sort"), ("Enter", "details"), ("?", "all keys")));
        return screen;
    }

    private UiComponent About(Sale sale)
    {
        // What the same customer has bought in every month of the year.
        double[] months = new double[12];
        foreach (Sale s in SampleData.sales.Where(s => s.Customer == sale.Customer)) months[s.Day.Month - 1] += s.Total;
        UiComponent year = new Sparkline(months);
        if (_hasRoom)
        {
            var chart = new ColumnChart().Height(6);
            for (int i = 0; i < 12; i++) chart.Add("JFMAMJJASOND"[i].ToString(), months[i]);
            year = chart;
        }

        return new Stack(
            new KeyValueList().Add("Customer", sale.Customer).Add("Product", $"{sale.Amount} × {sale.Product}")
                .Add("State", sale.Paid ? "paid" : "not paid yet", sale.Paid ? Tone.Success : Tone.Warning),
            new Stack(UI.Line().Muted("The year of this customer"), year)).Gap(1);
    }
}
