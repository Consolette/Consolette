using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>
/// Real, interactive input controls: the user types in the text, password,
/// number and search boxes, chooses in Select and MultiSelect, and answers
/// Confirm. Tab / Shift+Tab move between controls; Esc goes back to the menu.
/// Each control gets the rows it really uses; the focused control is marked
/// with a ▸ and its current value is shown in a column on the right.
/// </summary>
public sealed class InputPage : ShowcasePage, IDisposable
{
    private const int ControlCount = 7;

    private readonly IInputReader _reader;
    private readonly List<IFormInput> _controls;
    private int _focusIndex;
    private int _firstVisible;
    private bool _ownsReader;

    private readonly TextBox _textBox;
    private readonly PasswordBox _passwordBox;
    private readonly NumberBox _numberBox;
    private readonly SearchBox<string> _searchBox;
    private readonly Select<string> _select;
    private readonly MultiSelect<string> _multiSelect;
    private readonly Confirm _confirm;

    public InputPage() : this(new TestInputReader(), ownsReader: true)
    {
    }

    /// <summary>Test constructor: build the page against a scripted reader.</summary>
    public InputPage(IInputReader reader) : this(reader, ownsReader: false)
    {
    }

    private InputPage(IInputReader reader, bool ownsReader)
    {
        _reader = reader;
        _ownsReader = ownsReader;

        _textBox = new TextBox(reader).WithLabel("Name").WithPlaceholder("Enter your name...");
        _passwordBox = new PasswordBox(reader).WithLabel("Secret").WithPlaceholder("Enter password...");
        _numberBox = new NumberBox(reader).WithLabel("Amount").WithMin(0).WithMax(100);
        _searchBox = new SearchBox<string>(reader).WithLabel("Find").WithItems(["tables", "charts", "trees", "input", "live"]);
        _select = new Select<string>(reader).WithLabel("Choose a framework").WithMaxVisibleItems(3);
        _select.AddItems(["ASP.NET Core", "Blazor", "Orleans", "MAUI", "Aspire"]);
        _multiSelect = new MultiSelect<string>(reader).WithLabel("Select features").WithMaxVisibleItems(3);
        _multiSelect.AddItems(["Tables", "Charts", "Trees", "Input", "Live updates"]);
        _confirm = new Confirm(reader).WithPrompt("Deploy to production?").WithDefaultToYes(true);

        _controls = [_textBox, _passwordBox, _numberBox, _searchBox, _select, _multiSelect, _confirm];
        FocusFirst();
    }

    public override string Name => "input";
    public override string Title => "Input Controls";
    public override string Description => "Real text boxes, selectors, and confirmations — try them";

    /// <summary>The control that currently has focus (first by default).</summary>
    public IFormInput Focused => _controls[_focusIndex];

    /// <summary>True when a control has the keyboard (typing q is a letter).</summary>
    public bool HasFocus => true;

    private void FocusFirst()
    {
        foreach (IFormInput control in _controls) control.Blur();
        _focusIndex = 0;
        _controls[0].Focus();
    }

    private void FocusNext(int direction)
    {
        _controls[_focusIndex].Blur();
        _focusIndex = (_focusIndex + direction + _controls.Count) % _controls.Count;
        _controls[_focusIndex].Focus();
    }

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Tab)
        {
            FocusNext((key.Modifiers & ConsoleModifiers.Shift) != 0 ? -1 : 1);
            return;
        }

        // Up/Down and letters go to the focused control.
        _controls[_focusIndex].HandleKey(key);
    }

    /// <summary>Esc: when a control has focus it keeps it (no global Esc here).</summary>
    public void ClearFocus() => FocusFirst();

    /// <summary>Rows a control really uses when rendered at (col, row).</summary>
    private int RowsUsed(int index, int fieldWidth) => index switch
    {
        0 => _textBox.Rows(fieldWidth),
        1 => _passwordBox.Rows(fieldWidth),
        2 => _numberBox.Rows(fieldWidth),
        3 => 2 + Math.Min(5, Math.Max(1, _searchBox.FilteredItems.Count)), // SearchBox + results
        4 => 1 + Math.Min(_select.MaxVisibleItems, Math.Max(1, _select.ItemCount)),
        5 => 1 + Math.Min(_multiSelect.MaxVisibleItems, Math.Max(1, _multiSelect.SelectedItems.Count > 0 ? _multiSelect.SelectedItems.Count : 3)),
        6 => 1, // Confirm: one line
        _ => 1,
    };

    private string ValueText(int index) => index switch
    {
        0 => _textBox.Text.Length == 0 ? "…" : $"{_textBox.Text.Length} chars",
        1 => _passwordBox.Text.Length == 0 ? "…" : $"{_passwordBox.Text.Length} chars",
        2 => _numberBox.Value.ToString(),
        3 => _searchBox.SearchText.Length == 0 ? "…" : $"\"{_searchBox.SearchText}\"",
        4 => _select.SelectedIndex >= 0 ? _select.SelectedIndex.ToString() : "…",
        5 => _multiSelect.SelectedItems.Count == 0 ? "…" : $"{_multiSelect.SelectedItems.Count} chosen",
        6 => _confirm.Result is bool b ? (b ? "yes" : "no") : "…",
        _ => "…",
    };

    public override bool IsTyping => true;

    public override UiComponent Draw(int width, int height)
    {
        var buffer = ScreenBuffer.Create(Math.Max(20, width), Math.Max(8, height));
        Render(buffer);
        return new BufferView(buffer);
    }

    private void Render(ScreenBuffer buffer)
    {
        UiTheme t = ThemeManager.Current;
        int col = 2;
        int row = 2;

        buffer.WriteText(1, 0, "input controls", t.HeadingStyle);

        int fieldWidth = Math.Min(60, Math.Max(20, buffer.Width - col - 30));
        int valueCol = col + fieldWidth + 3;

        // The list scrolls: the focused control is always on the screen. The
        // first visible control is remembered between frames so the page does
        // not jump back to the top when the user tabs down.
        int first = Math.Clamp(_firstVisible, 0, Math.Max(0, _controls.Count - 1));
        int bottom = buffer.Height - 1; // the hint line owns the last row

        // Scroll until the focused control fits (top first, then bottom).
        int top = first;
        int used = 0;
        while (top < _focusIndex && used + RowsUsed(top, fieldWidth) + 1 <= bottom - row)
        {
            used += RowsUsed(top, fieldWidth) + 1;
            top++;
        }

        used = 0;
        while (top > 0 && used + RowsUsed(_focusIndex, fieldWidth) > bottom - row)
        {
            used += RowsUsed(top - 1, fieldWidth) + 1;
            top--;
        }

        _firstVisible = top;
        int drawRow = row;
        for (int i = top; i < _controls.Count; i++)
        {
            if (drawRow + 1 >= bottom) break;

            bool focused = i == _focusIndex;
            // Focus marker in the left margin.
            if (focused)
            {
                buffer.WriteText(col - 1, drawRow, "▸", t.AccentStyle);
            }

            switch (i)
            {
                case 0:
                    _textBox.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 1:
                    _passwordBox.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 2:
                    _numberBox.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 3:
                    _searchBox.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 4:
                    _select.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 5:
                    _multiSelect.Render(buffer, col, drawRow, fieldWidth);
                    break;
                case 6:
                    _confirm.Render(buffer, col, drawRow, fieldWidth);
                    break;
            }

            string value = ValueText(i);
            if (valueCol + value.Length <= buffer.Width - 1)
            {
                buffer.WriteText(valueCol, drawRow, "→ " + value, focused ? t.AccentStyle : t.MutedStyle);
            }

            drawRow += RowsUsed(i, fieldWidth) + 1;
        }

        buffer.WriteText(1, buffer.Height - 1, "Tab focus  Space/Enter choose  y/n confirm  Esc back"[..Math.Min("Tab focus  Space/Enter choose  y/n confirm  Esc back".Length, buffer.Width - 2)], t.MutedStyle);
    }

    public void Dispose()
    {
        if (_ownsReader && _reader is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
