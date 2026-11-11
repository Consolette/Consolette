using System.Text;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A single-line text input field with cursor, placeholder, and validation.
/// </summary>
public sealed class TextBox : IFormInput
{
    private readonly StringBuilder _text = new();
    private readonly IInputReader _reader;
    private int _cursorPosition;
    private string _placeholder = string.Empty;
    private string _label = string.Empty;
    private UiStyle _style = UiStyle.Plain;
    private UiStyle _focusedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private bool _focused;
    private Func<string, (bool IsValid, string Error)>? _validator;
    private string _lastError = string.Empty;

    public string Text => _text.ToString();
    public int CursorPosition => _cursorPosition;
    public bool IsFocused => _focused;
    public string Placeholder { get => _placeholder; set => _placeholder = value ?? string.Empty; }
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public int MaxLength { get; set; } = int.MaxValue;

    public Func<string, (bool IsValid, string Error)>? Validator
    {
        get => _validator;
        set
        {
            _validator = value;
            if (value is not null)
            {
                Validate();
            }
        }
    }

    public TextBox(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public TextBox WithPlaceholder(string placeholder)
    {
        Placeholder = placeholder;
        return this;
    }

    public TextBox WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public TextBox WithStyle(UiStyle style)
    {
        _style = style;
        return this;
    }

    public TextBox WithFocusedStyle(UiStyle style)
    {
        _focusedStyle = style;
        return this;
    }

    public TextBox WithMaxLength(int maxLength)
    {
        MaxLength = maxLength;
        return this;
    }

    public TextBox WithValidator(Func<string, (bool IsValid, string Error)> validator)
    {
        Validator = validator;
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

    public bool Validate()
    {
        if (_validator is null)
        {
            _lastError = string.Empty;
            return true;
        }

        (bool isValid, string error) = _validator(Text);
        _lastError = isValid ? string.Empty : error;
        return isValid;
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

        Validate();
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
        // Label
        int currentY = y;
        if (!string.IsNullOrEmpty(Label))
        {
            buffer.WriteText(x, currentY, Label, ThemeManager.Current.MutedStyle);
            currentY++;
        }

        // Input field
        UiStyle fieldStyle = _focused ? _focusedStyle : _style;
        string displayText = _text.Length == 0 ? Placeholder : Text;
        UiStyle displayStyle = _text.Length == 0 ? ThemeManager.Current.MutedStyle : fieldStyle;

        // Truncate to width
        int availableWidth = Math.Max(1, width - 2); // Leave space for border
        var clipped = StyledText.Wrap(displayText, availableWidth);
        if (clipped.Count > 0)
        {
            buffer.WriteText(x, currentY, clipped[0], displayStyle);
        }

        // Cursor
        if (_focused && _cursorPosition < availableWidth && clipped.Count > 0)
        {
            // Move cursor to position (simplified: just draw a block at cursor position)
            int cursorX = x + _cursorPosition;
            if (_cursorPosition < clipped[0].Length)
            {
                // Draw inverse video at cursor position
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

        // Error message
        if (!string.IsNullOrEmpty(_lastError))
        {
            currentY++;
            buffer.WriteText(x, currentY, _lastError, UiStyle.Plain.WithForeground(ThemeManager.Current.Error));
        }
    }
}