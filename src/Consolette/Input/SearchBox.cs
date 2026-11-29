using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

using Consolette.Layout;

namespace Consolette.Input;

/// <summary>
/// A search box with filtering and result highlighting.
/// </summary>
public sealed class SearchBox<T> : IFormInput where T : notnull
{
    private readonly TextBox _searchBox;
    private readonly IInputReader? _reader;
    private readonly List<T> _allItems = new();
    private readonly List<T> _filteredItems = new();
    private Func<T, string>? _searchTextSelector;
    private Action<List<T>>? _onFilterChanged;
    private int _selectedIndex = -1;
    private string _label = "Search";
    private bool _focused;

    public IReadOnlyList<T> FilteredItems => _filteredItems;
    public int SelectedIndex => _selectedIndex;
    public bool IsFocused => _focused;
    public string SearchText => _searchBox.Text;

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public SearchBox()
    {
        _searchBox = new TextBox()
            .WithPlaceholder("Type to search...")
            .WithLabel("");
    }

    public SearchBox(IInputReader reader)
    {
        _reader = reader;
        _searchBox = new TextBox(reader)
            .WithPlaceholder("Type to search...")
            .WithLabel("");
    }

    public SearchBox<T> WithLabel(string label)
    {
        _label = label;
        return this;
    }

    public SearchBox<T> WithSearchTextSelector(Func<T, string> selector)
    {
        _searchTextSelector = selector;
        return this;
    }

    public SearchBox<T> WithItems(IEnumerable<T> items)
    {
        _allItems.AddRange(items);
        _filteredItems.AddRange(_allItems);
        if (_filteredItems.Count > 0)
        {
            _selectedIndex = 0;
        }
        return this;
    }

    public SearchBox<T> OnFilterChanged(Action<List<T>> callback)
    {
        _onFilterChanged = callback;
        return this;
    }

    public void Focus()
    {
        _focused = true;
        _searchBox.Focus();
    }

    public void Blur()
    {
        _focused = false;
        _searchBox.Blur();
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.DownArrow && _selectedIndex < _filteredItems.Count - 1)
        {
            _selectedIndex++;
        }
        else if (key.Key == ConsoleKey.UpArrow && _selectedIndex > 0)
        {
            _selectedIndex--;
        }
        else
        {
            _searchBox.HandleKey(key);
            Filter();
        }
    }

    private void Filter()
    {
        string query = SearchText.Trim().ToLowerInvariant();
        
        if (string.IsNullOrEmpty(query))
        {
            _filteredItems.Clear();
            _filteredItems.AddRange(_allItems);
        }
        else
        {
            _filteredItems.Clear();
            foreach (T item in _allItems)
            {
                string searchText = _searchTextSelector is not null
                    ? _searchTextSelector(item)
                    : item.ToString() ?? string.Empty;
                if (searchText.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    _filteredItems.Add(item);
                }
            }
        }

        _selectedIndex = _filteredItems.Count > 0 ? 0 : -1;
        _onFilterChanged?.Invoke(_filteredItems);
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        int currentY = y;
        if (!string.IsNullOrEmpty(_label))
        {
            buffer.WriteText(x, currentY, _label, ThemeManager.Current.MutedStyle);
            currentY++;
        }

        _searchBox.Render(buffer, x, currentY, width);
        currentY++;

        // Render filtered results
        int maxResults = Math.Min(5, _filteredItems.Count);
        for (int i = 0; i < maxResults; i++)
        {
            int itemIndex = i;
            if (itemIndex >= _filteredItems.Count)
            {
                break;
            }

            T item = _filteredItems[itemIndex];
            string itemText = item?.ToString() ?? "(null)";
            
            int availableWidth = Math.Max(0, width - 4);
            if (itemText.Length > availableWidth)
            {
                itemText = itemText.Substring(0, availableWidth);
            }

            bool isSelected = itemIndex == _selectedIndex;
            string prefix = isSelected ? "▶ " : "  ";
            UiStyle style = isSelected 
                ? UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true)
                : UiStyle.Plain;
            
            buffer.WriteText(x, currentY, prefix + itemText, style);
            currentY++;
        }
    }

    /// <summary>The rows the field needs in this width: label, search box, results.</summary>
    public int Rows(int width)
    {
        int rows = 0;
        if (!string.IsNullOrEmpty(_label)) rows++;
        rows += _searchBox.Rows(width);
        int maxResults = Math.Min(5, _filteredItems.Count);
        rows += maxResults;
        return rows;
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
            else if (_selectedIndex >= 0 && _selectedIndex < _filteredItems.Count) break;
        }

        Blur();
        Draw(region);
        Console.Out.WriteLine();
        return _selectedIndex >= 0 && _selectedIndex < _filteredItems.Count
            ? _filteredItems[_selectedIndex]
            : default;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, Rows(width));
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}