using System.Globalization;
using System.Text.Json;

namespace Consolette;

/// <summary>The words that run a command for an agent. A secret goes through its variable, because every program on the computer can read the words.</summary>
internal sealed record ToolCall(string[] Words, Dictionary<string, string> Secrets);

/// <summary>One command as a tool for an AI agent: how it is called, what it takes, and the words that run it.</summary>
internal sealed class Tool
{
    private const int LongestName = 60; // the services behind an agent allow 64, and a number can follow

    private readonly CommandDefinition _command;
    private readonly Parameter? _json;
    private readonly List<(string Name, Parameter Parameter)> _takes = [];

    private Tool(CommandDefinition command, string name)
    {
        (_command, Name) = (command, name);
        _json = command.Chain.LastOrDefault(c => c.JsonOption is not null)?.JsonOption;
        var taken = new HashSet<string>(StringComparer.Ordinal);
        Parameter[] options = [.. command.Chain.Reverse().SelectMany(c => c.Options)]; // the nearest first, as the command line looks for them
        foreach (Parameter parameter in command.Parameters.Concat(command.SharedOptions))
        {
            if (parameter.IsHidden || parameter.Kind == ParameterKind.Group || command.Chain.Any(c => c.JsonOption == parameter)) continue;
            if (parameter.IsSecret && IsSet(parameter)) continue; // the agent does not have to know it
            if (parameter.IsNamed && Array.Find(options, o => parameter.Names.Count > 0 ? o.Names.Contains(parameter.Name) : o.Letters.Contains(parameter.Letters[0])) != parameter) continue;
            _takes.Add((DataNames.Free(NameOf(parameter.Name), taken, "value"), parameter));
        }
    }

    public string Name { get; }

    /// <summary>What the command does.</summary>
    public string Help => _command.Help;

    /// <summary>True when the command writes its data as JSON.</summary>
    public bool HasData => _json is not null;

    /// <summary>True when the program promises that the command changes nothing.</summary>
    public bool IsReadOnly => _command.Chain.Any(c => c.IsReadOnly);

    /// <summary>Every command that does something and that the help shows, from this one down.</summary>
    public static List<Tool> Of(CommandDefinition top, bool onlyReadOnly)
    {
        var tools = new List<Tool>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (CommandDefinition command in top.All)
        {
            if (command.Handler is null || command.IsServer || command.Chain.Any(c => c.IsHidden)) continue;
            string path = command == top ? top.Name : string.Join('_', command.Chain.SkipWhile(c => c != top).Skip(1).Select(c => c.Name));
            var tool = new Tool(command, DataNames.Free(NameOf(path), taken, "command"));
            if (tool.IsReadOnly || !onlyReadOnly) tools.Add(tool);
        }

        return tools;
    }

    /// <summary>"users add" is users_add: letters, digits, _ and - work with every agent.</summary>
    private static string NameOf(string name)
    {
        string plain = string.Concat(name.Select(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '_'));
        return plain.Length <= LongestName ? plain : plain[..LongestName];
    }

    // ------------------------------------------------------------------ what it is and what it takes

    public void Write(DataWriter data) => data.Object(() =>
    {
        data.Pair("name", Name);
        data.Pair("title", _command.FullName);
        data.Pair("description", _command.About is { } about ? $"{_command.Help}\n{about.PlainText}" : _command.Help);
        data.Name("inputSchema");
        data.Object(() =>
        {
            data.Type("object");
            if (_takes.Count > 0)
            {
                data.Name("properties");
                data.Object(() =>
                {
                    foreach ((string name, Parameter parameter) in _takes) Write(data, name, parameter);
                });
            }

            string[] needed = [.. _takes.Where(one => IsNeeded(one.Parameter)).Select(one => one.Name)];
            if (needed.Length > 0)
            {
                data.Name("required");
                data.List(needed, data.Text);
            }

            data.Pair("additionalProperties", false);
        });
        if (!IsReadOnly) return; // nothing is promised, so the agent asks a person first
        data.Name("annotations");
        data.Object(() => data.Pair("readOnlyHint", true));
    });

    private static void Write(DataWriter data, string name, Parameter parameter)
    {
        data.Name(name);
        data.Object(() =>
        {
            string help = parameter.Help;
            if (parameter is not Parameter<IReadOnlyDictionary<string, string>> && CommandDescription.Expected(parameter) is { } expected) help += $" ({expected})";
            if (parameter is { IsSecret: true, Environment: { } variable }) help += $" ({Said($"or the variable {variable}")})";
            data.Pair("description", help);
            CommandDescription.Schema(data, parameter, isKept: true);
        });
    }

    private static bool IsNeeded(Parameter parameter) => !parameter.HasFallback && !IsSet(parameter);

    /// <summary>True when the value stands in a variable already.</summary>
    private static bool IsSet(Parameter parameter) => parameter.Environment is { } name && Environment.GetEnvironmentVariable(name) is { Length: > 0 };

    // ------------------------------------------------------------------ the words

    /// <summary>
    /// The command line for the values of an agent. Whatever stands in a value, it stays this value and never becomes an option. A wrong one goes to the
    /// program, which says what is wrong with it.
    /// </summary>
    public ToolCall Call(JsonElement arguments)
    {
        Dictionary<Parameter, JsonElement> given = Given(arguments);
        var secrets = new Dictionary<string, string>();
        List<string> words = [.. _command.Chain.Skip(1).Select(c => c.Name)], rest = [];
        if (_json is not null) words.Add(_json.Label);
        foreach ((_, Parameter parameter) in _takes)
        {
            if (parameter.Kind == ParameterKind.Argument || !given.TryGetValue(parameter, out JsonElement value)) continue;
            string[] all = [.. WordsOf(parameter, value)];
            if (parameter.Kind == ParameterKind.Rest) rest = [.. all];
            else if (parameter.Kind == ParameterKind.Count) words.AddRange(Enumerable.Repeat(parameter.Label, Times(parameter, all[0])));
            else if (parameter is { IsSecret: true, IsMany: false, Environment: { } variable }) secrets[variable] = all[0];
            else words.AddRange(all.Select(word => $"{parameter.Label}={word}"));
        }

        List<string> texts = Texts(given);
        if (_command.Rest is null) return new ToolCall(texts.Count > 0 || words.Count == 0 ? [.. words, "--", .. texts] : [.. words], secrets);

        // Behind -- stands the rest here, so the others stand in front of it, where a word can be an option or a command.
        if (texts.Find(text => (text.Length > 1 && text[0] == '-') || (text == texts[0] && _command.Find(text) is not null)) is { } wrong)
            throw new UsageError(Said($"{_command.Arguments.First().Label} cannot be \"{wrong}\"."));
        return new ToolCall([.. words, .. texts, "--", .. rest], secrets);
    }

    private Dictionary<Parameter, JsonElement> Given(JsonElement arguments)
    {
        var given = new Dictionary<Parameter, JsonElement>();
        if (arguments.ValueKind != JsonValueKind.Object) return given;
        foreach (JsonProperty one in arguments.EnumerateObject())
        {
            if (_takes.Find(take => take.Name == one.Name).Parameter is { } parameter)
            {
                if (one.Value.ValueKind != JsonValueKind.Null) given[parameter] = one.Value; // null is the same as nothing
                continue;
            }

            string[] all = [.. _takes.Select(take => take.Name)];
            throw new UsageError(Said($"\"{Name}\" takes no \"{one.Name}\".") + Nearest.Hint(one.Name, all), all.Length > 0 ? Said($"Possible: {string.Join(", ", all)}") : null);
        }

        return given;
    }

    /// <summary>The values without a name. Their place says which is which, so one that is left out in the middle gets the value it has without it.</summary>
    private List<string> Texts(Dictionary<Parameter, JsonElement> given)
    {
        var texts = new List<string>();
        Parameter[] arguments = [.. _command.Arguments];
        int last = Array.FindLastIndex(arguments, given.ContainsKey);
        foreach (Parameter argument in arguments.AsSpan(0, last + 1))
        {
            if (given.TryGetValue(argument, out JsonElement value)) texts.AddRange(WordsOf(argument, value));
            else if (argument.FallbackText is { Length: > 0 } text) texts.Add(text);
            else throw new UsageError(Said($"{argument.Label} is missing."));
        }

        return texts;
    }

    private static IEnumerable<string> WordsOf(Parameter parameter, JsonElement value)
    {
        if (parameter is Parameter<IReadOnlyDictionary<string, string>> && value.ValueKind == JsonValueKind.Object)
        {
            return value.EnumerateObject().Select(pair => pair.Name.Contains('=')
                ? throw new UsageError(Said($"{parameter.Label} cannot be \"{pair.Name}\".")) : $"{pair.Name}={Word(parameter, pair.Value)}");
        }

        return parameter.IsMany && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Select(one => Word(parameter, one)) : [Word(parameter, value)];
    }

    private static string Word(Parameter parameter, JsonElement value)
    {
        string word = value.ValueKind switch
        {
            JsonValueKind.String => JsonView.Text(value),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            // An agent also writes 3.0 for 3, and a command line knows only 3. As a text, for example of a version, it stays 3.0.
            JsonValueKind.Number => CommandDescription.KindOf(parameter) != "string" && value.TryGetDecimal(out decimal number) && number == decimal.Truncate(number)
                ? number.ToString("0", CultureInfo.InvariantCulture) : value.GetRawText(),
            _ => throw new UsageError(Said($"{parameter.Label} takes one value.")),
        };
        // The system ends a word there, and what stands behind it would get lost without a sound.
        return word.Contains('\0') ? throw new UsageError(Said($"{parameter.Label} is not correct.")) : word;
    }

    private static int Times(Parameter parameter, string word) =>
        int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int times) && times <= 100 ? times : throw new UsageError(Said($"{parameter.Label} must be from {"0"} to {"100"}, not \"{word}\"."));

    // ------------------------------------------------------------------ the end

    /// <summary>What an exit code means, when the program has told it.</summary>
    public string Ended(int code) =>
        _command.Chain.Reverse().SelectMany(c => c.ExitCodes).FirstOrDefault(e => e.Code == code).What is { } what ? Said($"Exit code {code}: {what}") : Said($"Exit code {code}");
}
