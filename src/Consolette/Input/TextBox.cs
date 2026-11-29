using System.Text;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A single-line text input field with cursor, placeholder, and validation.
/// The field needs no size: it uses the columns it gets and scrolls sideways when the text is
/// longer, so the cursor is always visible.
/// </summary>
public sealed class TextBox : IFormInput
{
    private readonly StringBuilder _text = new();
    private readonly IInputReader? _reader;
    private int _cursorPosition;
    private string _placeholder = string.Empty;
    private string _label = string.Empty;
    private UiStyle _style = UiStyle.Plain;
    private UiStyle _focusedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private bool _focused;
    private Func<string, (bool IsValid, string Error)>? _validator;
    private string _lastError = string.Empty;
    private int? _width;
    private int _scroll;
    private UiStyle? _labelStyle;

    public string Text => _text.ToString();
    public int CursorPosition => _cursorPosition;
    public bool IsFocused => _focused;
    public string Placeholder { get => _placeholder; set => _placeholder = value ?? string.Empty; }
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public int MaxLength { get; set; } = int.MaxValue;

    /// <summary>
    /// A fixed field width. When set, the field never auto-sizes. Optional.
    /// </summary>
    public int? Width
    {
        get => _width;
        set => _width = value;
    }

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

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public TextBox()
    {
    }

    public TextBox(IInputReader reader)
    {
        _reader = reader;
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

    /// <summary>Fixes the field width (optional; the default is content-sized).</summary>
    public TextBox WithWidth(int width)
    {
        _width = Math.Max(1, width);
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
            int start = FieldView.Step(Text, _cursorPosition, -1);
            _text.Remove(start, _cursorPosition - start);
            _cursorPosition = start;
        }
    }

    private void Delete()
    {
        if (_cursorPosition < _text.Length)
        {
            _text.Remove(_cursorPosition, FieldView.Step(Text, _cursorPosition, 1) - _cursorPosition);
        }
    }

    private void MoveCursorLeft()
    {
        _cursorPosition = FieldView.Step(Text, _cursorPosition, -1);
    }

    private void MoveCursorRight()
    {
        _cursorPosition = FieldView.Step(Text, _cursorPosition, 1);
    }

    public void MoveCursorTo(int position)
    {
        _cursorPosition = Math.Clamp(position, 0, _text.Length);
    }

    /// <summary>The rows the field needs in this width: question, text, error message.</summary>
    public int Rows(int width) => LabelLines(width).Count + 1 + ErrorLines(width).Count;

    /// <summary>
    /// Draws the field into <paramref name="width"/> columns. Long text scrolls so that the cursor
    /// is always visible; <c>…</c> marks the side where text is hidden.
    /// </summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        width = Math.Min(width, buffer.Width - x);
        if (width <= 0) return;

        foreach (string line in LabelLines(width))
        {
            buffer.WriteText(x, y++, line, _labelStyle ?? ThemeManager.Current.MutedStyle);
        }

        bool empty = _text.Length == 0;
        UiStyle fieldStyle = _focused ? _focusedStyle : _style;
        UiStyle textStyle = empty ? ThemeManager.Current.MutedStyle : fieldStyle;
        string shown = empty ? Placeholder : Text;
        int cursor = !_focused ? -1 : empty ? 0 : _cursorPosition;
        FieldView.Write(buffer, x, y++, Math.Min(_width ?? width, width), shown, cursor, ref _scroll,
            textStyle, fieldStyle.WithReverse(true));

        foreach (string line in ErrorLines(width))
        {
            buffer.WriteText(x, y++, line, UiStyle.Plain.WithForeground(ThemeManager.Current.Error));
        }
    }

    private IReadOnlyList<string> LabelLines(int width) => Label.Length == 0 ? [] : StyledText.Wrap(Label, width);

    private IReadOnlyList<string> ErrorLines(int width) => _lastError.Length == 0 ? [] : StyledText.Wrap(_lastError, width);

    /// <summary>
    /// Asks the user and returns the text. The field follows the size of the window. Enter accepts,
    /// but only a valid text when there is a <see cref="Validator"/>.
    /// </summary>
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

            if (key.Key != ConsoleKey.Enter) HandleKey(key);
            else if (Validate()) break;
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

    internal TextBox WithLabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return this;
    }
}
