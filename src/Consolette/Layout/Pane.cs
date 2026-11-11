using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// A pane is a rectangular region of the screen that can contain other controls.
/// </summary>
public sealed class Pane
{
    private string _title = string.Empty;
    private UiStyle _borderStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Muted);
    private UiStyle _titleStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true);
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

    public void Render(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (!ShowBorder || width < 2 || height < 1)
        {
            return;
        }

        // Top border
        if (ShowTitle && !string.IsNullOrEmpty(Title))
        {
            string titleText = " " + Title + " ";
            int titleWidth = CharacterWidth.Width(titleText);
            
            buffer.WriteText(x, y, "╭", _borderStyle);
            if (titleWidth < width - 2)
            {
                buffer.WriteCell(x + 1, y, '─', _borderStyle);
                // Write title in the middle-ish
                buffer.WriteText(x + 2, y, titleText, _titleStyle);
                int remaining = width - titleWidth - 4;
                if (remaining > 0)
                {
                    buffer.WriteText(x + 2 + titleWidth, y, new string('─', remaining), _borderStyle);
                }
            }
            buffer.WriteText(x + width - 1, y, "╮", _borderStyle);
        }
        else
        {
            buffer.WriteText(x, y, "╭" + new string('─', width - 2) + "╮", _borderStyle);
        }

        // Side borders
        for (int row = 1; row < height - 1; row++)
        {
            buffer.WriteCell(x, y + row, '│', _borderStyle);
            buffer.WriteCell(x + width - 1, y + row, '│', _borderStyle);
        }

        // Bottom border
        buffer.WriteText(x, y + height - 1, "╰" + new string('─', width - 2) + "╯", _borderStyle);
    }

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