using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// A tab bar for navigating between tabs.
/// </summary>
public sealed class TabBar
{
    private readonly List<string> _tabs = new();
    private int _selectedIndex;
    private UiStyle _tabStyle = UiStyle.Plain;
    private UiStyle _selectedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true);
    private UiStyle _borderStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Muted);

    public IReadOnlyList<string> Tabs => _tabs;
    public int SelectedIndex => _selectedIndex;

    public TabBar WithTabs(IEnumerable<string> tabs)
    {
        _tabs.AddRange(tabs);
        if (_tabs.Count > 0)
        {
            _selectedIndex = 0;
        }
        return this;
    }

    /// <summary>Selects the tab at <paramref name="index"/> (clamped).</summary>
    public TabBar Select(int index)
    {
        if (_tabs.Count > 0) _selectedIndex = Math.Clamp(index, 0, _tabs.Count - 1);
        return this;
    }

    public TabBar WithTabStyle(UiStyle style)
    {
        _tabStyle = style;
        return this;
    }

    public TabBar WithSelectedStyle(UiStyle style)
    {
        _selectedStyle = style;
        return this;
    }

    public TabBar WithBorderStyle(UiStyle style)
    {
        _borderStyle = style;
        return this;
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.LeftArrow && _selectedIndex > 0)
        {
            _selectedIndex--;
        }
        else if (key.Key == ConsoleKey.RightArrow && _selectedIndex < _tabs.Count - 1)
        {
            _selectedIndex++;
        }
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        int currentX = x;
        for (int i = 0; i < _tabs.Count; i++)
        {
            string tab = _tabs[i];
            int tabWidth = Text.CharacterWidth.Width(tab) + 2; // Padding

            if (currentX + tabWidth > x + width)
            {
                break; // No more space
            }

            bool isSelected = i == _selectedIndex;
            UiStyle style = isSelected ? _selectedStyle : _tabStyle;
            
            string displayTab = " " + tab + " ";
            buffer.WriteText(currentX, y, displayTab, style);
            
            currentX += tabWidth;
        }

        // Draw bottom border
        if (width > 0)
        {
            buffer.WriteText(x, y + 1, new string('─', width), _borderStyle);
        }
    }
}