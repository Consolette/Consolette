using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// A tab bar for navigating between tabs.
/// </summary>
public sealed class TabBar : IUiComponent
{
    private readonly List<string> _tabs = new();
    private int _selectedIndex;
    private UiStyle _tabStyle = UiStyle.Plain;
    private UiStyle _selectedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true);
    private UiStyle _borderStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Muted);
    private TabBarStyle _style = TabBarStyles.Default;
    private bool _userSetTabStyle;
    private bool _userSetSelectedStyle;
    private bool _userSetBorderStyle;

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
        _userSetTabStyle = true;
        return this;
    }

    public TabBar WithSelectedStyle(UiStyle style)
    {
        _selectedStyle = style;
        _userSetSelectedStyle = true;
        return this;
    }

    public TabBar WithBorderStyle(UiStyle style)
    {
        _borderStyle = style;
        _userSetBorderStyle = true;
        return this;
    }

    /// <summary>Applies a <see cref="TabBarStyle"/> preset (separators, marks, theme colors).</summary>
    public TabBar WithStyle(TabBarStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _style = style;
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

    /// <summary>Measures the size the tab bar wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        return (availableWidth, 2);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Region.Draw(buffer, x, y, width, height, part =>
        {
            Render(part, 0, 0, part.Width);
            return 2;
        });
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        // Colors come from the active theme so presets follow light/dark themes.
        // A user-set style (via WithTabStyle, WithSelectedStyle, WithBorderStyle) wins over the preset.
        var theme = ThemeManager.Current;
        UiStyle tabStyle = _userSetTabStyle ? _tabStyle : _tabStyle.WithForeground(ResolveRole(_style.TabRole, theme));
        UiStyle selectedStyle = _userSetSelectedStyle ? _selectedStyle : _selectedStyle.WithForeground(ResolveRole(_style.SelectedRole, theme));
        UiStyle borderStyle = _userSetBorderStyle ? _borderStyle : _borderStyle.WithForeground(ResolveRole(_style.BorderRole, theme));

        int currentX = x;
        for (int i = 0; i < _tabs.Count; i++)
        {
            string tab = _tabs[i];
            bool isSelected = i == _selectedIndex;

            string displayTab = " " + tab + " ";
            if (isSelected)
            {
                displayTab = (_style.SelectedPrefix ?? string.Empty) + displayTab + (_style.SelectedSuffix ?? string.Empty);
            }

            int tabWidth = Text.CharacterWidth.Width(displayTab);
            if (currentX + tabWidth > x + width)
            {
                break; // No more space
            }

            buffer.WriteText(currentX, y, displayTab, isSelected ? selectedStyle : tabStyle);
            currentX += tabWidth;

            if (_style.Separator is not null && i < _tabs.Count - 1)
            {
                int sepWidth = Text.CharacterWidth.Width(_style.Separator);
                if (currentX + sepWidth > x + width)
                {
                    break;
                }

                buffer.WriteText(currentX, y, _style.Separator, tabStyle);
                currentX += sepWidth;
            }
        }

        // Draw bottom border
        if (width > 0)
        {
            char line = _style.Ascii ? '-' : '─';
            buffer.WriteText(x, y + 1, new string(line, width), borderStyle);
        }
    }

    private static UiColor ResolveRole(TabColorRole role, UiTheme theme) => role switch
    {
        TabColorRole.Accent => theme.Accent,
        TabColorRole.Success => theme.Success,
        TabColorRole.Warning => theme.Warning,
        TabColorRole.Error => theme.Error,
        _ => theme.Muted,
    };
}