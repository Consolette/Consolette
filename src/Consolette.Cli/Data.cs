using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Consolette.Cli;

/// <summary>Rows and columns that came from a pipe, a file or the command line.</summary>
internal sealed class Data
{
    public List<string> Headers { get; private init; } = [];

    /// <summary>The cells as text, one for every header. A missing value is null.</summary>
    public List<string?[]> Rows { get; private init; } = [];

    /// <summary>What the text was, one of the <see cref="Formats"/>.</summary>
    public string Format { get; private set; } = "";

    /// <summary>False when the first line had no names, so the columns have numbers.</summary>
    public bool HasNames { get; private init; } = true;

    /// <summary>What to say about a CSV whose lines do not all have as many values as the first one. Null when they do.</summary>
    public string? Uneven { get; private init; }

    /// <summary>True when nothing came: an empty list or an empty text. There can be columns that somebody has asked for.</summary>
    public bool IsEmpty => Rows.Count == 0 && Format.Length == 0;

    public static string[] Formats { get; } = ["auto", "json", "csv", "tsv", "columns", "lines"];

    /// <summary>Reads a text in one of the <see cref="Formats"/>. "auto" looks at the text.</summary>
    public static Data Parse(string text, string format = "auto")
    {
        text = Source.WithoutColors(Source.Lines(text.TrimStart('\ufeff')));
        if (format == "auto") format = Guess(text);
        Data data = format switch
        {
            "json" => FromJson(text),
            "csv" => FromCsv(text, CsvMark(text) ?? AlmostCsvMark(text) ?? ','),
            "tsv" => FromCsv(text, '\t'),
            _ when text.Length == 0 => new Data(),
            "columns" => FromRecords(Aligned(text)),
            _ => new Data { Headers = ["Value"], Rows = [.. text.Split('\n').Where(line => line.Length > 0).Select(line => new string?[] { line })] },
        };
        data.Format = format;
        return data;
    }

    /// <summary>What kind of text this is.</summary>
    public static string Guess(string text)
    {
        string start = text.TrimStart();
        if (start.Length > 0 && start[0] is '[' or '{')
        {
            try
            {
                ReadJson(text);
                return "json";
            }
            catch (JsonException)
            {
                // Lines that only look like JSON, for example a log with "[12:30]".
            }
        }

        if (CsvMark(text) is { } mark) return mark == '\t' ? "tsv" : "csv";

        // Columns have wide gaps in the first line. A sentence does not.
        string head = text.Split('\n', 2)[0].Trim();
        return head.Contains("  ", StringComparison.Ordinal) && Aligned(text) is { Count: > 1 } rows && rows[0].Length > 1 ? "columns"
            : AlmostCsvMark(text) is { } almost ? almost == '\t' ? "tsv" : "csv" : "lines";
    }

    /// <summary>Only these columns, in this order. "cpu:Load" gives a column another name.</summary>
    public Data Pick(string columns)
    {
        var picked = NamesOf(columns).Select(one => (At: Column(one.Name), one.Title)).ToList();
        return With([.. picked.Select(p => p.Title ?? Headers[p.At])], Rows.Select(row => picked.Select(p => row[p.At]).ToArray()));
    }

    /// <summary>The words of "name,cpu:Load": the columns and their other names.</summary>
    public static IEnumerable<(string Name, string? Title)> NamesOf(string? columns) =>
        Source.Parts(columns).Select(part => part.Split(':', 2)).Select(names => (names[0], names.Length > 1 ? names[1] : null));

    /// <summary>All columns but these. The last one stays.</summary>
    public Data Without(params int[] columns)
    {
        int[] left = [.. Enumerable.Range(0, Headers.Count).Except(columns)];
        return left.Length == 0 || left.Length == Headers.Count ? this : With([.. left.Select(c => Headers[c])], Rows.Select(row => left.Select(c => row[c]).ToArray()));
    }

    /// <summary>Sorted by a column, numbers as numbers. "-cpu" starts with the largest.</summary>
    public Data Sort(string column)
    {
        bool down = column.StartsWith('-');
        int at = Column(down ? column[1..] : column);
        string Cell(string?[] row) => row[at] ?? "";
        IOrderedEnumerable<string?[]> sorted = IsNumeric(at)
            ? (down ? Rows.OrderByDescending(r => ToNumber(Cell(r))) : Rows.OrderBy(r => ToNumber(Cell(r))))
            : (down ? Rows.OrderByDescending(Cell, StringComparer.OrdinalIgnoreCase) : Rows.OrderBy(Cell, StringComparer.OrdinalIgnoreCase));
        return With(Headers, sorted);
    }

    public static Data Of(string[] headers, IEnumerable<string?[]> rows) => new() { Headers = [.. headers], Rows = [.. rows] };

    private Data With(List<string> headers, IEnumerable<string?[]> rows) => new() { Headers = headers, Rows = [.. rows], Format = Format, HasNames = HasNames };

    /// <summary>The first line is data too; the columns get numbers as names.</summary>
    public Data WithoutHeader() => Headers.Count == 0 ? this : new() { Headers = [.. Headers.Select((_, i) => $"{i + 1}")], Rows = [[.. Headers], .. Rows], Format = Format, HasNames = false };

    /// <summary>The same rows. When the first line has data and no names, it is a row too.</summary>
    public Data WithFirstLine() => StartsWithData() ? WithoutHeader() : this;

    /// <summary>
    /// True when the first line has no names but data: a number is no name. Only a year is one, as long as the numbers below
    /// it are no years: "name,2025". In JSON the names are always names.
    /// </summary>
    public bool StartsWithData()
    {
        if (Format == "json") return false;
        for (int c = 0; c < Headers.Count; c++)
            if (TryNumber(Headers[c], out _) && !(IsYear(Headers[c]) && !Rows.TrueForAll(row => IsYear(row[c])))) return true;
        return false;
    }

    /// <summary>True for "2026". It is a number and also a name for a column.</summary>
    public static bool IsYear(string? text) => text?.Trim() is { Length: 4 } four && int.TryParse(four, NumberStyles.None, CultureInfo.InvariantCulture, out int year) && year is >= 1900 and < 2100;

    public Data Take(int rows) => With(Headers, Rows.Take(rows));

    /// <summary>The place of a column by its name or its number (1 is the first).</summary>
    public int Column(string name)
    {
        int at = Headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (at < 0 && int.TryParse(name, out int number) && number >= 1 && number <= Headers.Count) at = number - 1;
        return at >= 0 ? at : throw UiAppException.Unknown("column", name, Headers);
    }

    /// <summary>True when the column has numbers and nothing else.</summary>
    public bool IsNumeric(int column) => All(column, IsNumber);

    /// <summary>
    /// True for a column that stands on the right: one with numbers, also "1,234.50" or "1.234,50". Which number such a text is depends on the
    /// country, so nothing is calculated with it.
    /// </summary>
    public bool StandsRight(int column) => All(column, cell => IsNumber(cell) || LooksLikeNumber(Bare(cell)));

    // Empty cells do not count, but one cell has to be there.
    private bool All(int column, Predicate<string> fits)
    {
        bool any = false;
        foreach (string?[] row in Rows)
        {
            if (IsMissing(row[column])) continue;
            if (!fits(row[column]!)) return false;
            any = true;
        }

        return any;
    }

    /// <summary>True for a cell that says nothing: empty, or only a line.</summary>
    public static bool IsMissing(string? cell) => string.IsNullOrWhiteSpace(cell) || cell is "-" or "–";

    /// <summary>True for "41", "41.5%" and "12Gi".</summary>
    public static bool IsNumber(string cell) => TryNumber(Bare(cell), out _);

    /// <summary>The number in a cell: "41.5", "41.5%" and "12Gi" work, everything else is 0.</summary>
    public static double ToNumber(string? cell)
    {
        if (string.IsNullOrWhiteSpace(cell)) return 0;
        string text = cell.Trim();
        double times = 1;
        int end = text.Length;
        while (end > 0 && !char.IsAsciiDigit(text[end - 1])) end--;
        string unit = text[end..].Trim();
        if (unit.Length > 0 && unit != "%")
        {
            int power = "KMGTP".IndexOf(char.ToUpperInvariant(unit[0]));
            if (power >= 0) times = Math.Pow(1024, power + 1);
        }

        return TryNumber(text[..end], out double number) ? number * times : 0;
    }

    public static bool TryNumber(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

    /// <summary>The sum of a column, with as many decimals as its numbers have.</summary>
    public string Sum(int column)
    {
        string[] cells = [.. Rows.Where(row => row[column] is not null).Select(row => row[column]!.Trim())];
        int decimals = cells.Select(c => c.IndexOf('.') is >= 0 and int dot ? c[(dot + 1)..].TakeWhile(char.IsAsciiDigit).Count() : 0).DefaultIfEmpty(0).Max();
        return cells.Sum(ToNumber).ToString("F" + Math.Min(decimals, 6), CultureInfo.InvariantCulture);
    }

    // "1,234,567", "1.234,50", "1 234" and "0,5": groups of three digits with the same sign between them, and at the end maybe a fraction.
    private static bool LooksLikeNumber(string text)
    {
        string digits = text.TrimStart('-', '+');
        int first = digits.AsSpan().IndexOfAnyExceptInRange('0', '9'), last = digits.AsSpan().LastIndexOfAnyExceptInRange('0', '9');
        if (first < 1 || last == digits.Length - 1) return false;
        char between = digits[first];
        bool hasFraction = digits[last] is '.' or ',' && (first == last || digits[last] != between);
        string[] groups = (hasFraction ? digits[..last] : digits).Split(between);
        return groups.Length == 1 || (between is '.' or ',' or ' ' or '\'' or '’' or '\u00a0' or '\u202f' && first <= 3
            && groups.Skip(1).All(group => group.Length == 3 && group.All(char.IsAsciiDigit)));
    }

    // "41%" and "12G" stand right like numbers.
    private static string Bare(string cell)
    {
        cell = cell.Trim();
        if (cell.EndsWith('%')) return cell[..^1];
        if (cell.EndsWith("iB", StringComparison.Ordinal)) cell = cell[..^2];
        else if (cell.EndsWith('i') || cell.EndsWith('B')) cell = cell[..^1];
        return cell.Length > 1 && "KMGTPkmgtp".Contains(cell[^1]) && char.IsAsciiDigit(cell[^2]) ? cell[..^1] : cell;
    }

    // Every row gets a cell for every column, so nobody has to look how long a row is.
    private static Data FromRecords(List<string[]> records, string? uneven = null)
    {
        if (records.Count == 0) return new Data();
        // Marks too many at the end of a line are no columns.
        int first = records[0].Length, columns = records.Max(r => r.Length <= first ? first : Array.FindLastIndex(r, cell => cell.Length > 0) + 1);
        columns = Math.Max(first, columns);
        string[] Full(string[] record) => record.Length >= columns ? record[..columns] : [.. record, .. Enumerable.Repeat(string.Empty, columns - record.Length)];
        return new Data { Headers = [.. Full(records[0])], Rows = [.. records.Skip(1).Select(Full)], Uneven = uneven };
    }

    // ------------------------------------------------------------------ CSV

    private static Data FromCsv(string text, char mark)
    {
        var lines = new List<int>();
        List<string[]> records = Csv(text, mark, lines);
        // "helm list" fills its values up with spaces before every tab.
        if (mark == '\t') records = records.ConvertAll(record => Array.ConvertAll(record, cell => cell.TrimEnd()));
        int[] wrong = [.. Enumerable.Range(0, records.Count).Where(i => records[i].Length != records[0].Length)];
        if (wrong.Length == 0) return FromRecords(records);
        int count = records[wrong[0]].Length;
        return FromRecords(records, $"Line {lines[wrong[0]]} has {count} value{(count == 1 ? "" : "s")}, the head has {records[0].Length}"
            + (wrong.Length > 1 ? $" ({wrong.Length - 1} more like this)" : ""));
    }

    // The mark of a CSV in which a few lines have too many or too few values. Texts have commas too, so the first line needs real names,
    // more than half of the lines have to fit, and in those no space comes after a mark, as it does in a sentence.
    private static char? AlmostCsvMark(string text)
    {
        foreach (char mark in "\t,;|")
        {
            List<string[]> records = Csv(text, mark);
            if (records.Count < 3 || records[0].Length < 2 || !Array.TrueForAll(records[0], IsColumnName)) continue;
            List<string[]> fitting = records.FindAll(r => r.Length == records[0].Length);
            if (fitting.Count * 2 > records.Count && fitting.TrueForAll(r => !Array.Exists(r, cell => cell.StartsWith(' ')))) return mark;
        }

        return null;
    }

    private static bool IsColumnName(string text) => text.Length > 0 && (char.IsLetter(text[0]) || text[0] is '_' or '#' or '%' || IsYear(text));

    /// <summary>The mark that stands equally often in every line, or null.</summary>
    public static char? CsvMark(string text)
    {
        string[] lines = [.. text.Split('\n').Where(l => l.Length > 0).Take(20)];
        if (lines.Length == 0) return null;
        bool cut = text.Length > 20_000;
        string sample = cut ? string.Join('\n', lines) : text;
        foreach (char mark in "\t,;|")
        {
            // A quoted field can go over several lines, so records are counted and not lines.
            List<string[]> records = Csv(sample, mark);
            if (cut && records.Count > 1) records.RemoveAt(records.Count - 1); // its end may be missing
            int first = records.Count > 0 ? records[0].Length : 0;
            if (first < 2) continue;
            if (lines.Length == 1 ? mark == '\t' || !lines[0].Contains(mark + " ", StringComparison.Ordinal) : records.Take(20).All(r => r.Length == first)) return mark;
        }

        return null;
    }

    // Into <lines> goes the number of the line in which each record begins.
    private static List<string[]> Csv(string text, char mark, List<int>? lines = null)
    {
        int line = 1, began = 1;
        var records = new List<string[]>();
        var record = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i <= text.Length; i++)
        {
            char c = i < text.Length ? text[i] : '\n';
            if (c == '\n') line++;
            if (quoted && i == text.Length) break;
            if (quoted && c == '"' && i + 1 < text.Length && text[i + 1] == '"') field.Append(text[++i]);
            else if (c == '"' && (quoted || field.Length == 0)) quoted = !quoted;
            else if (quoted) field.Append(c);
            else if (c == mark || c == '\n')
            {
                record.Add(field.ToString());
                field.Clear();
                if (c == mark) continue;
                if (record.Count > 1 || record[0].Length > 0)
                {
                    records.Add([.. record]);
                    lines?.Add(began);
                }

                record.Clear();
                began = line;
            }
            else field.Append(c);
        }

        // The last quote is missing: keep what is there.
        if (quoted)
        {
            records.Add([.. record, field.ToString()]);
            lines?.Add(began);
        }

        return records;
    }

    // ------------------------------------------------------------------ the output of ps, df, docker ps …

    // Columns begin where the header has a word and every line has a space before it.
    private static List<string[]> Aligned(string text)
    {
        string[] lines = [.. text.Replace("\t", "    ").Split('\n').Where(l => l.Trim().Length > 0)];
        if (lines.Length < 2) return [];
        int width = lines.Max(l => l.Length);
        var free = new bool[width + 1];
        for (int c = 0; c <= width; c++) free[c] = lines.All(l => c >= l.Length || l[c] == ' ');

        var parts = new List<(int From, int To)>();
        for (int c = 0; c < width;)
        {
            while (c < width && free[c]) c++;
            int from = c;
            while (c < width && !free[c]) c++;
            if (c > from) parts.Add((from, c));
        }

        // A part without a header belongs to the column before it ("Mounted on", names with spaces).
        string head = lines[0];
        for (int i = parts.Count - 1; i > 0; i--)
        {
            (int from, int to) = parts[i];
            bool named = from < head.Length && head[from..Math.Min(to, head.Length)].Trim().Length > 0;
            // The short word at the end of "Mounted on" is no column of its own.
            bool goesOn = named && i == parts.Count - 1 && from - parts[i - 1].To == 1 && char.IsLower(head[from]) && head[from..].TrimEnd().Length <= 3;
            if (named && !goesOn) continue;
            parts[i - 1] = (parts[i - 1].From, to);
            parts.RemoveAt(i);
        }

        // In "ps" a very long number pushes the rest of its line to the right. Then two names stand in one column, with a
        // wide gap between them, and the words of a line say more than their places.
        bool pushed = parts.Any(p => head[Math.Min(p.From, head.Length)..Math.Min(p.To, head.Length)].Trim().Contains("  ", StringComparison.Ordinal));
        int names = pushed ? head.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length : 0;
        if (pushed)
        {
            List<string[]> words = [.. lines.Select(l => l.Split(' ', names, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
            if (words.All(w => w.Length == names)) return words;
        }

        // The last column takes the rest of the line.
        return [.. lines.Select(l => parts.Select((p, i) => p.From >= l.Length ? "" : l[p.From..(i == parts.Count - 1 ? l.Length : Math.Min(p.To, l.Length))].Trim()).ToArray())];
    }

    // ------------------------------------------------------------------ JSON

    private static List<JsonElement> ReadJson(string text)
    {
        var items = new List<JsonElement>();
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), new JsonReaderOptions
        {
            AllowMultipleValues = true,
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        while (reader.Read()) items.Add(JsonElement.ParseValue(ref reader));
        return items is [{ ValueKind: JsonValueKind.Array } list] ? [.. list.EnumerateArray()] : items;
    }

    private static Data FromJson(string text)
    {
        List<JsonElement> items;
        try
        {
            items = ReadJson(text);
        }
        catch (JsonException e)
        {
            throw new UiAppException($"This is not correct JSON (line {(e.LineNumber ?? 0) + 1}).", 2);
        }

        if (items.Count == 0) return new Data(); // an empty list has no columns
        if (items is [{ ValueKind: JsonValueKind.Object } one] && !text.TrimStart().StartsWith('['))
            return new Data { Headers = ["Name", "Value"], Rows = [.. one.EnumerateObject().Select(p => new[] { p.Name, Cell(p.Value) })] };

        var names = new List<string>();
        foreach (JsonElement item in items.Where(i => i.ValueKind == JsonValueKind.Object))
            foreach (JsonProperty property in item.EnumerateObject())
                if (!names.Contains(property.Name)) names.Add(property.Name);
        if (names.Count == 0) names.Add("Value");
        return new Data
        {
            Headers = names,
            Rows = [.. items.Select(item => item.ValueKind == JsonValueKind.Object
                ? names.Select(n => item.TryGetProperty(n, out JsonElement value) ? Cell(value) : null).ToArray()
                : [Cell(item)])],
        };
    }

    private static string? Cell(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => Source.WithoutColors(value.GetString()!),
        JsonValueKind.Array when value.EnumerateArray().All(v => v.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object)) =>
            string.Join(", ", value.EnumerateArray().Select(Cell)),
        _ => value.GetRawText(),
    };
}
