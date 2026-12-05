using Consolette.Rendering;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// The common part of the components that are made of rows of text: a title, a largest width,
/// printing, measuring and drawing. A component only says which rows it has at a width.
/// It takes the width it gets, so it follows the window by itself.
/// </summary>
public abstract class UiBlock<TSelf> : IUiComponent, IRowSource where TSelf : UiBlock<TSelf>
{
    private int _maxWidth = int.MaxValue;

    private protected UiBlock()
    {
    }

    /// <summary>The title, or an empty text.</summary>
    private protected string TitleText { get; private set; } = string.Empty;

    /// <summary>True for components that put the title into their own frame or line.</summary>
    private protected virtual bool DrawsTitle => false;

    /// <summary>True when the chosen look must use only ASCII characters.</summary>
    private protected virtual bool IsAscii => false;

    /// <summary>The rows at this width.</summary>
    private protected abstract List<Row> Layout(int width, UiTheme theme);

    /// <summary>Sets the title.</summary>
    public TSelf Title(string title)
    {
        TitleText = title ?? string.Empty;
        return (TSelf)this;
    }

    /// <summary>Sets the largest width. Without it the component uses what it needs, at most the window.</summary>
    public TSelf Width(int columns)
    {
        _maxWidth = Math.Max(1, columns);
        return (TSelf)this;
    }

    /// <summary>Prints the component at the current position and returns the number of rows.</summary>
    public int Print()
    {
        UI.Print(this);
        return Measure(PromptRegion.WindowWidth()).Height;
    }

    List<Row> IRowSource.RowsFor(int width) => RowsFor(width);

    private List<Row> RowsFor(int width)
    {
        width = Math.Clamp(width, 1, _maxWidth);
        UiTheme theme = ThemeManager.Current;
        List<Row> rows = Layout(width, theme);
        if (TitleText.Length > 0 && !DrawsTitle) rows.InsertRange(0, Rows.Wrap(TitleText, theme.HeadingStyle, width));
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i].Cut(width);
            rows[i] = ascii ? [.. row.Select(s => new TextSegment(AsciiGlyphs.Map(s.Text), s.Style))] : row;
        }

        return rows;
    }

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        List<Row> rows = RowsFor(availableWidth);
        return (Rows.Widest(rows), rows.Count);
    }

    /// <summary>Draws the component into the rectangle and returns the rows used.</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, RowsFor(width), height);
    }
}
