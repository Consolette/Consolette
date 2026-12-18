using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>A message that must not be overlooked: a note, a tip, a success, a warning or an error.</summary>
public sealed partial class Callout : UiBlock<Callout>
{
    private readonly Tone _tone;
    private readonly string _glyph;
    private readonly List<UiComponent> _content = [];
    private CalloutStyle _style = CalloutStyles.Bar;

    private Callout(Tone tone, string glyph, string title, StyledLine text)
    {
        _tone = tone;
        _glyph = glyph;
        Title(title);
        if (text.PlainText.Length > 0) Add(text);
    }

    /// <summary>Something the reader should know.</summary>
    public static Callout Info(string text = "") => new(Tone.Accent, "i", "Info", text);

    /// <summary>Something the reader should know. The text has tags like in <see cref="UI.Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static Callout Info(MarkupText text) => new(Tone.Accent, "i", "Info", UI.Markup(text));

    /// <summary>Something that makes the work easier.</summary>
    public static Callout Tip(string text = "") => new(Tone.Default, "★", "Tip", text);

    /// <summary>Something that makes the work easier. The text has tags like in <see cref="UI.Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static Callout Tip(MarkupText text) => new(Tone.Default, "★", "Tip", UI.Markup(text));

    /// <summary>Something that worked.</summary>
    public static Callout Success(string text = "") => new(Tone.Success, "✓", "Done", text);

    /// <summary>Something that worked. The text has tags like in <see cref="UI.Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static Callout Success(MarkupText text) => new(Tone.Success, "✓", "Done", UI.Markup(text));

    /// <summary>Something that can become a problem.</summary>
    public static Callout Warning(string text = "") => new(Tone.Warning, "!", "Warning", text);

    /// <summary>Something that can become a problem. The text has tags like in <see cref="UI.Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static Callout Warning(MarkupText text) => new(Tone.Warning, "!", "Warning", UI.Markup(text));

    /// <summary>Something that went wrong.</summary>
    public static Callout Error(string text = "") => new(Tone.Error, "✗", "Error", text);

    /// <summary>Something that went wrong. The text has tags like in <see cref="UI.Say(MarkupText)"/>.</summary>
    [OverloadResolutionPriority(1)]
    public static Callout Error(MarkupText text) => new(Tone.Error, "✗", "Error", UI.Markup(text));

    /// <summary>Adds a paragraph.</summary>
    public Callout Add(string text) => Add(UI.Line(text));

    /// <summary>Adds any component, for example a table with the details.</summary>
    public Callout Add(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        _content.Add(component);
        return this;
    }

    /// <summary>Applies a preset from <see cref="CalloutStyles"/>.</summary>
    public Callout Style(CalloutStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        var color = _tone.Style(theme);
        Row head = RowKit.Of(_glyph + " ", color.WithBold()).Put(TitleRow(theme, color.WithBold()));

        if (_style.Frame is { } frame)
        {
            List<Row> inside = Content(width - 4);
            int needed = Math.Max(RowKit.Widest(inside) + 4, head.Columns() + 6);
            return RowKit.Frame(inside, Math.Min(width, needed), frame, color, theme, head);
        }

        if (_style.Rules is { } rule)
        {
            List<Row> inside = Content(width);
            int needed = Math.Min(width, Math.Max(RowKit.Widest(inside), head.Columns() + 6));
            Row top = RowKit.Of(RowKit.Repeat(rule, 2) + " ", color).Put(head).Put(" ", color);
            return [top.Put(RowKit.Repeat(rule, needed - top.Columns()), color), .. inside, RowKit.Of(RowKit.Repeat(rule, needed), color)];
        }

        string side = _style.Side is { } bar ? bar + " " : string.Empty;
        if (_style.OneLine)
        {
            // The sign, then the text beside it. No title.
            List<Row> inside = Content(width - 2);
            return [.. inside.Select((row, i) => RowKit.Of(i == 0 ? _glyph + " " : "  ", color.WithBold()).Put(row))];
        }

        var rows = new List<Row> { RowKit.Of(side, color).Put(head) };
        rows.AddRange(Content(width - side.Length).Select(row => RowKit.Of(side, color).Put(row)));
        return rows;
    }

    private List<Row> Content(int width) => [.. _content.SelectMany(c => c.RowsFor(Math.Max(1, width)))];
}

/// <summary>The look of a <see cref="Callout"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record CalloutStyle
{
    /// <summary>A bar on the left side, or null.</summary>
    public char? Side { get; init; }

    /// <summary>A frame around the message, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Lines above and below, or null.</summary>
    public char? Rules { get; init; }

    /// <summary>Only the sign and the text, without the title.</summary>
    public bool OneLine { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Callout"/>.</summary>
public static class CalloutStyles
{
    /// <summary>A bar on the left. The default.</summary>
    public static CalloutStyle Bar { get; } = new() { Side = '┃' };

    /// <summary>A thick bar on the left.</summary>
    public static CalloutStyle HeavyBar { get; } = new() { Side = '█' };

    /// <summary>A rounded frame.</summary>
    public static CalloutStyle Box { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A double frame, for the most important message.</summary>
    public static CalloutStyle Double { get; } = new() { Frame = PaneStyles.Double };

    /// <summary>A line above and below.</summary>
    public static CalloutStyle Lines { get; } = new() { Rules = '─' };

    /// <summary>Only the sign and the text.</summary>
    public static CalloutStyle Quiet { get; } = new() { OneLine = true };

    /// <summary>ASCII characters only.</summary>
    public static CalloutStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<CalloutStyle> All { get; } = [Bar, HeavyBar, Box, Double, Lines, Quiet, Ascii];
}
