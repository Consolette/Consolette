using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Consolette;

// Themes in files. The file has one line for every color, and only "accent" is needed: { "accent": "#ff8800" }.
public sealed partial record UiTheme
{
    /// <summary>
    /// Reads a theme from a JSON file: <c>UI.Theme = UiTheme.Load("brand.json")</c>. One color is enough,
    /// <c>{ "accent": "#ff8800" }</c>, and what is missing is made from it. <c>"from": "Nord"</c> starts with a built-in theme.
    /// </summary>
    public static UiTheme Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            return FromJson(File.ReadAllText(path));
        }
        catch (FormatException e)
        {
            throw new FormatException($"{Path.GetFileName(path)}: {e.Message}", e);
        }
    }

    /// <summary>Writes all colors into a JSON file, for <see cref="Load"/> or as a start for a theme of your own.</summary>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        File.WriteAllText(path, ToJson() + "\n");
    }

    /// <summary>Reads a theme from a JSON text, see <see cref="Load"/>. Comments are allowed.</summary>
    public static UiTheme FromJson(string json) => new ThemeReader(json).Read();

    /// <summary>All colors as a JSON text, see <see cref="Save"/>.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>(1024);
        using (var json = new Utf8JsonWriter(bytes, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            json.WriteStartObject();
            json.WriteString("name", Name);
            json.WriteBoolean("light", IsLight);
            if (Glyphs == ThemeGlyphs.Ascii) json.WriteBoolean("ascii", true);
            foreach (ThemeColor color in ThemeColor.All) json.WriteString(color.Name, color.Of(this).ToText());
            Write(json, "series", Series);
            Write(json, "gradient", Gradient.Colors);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);

        static void Write(Utf8JsonWriter json, string name, IReadOnlyList<UiColor> colors)
        {
            json.WriteStartArray(name);
            foreach (UiColor color in colors) json.WriteStringValue(color.ToText());
            json.WriteEndArray();
        }
    }
}

/// <summary>One color of a theme: its name in a file, and how it is read and changed.</summary>
internal sealed record ThemeColor(string Name, Func<UiTheme, UiColor> Of, Func<UiTheme, UiColor, UiTheme> With)
{
    public static ThemeColor[] All { get; } =
    [
        new("background", t => t.Background, (t, c) => t with { Background = c }),
        new("surface", t => t.Surface, (t, c) => t with { Surface = c }),
        new("selection", t => t.Selection, (t, c) => t with { Selection = c }),
        new("border", t => t.Border, (t, c) => t with { Border = c }),
        new("text", t => t.Text, (t, c) => t with { Text = c }),
        new("muted", t => t.Muted, (t, c) => t with { Muted = c }),
        new("accent", t => t.Accent, (t, c) => t with { Accent = c }),
        new("secondary", t => t.Secondary, (t, c) => t with { Secondary = c }),
        new("success", t => t.Success, (t, c) => t with { Success = c }),
        new("warning", t => t.Warning, (t, c) => t with { Warning = c }),
        new("error", t => t.Error, (t, c) => t with { Error = c }),
        new("info", t => t.Info, (t, c) => t with { Info = c }),
    ];
}

/// <summary>Reads a theme and says in simple words what is wrong with it.</summary>
internal sealed class ThemeReader(string json)
{
    private readonly Dictionary<string, UiColor> _colors = [];
    private UiColor[]? _series, _gradient;
    private string? _name, _from;
    private bool? _light, _ascii;

    public UiTheme Read()
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using JsonDocument file = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (file.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException("A theme is an object with colors, for example { \"accent\": \"#ff8800\" }.");
            foreach (JsonProperty part in file.RootElement.EnumerateObject()) Take(part.Name, part.Value);
        }
        catch (JsonException e)
        {
            throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"This is not correct JSON, look at line {(e.LineNumber ?? 0) + 1}."), e);
        }

        return Make();
    }

    private void Take(string name, JsonElement value)
    {
        switch (name)
        {
            case "name": _name = Text(name, value); break;
            case "from": _from = Text(name, value); break;
            case "light": _light = YesOrNo(name, value); break;
            case "ascii": _ascii = YesOrNo(name, value); break;
            case "series": _series = Colors(name, value); break;
            case "gradient": _gradient = Colors(name, value); break;
            case "$schema": break;
            default:
                if (!Array.Exists(ThemeColor.All, color => color.Name == name)) throw Unknown(name);
                _colors[name] = Color(name, value);
                break;
        }
    }

    private UiTheme Make()
    {
        UiTheme theme = Start();
        foreach (ThemeColor color in ThemeColor.All)
        {
            // One color makes a theme that can be read. All other colors stay as they are in the file.
            bool made = color.Name == "accent" && _from is null && _colors["accent"].Kind == ColorKind.Rgb;
            if (!made && _colors.TryGetValue(color.Name, out UiColor own)) theme = color.With(theme, own);
        }

        if (_series is not null) theme = theme with { Series = _series };
        if (_gradient is not null) theme = theme with { Gradient = new Gradient(_gradient) };
        if (_ascii == true) theme = theme.WithAsciiGlyphs();
        return theme with { Name = _name ?? theme.Name, IsLight = _light ?? theme.IsLight };
    }

    private UiTheme Start()
    {
        if (_from is not null) return UiThemes.Find(_from) ?? throw new FormatException($"There is no theme \"{_from}\".{Nearest.Hint(_from, UiThemes.All.Select(theme => theme.Name))}");
        if (!_colors.TryGetValue("accent", out UiColor accent)) throw new FormatException("A theme needs at least one color: { \"accent\": \"#ff8800\" }.");
        return _colors.TryGetValue("background", out UiColor background) && background.Kind != ColorKind.None ? UiTheme.From(accent, background) : UiTheme.From(accent, _light ?? false);
    }

    private static FormatException Unknown(string name)
    {
        string[] names = [.. ThemeColor.All.Select(color => color.Name), "series", "gradient", "name", "light", "ascii", "from"];
        string similar = Nearest.Hint(name, names);
        return new FormatException($"A theme has no \"{name}\".{(similar.Length > 0 ? similar : $" It has {string.Join(", ", names)}.")}");
    }

    private static string Text(string name, JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new FormatException($"\"{name}\" has to be a text.");

    private static bool YesOrNo(string name, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new FormatException($"\"{name}\" has to be true or false."),
    };

    private static UiColor Color(string name, JsonElement value)
    {
        string text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
        if (text == "none") return UiColor.None;
        return UiColor.TryParse(text, out UiColor color) ? color
            : throw new FormatException($"\"{name}\": \"{text}\" is not a color. Use a name such as \"orange\", a value such as \"#ff8800\" or a number from 0 to 255.");
    }

    private static UiColor[] Colors(string name, JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0
        ? [.. value.EnumerateArray().Select(color => Color(name, color))]
        : throw new FormatException($"\"{name}\" has to be a list of colors, for example [\"#ff8800\", \"teal\"].");
}

internal static class ColorText
{
    /// <summary>The color the way <see cref="UiColor.Parse"/> reads it: "#ff8800", "208" for a palette color, or "none".</summary>
    public static string ToText(this UiColor color) => color.Kind switch
    {
        ColorKind.None => "none",
        ColorKind.Rgb => color.ToString(),
        _ => color.Index.ToString(CultureInfo.InvariantCulture),
    };
}
