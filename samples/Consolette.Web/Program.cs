using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Consolette.Playground;

[assembly: SupportedOSPlatform("browser")]

namespace Consolette.Web;

/// <summary>
/// The components and dashboards that a visitor of the website plays with. samples/Consolette.Showcase/Catalog/play.js calls these methods.
/// A page can have several of them: each is at a place of its own, a number that the page gives with every call. Everything else goes in
/// and comes out as a text.
/// </summary>
internal static partial class Program
{
    private static readonly Dictionary<int, PlaySession> Plays = [];

    /// <summary>The page calls the methods below, the program itself has nothing to do.</summary>
    private static void Main()
    {
    }

    /// <summary>Begins with a component or a dashboard.</summary>
    [JSExport]
    public static void Open(int place, string component) => Plays[place] = Playbook.Open(component);

    /// <summary>The knobs with their values of now as JSON.</summary>
    [JSExport]
    public static string Knobs(int place) => Plays[place].KnobsJson();

    /// <summary>Changes a knob. Returns its new value, or null when the text does not fit to it.</summary>
    [JSExport]
    public static string? Set(int place, string knob, string value)
    {
        try
        {
            Plays[place].Set(knob, value);
            return Plays[place][knob];
        }
        catch (ArgumentException)
        {
            return null; // from an address that somebody has changed
        }
    }

    /// <summary>Goes to the next (1) or the one before (-1) of the choices of a knob. Returns its new value.</summary>
    [JSExport]
    public static string Move(int place, string knob, int steps)
    {
        Plays[place].Move(knob, steps);
        return Plays[place][knob];
    }

    [JSExport]
    public static void Reset(int place) => Plays[place].Reset();

    [JSExport]
    public static void Restart(int place) => Plays[place].Restart();

    /// <summary>Gives a key by the name that the browser has for it.</summary>
    [JSExport]
    public static void Press(int place, string key)
    {
        try
        {
            Plays[place].Press(key);
        }
        catch (ArgumentException)
        {
            // A key that a terminal does not know, for example the volume.
        }
    }

    /// <summary>Copies the text that is marked, or cuts it. Returns it for the clipboard, or null when nothing is marked.</summary>
    [JSExport]
    public static string? Copy(int place, bool cuts) => Plays[place].Copy(cuts);

    /// <summary>A click on a letter of the picture that was drawn for a window of this size.</summary>
    [JSExport]
    public static void Click(int place, int column, int row, int width, int height) => Plays[place].Click(column, row, width, height);

    /// <summary>Lets time pass. Returns true when there is another picture now.</summary>
    [JSExport]
    public static bool Pass(int place, double seconds) => Plays[place].Pass(seconds);

    /// <summary>Goes to a picture of the film of a dashboard, which was in this place until now.</summary>
    [JSExport]
    public static void GoTo(int place, int picture, int width, int height) => Plays[place].GoTo(picture, width, height);

    [JSExport]
    public static string Code(int place) => Plays[place].Code;

    /// <summary>The picture of now as HTML. Characters that a font may not have get a cell of their own.</summary>
    [JSExport]
    public static string Draw(int place, string theme, int width, int height)
    {
        Plays[place].Theme = theme;
        return HtmlCells.Straight(Plays[place].Html(width, height));
    }

    /// <summary>What the page has to know after every picture: does it take keys and clicks, does it move, what is the answer?</summary>
    [JSExport]
    public static string State(int place)
    {
        PlaySession play = Plays[place];
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteBoolean("takesKeys", play.TakesKeys);
            json.WriteBoolean("takesClicks", play.TakesClicks);
            json.WriteBoolean("scrolls", play.Scrolls);
            json.WriteBoolean("moves", play.Moves);
            json.WriteBoolean("isDone", play.IsDone);
            json.WriteBoolean("isCancelled", play.IsCancelled);
            json.WriteString("answer", play.Answer);
            json.WriteString("problem", play.Problem);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
