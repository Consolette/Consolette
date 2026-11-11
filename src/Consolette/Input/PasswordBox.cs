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
    private readonly IInputReader _reader;
    private int _cursorPosition;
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

    public PasswordBox(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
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

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        int currentY = y;
        if (!string.IsNullOrEmpty(Label))
        {
            buffer.WriteText(x, currentY, Label, ThemeManager.Current.MutedStyle);
            currentY++;
        }

        UiStyle fieldStyle = _focused ? _focusedStyle : _style;
        string maskedText = new string(_maskChar, _text.Length);
        string displayText = _text.Length == 0 ? Placeholder : maskedText;
        UiStyle displayStyle = _text.Length == 0 ? ThemeManager.Current.MutedStyle : fieldStyle;

        int availableWidth = Math.Max(0, width - 2);
        var clipped = StyledText.Wrap(displayText, availableWidth);
        buffer.WriteText(x, currentY, clipped[0], displayStyle);

        if (_focused && _cursorPosition < availableWidth && _cursorPosition < clipped[0].Length)
        {
            int cursorX = x + _cursorPosition;
            var cell = buffer.ReadCell(cursorX, currentY);
            if (cell.Rune == default(Rune))
            {
                buffer.WriteCell(cursorX, currentY, ' ', fieldStyle.WithReverse(true));
            }
            else
            {
                buffer.WriteCell(cursorX, currentY, cell.Rune, fieldStyle.WithReverse(true));
            }
        }
    }
}