namespace Consolette.Showcase;

/// <summary>One line of a list to choose from. The selected one has a mark and a band.</summary>
internal static class ListLine
{
    public static StyledLine Of(string text, bool selected, int width)
    {
        text = (selected ? "▶ " : "  ") + text;
        text = text.Length > width ? text[..Math.Max(1, width - 1)] + "…" : text.PadRight(width);
        return (selected ? UI.Line().Styled(text, UI.Theme.AccentStyle.On(UI.Theme.Selection)) : UI.Line(text)).Shorten();
    }
}
