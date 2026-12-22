using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>Shows the part of a picture that fits, and says how much more there is. It keeps the row where the user is.</summary>
internal sealed class ScrolledView
{
    public int Row { get; set; }

    /// <summary>The picture in this many rows. <paramref name="hint"/> says how to see the rest.</summary>
    public UiComponent Show(ScreenBuffer content, int rows, string hint = "PgUp and PgDn")
    {
        if (content.Height <= rows) return new BufferView(content);
        rows = Math.Max(1, rows - 1);
        Row = Math.Clamp(Row, 0, content.Height - rows);
        return new BufferView(content, Row, rows).Above(UI.Line().Muted($"rows {Row + 1} to {Row + rows} of {content.Height}, {hint}").Shorten());
    }
}
