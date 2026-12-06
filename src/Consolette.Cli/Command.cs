namespace Consolette.Cli;

/// <summary>The exit codes. "No" and "cancelled" are different, so a script can tell them apart.</summary>
internal static class Exit
{
    public const int Ok = 0, No = 1, Usage = 2, TimedOut = 124, Cancelled = 130;
}

/// <summary>Something the user typed is wrong. The message goes to the error stream, the exit code is 2.</summary>
internal sealed class UsageException(string message) : Exception(message);

/// <summary>
/// One option of a command. With <paramref name="Value"/> it takes a value: <c>--title "Servers"</c>.
/// <paramref name="Choices"/> are the only values that work, Tab offers them in the shell.
/// </summary>
internal sealed record Option(string Name, string Help, string? Value = null, char Short = '\0', Func<IEnumerable<string>>? Choices = null);

/// <summary>What the arguments after a command are, for Tab.</summary>
internal enum Takes { Text, File, Folder, Command, Shell, CommandName }

/// <summary>One command of the tool. Help, Tab completion and the website are made from this.</summary>
internal sealed record Command(string Group, string Name, string Summary, string Usage, Func<Arguments, int> Run)
{
    public Option[] Options { get; init; } = [];

    /// <summary>Lines of code with a sentence before them.</summary>
    public (string What, string Code)[] Examples { get; init; } = [];

    /// <summary>What Tab offers after the options.</summary>
    public Takes Takes { get; init; } = Takes.Text;

    /// <summary>Every option, also the ones that all commands have.</summary>
    public IEnumerable<Option> AllOptions => [.. Options, .. Common];

    public static Option[] Common { get; } =
    [
        new("theme", "Colors: a name from \"cui themes\"", "NAME", Choices: () => ThemeNames.All.Select(t => t.Name)),
        new("color", "When to use colors", "WHEN", Choices: () => ["auto", "always", "never"]),
        new("width", "The largest width", "COLUMNS"),
        new("help", "Show this help", Short: 'h'),
    ];
}

/// <summary>The words after a command: options, texts and everything after "--".</summary>
internal sealed class Arguments
{
    private readonly Dictionary<string, List<string>> _options = [];

    /// <summary>The words that are no options.</summary>
    public List<string> Words { get; } = [];

    /// <summary>The words after "--", or null when there is no "--".</summary>
    public List<string>? Rest { get; private set; }

    public bool Has(string option) => _options.ContainsKey(option);

    public string? Get(string option) => _options.TryGetValue(option, out List<string>? values) ? values[^1] : null;

    public IReadOnlyList<string> All(string option) => _options.GetValueOrDefault(option) ?? [];

    /// <summary>The words as one text.</summary>
    public string Text => string.Join(' ', Words);

    public int? Int(string option)
    {
        if (Get(option) is not { } text) return null;
        return int.TryParse(text, out int number) ? number : throw new UsageException($"--{option} needs a whole number, not \"{text}\".");
    }

    public double? Number(string option)
    {
        if (Get(option) is not { } text) return null;
        return Data.TryNumber(text, out double number) ? number : throw new UsageException($"--{option} needs a number, not \"{text}\".");
    }

    /// <summary>Reads the words of a command line for one command.</summary>
    public static Arguments Parse(Command command, IReadOnlyList<string> words)
    {
        var result = new Arguments();
        Option[] options = [.. command.AllOptions];
        for (int i = 0; i < words.Count; i++)
        {
            string word = words[i];
            if (word == "--")
            {
                result.Rest = [.. words.Skip(i + 1)];
                break;
            }

            // "-" alone means the standard input, "-5" is a number.
            if (word.Length < 2 || word[0] != '-' || (word[1] != '-' && Data.TryNumber(word, out _)))
            {
                result.Words.Add(word);
                continue;
            }

            string name = word.TrimStart('-');
            string? value = null;
            if (word.StartsWith("--", StringComparison.Ordinal) && name.IndexOf('=') is > 0 and int at) (name, value) = (name[..at], name[(at + 1)..]);
            Option? option = word.StartsWith("--", StringComparison.Ordinal)
                ? options.FirstOrDefault(o => o.Name == name)
                : name.Length == 1 ? options.FirstOrDefault(o => o.Short == name[0]) : null;
            if (option is null)
                throw new UsageException($"\"cui {command.Name}\" has no option {word.Split('=')[0]}.{Near.Hint(name, options.Select(o => o.Name), "--")}");
            if (option.Value is null)
            {
                if (value is not null) throw new UsageException($"--{option.Name} takes no value.");
                value = string.Empty;
            }
            else if (value is null)
            {
                if (i + 1 >= words.Count) throw new UsageException($"--{option.Name} needs a value: --{option.Name} {option.Value}");
                value = words[++i];
            }

            if (option.Choices is not null)
            {
                string[] choices = [.. option.Choices()];
                value = choices.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase))
                    ?? throw new UsageException($"--{option.Name} cannot be \"{value}\".{Near.Hint(value, choices, "")}\nPossible: {string.Join(", ", choices)}");
            }

            if (!result._options.TryGetValue(option.Name, out List<string>? values)) result._options[option.Name] = values = [];
            values.Add(value);
        }

        return result;
    }
}

/// <summary>Finds what somebody probably wanted to type.</summary>
internal static class Near
{
    public static string Hint(string typed, IEnumerable<string> names, string before)
    {
        string? best = names.Select(name => (name, Steps: Distance(typed.ToLowerInvariant(), name.ToLowerInvariant())))
            .Where(x => x.Steps <= (Math.Min(typed.Length, x.name.Length) >= 4 ? 2 : 1) || (typed.Length > 1 && x.name.StartsWith(typed, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Steps).Select(x => x.name).FirstOrDefault();
        return best is null ? string.Empty : $" Did you mean {before}{best}?";
    }

    // Changed, missing, added and swapped letters count one each.
    private static int Distance(string a, string b)
    {
        var steps = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) steps[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) steps[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int best = Math.Min(Math.Min(steps[i - 1, j], steps[i, j - 1]) + 1, steps[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) best = Math.Min(best, steps[i - 2, j - 2] + 1);
                steps[i, j] = best;
            }
        }

        return steps[a.Length, b.Length];
    }
}
