using System.Globalization;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

/// <summary>An entry of a log as one line of JSON: a program can read it, and on a terminal it has the colors of the log.</summary>
internal static class JsonLine
{
    // Signs, letters of every language and emoji stay as they are. Quotes and control characters do not.
    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

    /// <summary>The names that every line has. A value with such a name gets a "_" behind it, so that no name is there twice.</summary>
    private static readonly string[] Own = ["time", "level", "from", "text", "error"];

    public static Row Of(LogEntry entry, string level, string time, bool withPlaces, UiStyle color, UiTheme theme)
    {
        Row row = RowKit.Of("{", theme.MutedStyle);
        if (time.Length > 0) Put(row, "time", entry.Time.ToString(time, CultureInfo.InvariantCulture), theme.TextStyle, theme);
        Put(row, "level", level, color, theme);
        if (entry.Category.Length > 0) Put(row, "from", entry.Category, theme.AccentStyle.Bold(false), theme);
        Put(row, "text", entry.Text.PlainText, entry.Kind == LogKind.Error ? theme.ErrorStyle : theme.TextStyle, theme);
        (string Name, object? Value)[] values = entry.Data.Length == 0 ? entry.Values : [.. entry.Values, .. entry.Data];
        for (int i = 0; i < values.Length; i++)
        {
            (string name, object? value) = values[i];
            if (IsNamedAgain(values, i)) continue;
            Name(row, Own.AsSpan().Contains(name) ? name + "_" : name, theme);
            row.Put(Value(value), theme.InfoStyle);
        }

        if (entry.Error is { } error)
        {
            Name(row, "error", theme);
            Put(row, error, withPlaces, theme);
        }

        return row.Put("}", theme.MutedStyle);
    }

    /// <summary>The line on a terminal. It breaks behind a comma, so what somebody copies from there is still JSON.</summary>
    public static List<Row> Wrapped(Row line, int width)
    {
        var rows = new List<Row> { new() };
        int used = 0;
        for (int from = 0; from < line.Count;)
        {
            int to = from, columns = 0;
            do columns += CharacterWidth.Width(line[to].Text);
            while (line[to++].Text != "," && to < line.Count);

            if (used > 0 && used + columns > width)
            {
                rows.Add(width > 20 ? RowKit.Of("  ", default) : []);
                used = rows[^1].Columns();
            }

            for (; from < to; from++) rows[^1].Put(line[from].Text, line[from].Style);
            used += columns;
        }

        for (int i = rows.Count - 1; i >= 0; i--)
        {
            if (rows[i].Columns() <= width) continue;
            List<Row> parts = TextLayout.Wrap(rows[i], width); // one value alone is too long
            rows.RemoveAt(i);
            rows.InsertRange(i, parts);
        }

        return rows;
    }

    /// <summary>The value of one line says more than the one that the log has for all lines.</summary>
    private static bool IsNamedAgain((string Name, object? Value)[] values, int at)
    {
        for (int i = at + 1; i < values.Length; i++)
        {
            if (values[i].Name == values[at].Name) return true;
        }

        return false;
    }

    private static void Name(Row row, string name, UiTheme theme) =>
        row.Put(row[^1].Text.EndsWith('{') ? "" : ",", theme.MutedStyle).Put(Quoted(name) + ":", theme.MutedStyle);

    private static void Put(Row row, string name, string text, UiStyle style, UiTheme theme)
    {
        Name(row, name, theme);
        row.Put(Quoted(text), style);
    }

    private static void Put(Row row, Exception error, bool withPlaces, UiTheme theme)
    {
        int open = 0;
        for (Exception? one = error; one is not null && open < 5; one = one.InnerException)
        {
            if (open++ > 0) Name(row, "cause", theme);
            row.Put("{", theme.MutedStyle);
            Put(row, "type", one.GetType().FullName ?? one.GetType().Name, theme.ErrorStyle, theme);
            Put(row, "message", ErrorText.Of(one), theme.TextStyle, theme);
            if (withPlaces && one.StackTrace is { Length: > 0 } places) Put(row, "places", places, theme.MutedStyle, theme);
        }

        row.Put(new string('}', open), theme.MutedStyle);
    }

    private static string Quoted(string text) => "\"" + Encoder.Encode(text) + "\"";

    /// <summary>Numbers, yes and no, and nothing stay what they are. Times are written so that every program can read them.</summary>
    private static string Value(object? value) => value switch
    {
        null => "null",
        bool yes => yes ? "true" : "false",
        double number when !double.IsFinite(number) => Quoted(number.ToString(CultureInfo.InvariantCulture)),
        float number when !float.IsFinite(number) => Quoted(number.ToString(CultureInfo.InvariantCulture)),
        byte or sbyte or short or ushort or int or uint or long or ulong or Int128 or UInt128 or BigInteger or nint or nuint or float or double or decimal or Half =>
            ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
        DateTime time => Quoted(time.ToString("O", CultureInfo.InvariantCulture)),
        DateTimeOffset time => Quoted(time.ToString("O", CultureInfo.InvariantCulture)),
        DateOnly day => Quoted(day.ToString("O", CultureInfo.InvariantCulture)),
        TimeOnly time => Quoted(time.ToString("O", CultureInfo.InvariantCulture)),
        TimeSpan time => Quoted(time.ToString("c", CultureInfo.InvariantCulture)),
        string text => Quoted(text),
        JsonElement json => json.ValueKind == JsonValueKind.Undefined ? "null" : json.GetRawText().ReplaceLineEndings(" "),
        Enum name => Quoted(name.ToString()),
        JsonNode json => json.ToJsonString(),
        System.Collections.IEnumerable when UI.Values.Of(value) is null && ObjectParts.KindOf(value.GetType()) == ObjectKind.Dictionary =>
            $"{{{string.Join(',', ObjectParts.Entries(value).Select(entry => Quoted(entry.Name) + ":" + Value(entry.Value)))}}}",
        System.Collections.IEnumerable list when UI.Values.Of(value) is null => $"[{string.Join(',', list.Cast<object?>().Select(Value))}]",
        _ => Quoted(RowKit.Text(value)),
    };
}
