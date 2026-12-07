using System.Diagnostics.CodeAnalysis;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The front door of the library. Everything here writes or asks at once; for more control create the
/// component yourself and call <c>Print()</c>:
/// <code>
/// UI.Say($"Hello &lt;b&gt;{name}&lt;/&gt;!");
/// UI.Table(servers);
/// new Table("Name", "CPU").Row("api-1", 41.5).Style(TableStyles.Rounded).Print();
/// </code>
/// </summary>
public static partial class UI
{
    private static readonly StatusStyle Said = new() { Info = "i", Success = "✓", Warning = "!", Error = "✗", ColorMessage = true };
    private static readonly AsyncLocal<UiOutput?> Redirected = new();
    private static UiOutput _output = UiOutput.Console;

    /// <summary>The theme for everything: <c>UI.Theme = UiThemes.Nord</c>.</summary>
    public static UiTheme Theme
    {
        get => ThemeManager.Current;
        set => ThemeManager.Current = value;
    }

    /// <summary>The place where everything is written to. The console, if you do not change it.</summary>
    public static UiOutput Output
    {
        get => Redirected.Value ?? _output;
        set => _output = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Runs <paramref name="work"/> and returns what it wrote, instead of showing it.</summary>
    public static string Capture(Action work, int width = 80, ColorMode colors = ColorMode.None)
    {
        ArgumentNullException.ThrowIfNull(work);
        UiRecorder recorder = UiOutput.Record(width, colors);
        WriteTo(recorder, work);
        return recorder.Text;
    }

    /// <summary>Writes everything in <paramref name="work"/> to another place: <c>UI.WriteTo(UiOutput.Error, () => UI.Error("No connection"))</c>.</summary>
    public static void WriteTo(UiOutput output, Action work)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(work);
        UiOutput? before = Redirected.Value;
        Redirected.Value = output;
        try
        {
            work();
        }
        finally
        {
            Redirected.Value = before;
        }
    }

    // ------------------------------------------------------------------ text

    /// <summary>
    /// Writes a line with tags: <c>UI.Say($"&lt;success&gt;{count}&lt;/&gt; files copied")</c>. Tags are colors, tones
    /// (accent, success, warning, error, info, muted), b, i, u, s, dim, gradient and link=address; <c>&lt;/&gt;</c> ends the last one.
    /// The values in it are never read as tags, so a file name with "&lt;" is safe.
    /// </summary>
    public static void Say(MarkupText text) => Print(Markup(text));

    /// <summary>Writes a line with tags. Use <c>$"..."</c> for texts with values.</summary>
    public static void Say(string text) => Print(Markup(text));

    /// <summary>A text with tags, for every place that takes a text or a component.</summary>
    public static StyledLine Markup(MarkupText text) => new StyledLine(string.Empty).Markup(text);

    /// <summary>A text with tags, for every place that takes a text or a component.</summary>
    public static StyledLine Markup(string text) => new StyledLine(string.Empty).Markup(text);

    /// <summary>Starts a styled line that you build with .Text(), .Accent(), .Success(), etc.</summary>
    public static StyledLine Line(string text = "") => new(text);

    /// <summary>Writes a text as it is, without tags.</summary>
    public static void Write(string text) => Output.WriteLine(text);

    /// <summary>Writes a text in this style. A color is a style too: <c>UI.Write("hot", UiColor.Orange)</c>.</summary>
    public static void Write(string text, UiStyle style) => Print(new StyledLine(string.Empty).Styled(text, style));

    /// <summary>Says that something went well.</summary>
    public static void Ok(string message) => new StatusIndicator().Style(Said).Success(message).Print();

    /// <summary>Says that something went wrong.</summary>
    public static void Error(string message) => new StatusIndicator().Style(Said).Error(message).Print();

    /// <summary>Says that something needs attention.</summary>
    public static void Warn(string message) => new StatusIndicator().Style(Said).Warning(message).Print();

    /// <summary>Writes a heading.</summary>
    public static void Heading(string text) => Write(text, Theme.HeadingStyle);

    /// <summary>Writes a quiet line, for things of less importance.</summary>
    public static void Muted(string text) => Write(text, Theme.MutedStyle);

    /// <summary>Writes a line over the whole width, with or without a title.</summary>
    public static void Rule(string title = "") => new Rule(title).Print();

    // ------------------------------------------------------------------ components

    /// <summary>Shows any component, or a text, at the current position. Returns the number of rows.</summary>
    public static int Print(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        UiOutput output = Output;
        if (component is StyledLine line && !output.IsInteractive && output.Colors == ColorMode.None)
        {
            output.WriteLine(line.PlainText); // a log file has no width, so a sentence stays in one row
            return 1;
        }

        ScreenBuffer frame = component.Draw(output.Width);
        if (frame.Height > 0) output.WriteFrame(frame);
        return frame.Height;
    }

    /// <summary>Shows a list as a table: one row for every item, one column for every property.</summary>
    public static int Table<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items) =>
        Print(Consolette.Table.From(items));

    /// <summary>Shows rows as a table.</summary>
    public static int Table(string[] headers, IEnumerable<object?[]> rows) => Print(new Table(headers).Rows(rows));

    /// <summary>Shows a table.</summary>
    public static int Table(Table table) => Print(table);
}
