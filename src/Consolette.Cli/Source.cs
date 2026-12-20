using System.Text;

namespace Consolette.Cli;

/// <summary>Where the data of a command comes from, and what is taken from it: the options that table, list and chart share.</summary>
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

    /// <summary>The text of the file, else what comes through the pipe, else null.</summary>
    public static string? Piped(string? file)
    {
        if (file is not null && file != "-")
        {
            if (!System.IO.File.Exists(file)) throw new UiAppException($"There is no file \"{file}\".", 2);
            return System.IO.File.ReadAllText(file);
        }

        if (!Console.IsInputRedirected) return null;
        using var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The text with "\n" at the end of every line but the last. Other signs that can end a line stay as they are, because
    /// inside of a value they are only signs.
    /// </summary>
    public static string Lines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');

    /// <summary>The words, or without words what comes through the pipe. "\\n" in a word is a new line.</summary>
    public static string TextOf(string[] words, string? file, string what = "a text")
    {
        if (words.Length > 0 && words is not ["-"]) return string.Join(' ', words).Replace("\\n", "\n", StringComparison.Ordinal);
        return Lines(Piped(file) ?? throw new UiAppException($"Nothing to show. Give {what}, or send it through a pipe.", 2));
    }

    /// <summary>The rows and columns, sorted, picked and limited.</summary>
    public Data DataOf(string[] words, Func<string[], Data> fromWords)
    {
        Data data = words.Length > 0 && words is not ["-"]
            ? fromWords(words)
            : Data.Parse(Piped(File) ?? throw new UiAppException("There is no data. Send it through a pipe, or give it as words.", 2), From);
        if (data.Headers.Count == 0) return data;
        // Sort first: the column can be one that is not shown.
        if (Sort is not null) data = data.Sort(Sort);
        if (Columns is not null) data = data.Pick(Columns);
        return Limit is { } rows ? data.Take(rows) : data;
    }
}
