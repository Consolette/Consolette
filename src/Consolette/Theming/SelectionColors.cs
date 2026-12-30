namespace Consolette;

/// <summary>Colors that can be read on the background of a selected row.</summary>
internal static class SelectionColors
{
    private const double Readable = 3.5, WellReadable = 4.5;

    [ThreadStatic]
    private static (UiStyle Style, UiTheme? Theme, ColorMode Colors, UiStyle Marked) _last; // it is asked for every letter

    /// <summary>
    /// The row on the background of a selection. A color that is hard to read there comes nearer to the text color. Parts that
    /// have their own background keep it.
    /// </summary>
    public static Row OnSelection(this Row row, UiTheme theme) =>
        [.. row.Select(part => part.Style.Background.Kind == ColorKind.None ? part with { Style = part.Style.OnSelection(theme) } : part)];

    /// <summary>The background of a marked text. A field can have a color of its own, so this one differs more from it than the one of a selected row.</summary>
    public static UiColor Marking(this UiTheme theme) => theme.Selection.Mix(theme.Accent, 0.25);

    /// <summary>
    /// The look of a marked text. With 16 colors the background of a selection can be the one of the window, and without colors there is none, so there
    /// the text is reversed.
    /// </summary>
    public static UiStyle AsMarked(this UiStyle style, UiTheme theme)
    {
        ColorMode colors = PlainText.Colors;
        if (_last.Theme == theme && _last.Style == style && _last.Colors == colors) return _last.Marked;
        UiStyle marked = style.Reverse(!style.IsReverse);
        if (colors is not (ColorMode.None or ColorMode.Ansi16) && theme.Selection.Kind == ColorKind.Rgb)
        {
            UiColor back = theme.Marking(), color = style.Foreground.Kind == ColorKind.None ? theme.Text : style.Foreground;
            marked = style.On(back).Color(UiTheme.Readable(color, back, theme.IsLight ? UiColor.Rgb(0, 0, 0) : UiColor.Rgb(255, 255, 255), WellReadable));
        }

        _last = (style, theme, colors, marked);
        return marked;
    }

    /// <summary>The style on the background of a selection.</summary>
    public static UiStyle OnSelection(this UiStyle style, UiTheme theme)
    {
        UiColor color = style.Foreground, back = theme.Selection;
        style = style.On(back);
        if (color.Kind == ColorKind.None || back.Kind == ColorKind.None || UiTheme.Contrast(color, back) >= Readable) return style;
        // A terminal with 16 colors has nothing between two of them, so there it is the text color at once.
        return style.Color(color.Kind == ColorKind.Ansi16 ? theme.Text : UiTheme.Readable(color, back, theme.Text, Readable));
    }
}
