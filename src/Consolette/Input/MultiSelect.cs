using Consolette.Rendering;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A multi-select list with checkbox toggles and keyboard navigation.
/// </summary>
public sealed class MultiSelect<T> : IFormInput where T : notnull
{
    private readonly IInputReader? _reader;
    private readonly List<T> _items = new();
    private readonly HashSet<T> _selected = new();
    private int _cursorIndex;
    private int _scrollOffset;
    private string _label = string.Empty;
    private int _maxVisibleItems = 10;
    private UiStyle _itemStyle = UiStyle.Plain;
    private UiStyle _cursorStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private bool _focused;

    public IReadOnlyCollection<T> SelectedItems => _selected;
    public int CursorIndex => _cursorIndex;
    public bool IsFocused => _focused;
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public int MaxVisibleItems { get => _maxVisibleItems; set => _maxVisibleItems = Math.Max(1, value); }

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public MultiSelect()
    {
    }

    public MultiSelect(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public MultiSelect<T> AddItems(IEnumerable<T> items)
    {
        _items.AddRange(items);
        return this;
    }

    public MultiSelect<T> WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public MultiSelect<T> WithMaxVisibleItems(int maxVisibleItems)
    {
        MaxVisibleItems = maxVisibleItems;
        return this;
    }

    public MultiSelect<T> WithItemStyle(UiStyle style)
    {
        _itemStyle = style;
        return this;
    }

    public MultiSelect<T> WithCursorStyle(UiStyle style)
    {
        _cursorStyle = style;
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
        else if (key.Key == ConsoleKey.Spacebar || key.Key == ConsoleKey.Enter)
        {
            ToggleCurrent();
        }
    }

    private void MoveUp()
    {
        if (_cursorIndex > 0)
        {
            _cursorIndex--;
            EnsureVisible();
        }
    }

    private void MoveDown()
    {
        if (_cursorIndex < _items.Count - 1)
        {
            _cursorIndex++;
            EnsureVisible();
        }
    }

    private void EnsureVisible()
    {
        if (_cursorIndex < _scrollOffset)
        {
            _scrollOffset = _cursorIndex;
        }
        else if (_cursorIndex >= _scrollOffset + MaxVisibleItems)
        {
            _scrollOffset = _cursorIndex - MaxVisibleItems + 1;
        }
    }

    private void ToggleCurrent()
    {
        if (_cursorIndex >= 0 && _cursorIndex < _items.Count)
        {
            T item = _items[_cursorIndex];
            if (!_selected.Add(item))
            {
                _selected.Remove(item);
            }
        }
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        int currentY = y;
        if (!string.IsNullOrEmpty(Label))
        {
            buffer.WriteText(x, currentY, Label, ThemeManager.Current.MutedStyle);
            currentY++;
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
            string itemText = item?.ToString() ?? "(null)";
            
            int availableWidth = Math.Max(0, width - 6); // Leave space for checkbox and cursor
            if (itemText.Length > availableWidth)
            {
                itemText = itemText.Substring(0, availableWidth);
            }

            bool isSelected = item is not null && _selected.Contains(item);
            bool isCursor = itemIndex == _cursorIndex;
            string checkbox = isSelected ? "[✓]" : "[ ]";
            string prefix = isCursor ? "▶ " : "  ";
            UiStyle style = isCursor ? _cursorStyle : _itemStyle;
            
            buffer.WriteText(x, currentY, prefix + checkbox + " " + itemText, style);
            currentY++;
        }
    }

    /// <summary>The rows the list needs in this width: question and visible items.</summary>
    public int Rows(int width) =>
        (string.IsNullOrEmpty(Label) ? 0 : StyledText.Wrap(Label, width).Count) +
        Math.Min(MaxVisibleItems, _items.Count - _scrollOffset);

    /// <summary>
    /// Asks the user and returns the selected items. The field follows the size of the window. Enter accepts.
    /// </summary>
    public IReadOnlyCollection<T> Ask(CancellationToken cancellationToken = default)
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
            else break;
        }

        Blur();
        Draw(region);
        Console.Out.WriteLine();
        return SelectedItems;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, Rows(width));
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}