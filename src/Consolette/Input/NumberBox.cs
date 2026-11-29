using Consolette.Rendering;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A numeric input field that only accepts digits and handles numeric navigation.
/// </summary>
public sealed class NumberBox : IFormInput
{
    private readonly IInputReader? _reader;
    private long _value;
    private long _min = long.MinValue;
    private long _max = long.MaxValue;
    private string _label = string.Empty;
    private UiStyle _style = UiStyle.Plain;
    private UiStyle _focusedStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private bool _focused;

    public long Value => _value;
    public bool IsFocused => _focused;
    public long Min { get => _min; set => _min = value; }
    public long Max { get => _max; set => _max = value; }
    public string Label { get => _label; set => _label = value ?? string.Empty; }

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public NumberBox()
    {
    }

    public NumberBox(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public NumberBox WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public NumberBox WithMin(long min)
    {
        Min = min;
        return this;
    }

    public NumberBox WithMax(long max)
    {
        Max = max;
        return this;
    }

    public NumberBox WithStyle(UiStyle style)
    {
        _style = style;
        return this;
    }

    public NumberBox WithFocusedStyle(UiStyle style)
    {
        _focusedStyle = style;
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
        if (key.KeyChar >= '0' && key.KeyChar <= '9')
        {
            // Simplified: just append digits
            string currentText = _value.ToString();
            if (currentText.Length < 18) // Prevent overflow
            {
                _value = _value * 10 + (key.KeyChar - '0');
                _value = Math.Clamp(_value, Min, Max);
            }
        }
        else if (key.Key == ConsoleKey.UpArrow)
        {
            Increment();
        }
        else if (key.Key == ConsoleKey.DownArrow)
        {
            Decrement();
        }
    }

    public void Increment()
    {
        if (_value < Max)
        {
            _value = Math.Min(_value + 1, Max);
        }
    }

    public void Decrement()
    {
        if (_value > Min)
        {
            _value = Math.Max(_value - 1, Min);
        }
    }

    /// <summary>The rows the field needs in this width: question and value.</summary>
    public int Rows(int width) => LabelLines(width).Count + 1;

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        width = Math.Min(width, buffer.Width - x);
        if (width <= 0) return;

        int currentY = y;
        foreach (string line in LabelLines(width))
        {
            buffer.WriteText(x, currentY++, line, ThemeManager.Current.MutedStyle);
        }

        UiStyle fieldStyle = _focused ? _focusedStyle : _style;
        string valueText = _value.ToString();

        int availableWidth = Math.Max(1, width - 2);
        if (valueText.Length > availableWidth)
        {
            valueText = valueText[..(availableWidth - 1)] + "…";
        }

        buffer.WriteText(x, currentY, valueText, fieldStyle);
    }

    private IReadOnlyList<string> LabelLines(int width) =>
        Label.Length == 0 ? [] : StyledText.Wrap(Label, width);

    /// <summary>
    /// Asks the user and returns the value. The field follows the size of the window. Enter accepts.
    /// </summary>
    public long Ask(CancellationToken cancellationToken = default)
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
        return Value;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, Rows(width));
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}