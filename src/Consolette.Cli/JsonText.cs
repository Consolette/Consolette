using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Consolette.Cli;

/// <summary>Writes answers as one line of JSON, for the next program.</summary>
internal static class JsonText
{
    private static readonly JsonWriterOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>One object. A value is a text, a number, yes or no, a list of texts, or null.</summary>
    public static string Of(IEnumerable<KeyValuePair<string, object?>> values)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, Readable))
        {
            json.WriteStartObject();
            foreach (var (name, value) in values)
            {
                json.WritePropertyName(name);
                Write(json, value);
            }

            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>A cell came as a text: "41.5" is a number, "true" is yes, and "007" stays a text.</summary>
    public static object? Guess(string? cell) => cell switch
    {
        "true" => true,
        "false" => false,
        { Length: > 0 and < 28 } when Data.TryNumber(cell, out _) && decimal.TryParse(cell, out decimal number) && Text(number) == cell => number,
        _ => cell,
    };

    private static string Text(decimal number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static void Write(Utf8JsonWriter json, object? value)
    {
        switch (value)
        {
            case null: json.WriteNullValue(); break;
            case bool yes: json.WriteBooleanValue(yes); break;
            case long number: json.WriteNumberValue(number); break;
            case int number: json.WriteNumberValue(number); break;
            case decimal number: json.WriteNumberValue(number); break;
            case IEnumerable<string> list:
                json.WriteStartArray();
                foreach (string item in list) json.WriteStringValue(item);
                json.WriteEndArray();
                break;
            default: json.WriteStringValue(value.ToString()); break;
        }
    }
}
