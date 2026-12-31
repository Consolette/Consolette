using System.Reflection;

namespace Consolette;

/// <summary>Everything that is known about one command. The builders with their types only fill it.</summary>
internal sealed class CommandDefinition(string names, string help, CommandDefinition? parent)
{
    /// <summary>The name and the other names: "remove|rm".</summary>
    public string[] Names { get; } = names.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } all && !all.Any(n => n.Any(char.IsWhiteSpace) || n[0] == '-')
        ? all
        : throw new ArgumentException($"\"{names}\" cannot be the name of a command.");

    public string Name => Names[0];

    public string Help => Says?.Invoke() ?? help;

    /// <summary>The help of a command of the library, in the language of the moment.</summary>
    public Func<string>? Says { get; init; }

    public CommandDefinition? Parent { get; } = parent;

    public StyledLine? About { get; set; }

    public string? Section { get; set; }

    public bool IsHidden { get; set; }

    /// <summary>The program promises that this command and those below it change nothing.</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>True for a command that another program starts and talks to. It is not one of the commands that the program is for.</summary>
    public bool IsServer { get; init; }

    public List<Parameter> Parameters { get; } = [];

    public List<CommandDefinition> Commands { get; } = [];

    public List<(string Code, string What)> Examples { get; } = [];

    public List<(int Code, string What)> ExitCodes { get; } = [];

    /// <summary>The titles that the next options and commands get in the help.</summary>
    public string? NextParameterSection { get; set; }

    public string? NextCommandSection { get; set; }

    public Func<CommandValues, CancellationToken, ValueTask<int>>? Handler { get; set; }

    /// <summary>True when the handler can be cancelled with Ctrl+C itself.</summary>
    public bool HandlesCancel { get; set; }

    public List<Func<CommandValues, ValueTask>> Before { get; } = [];

    public List<CommandRule> Rules { get; } = [];

    // Only the first command, the app itself, uses these.
    public string? Version { get; set; }

    /// <summary>What <c>--version</c> prints.</summary>
    public string VersionText =>
        Version ?? Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0";

    public Func<int, int>? After { get; set; }

    /// <summary>What stands before the line of the own shell. Null: there is no shell.</summary>
    public string? Shell { get; set; }

    public Func<Exception, int?>? OnError { get; set; }

    /// <summary>Runs this command and those below it, or their help, in another way, for example with the data as JSON. The output gets the messages.</summary>
    public Func<CommandLine, UiOutput, Func<Task<int>>, Task<int>>? Around { get; set; }

    /// <summary>The option <c>--json</c> of this command and those below it.</summary>
    public Parameter? JsonOption { get; set; }

    /// <summary>This command and everything below it.</summary>
    public IEnumerable<CommandDefinition> All => Commands.SelectMany(c => c.All).Prepend(this);

    /// <summary>True for a word that is the program itself and none of its commands.</summary>
    public bool IsNamed(string word) => word == Name && Find(word) is null;

    public CommandDefinition Root => Parent?.Root ?? this;

    /// <summary>The app, its command and so on, down to this one.</summary>
    public IEnumerable<CommandDefinition> Chain => Parent is null ? [this] : Parent.Chain.Append(this);

    /// <summary>"shop remote add".</summary>
    public string FullName => string.Join(' ', Chain.Select(c => c.Name));

    public IEnumerable<Parameter> Arguments => Parameters.Where(p => p.Kind == ParameterKind.Argument);

    public IEnumerable<Parameter> Options => Parameters.Where(p => p.IsNamed);

    public Parameter? Rest => Parameters.Find(p => p.Kind == ParameterKind.Rest);

    /// <summary>The options of the commands above, which work here too.</summary>
    public IEnumerable<Parameter> SharedOptions => Parent?.Chain.SelectMany(c => c.Options) ?? [];

    public CommandDefinition? Find(string name) => Commands.Find(c => c.Names.Contains(name, StringComparer.OrdinalIgnoreCase));

    /// <summary>Adds a rule for the values so far.</summary>
    public void Need(Func<CommandValues, bool> ok, string message) => Need(ok, () => message);

    /// <summary>The same with a message in the language of the user.</summary>
    public void Need(Func<CommandValues, bool> ok, Func<string> message) => Rules.Add(new CommandRule(ok, message, Arguments.Any()));

    /// <summary>Adds a command below this one. The one for other programs stays the last.</summary>
    public void Add(CommandDefinition command)
    {
        if (command.Names.FirstOrDefault(n => Find(n) is not null) is { } twice) throw new ArgumentException($"\"{Name}\" already has a command \"{twice}\".");
        int server = Commands.FindIndex(c => c.IsServer);
        Commands.Insert(server < 0 ? Commands.Count : server, command);
    }

    public void Add(Parameter parameter)
    {
        foreach (Parameter other in Parameters)
        {
            if (parameter.IsNamed != other.IsNamed) continue;
            if (parameter.Names.Intersect(other.Names).FirstOrDefault() is { } twice) throw new ArgumentException($"\"{Name}\" already has \"{twice}\".");
            if (parameter.Letters.Intersect(other.Letters).Any()) throw new ArgumentException($"\"{Name}\" already has \"-{parameter.Letters.Intersect(other.Letters).First()}\".");
        }

        if (parameter.Kind == ParameterKind.Argument && Arguments.LastOrDefault() is { } last)
        {
            if (last.IsMany) throw new ArgumentException($"{last.Label} takes all words that are left, so {parameter.Label} can never get one.");
            if (last.HasFallback && !parameter.HasFallback && !parameter.IsMany) throw new ArgumentException($"{parameter.Label} must have a fallback, because {last.Label} before it has one.");
        }

        parameter.Section ??= NextParameterSection;
        Parameters.Add(parameter);
    }
}

/// <summary>What the values of a command must fulfill. A rule that looks at arguments counts only when the command itself runs: a command below has other arguments.</summary>
internal readonly record struct CommandRule(Func<CommandValues, bool> Ok, Func<string> Message, bool UsesArguments);
