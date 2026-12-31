using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

/// <summary>
/// Writes what a component shows as JSON, for a command with <c>--json</c>. A value keeps its kind: a number is a number, and a time is written
/// so that every program can read it. The outermost list has a line for each of its items.
/// </summary>
internal sealed class DataWriter
{
    private readonly StringBuilder _text = new();
    private bool _follows; // something stands before it in this object, so a comma comes first

    /// <summary>The whole document.</summary>
    public override string ToString() => _text.ToString();

    // ------------------------------------------------------------------ groups

    /// <summary>A list. The outermost one has a line for each item, another one only with <paramref name="lines"/>.</summary>
    public void List<T>(IEnumerable<T> items, Action<T> write, bool lines = false)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack(); // a list can contain itself, and the end of the stack cannot be caught
        string line = lines || _text.Length == 0 ? Environment.NewLine + " " : string.Empty;
        bool any = false;
        _text.Append('[');
        foreach (T item in items)
        {
            if (any) _text.Append(',');
            if (any || lines) _text.Append(line);
            any = true;
            write(item);
        }

        _text.Append(']');
    }

    /// <summary>Names with values. <paramref name="write"/> calls <see cref="Pair"/> or <see cref="Name"/> for each of them.</summary>
    public void Object(Action write)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        bool follows = _follows;
        _follows = false;
        _text.Append('{');
        write();
        _text.Append('}');
        _follows = follows;
    }

    public void Pair(string name, object? value)
    {
        Name(name);
        Value(value);
    }

    /// <summary>The kind of what stands in this object, as JSON Schema and the tools of agents call it.</summary>
    public void Type(string kind) => Pair("type", kind);

    /// <summary>An object for things that have a title each. A name that comes twice gets a number.</summary>
    public void Object<T>(IEnumerable<T> items, Func<T, string> name, Action<T> write)
    {
        var taken = new HashSet<string>();
        Object(() =>
        {
            foreach (T item in items)
            {
                Name(DataNames.Free(name(item), taken, "value"));
                write(item);
            }
        });
    }

    /// <summary>The name of what is written next.</summary>
    public void Name(string name)
    {
        Next();
        Text(name);
        _text.Append(':');
    }

    /// <summary>The same for a name that has its backslashes already.</summary>
    public void QuotedName(string name)
    {
        Next();
        _text.Append('"').Append(name).Append("\":");
    }

    private void Next()
    {
        if (_follows) _text.Append(',');
        _follows = true;
    }

    /// <summary>The rows of a table: an object for each of them, with the names of the columns. In front stands the group that the row is in.</summary>
    public void Rows(IReadOnlyCollection<ColumnSpec> columns, bool grouped, IEnumerable<(object? Group, object?[] Values)> rows)
    {
        var taken = new HashSet<string>();
        string[] names = [.. columns.Select((column, i) => DataNames.Free(column.Name ?? DataNames.Of(column.Property ?? column.Header.PlainText), taken, $"column{i + 1}"))];
        string group = grouped ? DataNames.Free("group", taken, string.Empty) : string.Empty;
        List(rows, row => Object(() =>
        {
            if (grouped) Pair(group, row.Group);
            for (int i = 0; i < names.Length; i++) Pair(names[i], i < row.Values.Length ? row.Values[i] : null);
        }));
    }

    // ------------------------------------------------------------------ values

    public void Value(object? value)
    {
        CultureInfo same = CultureInfo.InvariantCulture;
        switch (value)
        {
            case null or DBNull: Raw("null"); break;
            case string text: Text(text); break;
            case UiComponent component: component.WriteValue(this); break;
            case TableCell cell: cell.WriteValue(this); break;
            case bool yes: Raw(yes ? "true" : "false"); break;
            case char letter: Text(letter.ToString()); break;
            case DateTime time: Text(time.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", same)); break;
            case DateTimeOffset time: Text(time.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz", same)); break;
            case DateOnly day: Text(day.ToString("yyyy-MM-dd", same)); break;
            case TimeOnly time: Text(time.ToString("HH:mm:ss.FFFFFFF", same)); break;
            case TimeSpan time: Text(time.ToString("c", same)); break;
            case Enum or Guid: Text(value.ToString()!); break;
            case Uri address: Text(address.OriginalString); break;
            case byte[] bytes: Text(Convert.ToBase64String(bytes)); break;
            case IFormattable number when ValueFormat.IsNumber(value): Number(number.ToString(null, same)); break;
            case ITuple or IEnumerable: Several(value); break;
            case JsonElement json: Json(json); break;
            case JsonDocument json: Json(json.RootElement); break;
            default: Text(RowKit.Text(value)); break;
        }
    }

    private void Several(object value)
    {
        switch (value)
        {
            case JsonNode node:
                using (JsonDocument json = JsonDocument.Parse(node.ToJsonString())) Json(json.RootElement);
                break;
            case ITuple tuple:
                List(Enumerable.Range(0, tuple.Length), i => Value(tuple[i]));
                break;
            case IDictionary entries:
                Object(() =>
                {
                    foreach (DictionaryEntry entry in entries) Pair(DataNames.OfKey(entry.Key), entry.Value);
                });
                break;
            case not null when ObjectParts.IsDictionary(value):
                Object(() =>
                {
                    foreach ((string name, object? one) in ObjectParts.Entries(value)) Pair(name, one);
                });
                break;
            default:
                List(((IEnumerable)value!).Cast<object?>(), Value);
                break;
        }
    }

    /// <summary>JSON without the blanks and lines between its parts. Dots stand for the values with a name that is hidden.</summary>
    public void Json(JsonElement json, HashSet<string>? hidden = null)
    {
        switch (json.ValueKind)
        {
            case JsonValueKind.Object:
                Object(() =>
                {
                    foreach (JsonProperty property in json.EnumerateObject())
                    {
                        Name(property.Name);
                        if (hidden?.Contains(property.Name) == true) Text(DataNode.Dots);
                        else Json(property.Value, hidden);
                    }
                });
                break;
            case JsonValueKind.Array:
                List(json.EnumerateArray(), item => Json(item, hidden));
                break;
            case JsonValueKind.String:
                Text(JsonView.Text(json));
                break;
            default:
                Raw(json.ValueKind == JsonValueKind.Undefined ? "null" : json.GetRawText());
                break;
        }
    }

    /// <summary>A number as somebody has written it. JSON has no number for infinity, so that one is a text.</summary>
    public void Number(string number)
    {
        if (DataNames.IsNumber(number)) Raw(number);
        else Text(number);
    }

    /// <summary>What is JSON already.</summary>
    public void Raw(string json) => _text.Append(json);

    /// <summary>A text. A half of a character, for example of an emoji that was cut, is no text for other programs.</summary>
    public void Text(string text)
    {
        _text.Append('"');
        int done = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is >= ' ' and not ('"' or '\\' or (>= '\x7f' and <= '\x9f')) && !char.IsSurrogate(c)) continue;
            if (i + 1 < text.Length && char.IsSurrogatePair(c, text[i + 1]))
            {
                i++;
                continue;
            }

            _text.Append(text, done, i - done);
            done = i + 1;
            _ = c switch
            {
                '"' => _text.Append("\\\""),
                '\\' => _text.Append(@"\\"),
                '\n' => _text.Append("\\n"),
                '\r' => _text.Append("\\r"),
                '\t' => _text.Append("\\t"),
                _ when char.IsSurrogate(c) => _text.Append('\ufffd'),
                _ => _text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)),
            };
        }

        _text.Append(text, done, text.Length - done).Append('"');
    }

    /// <summary>The same document with only ASCII characters, for a console that does not know all others.</summary>
    public static string InAscii(string json)
    {
        if (Ascii.IsValid(json)) return json;
        var ascii = new StringBuilder(json.Length + 32);
        foreach (char c in json)
        {
            if (char.IsAscii(c)) ascii.Append(c);
            else ascii.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
        }

        return ascii.ToString();
    }
}
