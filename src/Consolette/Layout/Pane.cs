using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// A pane is a rectangular region of the screen that can contain other controls.
/// </summary>
public sealed class Pane : IUiComponent
{
    private string _title = string.Empty;
    private UiStyle? _borderStyle; // null: the color of the preset and the theme
    private UiStyle? _titleStyle;
    private PaneStyle _style = PaneStyles.Rounded;
    private bool _showBorder = true;
    private bool _showTitle = true;
    private IUiComponent? _content;
    private string? _textContent;

    public string Title { get => _title; set => _title = value ?? string.Empty; }
    public bool ShowBorder { get => _showBorder; set => _showBorder = value; }
    public bool ShowTitle { get => _showTitle; set => _showTitle = value; }

    public Pane WithTitle(string title)
    {
        Title = title;
        return this;
    }

    public Pane WithBorder(bool showBorder = true)
    {
        ShowBorder = showBorder;
        return this;
    }

    public Pane WithTitleStyle(UiStyle style)
    {
        _titleStyle = style;
        return this;
    }

    public Pane WithBorderStyle(UiStyle style)
    {
        _borderStyle = style;
        return this;
    }

    /// <summary>Applies a <see cref="PaneStyle"/> preset (border glyphs and theme colors).</summary>
    public Pane WithStyle(PaneStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _style = style;
        return this;
    }

    /// <summary>Sets the content of the pane to another component.</summary>
    public Pane WithContent(IUiComponent content)
    {
        _content = content;
        _textContent = null;
        return this;
    }

    /// <summary>Sets the content of the pane to a string (rendered as plain text).</summary>
    public Pane WithContent(string text)
    {
        _textContent = text;
        _content = null;
        return this;
    }

    /// <summary>Measures the size the pane wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        if (_content is null && string.IsNullOrEmpty(_textContent))
        {
            // A pane without content wants a fixed height (default 10) and the available width.
            return (availableWidth, 10);
        }

        // With content, measure it and add space for the border and the space beside it.
        int border = ShowBorder ? 2 : 0;
        int sides = border + 2 * SideSpace(availableWidth);
        int contentWidth = Math.Max(1, availableWidth - sides);
        var (width, height) = _content?.Measure(contentWidth) ?? TextLayout.SizeOf(LayoutText(contentWidth));
        // The title needs its place too, so a short text does not shorten it.
        int title = ShowBorder && ShowTitle && Title.Length > 0 ? CharacterWidth.Width(Title) + 5 : 0;
        return (Math.Min(availableWidth, Math.Max(width + sides, title)), height + border);
    }

    /// <summary>One empty column between the border and the content, when there is room for it.</summary>
    private int SideSpace(int width) => ShowBorder && width >= 8 ? 1 : 0;

    private List<List<TextSegment>> LayoutText(int width)
        => TextLayout.Wrap([new TextSegment(_textContent ?? string.Empty, ThemeManager.Current.TextStyle)], width);

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        Render(buffer, x, y, width, height);
        return height;
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (width < 1 || height < 1) return;
        if (ShowBorder && width >= 2) RenderBorder(buffer, x, y, width, height);

        var (cx, cy, cw, ch) = GetContentArea(x, y, width, height);
        if (cw < 1 || ch < 1) return;
        cx += SideSpace(width);
        cw -= 2 * SideSpace(width);
        if (_content is not null) _content.RenderComponent(buffer, cx, cy, cw, ch);
        else if (!string.IsNullOrEmpty(_textContent)) TextLayout.Draw(buffer, cx, cy, LayoutText(cw), ch);
    }

    private void RenderBorder(ScreenBuffer buffer, int x, int y, int width, int height)
    {

        // Colors come from the active theme so presets follow light/dark themes.
        var theme = ThemeManager.Current;
        UiStyle borderStyle = _borderStyle ?? UiStyle.Plain.WithForeground(ResolveRole(_style.BorderRole, theme));
        UiStyle titleStyle = _titleStyle ?? UiStyle.Plain.WithForeground(ResolveRole(_style.TitleRole, theme)).WithBold(!_style.TitleNotBold);

        // Top border: the line first, then the title on it. A title that is too long is shortened.
        buffer.WriteText(x, y, _style.TopLeft.ToString() + new string(_style.Horizontal, width - 2) + _style.TopRight.ToString(), borderStyle);
        string title = ShowTitle ? Shorten(Title, width - 5) : string.Empty;
        if (title.Length > 0) buffer.WriteText(x + 2, y, " " + title + " ", titleStyle);

        // Side borders
        for (int row = 1; row < height - 1; row++)
        {
            buffer.WriteCell(x, y + row, _style.Vertical, borderStyle);
            buffer.WriteCell(x + width - 1, y + row, _style.Vertical, borderStyle);
        }

        // Bottom border
        buffer.WriteText(x, y + height - 1, _style.BottomLeft.ToString() + new string(_style.Horizontal, width - 2) + _style.BottomRight.ToString(), borderStyle);
    }

    private static string Shorten(string text, int width)
    {
        if (width < 1) return string.Empty;
        if (CharacterWidth.Width(text) <= width) return text;
        while (text.Length > 0 && CharacterWidth.Width(text) > width - 1) text = text[..^1];
        return text.TrimEnd() + "…";
    }

    private static UiColor ResolveRole(PaneColorRole role, UiTheme theme) => role switch
    {
        PaneColorRole.Accent => theme.Accent,
        PaneColorRole.Success => theme.Success,
        PaneColorRole.Warning => theme.Warning,
        PaneColorRole.Error => theme.Error,
        _ => theme.Muted,
    };

    public (int ContentX, int ContentY, int ContentWidth, int ContentHeight) GetContentArea(int x, int y, int width, int height)
    {
        if (!ShowBorder)
        {
            return (x, y, width, height);
        }

        int contentX = x + 1;
        int contentY = y + 1;
        int contentWidth = width - 2;
        int contentHeight = height - 2;

        return (contentX, contentY, contentWidth, contentHeight);
    }
}
