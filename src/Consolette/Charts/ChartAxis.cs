namespace Consolette;

/// <summary>
/// The scale of a chart: round numbers that lie on whole rows whenever that is possible.
/// <see cref="Low"/> is the bottom row and <see cref="High"/> the top one.
/// </summary>
internal readonly record struct ChartAxis(double Low, double High, double Step, int Rows)
{
    /// <summary>The bottom and the top get a number, also when it is not a round one.</summary>
    private bool ShowsLow { get; init; }

    private bool ShowsHigh { get; init; }

    /// <summary>Larger numbers would leave the range of a double when they are subtracted.</summary>
    private const double Largest = 1e300;

    private static readonly double[] RoundNumbers = [1, 2, 2.5, 5, 10];

    /// <summary>The place of a value in rows, from 0 to <see cref="Rows"/>. Values outside stay at the edge.</summary>
    public double Place(double value) => Math.Clamp((Tame(value) - Low) / (High - Low) * Rows, 0, Rows);

    /// <summary>Finds a scale for values from low to high. The user can fix one end or both.</summary>
    public static ChartAxis Fit(double low, double high, int rows, double? min = null, double? max = null)
    {
        rows = Math.Max(1, rows);
        (low, high) = (Tame(low), Tame(high));
        // Zero belongs to the scale when the values start near it.
        double from = Tame(min ?? (low >= 0 && low <= high * 0.5 ? 0 : low)), to = Tame(max ?? (high <= 0 && high >= low * 0.5 ? 0 : high));
        if (to <= from)
        {
            if (min is null && from > 0) from = 0;
            else if (max is null && to < 0) to = 0;
            if (to <= from) to = from + Math.Max(1, Math.Abs(from) / 10);
        }

        if (max is not null && (min is not null || from == 0)) return Between(from, to, rows);

        ChartAxis best = default;
        double lowest = double.MaxValue;
        for (int gap = rows > 5 ? 2 : 1; gap <= rows; gap++)
        {
            double step = RoundUp((to - from) * gap / rows);
            for (int i = 0; i < 6; i++, step = RoundUp(step * 1.01))
            {
                double row = step / gap, length = row * rows;
                // The scale starts at a round number, or some rows below one when that wastes less space.
                Try(gap, step, max is not null ? to - length : min ?? Math.Floor(from / step + 1e-9) * step);
                if (max is null && min is null) Try(gap, step, Math.Floor(from / row + 1e-9) * row);
            }
        }

        if (best.Rows == 0) return Between(from, to, rows); // one row has no place for round numbers on both sides of zero
        return max is not null && best.Low < 0 && low >= 0 ? Between(0, to, rows) : best;

        void Try(int gap, double step, double start)
        {
            double length = step / gap * rows, end = start + length;
            if (max is null ? end < to - length * 1e-9 : start > from + length * 1e-9) return;
            int marks = (int)(Math.Floor(end / step + 1e-6) - Math.Ceiling(start / step - 1e-6));
            if (marks > 6) return;
            // The best scale is full of data, has about four steps, numbers at both ends and only whole numbers.
            double score = Math.Pow(length / (to - from), 1.5) * marks switch { < 2 => 1.8, 2 => 1.15, 3 => 1.05, 4 => 1, 5 => 1.02, _ => 1.1 }
                * (Whole(start / step) ? 1 : 1.35) * (Whole(end / step) ? 1 : 1.08) * (step > 1 && !Whole(step) ? 1.4 : 1)
                * (gap == 1 && rows > 3 ? 1.3 : 1); // a number in every row is a lot
            if (score >= lowest) return;
            (lowest, best) = (score, new ChartAxis(start, end, step, rows) { ShowsLow = min is not null, ShowsHigh = max is not null });
        }
    }

    /// <summary>A scale of a horizontal axis: it starts and ends with a round number.</summary>
    public static (double Low, double High) Around(double low, double high, int steps)
    {
        if (low >= 0 && low <= high * 0.5) low = 0;
        if (high <= low)
        {
            double half = low == 0 ? 1 : Math.Abs(low) / 2;
            (low, high) = (low - half, high + half);
        }

        double step = RoundUp((high - low) / Math.Max(1, steps));
        return (Math.Floor(low / step + 1e-9) * step, Math.Ceiling(high / step - 1e-9) * step);
    }

    /// <summary>Both ends are given.</summary>
    private static ChartAxis Between(double low, double high, int rows)
    {
        double step = 0, off = double.MaxValue;
        for (int gap = rows > 5 ? 2 : 1; gap <= rows; gap++)
        {
            double wanted = (high - low) * gap / rows;
            int marks = rows / gap;
            double from = Math.Abs(marks - 4) + (marks == 1 || (gap == 1 && rows > 3) ? 3 : 0);
            if (rows % gap != 0 || marks > 6 || from >= off || !Same(RoundUp(wanted), wanted) || !Whole(low / wanted)) continue;
            (step, off) = (wanted, from);
        }

        return new ChartAxis(low, high, step > 0 ? step : RoundUp((high - low) / Math.Clamp(rows / 2, 1, 4)), rows) { ShowsLow = true, ShowsHigh = true };
    }

    /// <summary>The rows that get a number, from the bottom to the top.</summary>
    public List<(int Row, double Value)> Marks()
    {
        int least = Step / (High - Low) * Rows < 1.5 ? 1 : 2;
        var marks = new List<(int Row, double Value)>();
        if (ShowsLow) marks.Add((0, Low));
        double first = Math.Ceiling(Low / Step - 1e-6);
        for (int i = 0; i < 20; i++)
        {
            double value = (first + i) * Step;
            if (value > High + Step * 1e-6) break;
            int row = (int)Math.Round(Place(value));
            if (marks.Count == 0 || row >= marks[^1].Row + least) marks.Add((row, value));
        }

        if (ShowsHigh && (marks.Count == 0 || marks[^1].Row != Rows))
        {
            if (marks.Count > 1 && Rows - marks[^1].Row < least) marks.RemoveAt(marks.Count - 1);
            marks.Add((Rows, High));
        }

        return marks;
    }

    public static double Tame(double value) => Math.Clamp(value, -Largest, Largest);

    /// <summary>The next round number: 1, 2, 2.5 or 5 with any number of zeros.</summary>
    public static double RoundUp(double value)
    {
        if (!(value > 0)) return 1;
        double power = Math.Pow(10, Math.Floor(Math.Log10(value)));
        if (power == 0) return double.Epsilon;
        foreach (double number in RoundNumbers)
            if (number * power >= value * (1 - 1e-9)) return number * power;
        return 10 * power;
    }

    private static bool Same(double a, double b) => Math.Abs(a - b) <= Math.Abs(a) * 1e-9;

    private static bool Whole(double value) => Math.Abs(value - Math.Round(value)) < 1e-9 * Math.Max(1, Math.Abs(value));

    /// <summary>
    /// The numbers of a scale. All have the same number of decimals; large ones are short: "250k", "1.5M". When they are too close to each
    /// other for that they are written with all their digits: 5,000,001,000 and 5,000,002,000.
    /// </summary>
    public static string[] Texts(IReadOnlyList<double> values, string? format, string unit)
    {
        double largest = 0;
        foreach (double value in values) largest = Math.Max(largest, Math.Abs(value));
        (double divisor, string sign) = largest switch
        {
            >= 1e12 => (1e12, "T"),
            >= 1e9 => (1e9, "G"),
            >= 1e6 => (1e6, "M"),
            >= 1e5 => (1e3, "k"),
            _ => (1, string.Empty),
        };
        bool tiny = largest is >= 1e15 or (> 0 and < 1e-4);
        int decimals = tiny ? 0 : DecimalsOf(values, divisor, MostShort);
        if (decimals > MostShort)
        {
            (divisor, sign) = (1, string.Empty);
            int most = largest >= 100 ? 3 : 5;
            decimals = Math.Min(DecimalsOf(values, 1, most), most);
            while (decimals < 15 && AreSame(values, value => Math.Round(value, decimals))) decimals++;
        }

        string power = "0.##e0";
        while (tiny && power.Length < 19 && AreSame(values, value => value.ToString(power, UI.Culture))) power = power.Replace(".", ".#", StringComparison.Ordinal);

        var texts = new string[values.Count];
        for (int i = 0; i < texts.Length; i++)
        {
            string text = format is not null ? RowKit.Text(values[i], format)
                : values[i] == 0 ? "0"
                : tiny ? values[i].ToString(power, UI.Culture)
                : (Math.Round(values[i] / divisor, decimals) + 0.0).ToString("N" + decimals, UI.Culture) + sign;
            texts[i] = text + unit;
        }

        return texts;
    }

    /// <summary>The most decimals of a short number such as "1.25M".</summary>
    private const int MostShort = 3;

    /// <summary>The decimals with which all values are exact, or one more than <paramref name="most"/>.</summary>
    private static int DecimalsOf(IReadOnlyList<double> values, double divisor, int most)
    {
        int decimals = 0;
        double power = 1;
        foreach (double value in values)
        {
            while (decimals <= most && !Whole(value / divisor * power)) (decimals, power) = (decimals + 1, power * 10);
        }

        return decimals;
    }

    /// <summary>True when two different values that follow each other are written in the same way.</summary>
    private static bool AreSame<TWritten>(IReadOnlyList<double> values, Func<double, TWritten> write)
    {
        for (int i = 1; i < values.Count; i++)
            if (values[i] != values[i - 1] && Equals(write(values[i]), write(values[i - 1]))) return true;
        return false;
    }
}
