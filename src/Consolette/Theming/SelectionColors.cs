namespace Consolette;

/// <summary>Colors that can be read on the background of a selected row.</summary>
internal static class SelectionColors
{
    private const double Readable = 3.5;

    /// <summary>
    /// The row on the background of a selection. A color that is hard to read there comes nearer to the text color. Parts that
    /// have their own background keep it.
    /// </summary>
    public static Row OnSelection(this Row row, UiTheme theme) =>
        [.. row.Select(part => part.Style.Background.Kind == ColorKind.None ? part with { Style = part.Style.OnSelection(theme) } : part)];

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
