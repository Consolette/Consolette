namespace Consolette.Cli;

/// <summary>Where the data of a command comes from, and what is taken from it: the options that all commands with rows share.</summary>
internal sealed record Source(string? File, string From, string? Columns, string? Sort, int? Limit)
{
    /// <summary>The options, for <c>Group</c>.</summary>
    public static UiOptions<Source> Options(UiCommand command) => command
        .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
        .Option("from", "What the data is; \"auto\" finds it out", "auto").OneOf([.. Data.Formats])
        .Option<string?>("columns|c", "Only these columns, in this order. \"cpu:Load\" renames one", null).Called("a,b")
        .Option<string?>("sort", "Sort by a column; \"-cpu\" starts with the largest", null).Called("column")
        .Option<int?>("limit|n", "Only the first rows", null)
        .As((file, from, columns, sort, limit) => new Source(file, from, columns, sort, limit));

    /// <summary>Makes sure that a file is there, with a message that a person can read.</summary>
    public static string Existing(string file) => System.IO.File.Exists(file) ? file : throw new UiAppException($"There is no file \"{file}\".", 2);

    /// <summary>The text of the file, else what comes through the pipe, else null.</summary>
    public static string? Piped(string? file)
    {
        if (file is not null && file != "-") return System.IO.File.ReadAllText(Existing(file));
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

    /// <summary>The words, or without words what comes through the pipe. "\\n" in a word is a new line.</summary>
    public static string TextOf(string[] words, string? file, string what = "a text")
    {
        if (AreGiven(words)) return string.Join(' ', words).Replace("\\n", "\n", StringComparison.Ordinal);
        return Lines(Piped(file) ?? throw Missing(what));
    }

    /// <summary>Every line of the file or of the pipe, as soon as it comes.</summary>
    public static IEnumerable<string> LinesOf(string? file, string what = "a file") =>
        file is not null and not "-" ? System.IO.File.ReadLines(Existing(file)) : Pipe.IsThere ? Pipe.Lines() : throw Missing(what);

    /// <summary>The message when there is neither a word nor a file nor a pipe.</summary>
    public static UiAppException Missing(string what = "a file") => new($"Nothing to show. Give {what}, or send it through a pipe.", 2);

    /// <summary>A line of another program without its colors.</summary>
    public static string WithoutColors(string line) => line.Contains('\x1b') ? UI.Ansi(line).ToText(short.MaxValue) : line;

    /// <summary>The words of an option like "a,b".</summary>
    public static string[] Parts(string? list) => list?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>"Name,Load" "api,41": every word is a row, and the first one has the names.</summary>
    public Data Rows(string[] words) => DataOf(words, rows => Data.Parse(string.Join('\n', rows), From == "auto" ? "csv" : From));

    /// <summary>The rows and columns, sorted, picked and limited.</summary>
    public Data DataOf(string[] words, Func<string[], Data> fromWords)
    {
        Data data = AreGiven(words)
            ? fromWords(words)
            : Data.Parse(Piped(File) ?? throw new UiAppException("There is no data. Send it through a pipe, or give it as words.", 2), From);
        if (data.Headers.Count == 0) return data;
        // Sort first: the column can be one that is not shown.
        if (Sort is not null) data = data.Sort(Sort);
        if (Columns is not null) data = data.Pick(Columns);
        return Limit is { } rows ? data.Take(rows) : data;
    }
}
