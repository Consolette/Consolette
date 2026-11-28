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
    private UiStyle _borderStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Muted);
    private UiStyle _titleStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true);
    private PaneStyle _style = PaneStyles.Rounded;
    private bool _showBorder = true;
    private bool _showTitle = true;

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

    /// <summary>Measures the size the pane wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        // A pane wants a fixed height (default 10) and the available width.
        return (availableWidth, 10);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        Render(buffer, x, y, width, height);
        return height;
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (!ShowBorder || width < 2 || height < 1)
        {
            return;
        }

        // Colors come from the active theme so presets follow light/dark themes.
        var theme = ThemeManager.Current;
        UiStyle borderStyle = _borderStyle.WithForeground(ResolveRole(_style.BorderRole, theme));
        UiStyle titleStyle = _titleStyle.WithForeground(ResolveRole(_style.TitleRole, theme));
        if (!_style.TitleNotBold)
        {
            titleStyle = titleStyle.WithBold(true);
        }

        // Top border
        if (ShowTitle && !string.IsNullOrEmpty(Title))
        {
            string titleText = " " + Title + " ";
            int titleWidth = CharacterWidth.Width(titleText);
            
            buffer.WriteText(x, y, _style.TopLeft.ToString(), borderStyle);
            if (titleWidth < width - 2)
            {
                buffer.WriteCell(x + 1, y, _style.Horizontal, borderStyle);
                // Write title in the middle-ish
                buffer.WriteText(x + 2, y, titleText, titleStyle);
                int remaining = width - titleWidth - 3;
                if (remaining > 0)
                {
                    buffer.WriteText(x + 2 + titleWidth, y, new string(_style.Horizontal, remaining), borderStyle);
                }
            }
            buffer.WriteText(x + width - 1, y, _style.TopRight.ToString(), borderStyle);
        }
        else
        {
            buffer.WriteText(x, y, _style.TopLeft.ToString() + new string(_style.Horizontal, width - 2) + _style.TopRight.ToString(), borderStyle);
        }

        // Side borders
        for (int row = 1; row < height - 1; row++)
        {
            buffer.WriteCell(x, y + row, _style.Vertical, borderStyle);
            buffer.WriteCell(x + width - 1, y + row, _style.Vertical, borderStyle);
        }

        // Bottom border
        buffer.WriteText(x, y + height - 1, _style.BottomLeft.ToString() + new string(_style.Horizontal, width - 2) + _style.BottomRight.ToString(), borderStyle);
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