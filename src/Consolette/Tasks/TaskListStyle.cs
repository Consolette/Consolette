namespace Consolette;

/// <summary>How the steps of a <see cref="TaskList"/> stand together.</summary>
public enum TaskListShape
{
    /// <summary>One line for every step.</summary>
    Lines,

    /// <summary>Lines connect the steps like the folders of a tree.</summary>
    Tree,

    /// <summary>A line goes down from step to step, details stand below the title.</summary>
    Timeline,

    /// <summary>The steps stand beside each other.</summary>
    Chain,
}

/// <summary>The look of a <see cref="TaskList"/>. Take a preset from <see cref="TaskListStyles"/> or change one with <c>with</c>.</summary>
public sealed record TaskListStyle
{
    /// <summary>How the steps stand together.</summary>
    public TaskListShape Shape { get; init; }

    /// <summary>The sign of a step that did not begin yet.</summary>
    public string Waiting { get; init; } = "○";

    /// <summary>The sign of a step that runs. Empty: a spinner.</summary>
    public string Running { get; init; } = string.Empty;

    /// <summary>The sign of a finished step.</summary>
    public string Done { get; init; } = "✓";

    /// <summary>The sign of a finished step that needs attention.</summary>
    public string Warning { get; init; } = "!";

    /// <summary>The sign of a step that went wrong.</summary>
    public string Failed { get; init; } = "✗";

    /// <summary>The sign of a step that was not necessary or had no turn.</summary>
    public string Skipped { get; init; } = "–";

    /// <summary>What stands before and behind the sign, for example "[" and "]".</summary>
    public (string Open, string Close) Around { get; init; } = (string.Empty, string.Empty);

    /// <summary>The spinner of a step that runs.</summary>
    public SpinnerStyle Spinner { get; init; } = SpinnerStyles.Dots;

    /// <summary>The sign stands on a filled background.</summary>
    public bool Filled { get; init; }

    /// <summary>Counts the steps: "2/5".</summary>
    public bool Numbered { get; init; }

    /// <summary>Fills the space to the time, which then stands on the right side. Null: the time stands beside the titles.</summary>
    public char? Leader { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    internal string SignOf(WorkState state) => state switch
    {
        WorkState.Waiting => Waiting,
        WorkState.Running or WorkState.Paused => Running,
        WorkState.Done => Done,
        WorkState.Warning => Warning,
        WorkState.Failed => Failed,
        _ => Skipped,
    };
}

/// <summary>Built-in looks for a <see cref="TaskList"/>.</summary>
public static class TaskListStyles
{
    /// <summary>The default: a sign for every step, times and texts below each other.</summary>
    public static TaskListStyle Marks { get; } = new();

    /// <summary>Connected like the folders of a tree.</summary>
    public static TaskListStyle Tree { get; } = new() { Shape = TaskListShape.Tree, Done = "●", Failed = "✗", Waiting = "○", Skipped = "◌", Warning = "◆", Spinner = SpinnerStyles.Circle };

    /// <summary>A line goes down from step to step, with time and text below the title.</summary>
    public static TaskListStyle Timeline { get; } = new() { Shape = TaskListShape.Timeline, Done = "◆", Failed = "✗", Waiting = "◇", Skipped = "◇", Warning = "◆", Running = "◈" };

    /// <summary>A word on a filled background.</summary>
    public static TaskListStyle Pills { get; } = new()
    {
        Filled = true,
        Waiting = " WAIT ",
        Running = " WORK ",
        Done = " DONE ",
        Warning = " WARN ",
        Failed = " FAIL ",
        Skipped = " SKIP ",
    };

    /// <summary>Numbered, with dots up to the time on the right side.</summary>
    public static TaskListStyle Ledger { get; } = new() { Numbered = true, Leader = '·' };

    /// <summary>A list to tick off.</summary>
    public static TaskListStyle Checklist { get; } = new() { Around = ("[", "]"), Waiting = " ", Skipped = "-", Spinner = SpinnerStyles.Pulse };

    /// <summary>All steps in one row, for a short way through few steps.</summary>
    public static TaskListStyle Chain { get; } = new() { Shape = TaskListShape.Chain };

    /// <summary>ASCII characters only, like the start of a Linux computer.</summary>
    public static TaskListStyle Ascii { get; } = new()
    {
        Around = ("[", "]"),
        Waiting = "    ",
        Running = " .. ",
        Done = " ok ",
        Warning = "warn",
        Failed = "FAIL",
        Skipped = "skip",
        Ascii = true,
    };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<TaskListStyle> All { get; } = [Marks, Tree, Timeline, Pills, Ledger, Checklist, Chain, Ascii];
}
