using System.Globalization;
using System.Text.Json;
using Consolette.Playground;

namespace Consolette.Showcase;

/// <summary>
/// Writes the code and the picture of every play into a file, with the values of the start and with other ones.
/// tests/docs/check_play.py compiles the code, runs it and compares the two pictures.
/// </summary>
internal static class PlayExport
{
    private const int Width = 80, Height = 24;

    public static void Write(string path)
    {
        using FileStream file = File.Create(path);
        using var json = new Utf8JsonWriter(file);
        json.WriteStartArray();
        foreach (string component in Playbook.Components)
        {
            foreach ((string variant, PlaySession play) in Variants(component)) Write(json, variant, play);
        }

        json.WriteEndArray();
    }

    /// <summary>The start, every knob alone at another value, and all knobs together at other values.</summary>
    internal static IEnumerable<(string Name, PlaySession Play)> Variants(string component)
    {
        PlaySession start = Playbook.Open(component);
        if (start.Knobs.Count == 0) yield break;
        yield return ("start", start);
        foreach (Knob knob in start.Knobs)
        {
            PlaySession one = Playbook.Open(component);
            Change(one, knob);
            yield return ($"{knob.Name} = {one[knob.Name]}", one);
        }

        PlaySession all = Playbook.Open(component);
        foreach (Knob knob in all.Knobs) Change(all, knob);
        yield return ("all together", all);

        PlaySession last = Playbook.Open(component);
        foreach (Knob knob in last.Knobs.Where(knob => knob.Choices.Count > 0)) last.Move(knob.Name, -1);
        yield return ("the choices before", last);
    }

    private static void Change(PlaySession play, Knob knob)
    {
        if (knob.Kind == KnobKind.Text) play.Set(knob.Name, knob.Name == "Command line" ? "list" : """A "new" \ one, 100%""");
        else if (knob.Kind == KnobKind.Number) play.Set(knob.Name, ((knob.Smallest + knob.Largest) / 2 + 1).ToString(CultureInfo.InvariantCulture));
        else play.Move(knob.Name, 1);
    }

    private static void Write(Utf8JsonWriter json, string variant, PlaySession play)
    {
        json.WriteStartObject();
        json.WriteString("component", play.Component);
        json.WriteString("variant", variant);
        json.WriteString("code", play.Code);
        json.WriteBoolean("moves", play.Moves);
        json.WriteBoolean("keys", play.TakesKeys);
        string picture = play.Html(Width, Height);
        if (play.Moves)
        {
            play.Pass(TimeSpan.FromHours(1).TotalSeconds);
            picture = play.Html(Width, Height);
        }

        json.WriteString("picture", picture);
        json.WriteString("problem", play.Problem);
        if (play.TakesKeys)
        {
            play.Press("ArrowDown");
            json.WriteString("afterDown", play.Html(Width, Height));
        }

        json.WriteEndObject();
    }
}
