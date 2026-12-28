using System.Globalization;

namespace Consolette.Cli;

/// <summary>The commands that show numbers over time, and days.</summary>
internal static class ChartCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("line", "Shows how numbers change, as a line", c => c
            .Arguments<string>("numbers", "The numbers, from left to right; without them rows of the pipe")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<string?>("unit", "A unit after the numbers", null).Called("ms")
            .Option<int?>("height", "How many rows high", null).Called("rows")
            .Option<LineChartStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<LineChartStyle>(typeof(LineChartStyles))).Called("name")
            .Do(Line)
            .Example("cui line 3 7 4 9 12 8 --title Requests", "Numbers")
            .Example("cui line --file load.csv --columns time,cpu,memory", "One line for each column"));

        cui.AddCommand("gauge", "Shows how full something is", c => c
            .Arguments<string>("pairs", "A number, or pairs like CPU=41", 1)
            .Option("max", "The highest value", 100.0)
            .Option<string?>("title|t", "A title", null)
            .Option<GaugeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<GaugeStyle>(typeof(GaugeStyles))).Called("name")
            .Do(Gauge)
            .Example("cui gauge CPU=41 Memory=78", "Two of them"));

        cui.AddCommand("histogram", "Shows how often numbers come", c => c
            .Arguments<string>("numbers", "The numbers; without them the first column of the pipe with numbers")
            .Group("Data", Source.Options)
            .Option<int?>("steps", "How many bars, else as many as fit the numbers", null).Range(1, 200)
            .Option<string?>("unit", "A unit after the numbers", null).Called("ms")
            .Flag("middle", "Mark the number in the middle")
            .Option<string?>("title|t", "A title", null)
            .Option<HistogramStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<HistogramStyle>(typeof(HistogramStyles))).Called("name")
            .Do(Often)
            .Example("cui histogram 12 14 15 15 16 18 19 25 --unit ms --middle", "Numbers")
            .Example("cui histogram --file times.csv --columns ms", "One column of many rows"));

        cui.AddCommand("flowchart", "Shows boxes and arrows", c => c
            .Arguments<string>("links", "Links like \"Build -> Test: ok\", or lines of the pipe, also in Mermaid")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Flag("down", "From the top to the bottom")
            .Option<string?>("title|t", "A title", null)
            .Option<FlowChartStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<FlowChartStyle>(typeof(FlowChartStyles))).Called("name")
            .Do(Flow)
            .Example("cui flowchart \"Build -> Test -> Deploy\" \"Test -> Repair: failed\"", "Links with a text")
            .Example("cui flowchart --file order.mmd", "A chart in Mermaid"));

        cui.AddCommand("heatmap", "Shows many numbers as colors", c => c
            .Arguments<string>("rows", "Rows like \"Mon,3,9,7\"; the first one has the names")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<HeatmapStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<HeatmapStyle>(typeof(HeatmapStyles))).Called("name")
            .Do(Heat)
            .Example("cui heatmap --file visits.csv", "Names in the first column, numbers in the others")
            .Example("git log --format=%as | sort | uniq -c | awk '{print $2\",\"$1}' | cui heatmap --title Commits", "Days and numbers become a year"));

        cui.AddCommand("calendar", "Shows a month and marks days", c => c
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
        Data data = source.DataOf(words, w => Data.Of(["Value"], DataCommands.Numbers(string.Join(' ', w)).Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) })), rows => rows.WithFirstLine());
        if (data.IsEmpty)
        {
            DataCommands.SayNoData();
            return;
        }

        // One line of numbers in the pipe: "3 7 4 9".
        if (data.Headers.Count == 1 && data.Rows.Count == 1) data = Data.Of(["Value"], DataCommands.Numbers(data.Rows[0][0] ?? "").Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) }));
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
        if (title is not null) chart.Title(title);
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

        if (title is not null) gauge.Title(title);
        if (style is not null) gauge.Style(style);
        Program.Print(gauge);
    }

    private static void Often(string[] words, Source source, int? steps, string? unit, bool middle, string? title, HistogramStyle? style)
    {
        Data data = source.DataOf(words, w => Data.Of(["Value"], DataCommands.Numbers(string.Join(' ', w)).Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) })), rows => rows.WithFirstLine());
        if (data.IsEmpty)
        {
            DataCommands.SayNoData();
            return;
        }

        // Several numbers in one line: "3 7 4 9".
        if (data.Headers.Count == 1 && !data.IsNumeric(0)) data = Data.Of(["Value"], data.Rows.SelectMany(row => DataCommands.Numbers(row[0] ?? "")).Select(n => new string?[] { n.ToString(CultureInfo.InvariantCulture) }));
        int column = Enumerable.Range(0, data.Headers.Count).Where(data.IsNumeric).DefaultIfEmpty(-1).First();
        if (column < 0) throw new UiAppException("There is no column with numbers.", 2) { More = $"Columns: {string.Join(", ", data.Headers)}" };
        Histogram chart = Histogram.From(data.Rows.Where(row => !Data.IsMissing(row[column])), row => Data.ToNumber(row[column]));
        if (middle) chart.MarkMiddle();
        Program.Print(chart.If(steps, (bars, count) => bars.Steps(count)).If(unit, (bars, text) => bars.Unit(text)).If(title, (bars, text) => bars.Title(text)).If(style, (bars, look) => bars.Style(look)));
    }

    private static void Flow(string[] words, string? file, bool down, string? title, FlowChartStyle? style)
    {
        string text = Source.AreGiven(words) ? string.Join('\n', words) : Source.TextOf(words, file, "links");
        FlowChart chart = text.TrimStart() is { } start && (start.StartsWith("graph", StringComparison.Ordinal) || start.StartsWith("flowchart", StringComparison.Ordinal)) ? Mermaid(text) : Links(text);
        if (down) chart.Down();
        Program.Print(chart.If(title, (boxes, name) => boxes.Title(name)).If(style, (boxes, look) => boxes.Style(look)));
    }

    private static FlowChart Mermaid(string text)
    {
        try
        {
            return FlowChart.FromMermaid(text);
        }
        catch (FormatException e)
        {
            throw new UiAppException(e.Message, 2);
        }
    }

    // "Build -> Test -> Deploy: at night": the text belongs to the last arrow.
    private static FlowChart Links(string text)
    {
        var chart = new FlowChart();
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] names = line.Split("->", StringSplitOptions.TrimEntries);
            if (Array.Exists(names, name => name.Length == 0)) throw new UiAppException($"\"{line}\" is no link. Write \"Build -> Test\".", 2);
            string label = "";
            if (names.Length > 1 && names[^1].LastIndexOf(": ", StringComparison.Ordinal) is > 0 and int at) (names[^1], label) = (names[^1][..at].TrimEnd(), names[^1][(at + 1)..].Trim());
            if (names.Length == 1) chart.Box(names[0]);
            for (int i = 1; i < names.Length; i++) chart.Link(names[i - 1], names[i], i == names.Length - 1 ? label : "");
        }

        return chart;
    }

    private static void Heat(string[] words, Source source, string? title, HeatmapStyle? style)
    {
        Data data = source.Rows(words, rows => Days.Find(rows.Headers[0]) is null ? rows : rows.WithoutHeader()); // "2026-12-01,4" in the first line
        if (data.Headers.Count < 2) throw new UiAppException("A row needs a name and at least one number: Mon,3,9,7", 2);
        double? Value(string?[] row, int column) => Data.TryNumber(row[column] ?? "", out double n) ? n : null;
        Heatmap map;
        if (data.Headers.Count == 2 && data.Rows.Count > 0 && data.Rows.All(r => Days.Find(r[0]) is not null))
        {
            Dictionary<DateOnly, double> days = data.Rows.GroupBy(r => Days.Find(r[0])!.Value).ToDictionary(g => g.Key, g => g.Sum(r => Value(r, 1) ?? 0));
            DateOnly last = days.Keys.Max(), first = days.Keys.Min();
            // A year at most, so it stays readable.
            if (first.DayNumber < last.DayNumber - 366 && first < last.AddYears(-1)) first = last.AddYears(-1).AddDays(1);
            map = Heatmap.Days(first, last, day => days.TryGetValue(day, out double n) ? n : 0);
        }
        else
        {
            var cells = data.Rows.SelectMany(row => Enumerable.Range(1, data.Headers.Count - 1).Select(c => (Row: row[0] ?? "", Column: data.Headers[c], Value: Value(row, c))));
            map = Heatmap.From(cells, c => c.Row, c => c.Column, c => c.Value);
        }

        if (title is not null) map.Title(title);
        if (style is not null) map.Style(style);
        Program.Print(map);
    }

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
            calendar.Mark(Days.Find(parts[0]) ?? throw new UiAppException($"\"{parts[0]}\" is not a day. Write it like 2026-12-24.", 2), text: parts.ElementAtOrDefault(1) ?? "");
        }

        if (style is not null) calendar.Style(style);
        Program.Print(calendar);
    }
}
