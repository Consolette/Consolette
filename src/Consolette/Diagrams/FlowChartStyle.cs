namespace Consolette;

/// <summary>The look of a <see cref="FlowChart"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record FlowChartStyle
{
    /// <summary>The line around a box, or <see cref="LineKind.None"/>.</summary>
    public LineKind Frame { get; init; } = LineKind.Light;

    /// <summary>The boxes are filled with their color and have no line around them.</summary>
    public bool Filled { get; init; }

    /// <summary>The lines between the boxes.</summary>
    public LineKind Line { get; init; } = LineKind.Light;

    /// <summary>Round corners of thin lines.</summary>
    public bool Round { get; init; } = true;

    /// <summary>The arrows to the right, down, to the left and up.</summary>
    public string Arrows { get; init; } = "▶▼◀▲";

    /// <summary>The colors of the boxes: by their shape, one for each, or flowing from the first to the last one.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    internal FlowSpace Space => Filled ? new FlowSpace(0, 1, 2) : Frame == LineKind.None ? new FlowSpace(0, 0, 1) : new FlowSpace(1, 1, 1);
}

/// <summary>Ready-made looks for a <see cref="FlowChart"/>.</summary>
public static class FlowChartStyles
{
    /// <summary>Boxes with round corners and thin lines. The default.</summary>
    public static FlowChartStyle Rounded { get; } = new();

    /// <summary>Every box and its lines have a color of their own.</summary>
    public static FlowChartStyle Colorful { get; } = new() { Paint = ChartPaint.Colorful, Frame = LineKind.Heavy, Round = false };

    /// <summary>Filled boxes without a line around them.</summary>
    public static FlowChartStyle Blocks { get; } = new() { Filled = true };

    /// <summary>Filled boxes, and the color flows from the first to the last one.</summary>
    public static FlowChartStyle Gradient { get; } = new() { Filled = true, Paint = ChartPaint.Gradient, Line = LineKind.Heavy };

    /// <summary>Boxes with double lines.</summary>
    public static FlowChartStyle Double { get; } = new() { Frame = LineKind.Double, Round = false };

    /// <summary>Dashed boxes and dotted lines, like a first idea.</summary>
    public static FlowChartStyle Sketch { get; } = new() { Frame = LineKind.Dashed, Line = LineKind.Dotted, Arrows = "▷▽◁△" };

    /// <summary>Only the names and the arrows, one row for each.</summary>
    public static FlowChartStyle Slim { get; } = new() { Frame = LineKind.None };

    /// <summary>ASCII characters only.</summary>
    public static FlowChartStyle Ascii { get; } = new() { Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<FlowChartStyle> All { get; } = [Rounded, Colorful, Blocks, Gradient, Double, Sketch, Slim, Ascii];
}
