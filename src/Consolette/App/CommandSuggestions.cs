namespace Consolette;

/// <summary>What can come next in a line of the shell: the same as Tab offers outside, and files and folders too.</summary>
internal sealed class CommandSuggestions(CommandDefinition root)
{
    private const int MostFiles = 200;

    private static readonly EnumerationOptions Here = new() { IgnoreInaccessible = true, AttributesToSkip = 0 };

    // The program may look its words up in a slow place. So it is asked once for every place in the line and not after every letter.
    private string? _place;
    private List<(string Word, string Help)> _known = [];

    /// <summary>The next line is another one, and until then other words can be possible.</summary>
    public void Forget() => _place = null;

    /// <summary>Fills the list for the word at the cursor. <paramref name="all"/>: also when nothing of it is typed.</summary>
    public void Fill(SuggestList list, string line, int cursor, bool all)
    {
        list.Close();
        string typed = line[..cursor];
        string[] words = CommandLine.Split(typed, out int start);
        string current = words[^1];
        if ((current.Length == 0 && !all) || (cursor < line.Length && !char.IsWhiteSpace(line[cursor]))) return;
        if (Known(typed[..start], words, Seed(current)) is not { Count: > 0 } known) return;

        // "--style=Ro": only the part behind the sign is another word.
        string before = Seed(current) is ['-', '-', .., '='] and var option ? option : string.Empty, rest = current[before.Length..];
        var found = new List<Suggestion>();
        foreach ((string word, string help) in known)
        {
            if (CommandCompletion.IsPath(word)) found.AddRange(Files(rest, folders: word == ":folders").Select(path => new Suggestion(Quoted(before + path))));
            else if (word.Length > rest.Length && word.StartsWith(rest, StringComparison.OrdinalIgnoreCase)) found.Add(new Suggestion(Quoted(before + word), help));
        }

        list.Take(line, cursor, start, found);
    }

    /// <summary>The part of a word that decides which kind of words is possible.</summary>
    private static string Seed(string word) =>
        !word.StartsWith('-') ? string.Empty : word.StartsWith("--", StringComparison.Ordinal) && word.IndexOf('=') is > 0 and var at ? word[..(at + 1)] : "-";

    private List<(string Word, string Help)> Known(string before, string[] words, string seed)
    {
        string place = before + "\n" + seed;
        if (place == _place) return _known;
        int first = words.Length > 1 && root.IsNamed(words[0]) ? 1 : 0;
        _known = CommandCompletion.For(root, words[first..^1], seed, out _);
        if (words.Length - first == 1 && seed.Length == 0)
        {
            if (root.Find("help") is null) _known.Add(("help", Said("Shows the commands")));
            if (root.Find("exit") is null) _known.Add(("exit", Said("Leaves the shell")));
        }

        _place = place;
        return _known;
    }

    /// <summary>The files and folders that begin with the typed path, the folders with a / at their end.</summary>
    public static List<string> Files(string typed, bool folders)
    {
        int cut = typed.LastIndexOf('/') + 1;
        string folder = typed[..cut], name = typed[cut..];
        var found = new List<string>();
        try
        {
            foreach (FileSystemInfo one in new DirectoryInfo(folder.Length == 0 ? "." : ValueText.Home(folder)).EnumerateFileSystemInfos("*", Here))
            {
                bool isFolder = one is DirectoryInfo;
                if ((folders && !isFolder) || !one.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) || (one.Name[0] == '.' && name.Length == 0)) continue;
                found.Add(folder + one.Name + (isFolder ? "/" : string.Empty));
                if (found.Count == MostFiles) break;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return []; // there is no such folder
        }

        found.Sort(StringComparer.OrdinalIgnoreCase);
        return found;
    }

    /// <summary>A word that <see cref="CommandLine.Split(string, bool)"/> gives back as it is.</summary>
    private static string Quoted(string word)
    {
        if (!word.AsSpan().ContainsAny(" \t\"'\\")) return word;
        return "\"" + word.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    /// <summary>True for a line with a password or a token in it. Nobody should find it in the history.</summary>
    public bool HasSecret(string text)
    {
        string[] words = CommandLine.Split(text);
        var line = new CommandLine(root);
        try
        {
            line.Read(words.Length > 1 && root.IsNamed(words[0]) ? words[1..] : words);
        }
        catch (UsageError)
        {
            return IsPerhapsSecret(line, words);
        }

        Parameter[] arguments = [.. line.Command.Arguments];
        return line.Given.Keys.Any(option => option.IsSecret)
            || (line.Words.Count > 0 && arguments.Any(argument => argument.IsSecret))
            || (line.CanHaveSecret && line.Words.Count > arguments.Length && !arguments.Any(argument => argument.IsMany)); // the name of the option is missing
    }

    /// <summary>
    /// A line with a mistake can have the secret behind a wrong name, so everything that is possible at the place of the mistake counts, and the
    /// names and letters of all secrets. After the wrong name of a command that is a secret without a name of its own, "unlok abc", and
    /// everything of the command that was meant. A single word is only a name.
    /// </summary>
    private bool IsPerhapsSecret(CommandLine line, string[] words)
    {
        if (words is [not ['-', ..]]) return false;
        List<CommandDefinition> commands = line.Command.Commands;
        if (line.CanHaveSecret || commands.Exists(command => command.All.Any(one => one.Arguments.Any(p => p.IsSecret)))) return true;
        if (Array.Exists(words, word => Nearest.To(word, commands.Select(command => command.Name)) is { } name && HasSecretIn(commands.Find(command => command.Name == name)!))) return true;
        foreach (Parameter option in root.All.SelectMany(command => command.Options))
        {
            if (option.IsSecret && Array.Exists(words, word => word.StartsWith("--", StringComparison.Ordinal)
                ? option.Names.Exists(name => word.AsSpan(2).StartsWith(name)) : word.StartsWith('-') && option.Letters.Exists(word.Contains))) return true;
        }

        return false;

        static bool HasSecretIn(CommandDefinition command) => command.All.Any(one => one.Parameters.Exists(p => p.IsSecret));
    }
}
