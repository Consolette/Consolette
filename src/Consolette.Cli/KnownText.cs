using System.Text;
using System.Text.Json;

namespace Consolette.Cli;

/// <summary>
/// Finds out what a text is, for <c>cui show</c>. It says something only when it is sure, because a text that stays as it is does less harm
/// than a table with a row in the place of the names. So every rule here looks for a reason and not for a possibility.
/// </summary>
internal static class KnownText
{
    /// <summary>Longer texts are no names of columns.</summary>
    private const int LongestName = 40;

    // The only signs that stand in a name beside letters and digits: "%CPU", "SIZE/OFF", "count(*)", "Price ($)", "Mounted on".
    private const string SignsOfNames = " _-./%#()*&+'$€?";

    private static readonly string[] LinesOfPatch =
        ["diff ", "index ", "--- ", "+++ ", "@@ -", "new file mode ", "deleted file mode ", "similarity index ", "rename from ", "rename to ", "Binary files "];

    /// <summary>JSON, a patch or a table. Null for everything else, and for a text that has its own colors.</summary>
    /// <param name="text">The whole text.</param>
    /// <param name="width">The columns of the window. Text with columns stays as it is when a table has no room.</param>
    /// <param name="isTable">Something else says already that the first line has the names, for example a file that is called "people.tsv".</param>
    public static UiComponent? Find(string text, int width, bool isTable = false)
    {
        if (text.AsSpan().ContainsAny('\x1b', '\0')) return null;
        text = Source.Lines(text.TrimStart('\ufeff'));
        return FindJson(text) ?? FindPatch(text) ?? FindTable(text, width, isTable);
    }

    /// <summary>
    /// False when the first line says already that this is only text. Then nobody has to wait for the rest. It never says no to something that
    /// <see cref="Find"/> knows.
    /// </summary>
    public static bool MayBegin(string firstLine)
    {
        string line = firstLine.TrimStart('\ufeff').Trim();
        if (line.Length == 0 || line.StartsWith("diff ", StringComparison.Ordinal) || line.StartsWith("--- ", StringComparison.Ordinal)) return true;
        if (line[0] is '[' or '{') return JsonSoFar(Encoding.UTF8.GetBytes(line)) is not JsonPart.None;
        foreach (string mark in (string[])["\t", ",", ";", "|", "  "])
        {
            string[] cells = [.. line.Split(mark, StringSplitOptions.RemoveEmptyEntries).Select(cell => cell.Trim().Trim('"'))];
            if (cells.Length > 1 && Array.TrueForAll(cells, cell => HasSignsOfName(cell, mark is "," or ";"))) return true;
        }

        return false;
    }

    // ------------------------------------------------------------------ JSON

    /// <summary>What the beginning of a text is.</summary>
    public enum JsonPart
    {
        /// <summary>No JSON.</summary>
        None,

        /// <summary>JSON whose end is missing.</summary>
        Open,

        /// <summary>One value is there, and more can come.</summary>
        Whole,
    }

    /// <summary>Looks at the beginning of a text that comes in pieces. Only a list or an object counts, because any number is JSON too.</summary>
    public static JsonPart JsonSoFar(ReadOnlySpan<byte> text)
    {
        if (text.TrimStart(" \t\r\n"u8) is not [(byte)'[' or (byte)'{', ..]) return JsonPart.None;
        var reader = new Utf8JsonReader(text, isFinalBlock: false, new JsonReaderState(Options));
        try
        {
            while (reader.Read())
                if (reader.CurrentDepth == 0 && reader.TokenType is not (JsonTokenType.StartArray or JsonTokenType.StartObject)) return JsonPart.Whole;
            return JsonPart.Open;
        }
        catch (JsonException)
        {
            return JsonPart.None;
        }
    }

    // Comments are a mistake here: the picture would not have them.
    private static JsonReaderOptions Options => new() { AllowMultipleValues = true, MaxDepth = 256 };

    private static UiComponent? FindJson(string text)
    {
        if (text.TrimStart() is not ['[' or '{', ..]) return null;
        var values = new List<JsonElement>();
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), Options);
            while (reader.Read()) values.Add(JsonElement.ParseValue(ref reader));
        }
        catch (JsonException)
        {
            return null; // "[12:30] started"
        }

        // A list, or one thing in every line.
        List<JsonElement> items = values is [{ ValueKind: JsonValueKind.Array } list] ? [.. list.EnumerateArray()] : values.Count > 1 ? values : [];
        if (items.Count > 0 && items.TrueForAll(IsRow)) return DataCommands.TableOf(Data.Parse(text, "json"));
        return values.Count == 1 ? JsonView.From(values[0]) : JsonView.From($"[{string.Join(',', values.Select(value => value.GetRawText()))}]");
    }

    /// <summary>True for a thing whose values fit into cells.</summary>
    private static bool IsRow(JsonElement item) => item.ValueKind == JsonValueKind.Object && item.EnumerateObject().Any()
        && item.EnumerateObject().All(one => IsSimple(one.Value) || (one.Value.ValueKind == JsonValueKind.Array && one.Value.EnumerateArray().All(IsSimple)));

    private static bool IsSimple(JsonElement value) => value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array);

    // ------------------------------------------------------------------ patches

    private static DiffView? FindPatch(string text)
    {
        if (!text.StartsWith("diff ", StringComparison.Ordinal) && !text.StartsWith("--- ", StringComparison.Ordinal)) return null;
        // What the picture leaves out has to stay: the message of a commit, a file that only got another name.
        bool isPatch = Array.TrueForAll(text.Split('\n'), line => line.Length == 0 || line[0] is ' ' or '+' or '-' or '\\' || Array.Exists(LinesOfPatch, begin => line.StartsWith(begin, StringComparison.Ordinal)));
        return isPatch && Array.TrueForAll(text.Split("\ndiff "), file => file.Contains("\n@@ -", StringComparison.Ordinal) || file.Contains("\nBinary files ", StringComparison.Ordinal))
            ? DiffView.FromPatch(text) : null;
    }

    // ------------------------------------------------------------------ tables

    private static UiComponent? FindTable(string text, int width, bool isTable)
    {
        if (Data.CsvMark(text) is { } mark)
        {
            // The first line of a CSV has the names, everybody does it like that. Tabs and "|" stand between values without names too.
            Data data = Data.Parse(text, mark == '\t' ? "tsv" : "csv");
            return data.Uneven is null && HasNames(data, isTable || mark is ',' or ';', mark is ',' or ';') ? DataCommands.TableOf(data) : null;
        }

        // Some programs print several tables with an empty line between them, such as "kubectl get all".
        var tables = new List<UiComponent>();
        foreach (List<string> part in Parts(text))
        {
            if (Columns(part, width) is not { } table) return null;
            tables.Add(table);
        }

        return tables.Count > 1 ? new Stack(tables).Gap(1) : tables.FirstOrDefault();
    }

    private static List<List<string>> Parts(string text)
    {
        var parts = new List<List<string>>();
        bool goesOn = false;
        foreach (string line in text.Split('\n'))
        {
            bool isEmpty = string.IsNullOrWhiteSpace(line);
            if (!isEmpty && !goesOn) parts.Add([]);
            if (!isEmpty) parts[^1].Add(line);
            goesOn = !isEmpty;
        }

        return parts;
    }

    /// <summary>The columns that "df", "ps" and "docker ps" print.</summary>
    private static Table? Columns(List<string> lines, int width)
    {
        // "sqlite3", "pip list" and PowerShell draw lines below the names, one for each column. "winget" draws a single one.
        int underlines = lines.Count > 1 && !lines[1].AsSpan().ContainsAnyExcept('-', '=', ' ') ? lines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length : 0;
        if (underlines > 0) lines.RemoveAt(1);
        if (underlines < 2 && !lines[0].Trim().Contains("  ", StringComparison.Ordinal)) return null;
        Data data = Data.Parse(string.Join('\n', lines), "columns");
        if (!HasNames(data, underlines == 1 || underlines == data.Headers.Count, isCsv: false)) return null;

        // The text has columns already. So it stays when the window is too narrow for a better table. But the lines of "ps aux" can be very
        // long in a pipe: then a table with "…" at the end of long cells is still better than lines that go on in the next row.
        int height = lines.Sum(line => ((CharacterWidth.Width(line) - 1) / width) + 1);
        Table table = DataCommands.TableOf(data);
        if (Fits(table, data, width, height)) return table;
        if (height <= 2 * lines.Count) return null;
        table = DataCommands.TableOf(data, shorten: true);
        return Fits(table, data, width, height) ? table : null;
    }

    /// <summary>
    /// True when the table is not much higher than the text, and breaks no name of a column, no number and no word of the first column, which says
    /// what the row is. Half a number is another number.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="data">What is in it.</param>
    /// <param name="width">The columns of the window.</param>
    /// <param name="height">The rows that the text needs in this window.</param>
    private static bool Fits(Table table, Data data, int width, int height)
    {
        if (UI.Plain) return true; // words and no columns
        if (table.Measure(width).Height > height + (data.Rows.Count / 2) + 2) return false;
        string shown = table.ToText(width), first = shown.Split('\n', 2)[0];
        return data.Headers.TrueForAll(name => first.Contains(name.Split(' ')[0], StringComparison.Ordinal))
            && Enumerable.Range(0, data.Headers.Count).Where(c => c == 0 || data.IsNumeric(c)).All(c => shown.Contains(LongestWord(data, c), StringComparison.Ordinal));
    }

    private static string LongestWord(Data data, int column) => data.Rows.SelectMany(row => (row[column] ?? "").Split(' ')).MaxBy(word => word.Length)!;

    /// <summary>True when the first line has the names of the columns, and is not only the first of many rows.</summary>
    private static bool HasNames(Data data, bool isSure, bool isCsv)
    {
        List<string> names = data.Headers;
        // The first column has often no name: "free" does it, and tables that were saved with the number of every row.
        if (data.Rows.Count == 0 || names.Count < 2 || !names.Index().All(one => IsName(one.Item, isCsv) || (one.Index == 0 && one.Item.Length == 0))) return false;
        return names.Distinct(StringComparer.Ordinal).Count() == names.Count && (isSure || InCapitals(data) || IsCalledName(names) || StandsOverNumbers(data));
    }

    /// <summary>True for a text that can be the name of a column.</summary>
    private static bool IsName(string text, bool isCsv) =>
        text.Length <= LongestName && text == text.Trim() && !text.Contains("  ", StringComparison.Ordinal) && HasSignsOfName(text, isCsv);

    /// <summary>Data has other signs than names, or a number.</summary>
    private static bool HasSignsOfName(string text, bool isCsv)
    {
        if (text.Length == 0) return false;
        if (text.EndsWith("-blocks", StringComparison.Ordinal)) return true; // "1K-blocks" of "df"
        if (isCsv && Data.IsYear(text)) return true;
        if (!char.IsLetter(text[0]) && text[0] is not ('%' or '#' or '_')) return false;
        int open = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '(') open++;
            else if (c == ')' && --open < 0) return false; // "foo(a,b)" is code
            if (char.IsLetterOrDigit(c))
            {
                // "Q1 2026" is a name in a CSV. In columns "Release 1.2" is a value, and "IPv4" a name.
                if (!isCsv && char.IsDigit(c) && !char.IsLetterOrDigit(text[i - 1])) return false;
            }
            else if (!SignsOfNames.Contains(c) && (isCsv || c != ':' || i == text.Length - 1)) return false; // "MAJ:MIN", but not "Name:"
        }

        return open == 0;
    }

    /// <summary>"NAME READY STATUS": all names are in capitals, and the values are not.</summary>
    private static bool InCapitals(Data data) => data.Headers.TrueForAll(name => name.Length == 0 || (name.Any(char.IsUpper) && !name.Any(char.IsLower)))
        && data.Rows.Exists(row => Array.Exists(row, cell => cell!.Any(c => char.IsLower(c) || char.IsDigit(c))));

    /// <summary>"Name  Status  User  File". With two columns it could be a fact: "Name  Ann".</summary>
    private static bool IsCalledName(List<string> names) => names.Count > 2 && (names[0].Equals("name", StringComparison.OrdinalIgnoreCase) || names[0].Equals("id", StringComparison.OrdinalIgnoreCase));

    /// <summary>Below a word stand only numbers. In one row, or in two columns such as "Host  apple" above "Port  8080", that can be an accident.</summary>
    private static bool StandsOverNumbers(Data data)
    {
        int numbers = Enumerable.Range(0, data.Headers.Count).Count(c => data.Headers[c].Length > 0 && !data.Headers[c].Any(char.IsDigit) && AreNumbers(c));
        return data.Headers.Count > 2 && (numbers > 1 || (numbers == 1 && data.Rows.Count > 1));

        bool AreNumbers(int column) => data.Rows.Exists(row => !Data.IsMissing(row[column]))
            && data.Rows.TrueForAll(row => Data.IsMissing(row[column]) || Data.IsNumber(row[column]!) || Version.TryParse(row[column], out _));
    }
}
