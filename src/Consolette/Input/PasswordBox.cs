using System.Text;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A password input field that masks characters.
/// </summary>
public sealed class PasswordBox : IFormInput
{
    private readonly StringBuilder _text = new();
    private readonly IInputReader? _reader;
    private int _cursorPosition;
    private int _scroll;
    private char _maskChar = '•';
    private string _placeholder = string.Empty;
    private string _label = string.Empty;
    private UiStyle _style = UiStyle.Plain;
    private UiStyle _focusedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private bool _focused;

    public string Text => _text.ToString();
    public int CursorPosition => _cursorPosition;
    public bool IsFocused => _focused;
    public char MaskChar { get => _maskChar; set => _maskChar = value; }
    public string Placeholder { get => _placeholder; set => _placeholder = value ?? string.Empty; }
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public int MaxLength { get; set; } = int.MaxValue;

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public PasswordBox()
    {
    }

    public PasswordBox(IInputReader reader)
    {
        _reader = reader;
    }

    public PasswordBox WithMaskChar(char maskChar)
    {
        MaskChar = maskChar;
        return this;
    }

    public PasswordBox WithPlaceholder(string placeholder)
    {
        Placeholder = placeholder;
        return this;
    }

    public PasswordBox WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public PasswordBox WithStyle(UiStyle style)
    {
        _style = style;
        return this;
    }

    public PasswordBox WithFocusedStyle(UiStyle style)
    {
        _focusedStyle = style;
        return this;
    }

    public PasswordBox WithMaxLength(int maxLength)
    {
        MaxLength = maxLength;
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
        if (key.KeyChar >= ' ' && key.KeyChar != '\x7f')
        {
            Insert(key.KeyChar);
        }
        else
        {
            switch (key.Key)
            {
                case ConsoleKey.Backspace:
                    Backspace();
                    break;
                case ConsoleKey.Delete:
                    Delete();
                    break;
                case ConsoleKey.LeftArrow:
                    MoveCursorLeft();
                    break;
                case ConsoleKey.RightArrow:
                    MoveCursorRight();
                    break;
                case ConsoleKey.Home:
                    MoveCursorTo(0);
                    break;
                case ConsoleKey.End:
                    MoveCursorTo(_text.Length);
                    break;
            }
        }
    }

    private void Insert(char c)
    {
        if (_text.Length >= MaxLength)
        {
            return;
        }

        _text.Insert(_cursorPosition, c);
        _cursorPosition++;
    }

    private void Backspace()
    {
        if (_cursorPosition > 0)
        {
            _cursorPosition--;
            _text.Remove(_cursorPosition, 1);
        }
    }

    private void Delete()
    {
        if (_cursorPosition < _text.Length)
        {
            _text.Remove(_cursorPosition, 1);
        }
    }

    private void MoveCursorLeft()
    {
        if (_cursorPosition > 0)
        {
            _cursorPosition--;
        }
    }

    private void MoveCursorRight()
    {
        if (_cursorPosition < _text.Length)
        {
            _cursorPosition++;
        }
    }

    public void MoveCursorTo(int position)
    {
        _cursorPosition = Math.Clamp(position, 0, _text.Length);
    }

    /// <summary>The rows the field needs in this width: question and text.</summary>
    public int Rows(int width) => LabelLines(width).Count + 1;

    /// <summary>Draws the field into <paramref name="width"/> columns. A long password scrolls like in <see cref="TextBox"/>.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        width = Math.Min(width, buffer.Width - x);
        if (width <= 0) return;

        foreach (string line in LabelLines(width))
        {
            buffer.WriteText(x, y++, line, ThemeManager.Current.MutedStyle);
        }

        bool empty = _text.Length == 0;
        UiStyle fieldStyle = _focused ? _focusedStyle : _style;
        UiStyle textStyle = empty ? ThemeManager.Current.MutedStyle : fieldStyle;
        string shown = empty ? Placeholder : new string(_maskChar, _text.Length);
        int cursor = !_focused ? -1 : empty ? 0 : _cursorPosition;
        FieldView.Write(buffer, x, y, width, shown, cursor, ref _scroll, textStyle, fieldStyle.WithReverse(true));
    }

    private IReadOnlyList<string> LabelLines(int width) => Label.Length == 0 ? [] : StyledText.Wrap(Label, width);

    /// <summary>Asks the user and returns the password. The field follows the size of the window. Enter accepts.</summary>
    public string Ask(CancellationToken cancellationToken = default)
    {
        IInputReader reader = _reader ?? UI.CreateInteractiveReader();
        var region = new PromptRegion();
        Focus();
        while (true)
        {
            Draw(region);
            if (!region.WaitForKey(reader, cancellationToken)) continue; // the window has a new size
            if (!reader.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (key.Key == ConsoleKey.Enter) break;
            HandleKey(key);
        }

        Blur();
        Draw(region); // the answer stays on the screen without a cursor
        Console.Out.WriteLine();
        return Text;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, Rows(width));
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}
