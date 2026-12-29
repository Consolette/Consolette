namespace Consolette.Playground;

/// <summary>Lets a knob hand over all three signs of the end at once. The code that is shown has them one after the other.</summary>
internal static class EndIcons
{
    /// <summary>The ready-made ones: good, with a warning, with an error.</summary>
    public static IReadOnlyList<Option<string[]>> All { get; } =
        [Options.Icon("Usual"), Options.Icon("Emoji", "🎉", "🚧", "💥"), Options.Icon("Letters", "+", "?", "x"), Options.Icon("Words", "good", "slow", "bad")];

    public static void Signs(this LiveStatus status, string[] signs) => status.Signs(signs[0], signs[1], signs[2]);

    public static void Signs(this Progress progress, string[] signs) => progress.Signs(signs[0], signs[1], signs[2]);

    public static void Signs(this TaskList tasks, string[] signs) => tasks.Signs(signs[0], signs[1], signs[2]);
}
