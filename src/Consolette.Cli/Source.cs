using System.Text;

namespace Consolette.Cli;

/// <summary>Where a command gets its text from: the words, a file or the pipe.</summary>
internal static class Source
{
    public static readonly Option File = new("file", "Read this file instead of the pipe", "FILE", 'f');
    public static readonly Option From = new("from", "What the data is; \"auto\" finds it out", "FORMAT", Choices: () => Data.Formats);
    public static readonly Option Pick = new("columns", "Only these columns, in this order. \"cpu:Load\" renames one", "A,B", 'c');
    public static readonly Option Sort = new("sort", "Sort by a column; \"-cpu\" starts with the largest", "COLUMN");
    public static readonly Option Limit = new("limit", "Only the first rows", "ROWS", 'n');

    /// <summary>The options of every command that reads rows and columns.</summary>
    public static Option[] DataOptions { get; } = [File, From, Pick, Sort, Limit];

    /// <summary>The text of <c>--file</c>, else what comes through the pipe, else null.</summary>
    public static string? Piped(Arguments args)
    {
        if (args.Get("file") is { } path && path != "-")
        {
            if (!System.IO.File.Exists(path)) throw new UsageException($"There is no file \"{path}\".");
            return System.IO.File.ReadAllText(path);
        }

        if (!Console.IsInputRedirected) return null;
        using var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        return reader.ReadToEnd();
    }

    /// <summary>The words, or without words what comes through the pipe.</summary>
    public static string TextOf(Arguments args, string what)
    {
        if (args.Words.Count > 0 && args.Text != "-") return args.Text.Replace("\\n", "\n", StringComparison.Ordinal);
        return Piped(args) ?? throw new UsageException($"Nothing to show. Give {what}, or send it through a pipe.");
    }

    /// <summary>The rows and columns, picked, sorted and limited by the options.</summary>
    public static Data DataOf(Arguments args, Func<List<string>, Data> fromWords)
    {
        Data data = args.Words.Count > 0 && args.Text != "-"
            ? fromWords(args.Words)
            : Data.Parse(Piped(args) ?? throw new UsageException("There is no data. Send it through a pipe, or give it as words."), args.Get("from") ?? "auto");
        if (data.Headers.Count == 0) return data;
        // Sort first: the column can be one that is not shown.
        if (args.Get("sort") is { } sort) data = data.Sort(sort);
        if (args.Get("columns") is { } columns) data = data.Pick(columns);
        return args.Int("limit") is { } rows ? data.Take(rows) : data;
    }
}
