namespace Consolette.Cli;

/// <summary>Where the data of a command comes from, and what is taken from it: the options that all commands with rows share.</summary>
internal sealed record Source(string? File, string From, string? Columns, string? Sort, int? Limit)
{
    /// <summary>The column whose values are the headings of a table.</summary>
    public string? Group { get; private init; }

    /// <summary>False when the first line is data too, and not the names of the columns.</summary>
    public bool Header { get; private init; } = true;

    /// <summary>The options, for <c>Group</c>.</summary>
    public static UiOptions<Source> Options(UiCommand command) => Shared(command)
        .As((file, from, columns, sort, limit) => new Source(file, from, columns, sort, limit));

    /// <summary>The options of a table: it can have headings, and no names of columns.</summary>
    public static UiOptions<Source> TableOptions(UiCommand command) => Shared(command)
        .Option<string?>("group", "This column is a heading above its rows", null).Called("column")
        .Flag("header", "The first line is data too, not the names of the columns", true)
        .As((file, from, columns, sort, limit, group, header) => new Source(file, from, columns, sort, limit) { Group = group, Header = header });

    private static UiCommand<string?, string, string?, string?, int?> Shared(UiCommand command) => command
        .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
        .Option("from", "What the data is; \"auto\" finds it out", "auto").OneOf([.. Data.Formats])
        .Option<string?>("columns|c", "Only these columns, in this order. \"cpu:Load\" renames one", null).Called("a,b")
        .Option<string?>("sort", "Sort by a column; \"-cpu\" starts with the largest", null).Called("column")
        .Option<int?>("limit|n", "Only the first rows", null);

    /// <summary>Makes sure that a file is there and can be read, with a message for a person.</summary>
    public static string Readable(string file) => Read(file, path =>
    {
        using FileStream stream = System.IO.File.OpenRead(path);
        return path;
    });

    /// <summary>Reads a file. When it is not there or nobody may read it, a person gets a message and no stack trace.</summary>
    public static T Read<T>(string file, Func<string, T> read)
    {
        if (!System.IO.File.Exists(file)) throw new UiAppException($"There is no file \"{file}\".", 2);
        try
        {
            return read(file);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            throw new UiAppException($"The file \"{file}\" cannot be read: {(e is UnauthorizedAccessException ? "you have no permission." : e.Message)}");
        }
    }

    /// <summary>The text of the file, else what comes through the pipe, else null.</summary>
    public static string? Piped(string? file)
    {
        if (file is not null && file != "-") return Read(file, System.IO.File.ReadAllText);
        if (!Pipe.IsThere) return null;
        using StreamReader reader = Pipe.Read();
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The text with "\n" at the end of every line but the last. Other signs that can end a line stay as they are, because
    /// inside of a value they are only signs.
    /// </summary>
    public static string Lines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');

    /// <summary>True when the words say something. A single "-" means the pipe.</summary>
    public static bool AreGiven(string[] words) => words.Length > 0 && words is not ["-"];

    /// <summary>The words as they are, or without words what comes through the pipe.</summary>
    public static string TextOf(string[] words, string? file, string what = "a text")
    {
        if (AreGiven(words)) return string.Join(' ', words);
        return Lines(Piped(file) ?? throw Missing(what));
    }

    /// <summary>Every line of the file or of the pipe, as soon as it comes.</summary>
    public static IEnumerable<string> LinesOf(string? file, string what = "a file") =>
        file is not null and not "-" ? Read(file, System.IO.File.ReadLines) : Pipe.IsThere ? Pipe.Lines() : throw Missing(what);

    /// <summary>The message when there is neither a word nor a file nor a pipe.</summary>
    public static UiAppException Missing(string what = "a file") => new($"Nothing to show. Give {what}, or send it through a pipe.", 2);

    /// <summary>The text of another program without its colors. The blanks and tabs between its columns stay.</summary>
    public static string WithoutColors(string text) => text.Contains('\x1b') ? UI.Ansi(text).PlainText : text;

    /// <summary>The words of an option like "a,b".</summary>
    public static string[] Parts(string? list) => list?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>"Name,Load" "api,41": every word is a row, and the first one has the names.</summary>
    public Data Rows(string[] words, Func<Data, Data>? shape = null) =>
        DataOf(words, rows => Data.Parse(string.Join('\n', rows), From == "auto" ? "csv" : From), shape);

    /// <summary>The rows and columns, sorted, picked and limited.</summary>
    /// <param name="words">The words of the command line.</param>
    /// <param name="fromWords">Makes rows of the words.</param>
    /// <param name="shape">Says what the rows are, for example that the first line is no line with names. It comes before the sorting.</param>
    public Data DataOf(string[] words, Func<string[], Data> fromWords, Func<Data, Data>? shape = null)
    {
        Data data = AreGiven(words)
            ? fromWords(words)
            : Data.Parse(Piped(File) ?? throw new UiAppException("There is no data. Send it through a pipe, or give it as words.", 2), From);
        if (data.Headers.Count == 0) return Data.Of([.. Data.NamesOf(Columns).Select(one => one.Title ?? one.Name)], []); // nothing came, and that is no mistake
        if (data.Uneven is not null && !AreGiven(words)) UI.WriteTo(UiOutput.Error, () => UI.Warn(data.Uneven));
        if (shape is not null) data = shape(data);
        // Sort first: the column can be one that is not shown.
        if (Sort is not null) data = data.Sort(Sort);
        if (Columns is not null) data = data.Pick(Columns);
        return Limit is { } rows ? data.Take(rows) : data;
    }
}
