using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Input;
using Consolette.Theming;
using Consolette.Text;

namespace Consolette.Showcase;

/// <summary>
/// Real, interactive input controls: the user types in the text, password,
/// number and search boxes, chooses in Select and MultiSelect, and answers
/// Confirm. Tab / Shift+Tab move between controls; Esc goes back to the menu
/// when no control is focused.
/// </summary>
public sealed class InputPage : ShowcasePage, IDisposable
{
    private readonly IInputReader _reader;
    private readonly List<IFormInput> _controls;
    private int _focusIndex;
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
        _select.AddItems(["Apple", "Pear", "Plum", "Cherry", "Fig"]);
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

        // q quits only when no control is focused; with focus, q is a letter.
        if (key.Key == ConsoleKey.Q && (key.Modifiers & ConsoleModifiers.Control) == 0 && !HasFocus)
        {
            // The app handles plain q; nothing to do here.
            return;
        }

        // Up/Down and letters go to the focused control.
        _controls[_focusIndex].HandleKey(key);
    }

    /// <summary>Esc: when a control has focus it keeps it (no global Esc here).</summary>
    public void ClearFocus() => FocusFirst();

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, "input controls", t.HeadingStyle);
        row++;

        int fieldWidth = Math.Min(60, Math.Max(20, width - col - 2));

        // Text boxes
        _textBox.Render(buffer, col, row, fieldWidth);
        row += 2;
        _passwordBox.Render(buffer, col, row, fieldWidth);
        row += 2;
        _numberBox.Render(buffer, col, row, fieldWidth);
        row += 2;
        _searchBox.Render(buffer, col, row, fieldWidth);
        row += 2;

        // Current values beside the controls
        string values =
            $"name: {_textBox.Text.Length} chars   password: {_passwordBox.Text.Length} chars   " +
            $"amount: {_numberBox.Value}   find: {_searchBox.SearchText}";
        if (values.Length > width - col - 2) values = values[..(width - col - 2)];
        buffer.WriteText(col, row, values, t.MutedStyle);
        row += 2;

        // Select
        _select.Render(buffer, col, row, fieldWidth);
        row += Math.Min(_select.MaxVisibleItems, _select.ItemCount) + 1;

        // MultiSelect
        _multiSelect.Render(buffer, col, row, fieldWidth);
        string selected = _multiSelect.SelectedItems.Count > 0
            ? string.Join(", ", _multiSelect.SelectedItems)
            : "(none)";
        if (selected.Length > width - col - 2) selected = selected[..(width - col - 2)];
        buffer.WriteText(col, row, "selected: " + selected, t.MutedStyle);
        row += Math.Min(_multiSelect.MaxVisibleItems, 5) + 2;

        // Confirm
        _confirm.Render(buffer, col, row, fieldWidth);
        string confirmText = _confirm.Result is bool b ? (b ? "yes" : "no") : "…";
        buffer.WriteText(col + 2, row, "answered: " + confirmText, t.MutedStyle);

        WriteHints(buffer, "Tab focus  Space/Enter choose  y/n confirm  q quit  Esc back");
    }

    public void Dispose()
    {
        if (_ownsReader && _reader is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}