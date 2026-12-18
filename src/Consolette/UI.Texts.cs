using System.Runtime.CompilerServices;

namespace Consolette;

// The one-line texts with tags. The same methods for a plain text are in UI.cs.
public static partial class UI
{
    /// <summary>Gives a hint. The text is shown as it is.</summary>
    public static void Info(string message) => new StatusIndicator().Style(Said).Info(message).Print();

    /// <summary>Gives a hint. The text has tags like in <see cref="Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static void Info(MarkupText message) => new StatusIndicator().Style(Said).Info(Markup(message)).Print();

    /// <summary>Says that something went well: <c>UI.Ok($"Saved to &lt;link={path}&gt;{name}&lt;/&gt;")</c>.</summary>
    [OverloadResolutionPriority(1)]
    public static void Ok(MarkupText message) => new StatusIndicator().Style(Said).Success(Markup(message)).Print();

    /// <summary>Says that something went wrong. The text has tags like in <see cref="Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static void Error(MarkupText message) => new StatusIndicator().Style(Said).Error(Markup(message)).Print();

    /// <summary>Says that something needs attention. The text has tags like in <see cref="Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static void Warn(MarkupText message) => new StatusIndicator().Style(Said).Warning(Markup(message)).Print();

    /// <summary>Writes a heading with tags.</summary>
    [OverloadResolutionPriority(1)]
    public static void Heading(MarkupText text) => PrintIn(Markup(text), Theme.HeadingStyle);

    /// <summary>Writes a quiet line with tags, for things of less importance.</summary>
    [OverloadResolutionPriority(1)]
    public static void Muted(MarkupText text) => PrintIn(Markup(text), Theme.MutedStyle);

    /// <summary>Writes a line over the whole width with a title that has tags.</summary>
    [OverloadResolutionPriority(1)]
    public static void Rule(MarkupText title, RuleStyle? style = null) => new Rule(Markup(title)).Style(style ?? RuleStyles.Line).Print();

    /// <summary>The parts without a color of their own get this style.</summary>
    private static void PrintIn(StyledLine line, UiStyle style) => Print(line.In(style));
}
