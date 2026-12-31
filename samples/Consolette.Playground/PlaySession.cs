using System.Text;
using System.Text.Json;

namespace Consolette.Playground;

/// <summary>
/// One component while somebody plays with it: <c>var play = Playbook.Open("Table"); play.Set("Style", "Rounded"); play.Html(80)</c>.
/// Everything goes in and comes out as a text, so a web page needs nothing else. Nothing here writes to a console or starts a thread:
/// what moves goes on when <see cref="Pass"/> is called. One session is for one user at a time.
/// </summary>
public sealed class PlaySession
{
    private readonly Play _play;
    private Knobs _values;
    private Stage? _stage;
    private Exception? _failure;
    private string? _code;

    internal PlaySession(Play play) => (_play, _values) = (play, new Knobs(play.Knobs));

    /// <summary>The name of the component.</summary>
    public string Component => _play.Component;

    /// <summary>What can be changed.</summary>
    public IReadOnlyList<Knob> Knobs => _play.Knobs;

    /// <summary>The value of a knob.</summary>
    public string this[string knob] => _values[knob];

    /// <summary>The theme of the picture, for example "Nord". Null is the theme of the program.</summary>
    public string? Theme { get; set; }

    /// <summary>
    /// Changes a knob and starts the component again. A number outside of the limits becomes the nearest one. Throws
    /// <see cref="ArgumentException"/> when there is no such knob or the value is not one of its choices.
    /// </summary>
    public void Set(string knob, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _values[knob] = value;
        Restart();
    }

    /// <summary>Goes one step up (1) or down (-1): the next choice, the other side of a switch, the next number.</summary>
    public void Move(string knob, int steps)
    {
        Knob one = _values.Find(knob);
        if (one.Kind == KnobKind.Text) return;
        if (one.Kind != KnobKind.Number)
        {
            if (steps == 0) return;
            List<string> all = one.Kind == KnobKind.Toggle ? [Knob.Off, Knob.On] : [.. one.Choices];
            Set(knob, all[((all.IndexOf(this[knob]) + steps) % all.Count + all.Count) % all.Count]);
            return;
        }

        bool isAuto = this[knob] == Knob.Auto;
        int next = isAuto ? one.Smallest + (steps - 1) * one.Step : _values.Number(knob) + steps * one.Step;
        Set(knob, one.CanBeAuto && next < one.Smallest ? Knob.Auto : CodeText.Number(next));
    }

    /// <summary>Sets everything back.</summary>
    public void Reset()
    {
        _values = new Knobs(_play.Knobs);
        Restart();
    }

    /// <summary>The same values from the beginning: a question is asked again, a program runs again.</summary>
    public void Restart() => (_stage, _failure, _code) = (null, null, null);

    /// <summary>The C# code that makes this picture.</summary>
    public string Code => _code ??= _play.Code(_values);

    /// <summary>The place in <see cref="Code"/> where the component begins, below its data. In a small window this is what one wants to see.</summary>
    public int CodeStart => _values.Chosen.Sum(option => option.Above.Length > 0 ? option.Above.Length + CodeText.Gap.Length : 0);

    /// <summary>The code in colors, as HTML.</summary>
    public string CodeHtml(int width = 80) => Themed(() => new CodeBlock(Code, "csharp").Style(CodeStyles.Plain).ToHtml(Math.Max(1, width)));

    // ------------------------------------------------------------------ the picture

    /// <summary>The picture of now as a component, for a program in a terminal.</summary>
    public UiComponent Picture(int width, int height = 24) => Themed(() =>
    {
        try
        {
            UiComponent shown = Stage().Picture(Math.Max(1, width), Math.Max(4, height));
            shown.Measure(Math.Max(1, width)); // some components find out only now that their values do not go together
            return shown;
        }
        catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException)
        {
            // Some values do not go together, for example a text that is too long for a QR code. The component says it best itself.
            _failure = e;
            return Failure(e);
        }
    });

    /// <summary>The picture of now as HTML: a <c>pre</c> element with the colors of the theme.</summary>
    public string Html(int width = 80, int height = 24) => Themed(() => Picture(width, height).ToHtml(Math.Max(1, width)));

    /// <summary>The picture of now as plain text.</summary>
    public string ToText(int width = 80, int height = 24) => Themed(() => Picture(width, height).ToText(Math.Max(1, width)));

    /// <summary>What went wrong with these values, or null.</summary>
    public string? Problem => _failure?.Message;

    private static UiComponent Failure(Exception e) => Callout.Error(e.Message).Title(e.GetType().Name);

    // ------------------------------------------------------------------ keys, time and the answer

    /// <summary>True for a component that can be used with keys, for example a question.</summary>
    public bool TakesKeys => Live(stage => stage.TakesKeys);

    /// <summary>True for something that moves. It goes on with <see cref="Pass"/>.</summary>
    public bool Moves => Live(stage => stage.Moves);

    /// <summary>True when the question is answered or the program has ended. <see cref="Restart"/> begins again.</summary>
    public bool IsDone => Live(stage => stage.IsDone);

    /// <summary>True when the user has left the question with Esc.</summary>
    public bool IsCancelled => Live(stage => stage.IsCancelled);

    /// <summary>The answer the way the program gets it, for example <c>"London"</c> in quotes or <c>8080</c>. Null while there is none.</summary>
    public string? Answer => _stage?.Answer;

    /// <summary>Gives a key to the component. Returns false when it takes none now.</summary>
    public bool Press(ConsoleKeyInfo key)
    {
        if (!TakesKeys || IsDone) return false;
        try
        {
            Themed(() =>
            {
                Stage().Press(key);
                return true;
            });
        }
        catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or OperationCanceledException)
        {
            _failure = e;
        }

        return true;
    }

    /// <summary>Gives a key by its name: "a", "Enter", "ArrowDown", "Backspace", "Ctrl+A". The names of a web page work as they are.</summary>
    public bool Press(string key) => Press(KeyNames.Parse(key));

    /// <summary>True while a text is marked in the component. Ctrl+C copies it then, see <see cref="Copy"/>.</summary>
    public bool HasMark => Live(stage => stage.Marked()) is not null;

    /// <summary>
    /// Ctrl+C for a text that is marked, or Ctrl+X when it <paramref name="cuts"/>: returns the text for a clipboard and gives the key to the component.
    /// Null when nothing is marked. Then the component gets no key, because this one would end it.
    /// </summary>
    public string? Copy(bool cuts = false)
    {
        string? text = Live(stage => stage.Marked());
        if (text is not null) Press(cuts ? "Ctrl+x" : "Ctrl+c");
        return text;
    }

    /// <summary>True for a component that knows what a click means.</summary>
    public bool TakesClicks => Live(stage => stage.TakesClicks);

    /// <summary>True while it shows a text that is longer than the window. The arrows scroll it.</summary>
    public bool Scrolls => Live(stage => stage.Scrolls);

    /// <summary>
    /// A click in the picture for a window of this size, where the first column and the first row are 0. Outside of the window nothing happens.
    /// </summary>
    public void Click(int column, int row, int width, int height) => Live(stage =>
    {
        if (column >= 0 && column < width && row >= 0 && row < height) stage.Click(column, row, width, height);
        return true;
    });

    /// <summary>Lets some time pass for something that moves. Returns true when there is another picture now.</summary>
    public bool Pass(double seconds) => _stage?.Pass(seconds) ?? false;

    /// <summary>
    /// Goes to a picture of the film of a dashboard, right after the beginning. So the dashboard takes the place of its film, and nobody sees
    /// a cut. Everything else has no film and stays as it is.
    /// </summary>
    public void GoTo(int picture, int width, int height) => Live(stage =>
    {
        stage.GoTo(picture, Math.Max(1, width), Math.Max(4, height));
        return true;
    });

    // ------------------------------------------------------------------ for a web page

    /// <summary>The knobs with their values of now as JSON: a list of name, kind, value, start, choices, smallest, largest and step.</summary>
    public string KnobsJson()
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartArray();
            foreach (Knob knob in Knobs)
            {
                json.WriteStartObject();
                json.WriteString("name", knob.Name);
                json.WriteString("kind", knob.Kind.ToString().ToLowerInvariant());
                json.WriteString("value", this[knob.Name]);
                json.WriteString("start", knob.Start);
                if (knob.Choices.Count > 0)
                {
                    json.WriteStartArray("choices");
                    foreach (string choice in knob.Choices) json.WriteStringValue(choice);
                    json.WriteEndArray();
                }

                if (knob.Kind == KnobKind.Number)
                {
                    json.WriteNumber("smallest", knob.Smallest);
                    json.WriteNumber("largest", knob.Largest);
                    json.WriteNumber("step", knob.Step);
                    json.WriteBoolean("canBeAuto", knob.CanBeAuto);
                }

                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    // ------------------------------------------------------------------ inside

    private Stage Stage() => _stage ??= _play.Start(_values);

    private T? Live<T>(Func<Stage, T> read)
    {
        try
        {
            return Themed(() => read(Stage()));
        }
        catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException)
        {
            _failure = e;
            return default;
        }
    }

    private T Themed<T>(Func<T> work)
    {
        if (Theme is null || UiThemes.Find(Theme) is not { } theme) return work();
        using (ThemeManager.Use(theme)) return work();
    }
}
