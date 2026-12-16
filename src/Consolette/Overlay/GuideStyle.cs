namespace Consolette;

/// <summary>
/// The look of a <see cref="Guide"/>: the line at the left side and the signs on it. Presets are in <see cref="GuideStyles"/>; make
/// your own with <c>GuideStyles.Track with { Here = "→" }</c>. All signs are one column wide.
/// </summary>
public sealed record GuideStyle
{
    /// <summary>The sign before the title.</summary>
    public string First { get; init; } = "╭";

    /// <summary>The line.</summary>
    public string Line { get; init; } = "│";

    /// <summary>The sign before the last text.</summary>
    public string Last { get; init; } = "╰";

    /// <summary>The sign of the question that waits for an answer.</summary>
    public string Here { get; init; } = "◆";

    /// <summary>The sign of a question that is answered.</summary>
    public string Done { get; init; } = "├";

    /// <summary>A second sign before an answered question, or empty.</summary>
    public string DoneMark { get; init; } = "✓";

    /// <summary>The answer stands below the question and not beside it.</summary>
    public bool AnswerBelow { get; init; }

    /// <summary>An empty piece of the line between two entries.</summary>
    public bool Loose { get; init; }

    /// <summary>The questions have numbers instead of signs.</summary>
    public bool Numbers { get; init; }

    /// <summary>The title is a filled label.</summary>
    public bool Tag { get; init; }

    /// <summary>The color of the title and of the question that waits.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Guide"/>.</summary>
public static class GuideStyles
{
    /// <summary>A short list: every answer is one row on the line. The default.</summary>
    public static GuideStyle Track { get; } = new();

    /// <summary>Stops on a line, with room between them and the answers below.</summary>
    public static GuideStyle Stops { get; } = new() { First = "●", Last = "●", Here = "◉", Done = "○", DoneMark = "", AnswerBelow = true, Loose = true };

    /// <summary>Diamonds on a thick line, the title is a label.</summary>
    public static GuideStyle Gems { get; } = new() { First = "▛", Line = "▌", Last = "▙", Here = "◆", Done = "◇", DoneMark = "", Tag = true };

    /// <summary>The questions have numbers, so the user sees how far it is.</summary>
    public static GuideStyle Numbers { get; } = new() { First = "┌", Last = "└", Numbers = true, DoneMark = "", Loose = true };

    /// <summary>A heavy line.</summary>
    public static GuideStyle Heavy { get; } = new() { First = "┏", Line = "┃", Last = "┗", Here = "▶", Done = "┣", DoneMark = "■" };

    /// <summary>A double line and squares.</summary>
    public static GuideStyle Classic { get; } = new() { First = "╔", Line = "║", Last = "╚", Here = "■", Done = "╠", DoneMark = "□", Loose = true };

    /// <summary>Only small dots, nearly nothing.</summary>
    public static GuideStyle Quiet { get; } = new() { First = " ", Line = "┊", Last = " ", Here = "›", Done = "·", DoneMark = "" };

    /// <summary>ASCII characters only.</summary>
    public static GuideStyle Ascii { get; } = new() { First = "+", Line = "|", Last = "+", Here = ">", Done = "|", DoneMark = "*", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<GuideStyle> All { get; } = [Track, Stops, Gems, Numbers, Heavy, Classic, Quiet, Ascii];
}
