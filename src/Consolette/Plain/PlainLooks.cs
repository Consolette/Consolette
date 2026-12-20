using System.Globalization;

namespace Consolette;

/// <summary>
/// The looks of <see cref="UI.Plain"/>. The looks that a program has chosen wait until it is over, so the switch works in
/// both directions at any time.
/// </summary>
internal static class PlainLooks
{
    /// <summary>Nothing around a table: the columns stand below each other and the header is the first row.</summary>
    public static readonly TableStyle Table = new() { Outer = LineKind.None, Inner = LineKind.None, Head = LineKind.None };

    /// <summary>What a message means, in words.</summary>
    public static readonly StatusStyle Status = new() { Info = "info:", Success = "done:", Warning = "warning:", Error = "error:", ColorMessage = true };

    /// <summary>How a piece of work is, in words.</summary>
    public static readonly TaskListStyle Tasks = new()
    {
        Waiting = "waiting:",
        Running = "running:",
        Done = "done:",
        Warning = "warning:",
        Failed = "failed:",
        Skipped = "skipped:",
    };

    /// <summary>The levels of parts: only their distance from the left side.</summary>
    public static readonly TreeStyle Tree = new() { Branch = "  ", End = "  ", Line = "  " };

    /// <summary>A star behind the days with a mark. The list below says what they mean.</summary>
    public static readonly CalendarStyle Calendar = new() { Mark = " *", Today = "[]", TodayFilled = false, Between = ' ', Ascii = true };

    /// <summary>A question and its answer: "Port: 8080".</summary>
    public static readonly PromptStyle Prompt = new() { Mark = string.Empty, DoneMark = string.Empty, CancelMark = string.Empty, Gap = ": " };

    /// <summary>The word for a state, for example in front of a task of a progress.</summary>
    public static string Word(this WorkState state) => state switch
    {
        WorkState.Running => "running:",
        WorkState.Paused => "paused:",
        WorkState.Waiting => "waiting:",
        WorkState.Done => "done:",
        WorkState.Warning => "warning:",
        WorkState.Failed => "failed:",
        WorkState.Stopped => "stopped:",
        _ => "skipped:",
    };

    /// <summary>"name: value". A name that ends with a sign of its own, such as a question, gets no colon.</summary>
    public static Row Pair(string name, Row value, UiTheme theme) => Pair(RowKit.Of(name, theme.TextStyle), value);

    /// <summary>"name: value", with the colors of both.</summary>
    public static Row Pair(Row name, Row value)
    {
        if (name.Count == 0 || value.Count == 0) return [.. name, .. value];
        char last = name[^1].Text.Length > 0 ? name[^1].Text[^1] : ' ';
        return new Row(name).Put(last is ' ' ? string.Empty : last is '?' or ':' or '.' or '!' or '>' ? " " : ": ", name[^1].Style).Put(value);
    }

    /// <summary>True for a text that is a question itself, such as "Go on? (Yes or No)", or a prompt such as "shop>", so it needs no colon.</summary>
    public static bool IsAsked(Row question)
    {
        string text = string.Concat(question.Select(part => part.Text));
        return text.EndsWith('?') || text.EndsWith('>') || text.Contains("? (", StringComparison.Ordinal);
    }

    /// <summary>"name: 12", a long name wraps.</summary>
    public static List<Row> Line(string name, string value, int width, UiTheme theme) =>
        TextLayout.Wrap(Pair(name, RowKit.Of(value, theme.TextStyle.Bold()), theme), width);

    /// <summary>What a row of numbers says: how many, the last, the lowest and the highest one.</summary>
    public static string Summary(IReadOnlyList<double> values, Func<double, string> text, Func<int, string>? place = null)
    {
        int low = -1, high = -1, last = -1, count = 0;
        for (int i = 0; i < values.Count; i++)
        {
            if (!double.IsFinite(values[i])) continue;
            count++;
            last = i;
            if (low < 0 || values[i] < values[low]) low = i;
            if (high < 0 || values[i] > values[high]) high = i;
        }

        if (count == 0) return "no data";
        if (count == 1) return text(values[last]);
        string At(int i) => place?.Invoke(i) is { Length: > 0 } where ? $"{text(values[i])} at {where}" : text(values[i]);
        return string.Create(CultureInfo.InvariantCulture, $"{count} values, lowest {At(low)}, highest {At(high)}, last {text(values[last])}");
    }
}
