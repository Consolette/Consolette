namespace Consolette;

/// <summary>The look of an <see cref="ExceptionView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ExceptionStyle
{
    /// <summary>A frame around the error, with the type as its title, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Bar { get; init; }

    /// <summary>The type of the error stands above the message, on a filled background.</summary>
    public bool Label { get; init; }

    /// <summary>The way of the program from its start down to the error.</summary>
    public bool Steps { get; init; }

    /// <summary>One row for every error.</summary>
    public bool OneLine { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for an <see cref="ExceptionView"/>.</summary>
public static class ExceptionStyles
{
    /// <summary>Message, type and places. The default.</summary>
    public static ExceptionStyle Clean { get; } = new();

    /// <summary>A rounded frame in the color of errors.</summary>
    public static ExceptionStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A bar on the left.</summary>
    public static ExceptionStyle Bar { get; } = new() { Bar = '┃' };

    /// <summary>The type as a filled label above the message.</summary>
    public static ExceptionStyle Label { get; } = new() { Label = true };

    /// <summary>The way of the program from its start down to the error.</summary>
    public static ExceptionStyle Steps { get; } = new() { Steps = true };

    /// <summary>One row for every error, for logs.</summary>
    public static ExceptionStyle OneLine { get; } = new() { OneLine = true };

    /// <summary>ASCII characters only.</summary>
    public static ExceptionStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ExceptionStyle> All { get; } = [Clean, Pane, Bar, Label, Steps, OneLine, Ascii];
}
