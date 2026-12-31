namespace Consolette;

/// <summary>A theme in a terminal with only 16 colors.</summary>
internal static class SixteenColors
{
    private const byte Black = 0, Blue = 4, Silver = 7, Gray = 8, White = 15, Light = 8;

    /// <summary>
    /// The same theme, made of the 16 colors as <see cref="UiThemes.Classic"/> is. Nothing is between two of them, so a color that was made for its background
    /// could become the background itself. Here a selected row is blue or light gray, and the components see at once what can be read on it.
    /// </summary>
    public static UiTheme Of(UiTheme theme)
    {
        if (theme.Text.Kind != ColorKind.Rgb) return theme; // it is made of them
        bool light = theme.IsLight;
        UiColor text = Of(theme.Text, light), muted = Of(theme.Muted, light), border = theme.Border.Adapt(ColorMode.Ansi16), page = UiColor.Ansi16(light ? White : Black);
        if (IsGray(text)) text = UiColor.Ansi16(light ? Black : text.Index == White ? White : Silver);
        if (IsGray(muted)) muted = UiColor.Ansi16(Gray);
        else if (muted == text) muted = UiColor.Ansi16((byte)(text.Index ^ Light)); // a theme with one hue
        UiColor error = Of(theme.Error, light), warning = Of(theme.Warning, light), success = Of(theme.Success, light), info = Of(theme.Info, light);
        if (!IsGray(error))
        {
            // What has become gray, or the same as another one, gets the usual color of its meaning. Only a theme of grays has no colors here either.
            if (IsGray(warning) || warning == error) warning = Of(UiThemes.Classic.Warning, light);
            if (IsGray(success) || success == error || success == warning) success = Of(UiThemes.Classic.Success, light);
            if (IsGray(info)) info = Of(UiThemes.Classic.Info, light);
        }

        return theme with
        {
            Accent = Of(theme.Accent, light),
            Secondary = Of(theme.Secondary, light),
            Success = success,
            Warning = warning,
            Error = error,
            Info = info,
            Text = text,
            Muted = muted,
            Border = IsGray(border) ? UiColor.Ansi16(Gray) : border,
            Background = theme.Background.Kind == ColorKind.None ? UiColor.None : page,
            Surface = page,
            Selection = UiColor.Ansi16(light ? Silver : Blue),
            Series = Series(theme.Series, light),
        };
    }

    /// <summary>The color with the same hue: the dark one of two on a light page and the light one on a dark page, so that it can be read.</summary>
    private static UiColor Of(UiColor color, bool light)
    {
        UiColor one = color.Adapt(ColorMode.Ansi16);
        return IsGray(one) ? one : UiColor.Ansi16((byte)(light ? one.Index % Light : one.Index | Light));
    }

    private static bool IsGray(UiColor color) => color.Index is Black or Silver or Gray or White;

    /// <summary>
    /// Two series that have become the same color could not be told apart, so the colors that nobody has yet come after the others. A gray looks as if
    /// it was not important, so it is the last one.
    /// </summary>
    private static List<UiColor> Series(IReadOnlyList<UiColor> all, bool light)
    {
        List<UiColor> series = [], grays = [];
        foreach (UiColor color in all) Add(color);
        if (series.Count > 0)
        {
            foreach (UiColor color in UiThemes.Classic.Series) Add(color);
        }

        series.AddRange(grays);
        return series;

        void Add(UiColor color)
        {
            UiColor one = Of(color, light);
            List<UiColor> place = IsGray(one) ? grays : series;
            if (!place.Contains(one)) place.Add(one);
        }
    }
}
