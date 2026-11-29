using System.Text;
using Consolette.Rendering;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A single-select list with keyboard navigation and scrolling.
/// </summary>
public sealed class Select<T> : IFormInput where T : notnull
{
    private readonly IInputReader? _reader;
    private readonly List<T> _items = new();
    private int _selectedIndex = -1;
    private int _scrollOffset;
    private string _label = string.Empty;
    private Func<T, string>? _itemSelector;
    private int _maxVisibleItems = 10;
    private UiStyle _itemStyle = UiStyle.Plain;
    private UiStyle _selectedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true);
    private bool _focused;

    public T? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : default;
    public int SelectedIndex => _selectedIndex;
    public bool IsFocused => _focused;
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public int MaxVisibleItems { get => _maxVisibleItems; set => _maxVisibleItems = Math.Max(1, value); }

    /// <summary>Number of items added so far.</summary>
    public int ItemCount => _items.Count;

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public Select()
    {
    }

    public Select(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public Select<T> AddItems(IEnumerable<T> items)
    {
        _items.AddRange(items);
        if (_items.Count > 0 && _selectedIndex < 0)
        {
            _selectedIndex = 0;
        }
        return this;
    }

    public Select<T> WithLabel(string label)
    {
        Label = label;
        return this;
    }

    /// <summary>Chooses the display text for an item. Defaults to item.ToString().</summary>
    public Select<T> WithItemSelector(Func<T, string> selector)
    {
        _itemSelector = selector ?? throw new ArgumentNullException(nameof(selector));
        return this;
    }

    public Select<T> WithMaxVisibleItems(int maxVisibleItems)
    {
        MaxVisibleItems = maxVisibleItems;
        return this;
    }

    public Select<T> WithItemStyle(UiStyle style)
    {
        _itemStyle = style;
        return this;
    }

    public Select<T> WithSelectedStyle(UiStyle style)
    {
        _selectedStyle = style;
        return this;
    }

    public void Focus()
    {
        _focused = true;
    }

    public void Blur()
    {
        _focused = false;
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.UpArrow)
        {
            MoveUp();
        }
        else if (key.Key == ConsoleKey.DownArrow)
        {
            MoveDown();
        }
        else if (key.Key == ConsoleKey.Enter)
        {
            // Selection complete
        }
    }

    private void MoveUp()
    {
        if (_selectedIndex > 0)
        {
            _selectedIndex--;
            EnsureVisible();
        }
    }

    private void MoveDown()
    {
        if (_selectedIndex < _items.Count - 1)
        {
            _selectedIndex++;
            EnsureVisible();
        }
    }

    private void EnsureVisible()
    {
        if (_selectedIndex < _scrollOffset)
        {
            _scrollOffset = _selectedIndex;
        }
        else if (_selectedIndex >= _scrollOffset + MaxVisibleItems)
        {
            _scrollOffset = _selectedIndex - MaxVisibleItems + 1;
        }
    }

    /// <summary>The rows the list needs in this width: question and visible items.</summary>
    public int Rows(int width) =>
        (string.IsNullOrEmpty(Label) ? 0 : StyledText.Wrap(Label, width).Count) +
        Math.Min(MaxVisibleItems, _items.Count - _scrollOffset);

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        width = Math.Min(width, buffer.Width - x);
        if (width <= 0) return;

        int currentY = y;
        if (!string.IsNullOrEmpty(Label))
        {
            foreach (string line in StyledText.Wrap(Label, width))
            {
                buffer.WriteText(x, currentY++, line, ThemeManager.Current.MutedStyle);
            }
        }

        int visibleCount = Math.Min(MaxVisibleItems, _items.Count - _scrollOffset);
        for (int i = 0; i < visibleCount; i++)
        {
            int itemIndex = _scrollOffset + i;
            if (itemIndex >= _items.Count)
            {
                break;
            }

            T item = _items[itemIndex];
            string itemText = item is not null ? (_itemSelector?.Invoke(item) ?? item.ToString() ?? "(null)") : "(null)";

            bool isSelected = itemIndex == _selectedIndex;
            string prefix = isSelected ? "▶ " : "  ";
            UiStyle style = isSelected ? _selectedStyle : _itemStyle;

            int availableWidth = Math.Max(1, width - 2);
            if (CharacterWidth.Width(itemText) > availableWidth)
            {
                itemText = Truncate(itemText, availableWidth);
            }

            buffer.WriteText(x, currentY, prefix + itemText, style);
            currentY++;
        }
    }

    private static string Truncate(string text, int room)
    {
        // Keep whole runes; the last one becomes … when it does not fit.
        int used = 0;
        var result = new StringBuilder();
        foreach (Rune rune in text.EnumerateRunes())
        {
            int w = Math.Max(1, CharacterWidth.Width(rune));
            if (used + w > room - 1) break;
            result.Append(rune);
            used += w;
        }

        result.Append('…');
        return result.ToString();
    }

    /// <summary>
    /// Asks the user and returns the selected item. The field follows the size of the window. Enter accepts.
    /// </summary>
    public T? Ask(CancellationToken cancellationToken = default)
    {
        IInputReader reader = _reader ?? UI.CreateInteractiveReader();
        var region = new PromptRegion();
        Focus();
        while (true)
        {
            Draw(region);
            if (!region.WaitForKey(reader, cancellationToken)) continue;
            if (!reader.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (key.Key != ConsoleKey.Enter) HandleKey(key);
            else if (_selectedIndex >= 0 && _selectedIndex < _items.Count) break;
        }

        Blur();
        Draw(region);
        Console.Out.WriteLine();
        return SelectedItem;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, Rows(width));
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}