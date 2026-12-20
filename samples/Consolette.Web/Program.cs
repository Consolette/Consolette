using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Consolette.Playground;

[assembly: SupportedOSPlatform("browser")]

namespace Consolette.Web;

/// <summary>
/// The component that a visitor of the website plays with. samples/Consolette.Showcase/Catalog/play.js calls these methods. There is one
/// at a time, and everything goes in and comes out as a text.
/// </summary>
internal static partial class Program
{
    private static PlaySession _play = Playbook.Open(Playbook.Components[0]);

    /// <summary>The page calls the methods below, the program itself has nothing to do.</summary>
    private static void Main()
    {
    }

    /// <summary>Begins with a component.</summary>
    [JSExport]
    public static void Open(string component) => _play = Playbook.Open(component);

    /// <summary>The knobs with their values of now as JSON.</summary>
    [JSExport]
    public static string Knobs() => _play.KnobsJson();

    /// <summary>Changes a knob. Returns its new value, or null when the text does not fit to it.</summary>
    [JSExport]
    public static string? Set(string knob, string value)
    {
        try
        {
            _play.Set(knob, value);
            return _play[knob];
        }
        catch (ArgumentException)
        {
            return null; // from an address that somebody has changed
        }
    }

    /// <summary>Goes to the next (1) or the one before (-1) of the choices of a knob. Returns its new value.</summary>
    [JSExport]
    public static string Move(string knob, int steps)
    {
        _play.Move(knob, steps);
        return _play[knob];
    }

    [JSExport]
    public static void Reset() => _play.Reset();

    [JSExport]
    public static void Restart() => _play.Restart();

    /// <summary>Gives a key by the name that the browser has for it.</summary>
    [JSExport]
    public static void Press(string key)
    {
        try
        {
            _play.Press(key);
        }
        catch (ArgumentException)
        {
            // A key that a terminal does not know, for example the volume.
        }
    }

    [JSExport]
    public static void Pass(double seconds) => _play.Pass(seconds);

    [JSExport]
    public static string Code() => _play.Code;

    /// <summary>The picture of now as HTML. Characters that a font may not have get a cell of their own.</summary>
    [JSExport]
    public static string Draw(string theme, int width, int height)
    {
        _play.Theme = theme;
        return HtmlCells.Straight(_play.Html(width, height));
    }

    /// <summary>What the page has to know after every picture: does it take keys, does it move, what is the answer?</summary>
    [JSExport]
    public static string State()
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteBoolean("takesKeys", _play.TakesKeys);
            json.WriteBoolean("moves", _play.Moves);
            json.WriteBoolean("isDone", _play.IsDone);
            json.WriteBoolean("isCancelled", _play.IsCancelled);
            json.WriteString("answer", _play.Answer);
            json.WriteString("problem", _play.Problem);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
