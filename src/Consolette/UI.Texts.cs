#define CONTRACTS_FULL // keeps [Pure] in the library: the rule CA1806 then says that a line was made and never printed
using System.Diagnostics.Contracts;
using System.Runtime.CompilerServices;

namespace Consolette;

// Texts. Everywhere a text is a StyledLine: a plain string is shown as it is, and in $"…" tags and formats work.
public static partial class UI
{
    /// <summary>
    /// Writes a line: <c>UI.Say($"&lt;success&gt;{count}&lt;/&gt; files copied")</c>. In <c>$"…"</c> tags are colors, tones
    /// (accent, success, warning, error, info, muted), b, i, u, s, dim, gradient and link=address; <c>&lt;/&gt;</c> ends the last one.
    /// The values in it are never read as tags, so a file name with "&lt;" is safe, and a text without the <c>$</c> is shown as it is.
    /// Numbers are short (1,234.5 and 0.0042), <c>{x:0.000}</c> or <c>{size:bytes}</c> says how; see <see cref="Text"/>.
    /// Without a text it writes an empty line.
    /// </summary>
    public static void Say(StyledLine? text = null) => Print(text ?? Line());

    /// <summary>Writes a line in this style. A color is a style too: <c>UI.Say("hot", UiColor.Orange)</c>.</summary>
    public static void Say(StyledLine text, UiStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        Print(text.In(style));
    }

    /// <summary>
    /// Writes a text and stays in the line, like <c>Console.Write</c>: <c>UI.Write("Copying ... "); UI.Say("done");</c>.
    /// A whole line comes with <see cref="Say(StyledLine?)"/>.
    /// </summary>
    public static void Write(StyledLine text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Output.Write(text);
    }

    /// <summary>
    /// Makes a text with tags out of a string that comes from a file or a setting. It does not print it: end with <c>.Print()</c>,
    /// or give it to a place that takes a text. In your own code <c>$"…"</c> is enough.
    /// A backslash before "&lt;" keeps a tag as text, and before ":" the name of an emoji: <c>UI.Markup(@"\&lt;b&gt; makes a text bold")</c>.
    /// </summary>
    [Pure]
    public static StyledLine Markup(string text) => new StyledLine(string.Empty).Markup(text);

    /// <summary>
    /// Makes a text with tags that you can keep in a variable: <c>var name = UI.Markup($"&lt;b&gt;{user}&lt;/&gt;");</c>.
    /// It does not print it: end with <c>.Print()</c>, or write it with <see cref="Say(StyledLine?)"/>.
    /// </summary>
    [Pure]
    [OverloadResolutionPriority(1)]
    public static StyledLine Markup(MarkupText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new StyledLine(text.Pieces());
    }

    /// <summary>
    /// Starts a text that you build with .Text(), .Accent(), .Success(), etc. It does not print it: end with <c>.Print()</c>,
    /// or write a line at once with <see cref="Say(StyledLine?)"/>.
    /// </summary>
    [Pure]
    public static StyledLine Line(StyledLine? text = null) => text is null ? new StyledLine(string.Empty) : text.Copy();

    /// <summary>Says that something went well.</summary>
    public static void Ok(StyledLine message) => new StatusIndicator().Style(Signs).Success(message).Print();

    /// <summary>Says that something went wrong.</summary>
    public static void Error(StyledLine message)
    {
        HasFailed(message.Plain());
        new StatusIndicator().Style(Signs).Error(message).Print();
    }

    /// <summary>Says that something needs attention.</summary>
    public static void Warn(StyledLine message) => new StatusIndicator().Style(Signs).Warning(message).Print();

    /// <summary>Gives a hint.</summary>
    public static void Info(StyledLine message) => new StatusIndicator().Style(Signs).Info(message).Print();

    /// <summary>Writes a heading.</summary>
    public static void Heading(StyledLine text) => Say(text, Theme.HeadingStyle);

    /// <summary>Writes a quiet line, for things of less importance.</summary>
    public static void Muted(StyledLine text) => Say(text, Theme.MutedStyle);

    /// <summary>Writes a line over the whole width, with or without a title.</summary>
    public static void Rule(StyledLine? title = null, RuleStyle? style = null) => new Rule(title).Style(style ?? RuleStyles.Line).Print();
}
