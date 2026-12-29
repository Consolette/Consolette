namespace Consolette;

public sealed partial record SpinnerStyle
{
    /// <summary>
    /// A spinner from your own icons: signs, emoji, words or arrows. The speed fits to their number, and you can change it:
    /// <c>SpinnerStyle.From("◐", "◓", "◑", "◒") with { Interval = 120 }</c>. Everywhere where a spinner is, the icons can also be
    /// given directly: <c>status.Spinner("◐", "◓", "◑", "◒")</c>.
    /// </summary>
    public static SpinnerStyle From(params string[] frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        return new SpinnerStyle
        {
            Frames = [.. frames],
            // A word must stay long enough to be read. Few signs go slower, so that they do not flicker.
            Interval = Array.Exists(frames, HasWord) ? 600 : Math.Clamp(600 / Math.Max(1, frames.Length), 80, 200),
        };
    }

    /// <summary>
    /// True when the pictures need signs that this theme does not have: they would all become the same one, and nothing would move. ASCII
    /// characters and the words of any language are always there.
    /// </summary>
    internal bool IsLostIn(UiTheme theme) => theme.Glyphs == ThemeGlyphs.Ascii && !Ascii && !Array.Exists(Frames, HasWord) && !Array.TrueForAll(Frames, frame => System.Text.Ascii.IsValid(frame));

    private static bool HasWord(string? icon)
    {
        for (int i = 1; i < icon?.Length; i++)
        {
            if (char.IsLetter(icon[i - 1]) && char.IsLetter(icon[i])) return true;
        }

        return false;
    }
}
