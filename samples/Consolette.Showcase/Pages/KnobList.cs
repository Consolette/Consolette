using System.Globalization;
using Consolette.Playground;

namespace Consolette.Showcase;

/// <summary>
/// The knobs of a component, one per row. They are questions of the library without their label: a switch, a slider, a text
/// field, and a list with a filter for a long choice.
/// </summary>
internal sealed class KnobList(PlaySession session)
{
    private const int FastSteps = 5;

    private int _selected;
    private TextBox? _text; // the field of the chosen knob, it keeps the place of the cursor
    private Select<string>? _list; // the open list of a choice
    private string _before = string.Empty; // the value when the list was opened
    private string _digits = string.Empty;

    private IReadOnlyList<Knob> Knobs => session.Knobs;

    private string Value => session[Chosen.Name];

    /// <summary>The knob with the mark.</summary>
    public Knob Chosen => Knobs[_selected];

    /// <summary>The place of the chosen knob, counted from 1.</summary>
    public int Place => _selected + 1;

    public int Count => Knobs.Count;

    /// <summary>True while the list of a choice is open.</summary>
    public bool IsOpen => _list is not null;

    /// <summary>True while letters are text.</summary>
    public bool IsTyping => IsOpen || Chosen.Kind == KnobKind.Text;

    /// <summary>Sets every knob back.</summary>
    public void Reset()
    {
        session.Reset();
        Leave();
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (_list is not null)
        {
            Filter(_list, key);
            return;
        }

        int steps = key.Modifiers.HasFlag(ConsoleModifiers.Shift) ? FastSteps : 1;
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: Go(_selected - 1); return;
            case ConsoleKey.DownArrow: Go(_selected + 1); return;
            case var _ when Chosen.Kind == KnobKind.Text: Type(key); return;
            case ConsoleKey.LeftArrow: session.Move(Chosen.Name, -steps); break;
            case ConsoleKey.RightArrow: session.Move(Chosen.Name, steps); break;
            case ConsoleKey.Home: Go(0); return;
            case ConsoleKey.End: Go(Count - 1); return;
            case ConsoleKey.Spacebar when Chosen.Kind == KnobKind.Toggle: session.Move(Chosen.Name, 1); break;
            default:
                if (key.KeyChar is '/' or ' ' && Chosen.Choices.Count > 0) Open();
                else if (char.IsAsciiDigit(key.KeyChar) && Chosen.Kind == KnobKind.Number) TypeDigit(key.KeyChar);
                return;
        }

        _digits = string.Empty;
    }

    private void Go(int index)
    {
        _selected = (index + Count) % Count;
        Leave();
    }

    private void Leave() => (_text, _list, _digits) = (null, null, string.Empty);

    private void Type(ConsoleKeyInfo key)
    {
        TextBox field = Field();
        field.HandleKey(key);
        if (field.Text != Value) session.Set(Chosen.Name, field.Text);
    }

    private void TypeDigit(char digit)
    {
        _digits += digit;
        if (_digits.Length > Chosen.Largest.ToString(CultureInfo.InvariantCulture).Length) _digits = digit.ToString();
        session.Set(Chosen.Name, _digits);
    }

    private void Open()
    {
        _before = Value;
        _list = new Select<string>().Items([.. Chosen.Choices]).Default(Value).ShowKeys(false);
        _list.Focus();
    }

    /// <summary>The component changes while the user goes through the list. Esc brings back what was there.</summary>
    private void Filter(Select<string> list, ConsoleKeyInfo key)
    {
        if (key.Key is ConsoleKey.Enter or ConsoleKey.Escape)
        {
            if (key.Key == ConsoleKey.Escape) session.Set(Chosen.Name, _before);
            _list = null;
            return;
        }

        list.HandleKey(key);
        if (list.FilteredItems.Count > 0 && list.SelectedItem is { } item && item != Value) session.Set(Chosen.Name, item);
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>
    /// The knobs in this many rows and columns of the window. In a wide place they stand in two columns. The chosen one has a mark
    /// while the keys come here.
    /// </summary>
    public UiComponent Draw(int width, int rows, bool isActive = true)
    {
        int names = Math.Min(Knobs.Max(knob => knob.Name.Length) + 4, width / 2);
        if (_list is not null)
        {
            return new Grid().Columns(names, "*").Gap(0)
                .Row(Name(Chosen, true, names), _list.MaxRows(Math.Max(2, rows - 1)));
        }

        int columns = width >= 70 && Count > 4 ? 2 : 1, each = Math.Min(rows, (Count + columns - 1) / columns);
        int first = Math.Clamp(_selected - each * columns + 1, 0, Math.Max(0, Count - each * columns));
        var parts = new Columns().Gap(2);
        for (int column = 0; column < columns; column++)
        {
            var list = new Grid().Columns(names, "*").Gap(0);
            for (int i = first + column * each; i < Math.Min(Count, first + (column + 1) * each); i++)
            {
                bool selected = isActive && i == _selected;
                list.Row(Name(Knobs[i], selected, names), Control(Knobs[i], selected));
            }


            parts.Add(new Place(list).Width((width - (columns - 1) * 2) / columns));
        }

        return parts;
    }

    /// <summary>How many rows <see cref="Draw"/> uses when it can choose.</summary>
    public int Rows(int width) => width >= 70 && Count > 4 ? (Count + 1) / 2 : Count;

    private static StyledLine Name(Knob knob, bool selected, int width) => ListLine.Of(knob.Name, selected, width - 1);

    private UiComponent Control(Knob knob, bool selected)
    {
        string value = session[knob.Name];
        bool changed = value != knob.Start;
        switch (knob.Kind)
        {
            case KnobKind.Toggle:
                return Bare(new Toggle().Default(value == "on"), selected);
            case KnobKind.Number when value != Knob.Auto:
                return Bare(new Slider().Range(knob.Smallest, knob.Largest).Default(int.Parse(value, CultureInfo.InvariantCulture)), selected);
            case KnobKind.Text when selected:
                return Field();
            case KnobKind.Text:
                return value.Length == 0 ? UI.Line().Muted("empty") : UI.Line().Styled(value, changed ? Tone.Accent : Tone.Default).Shorten();
            default:
                var line = UI.Line().Styled(value, changed ? Tone.Accent : value == Knob.Auto ? Tone.Muted : Tone.Default);
                if (selected) line.Muted(knob.Choices.Count > 0 ? $"  {PlaceOf(value, knob.Choices)} of {knob.Choices.Count}" : "  ←→");
                return line.Shorten();
        }
    }

    private static int PlaceOf(string value, IReadOnlyList<string> choices)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i] == value) return i + 1;
        }

        return 0;
    }

    private TextBox Field()
    {
        if (_text is not null) return _text;
        _text = new TextBox().StartWith(Value).Placeholder("type a text").ShowKeys(false);
        _text.Focus();
        return _text;
    }

    private static TSelf Bare<TSelf, TResult>(Prompt<TSelf, TResult> question, bool selected) where TSelf : Prompt<TSelf, TResult>
    {
        question.ShowKeys(false);
        if (selected) question.Focus();
        else question.Blur();
        return (TSelf)question;
    }
}
