using System.Text;

namespace Consolette;

/// <summary>Finds out what the words of a command line mean.</summary>
internal sealed class CommandLine(CommandDefinition root)
{
    /// <summary>The words of every option, flag and argument that was given. A null word: the option stood alone.</summary>
    public Dictionary<Parameter, List<string?>> Given { get; } = [];

    /// <summary>The command that the words name, also when reading stopped with an error behind it.</summary>
    public CommandDefinition Command { get; private set; } = root;

    /// <summary>The words that are no options and no commands.</summary>
    public List<string> Words { get; } = [];

    public bool WantsHelp { get; private set; }

    public bool WantsVersion { get; private set; }

    /// <summary>The shell of <c>--completion</c>.</summary>
    public string? CompletionShell { get; private set; }

    /// <summary>Reads all words. Throws <see cref="UsageError"/> for wrong ones.</summary>
    public CommandLine Read(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string word = args[i];
            if (word == "--")
            {
                string[] left = [.. args.Skip(i + 1)];
                if (Command.Rest is { } rest) Given[rest] = [.. left];
                else Words.AddRange(left);
                break;
            }

            if (IsOption(word)) i = word.StartsWith("--", StringComparison.Ordinal) ? Long(args, i) : Letters(args, i);
            else if (Words.Count == 0 && Command.Commands.Count > 0 && Descend(word)) continue;
            else Words.Add(word);
        }

        return this;
    }

    // "-" alone is the standard input, "-5" is a number.
    private bool IsOption(string word) =>
        word.Length > 1 && word[0] == '-' && (!(char.IsAsciiDigit(word[1]) || word[1] == '.') || Find(word[1]) is not null);

    private bool Descend(string word)
    {
        if (Command.Find(word) is { } command)
        {
            Command = command;
            return true;
        }

        if (word == "help" && Command.Parent is null)
        {
            WantsHelp = true;
            return true;
        }

        if (Command.Arguments.Any()) return false;
        throw new UsageError(Said($"\"{Command.FullName}\" has no command \"{word}\".") + $"{Nearest.Hint(word, Command.Commands.Where(c => !c.IsHidden).Select(c => c.Name), Command.FullName + " ")}");
    }

    /// <summary>True when a secret can stand in this line, at its right place or by mistake at another one.</summary>
    public bool CanHaveSecret => Scope.Concat(Command.Arguments).Any(p => p.IsSecret);

    /// <summary>The options that work at this place: the own ones first, then those of the commands above.</summary>
    public IEnumerable<Parameter> Scope => Command.Chain.Reverse().SelectMany(c => c.Options);

    private Parameter? Find(string name) => Scope.FirstOrDefault(p => p.Names.Contains(name));

    private Parameter? Find(char letter) => Scope.FirstOrDefault(p => p.Letters.Contains(letter));

    private int Long(IReadOnlyList<string> args, int i)
    {
        string name = args[i][2..];
        string? value = null;
        if (name.IndexOf('=') is > 0 and int at) (name, value) = (name[..at], name[(at + 1)..]);
        if (Find(name) is not { } option)
        {
            if (name.StartsWith("no-", StringComparison.Ordinal) && Find(name[3..]) is { Kind: ParameterKind.Flag } flag && value is null)
            {
                Give(flag, "no");
                return i;
            }

            if (name == "help") WantsHelp = true;
            else if (name == "version" && Command.Parent is null) WantsVersion = true;
            else if (name == "completion" && Command.Parent is null)
            {
                if (value is null && i + 1 < args.Count) value = args[++i];
                CompletionShell = CommandCompletion.Shell(value);
            }
            else throw Unknown("--" + name, name);
            return i;
        }

        return Take(args, i, option, value);
    }

    private int Letters(IReadOnlyList<string> args, int i)
    {
        string letters = args[i][1..];
        for (int at = 0; at < letters.Length; at++)
        {
            char letter = letters[at];
            if (Find(letter) is not { } option)
            {
                if (letter is not ('h' or '?')) throw Unknown("-" + letter, letters);
                WantsHelp = true;
                continue;
            }

            string left = letters[(at + 1)..];
            if (option.TakesValue || left.StartsWith('=')) return Take(args, i, option, left.Length == 0 ? null : left.TrimStart('='));
            Give(option, "yes"); // several flags in one word: -xvf
        }

        return i;
    }

    private int Take(IReadOnlyList<string> args, int i, Parameter option, string? value)
    {
        if (!option.TakesValue)
        {
            if (value is not null && option.Kind == ParameterKind.Count) throw new UsageError(Said($"{option.Label} takes no value."));
            Give(option, value ?? "yes");
        }
        else if (value is not null) Give(option, value);
        else if (option.MayBeAlone) Give(option, null);
        // The next word is the value, also "-5" or "-name". But "--title --style x" is a forgotten value.
        else if (i + 1 >= args.Count || (args[i + 1].StartsWith("--", StringComparison.Ordinal) && (args[i + 1].Length == 2 || Find(args[i + 1][2..].Split('=')[0]) is not null)))
            throw NoValue(option);
        else Give(option, args[++i]);
        return i;
    }

    private void Give(Parameter parameter, string? word)
    {
        if (!Given.TryGetValue(parameter, out List<string?>? words)) Given[parameter] = words = [];
        words.Add(word);
    }

    private static UsageError NoValue(Parameter option)
    {
        string value = CommandHelp.Value(option);
        // Many words do not stand in the option itself, so they get a line of their own.
        string[] words = option.OnlyChoices && value == option.ValueName ? option.Offered() : [];
        return new(Said($"{option.Label} needs a value: {option.Label} <{value}>"), words.Length > 0 ? Said($"Possible: {string.Join(", ", words)}") : null);
    }

    private UsageError Unknown(string shown, string typed)
    {
        IEnumerable<string> names = Scope.Where(p => !p.IsHidden).SelectMany(p => p.Names).Append("help");
        string hint = Nearest.Hint(typed, names, "--");
        // "--tokenabc": what stands behind the name is a secret, so it is not shown.
        if (Scope.FirstOrDefault(p => p.IsSecret && p.Names.Exists(name => typed.StartsWith(name, StringComparison.Ordinal))) is { } secret)
        {
            if (hint.Length == 0) return NoValue(secret);
            shown = secret.Label + "…";
        }

        return new UsageError(Said($"\"{Command.FullName}\" has no option {shown}.") + hint);
    }

    /// <summary>True when a switch is on. It is read before all others, so a value that is missing there does not matter.</summary>
    public bool IsOn(Parameter flag)
    {
        string? word = Given.TryGetValue(flag, out List<string?>? words) ? words[^1] : flag.Environment is { } name ? Environment.GetEnvironmentVariable(name) : null;
        return !string.IsNullOrEmpty(word) && flag.Read([word]) is true;
    }

    /// <summary>
    /// What was not given and perhaps answers a question of the command, as it is written in a call. The first ones, because nobody reads a long
    /// list.
    /// </summary>
    /// <param name="isYesNo">True for a question that only a switch can answer.</param>
    public string[] CouldAnswer(bool isYesNo) =>
    [
        .. Command.Parameters.Concat(Command.SharedOptions)
            .Where(p => !p.IsHidden && !Given.ContainsKey(p) && p.Kind is ParameterKind.Argument or ParameterKind.Option or ParameterKind.Flag && Command.Chain.All(c => c.JsonOption != p))
            .Where(p => isYesNo ? ValueText.NameOf(p.ValueType) == "yes|no" : !HasValue(p)).Take(6)
            .Select(p => p is { Kind: ParameterKind.Flag, Fallback: true, Names.Count: > 0 } ? "--no-" + p.Name : p.TakesValue ? $"{p.Label} <{CommandHelp.Value(p)}>" : p.Label)
    ];

    // No program asks for what it has: a word of the environment or a default such as "localhost". "0", "no" and "none" can also mean: not given.
    private static bool HasValue(Parameter p) =>
        (p.Environment is { } name && Environment.GetEnvironmentVariable(name) is { Length: > 0 })
        || (!p.IsMany && p.FallbackText is not ("" or "0" or "no" or "yes" or "none"));

    /// <summary>The values of all parameters: from the line, else from the environment, else the fallback.</summary>
    public CommandValues Resolve(Func<string, string?> environment)
    {
        List<Parameter> missing = [], asked = [];
        int next = 0;
        foreach (Parameter argument in Command.Arguments)
        {
            string[] own = argument.IsMany ? [.. Words.Skip(next)] : [.. Words.Skip(next).Take(1)];
            next += own.Length;
            if (own.Length > 0) Given[argument] = [.. own];
        }

        if (next < Words.Count)
        {
            throw new UsageError((CanHaveSecret ? Said("There is one word too many.") : Said($"\"{Words[next]}\" is one word too many."))
                + (Words[next].Contains(' ') ? "" : " " + Said("A text with spaces needs quotes.")));
        }

        var values = new CommandValues();
        foreach (Parameter parameter in Command.Chain.SelectMany(c => c == Command ? c.Parameters : c.Options))
        {
            if (parameter.Kind == ParameterKind.Group) continue;
            string? variable = null; // where the words come from, when they are not on the line
            if (!Given.TryGetValue(parameter, out List<string?>? words) && parameter.Environment is { } name && environment(name) is { Length: > 0 } text)
                (variable, words) = (name, parameter.IsMany ? [.. text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)] : [text]);
            if (words is null)
            {
                if (parameter.Question is not null) asked.Add(parameter);
                else if (!parameter.HasFallback) missing.Add(parameter);
                else values.Set(parameter, parameter.Fallback);
                continue;
            }

            if (words.Count < parameter.AtLeast) throw new UsageError(Said($"{parameter.Label} needs at least {parameter.AtLeast}."));
            try
            {
                values.Set(parameter, parameter.Kind != ParameterKind.Count ? parameter.Read(words)
                    : variable is null ? words.Count
                    : ValueText.TryCount(words[0]!, out int count) ? count
                    : throw parameter.Needs(ValueText.Expected(typeof(int)), words[0]));
            }
            catch (UsageError e) when (variable is not null)
            {
                throw new UsageError($"{e.Message} {Said($"It comes from the variable {variable}.")}", e.More);
            }
        }

        // Ask only when the rest is right, so nobody answers for nothing.
        bool ask = missing.Count == 0 && asked.Count > 0 && MissingValues.CanAsk();
        if (!ask) missing.AddRange(asked.Where(p => !p.HasFallback));
        string[] names = [.. missing.Select(p => p.IsNamed ? $"{p.Label} <{CommandHelp.Value(p)}>" : p.Label)];
        if (names.Length > 0) throw new UsageError(names.Length == 1 ? Said($"{names[0]} is missing.") : Said($"These are missing: {string.Join(", ", names)}"));
        foreach (Parameter parameter in asked) values.Set(parameter, ask ? MissingValues.Ask(parameter) : parameter.Fallback);
        foreach (CommandRule rule in Command.Chain.SelectMany(c => c == Command ? c.Rules : c.Rules.Where(r => !r.UsesArguments)))
            if (!Parameter.Holds(() => rule.Ok(values), CanHaveSecret)) throw new UsageError(rule.Message());
        return values;
    }

    /// <summary>Options like <c>--set color=red</c>.</summary>
    public static Parameter<IReadOnlyDictionary<string, string>> Pairs(string name, string help)
    {
        Parameter<IReadOnlyDictionary<string, string>> pairs = null!;
        pairs = new Parameter<IReadOnlyDictionary<string, string>>(ParameterKind.Option, name, help, new Dictionary<string, string>(), typeof(string), all =>
        {
            var result = new Dictionary<string, string>();
            foreach (object? one in all)
            {
                if (one is KeyValuePair<string, string> pair) // from an own parser
                {
                    result[pair.Key] = pair.Value;
                    continue;
                }

                string word = (string)one!;
                int at = word.IndexOf('=');
                if (at <= 0) throw new UsageError(pairs.IsSecret ? Said($"--{name.Split('|')[0]} needs a name and a value: name=value.")
                    : Said($"--{name.Split('|')[0]} needs a name and a value: name=value, not \"{word}\"."));
                result[word[..at]] = word[(at + 1)..]; // the value may have more "="
            }

            return result;
        })
        { IsMany = true, HasFallback = true };
        pairs.ValueName = "name=value";
        return pairs;
    }

    /// <summary>Splits a line into words like a shell: spaces, 'quotes', "quotes" and backslashes.</summary>
    /// <param name="line">The line.</param>
    /// <param name="keepLast">Also give an empty word when the line ends with a space, for Tab.</param>
    public static string[] Split(string line, bool keepLast = false) => Split(line, keepLast, out _);

    /// <summary>Splits a line that somebody still types. The last word is the one at its end, also when it is empty, and begins at <paramref name="start"/>.</summary>
    public static string[] Split(string line, out int start) => Split(line, keepLast: true, out start);

    private static string[] Split(string line, bool keepLast, out int start) => Split(line, keepLast, string.Empty, out start, out _, out _);

    /// <summary>Splits a line that somebody still types in another shell, which replaces only the end of a word.</summary>
    /// <param name="line">The line up to the cursor.</param>
    /// <param name="breaks">The signs that also end a word for that shell.</param>
    /// <param name="quote">The quote that is still open, or zero.</param>
    /// <param name="cut">So much of the last word stays as it is.</param>
    public static string[] Split(string line, string breaks, out char quote, out int cut) => Split(line, keepLast: true, breaks, out _, out quote, out cut);

    private static string[] Split(string line, bool keepLast, string breaks, out int start, out char quote, out int cut)
    {
        ArgumentNullException.ThrowIfNull(line);
        (start, quote, cut) = (0, '\0', 0);
        int opened = 0;
        var words = new List<string>();
        var word = new StringBuilder();
        bool any = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quote == '\0' && !any && word.Length == 0) start = i;
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else if (c == '\\' && quote == '"' && i + 1 < line.Length && line[i + 1] is '"' or '\\' && i + 1 < line.Length) word.Append(line[++i]);
                else word.Append(c);
            }
            else if (c is '"' or '\'')
            {
                (quote, opened) = (c, word.Length);
                any = true;
            }
            else if (c == '\\' && i + 1 < line.Length)
            {
                word.Append(line[++i]);
                any = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (any || word.Length > 0) words.Add(word.ToString());
                word.Clear();
                any = false;
                cut = 0;
            }
            else
            {
                word.Append(c);
                if (breaks.Contains(c)) cut = word.Length;
            }
        }

        if (quote != '\0') cut = opened;
        if (!any && word.Length == 0) start = line.Length;
        if (any || word.Length > 0 || keepLast) words.Add(word.ToString());
        return [.. words];
    }
}
