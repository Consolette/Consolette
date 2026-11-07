using Consolette.Rendering;
using Consolette.Style;
using Consolette.Input;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// A form groups input controls and provides Tab navigation between them.
/// </summary>
public sealed class Form
{
    private readonly List<IFormInput> _fields = new();
    private int _focusedFieldIndex;
    private readonly IInputReader _reader;

    public IReadOnlyList<IFormInput> Fields => _fields;
    public int FocusedFieldIndex => _focusedFieldIndex;
    public IFormInput? FocusedField => _focusedFieldIndex >= 0 && _focusedFieldIndex < _fields.Count ? _fields[_focusedFieldIndex] : null;

    public Form(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public Form AddField(IFormInput field)
    {
        _fields.Add(field);
        if (_fields.Count == 1)
        {
            _focusedFieldIndex = 0;
            field.Focus();
        }
        return this;
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Tab)
        {
            if (key.Modifiers.HasFlag(ConsoleModifiers.Shift))
            {
                MoveFocusPrevious();
            }
            else
            {
                MoveFocusNext();
            }
        }
        else
        {
            FocusedField?.HandleKey(key);
        }
    }

    private void MoveFocusNext()
    {
        if (_fields.Count == 0)
        {
            return;
        }

        FocusedField?.Blur();
        _focusedFieldIndex = (_focusedFieldIndex + 1) % _fields.Count;
        FocusedField?.Focus();
    }

    private void MoveFocusPrevious()
    {
        if (_fields.Count == 0)
        {
            return;
        }

        FocusedField?.Blur();
        _focusedFieldIndex = (_focusedFieldIndex - 1 + _fields.Count) % _fields.Count;
        FocusedField?.Focus();
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        int currentY = y;
        for (int i = 0; i < _fields.Count; i++)
        {
            _fields[i].Render(buffer, x, currentY, width);
            currentY += 2; // Assume each field takes 2 rows (label + input)
        }
    }
}

/// <summary>
/// Interface for form inputs that can be navigated with Tab.
/// </summary>
public interface IFormInput
{
    void Focus();
    void Blur();
    void HandleKey(ConsoleKeyInfo key);
    void Render(ScreenBuffer buffer, int x, int y, int width);
}