using System.Numerics;

namespace Consolette;

// The fields that are more fun than a text box. A day and a time together go in with Question(...).
public sealed partial class Form
{
    /// <summary>Adds a field for a day, with a calendar.</summary>
    public Form Date(string name, StyledLine label, Action<DatePicker>? more = null) => Add(name, new DatePicker(label), more);

    /// <summary>Adds a field for the first and the last day of something.</summary>
    public Form Dates(string name, StyledLine label, Action<DateSpanPicker>? more = null) => Add(name, new DateSpanPicker(label), more);

    /// <summary>Adds a field for a time.</summary>
    public Form Time(string name, StyledLine label, Action<TimePicker>? more = null) => Add(name, new TimePicker(label), more);

    /// <summary>Adds a slider for a whole number.</summary>
    public Form Slider(string name, StyledLine label, int smallest = 0, int largest = 100, Action<Slider>? more = null) =>
        Add(name, new Slider(label).Range(smallest, largest), more);

    /// <summary>Adds a slider for a number of any type: <c>.Slider("zoom", "Zoom", 0.5, 3.0)</c>.</summary>
    public Form Slider<T>(string name, StyledLine label, T smallest, T largest, Action<Slider<T>>? more = null) where T : struct, INumber<T> =>
        Add(name, new Slider<T>(label).Range(smallest, largest), more);

    /// <summary>Adds a switch.</summary>
    public Form Toggle(string name, StyledLine label, bool on = false, Action<Toggle>? more = null) => Add(name, new Toggle(label).Default(on), more);

    /// <summary>Adds a field for some stars.</summary>
    public Form Rating(string name, StyledLine label, Action<Rating>? more = null) => Add(name, new Rating(label), more);

    /// <summary>Adds a field for a color.</summary>
    public Form Color(string name, StyledLine label, Action<ColorPicker>? more = null) => Add(name, new ColorPicker(label), more);
}
