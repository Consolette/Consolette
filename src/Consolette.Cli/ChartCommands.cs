using System.Globalization;

namespace Consolette.Cli;

/// <summary>The commands that show numbers over time, and days.</summary>
internal static class ChartCommands
{
    public static void Add(UiCommand cui)
    {
        cui.Command("line", "Shows how numbers change, as a line", c => c
            .Arguments<string>("numbers", "The numbers, from left to right; without them rows of the pipe")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<string?>("unit", "A unit after the numbers", null).Called("ms")
            .Option<int?>("height", "How many rows high", null).Called("rows")
            .Option<LineChartStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<LineChartStyle>(typeof(LineChartStyles))).Called("name")
            .Do(Line)
            .Example("cui line 3 7 4 9 12 8 --title Requests", "Numbers")
            .Example("cui line --file load.csv --columns time,cpu,memory", "One line for each column"));

        cui.Command("gauge", "Shows how full something is", c => c
            .Arguments<string>("pairs", "A number, or pairs like CPU=41", 1)
            .Option("max", "The highest value", 100.0)
            .Option<string?>("title|t", "A title", null)
            .Option<GaugeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<GaugeStyle>(typeof(GaugeStyles))).Called("name")
            .Do(Gauge)
            .Example("cui gauge CPU=41 Memory=78", "Two of them"));

        cui.Command("heatmap", "Shows many numbers as colors", c => c
            .Arguments<string>("rows", "Rows like \"Mon,3,9,7\"; the first one has the names")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<HeatmapStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<HeatmapStyle>(typeof(HeatmapStyles))).Called("name")
            .Do(Heat)
            .Example("cui heatmap --file visits.csv", "Names in the first column, numbers in the others")
            .Example("git log --format=%as | sort | uniq -c | awk '{print $2\",\"$1}' | cui heatmap --title Commits", "Days and numbers become a year"));

        cui.Command("calendar", "Shows a month and marks days", c => c
            .Argument<string?>("month", "The month, like 2026-12; without it this month", null)
            .Options<string>("mark|m", "A day like 2026-12-24 or 2026-12-24=Party").Called("day")
            .Option("months", "How many months", 1).Check(m => m is >= 1 and <= 24, "must be from 1 to 24")
            .Flag("weeks", "Also the numbers of the weeks")
            .Flag("sunday", "Weeks begin on Sunday")
            .Option<CalendarStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<CalendarStyle>(typeof(CalendarStyles))).Called("name")
            .Do(Month)
            .Example("cui calendar --months 3", "Three months")
            .Example("cui calendar 2026-12 --mark 2026-12-24=Party --mark 2026-12-31", "With marked days"));
    }

    private static void Line(string[] words, Source source, string? title, string? unit, int? height, LineChartStyle? style)
    {
        Data data = source.DataOf(words, w => Data.Of(["Value"], DataCommands.Numbers(string.Join(' ', w)).Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) })));
        // One line of numbers in the pipe: "3 7 4 9".
        if (data.Headers.Count == 1 && data.Rows.Count == 1) data = Data.Of(["Value"], DataCommands.Numbers(data.Rows[0][0] ?? "").Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) }));
        if (data.StartsWithData()) data = data.WithoutHeader();
        var numeric = Enumerable.Range(0, data.Headers.Count).Where(data.IsNumeric).ToList();
        if (numeric.Count == 0) throw new UiAppException("There is no column with numbers.", 2) { More = $"Columns: {string.Join(", ", data.Headers)}" };
        // The first column that is not a number names the places from left to right.
        int names = Enumerable.Range(0, data.Headers.Count).Except(numeric).DefaultIfEmpty(-1).First();
        // Hours or years are numbers too: a first column that only grows says where, not how much.
        if (names < 0 && numeric.Count > 1 && numeric[0] == 0 && data.Rows.Select(row => Data.ToNumber(row[0])).ToList() is { Count: > 1 } first && first.Zip(first.Skip(1)).All(p => p.First < p.Second))
        {
            names = 0;
            numeric.RemoveAt(0);
        }

        var chart = new LineChart();
        foreach (int c in numeric) chart.Add(numeric.Count > 1 ? data.Headers[c] : "", data.Rows.Select(row => Data.TryNumber(row[c] ?? "", out double n) ? n : (double?)null));
        if (names >= 0) chart.Labels(data.Rows.Select(row => row[names] ?? ""));
        if (title is not null) chart.Title(UI.Markup(title));
        if (unit is not null) chart.Unit(unit);
        if (height is not null) chart.Height(height.Value);
        if (style is not null) chart.Style(style);
        Program.Print(chart);
    }

    private static void Gauge(string[] words, double max, string? title, GaugeStyle? style)
    {
        if (max <= 0) throw new UiAppException("--max must be more than 0.", 2);
        var gauge = new Gauge().Range(0, max);
        foreach (string word in words)
        {
            int at = word.LastIndexOf('=');
            gauge.Add(at < 0 ? "" : word[..at], DataCommands.Need(word[(at + 1)..]));
        }

        if (title is not null) gauge.Title(UI.Markup(title));
        if (style is not null) gauge.Style(style);
        Program.Print(gauge);
    }

    private static void Heat(string[] words, Source source, string? title, HeatmapStyle? style)
    {
        Data data = source.DataOf(words, rows => Data.Parse(string.Join('\n', rows), source.From == "auto" ? "csv" : source.From));
        if (data.Headers.Count > 0 && Day(data.Headers[0]) is not null) data = data.WithoutHeader(); // "2026-12-01,4" in the first line
        if (data.Headers.Count < 2) throw new UiAppException("A row needs a name and at least one number: Mon,3,9,7", 2);
        double? Value(string?[] row, int column) => Data.TryNumber(row[column] ?? "", out double n) ? n : null;
        Heatmap map;
        if (data.Headers.Count == 2 && data.Rows.Count > 0 && data.Rows.All(r => Day(r[0]) is not null))
        {
            Dictionary<DateOnly, double> days = data.Rows.GroupBy(r => Day(r[0])!.Value).ToDictionary(g => g.Key, g => g.Sum(r => Value(r, 1) ?? 0));
            DateOnly last = days.Keys.Max(), first = days.Keys.Min();
            // A year at most, so it stays readable.
            if (first < last.AddYears(-1)) first = last.AddYears(-1).AddDays(1);
            map = Heatmap.Days(first, last, day => days.TryGetValue(day, out double n) ? n : 0);
        }
        else
        {
            var cells = data.Rows.SelectMany(row => Enumerable.Range(1, data.Headers.Count - 1).Select(c => (Row: row[0] ?? "", Column: data.Headers[c], Value: Value(row, c))));
            map = Heatmap.From(cells, c => c.Row, c => c.Column, c => c.Value);
        }

        if (title is not null) map.Title(UI.Markup(title));
        if (style is not null) map.Style(style);
        Program.Print(map);
    }

    private static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ? day : null;

    private static void Month(string? month, string[] marks, int months, bool weeks, bool sunday, CalendarStyle? style)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now), first = today;
        if (month is not null && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out first))
            throw new UiAppException($"\"{month}\" is not a month. Write it like 2026-12.", 2);
        Calendar calendar = new Calendar(first.Year, first.Month).Today(today).Months(months).StartsOn(sunday ? DayOfWeek.Sunday : DayOfWeek.Monday);
        if (weeks) calendar.WeekNumbers();
        foreach (string mark in marks)
        {
            string[] parts = mark.Split('=', 2);
            calendar.Mark(Day(parts[0]) ?? throw new UiAppException($"\"{parts[0]}\" is not a day. Write it like 2026-12-24.", 2), text: parts.ElementAtOrDefault(1) ?? "");
        }

        if (style is not null) calendar.Style(style);
        Program.Print(calendar);
    }
}
