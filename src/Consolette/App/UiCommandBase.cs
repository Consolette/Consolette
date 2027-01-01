namespace Consolette;

/// <summary>
/// A command of a program, or the whole program. Make one with <see cref="UI.App"/>, end with <see cref="Run(string[])"/>.
/// </summary>
public abstract class UiCommandBase
{
    private protected UiCommandBase(CommandDefinition definition) => Definition = definition;

    internal CommandDefinition Definition { get; }

    /// <summary>
    /// Reads the words of the command line, runs what they ask for and gives back the exit code:
    /// <c>return UI.App(…)….Run(args);</c>
    /// </summary>
    public int Run(string[] args) => RunAsync(args).GetAwaiter().GetResult();

    /// <summary>The same as <see cref="Run(string[])"/>, for programs with <c>await</c>.</summary>
    public Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default) =>
        new CommandRunner(Definition.Root).RunAsync(args, UI.ErrorStream, cancellationToken);

    /// <summary>
    /// Runs a command line in memory and asks nobody, for tests: <c>app.Test("add apple --count 3").Output</c>. What it writes with
    /// <c>Console.WriteLine</c> is in the result too.
    /// </summary>
    public UiAppResult Test(string commandLine) => Test(CommandLine.Split(commandLine));

    /// <summary>Runs words in memory, for tests.</summary>
    public UiAppResult Test(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        UiRecorder output = UiOutput.Record(), errors = UiOutput.Record();
        int code = 0;
        UI.RunIn(output, errors, null, () => code = new CommandRunner(Definition.Root).RunAsync(args, errors, default).GetAwaiter().GetResult());
        return new UiAppResult(code, Trimmed(output.Text), Trimmed(errors.Text));

        static string Trimmed(string text) => string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(l => l.TrimEnd())).TrimEnd('\n');
    }

    /// <summary>The help page as a component. It is what <c>--help</c> prints.</summary>
    public UiComponent Help() => CommandHelp.Of(Definition);

    /// <summary>
    /// The script that switches on Tab completion in a shell: "zsh", "bash", "fish" or "powershell".
    /// Every program prints it with <c>--completion zsh</c>.
    /// </summary>
    public string CompletionScript(string shell) => CommandCompletion.Script(Definition.Root.Name, shell);
}

/// <summary>The settings that every command has. They give back the command, so they can be chained.</summary>
public abstract class UiCommandBase<TSelf> : UiCommandBase
    where TSelf : UiCommandBase<TSelf>
{
    private protected UiCommandBase(CommandDefinition definition)
        : base(definition)
    {
    }

    private TSelf Self => (TSelf)this;

    private protected Parameter Last(string setting) => Definition.Parameters.LastOrDefault()
        ?? throw new InvalidOperationException($".{setting} belongs behind an option or argument, and \"{Definition.Name}\" has none before it.");

    // ------------------------------------------------------------------ commands

    /// <summary>
    /// Adds a command: <c>.Command("add", "Adds an item", c => c.Argument&lt;string&gt;("name", "Its name").Do(name => …))</c>.
    /// Commands can have commands. More names go behind a line: <c>"remove|rm"</c>.
    /// </summary>
    public TSelf Command(string name, StyledLine help, Action<UiCommand> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var command = new CommandDefinition(name, help.Plain(), Definition) { Section = Definition.NextCommandSection };
        build(new UiCommand(command));
        Definition.Add(command);
        return Self;
    }

    /// <summary>Adds commands that are written in another place: <c>.Commands(UserCommands.Add)</c>, with <c>static void Add(UiCommand app)</c>.</summary>
    public TSelf Commands(Action<UiCommand> add)
    {
        ArgumentNullException.ThrowIfNull(add);
        add(new UiCommand(Definition));
        return Self;
    }

    /// <summary>A title in the help for the commands that come next.</summary>
    public TSelf Section(StyledLine title)
    {
        Definition.NextCommandSection = title.Plain();
        return Self;
    }

    // ------------------------------------------------------------------ the help

    /// <summary>More text for the help page of this command.</summary>
    public TSelf About(StyledLine text)
    {
        Definition.About = text;
        return Self;
    }

    /// <summary>An example for the help: the whole line, and what it does.</summary>
    public TSelf Example(string line, StyledLine what)
    {
        Definition.Examples.Add((line, what.Plain()));
        return Self;
    }

    /// <summary>Explains an exit code in the help.</summary>
    public TSelf ExitCode(int code, StyledLine meaning)
    {
        Definition.ExitCodes.Add((code, meaning.Plain()));
        return Self;
    }

    /// <summary>The command works, but the help and Tab do not show it.</summary>
    public TSelf HideCommand()
    {
        Definition.IsHidden = true;
        return Self;
    }

    /// <summary>What <c>--version</c> prints. Without this it is the version of the program file.</summary>
    public TSelf Version(StyledLine version)
    {
        Definition.Root.Version = version.Plain();
        return Self;
    }

    // ------------------------------------------------------------------ the option or argument before

    /// <summary>The option before gets its value from an environment variable when it is not on the command line.</summary>
    public TSelf FromEnvironment(string variable)
    {
        Last(nameof(FromEnvironment)).Environment = variable;
        return Self;
    }

    /// <summary>The option before works, but the help and Tab do not show it.</summary>
    public TSelf Hidden()
    {
        Last(nameof(Hidden)).IsHidden = true;
        return Self;
    }

    /// <summary>What the help shows for the value of the option before: <c>.Called("columns")</c> gives <c>--width &lt;columns&gt;</c>.</summary>
    public TSelf Called(StyledLine value)
    {
        Last(nameof(Called)).ValueName = value.Plain();
        return Self;
    }

    /// <summary>
    /// Asks a person for the option or argument before when it is not on the command line, with the same rules: a list for
    /// <see cref="OneOf(string[])"/>, yes or no for a flag, else a line of text. Without a question it is the text of the help.
    /// In a pipe or on a build server nothing is asked.
    /// </summary>
    public TSelf Ask(StyledLine? question = null)
    {
        Parameter last = Last(nameof(Ask));
        last.Question = question ?? last.Help;
        return Self;
    }

    /// <summary>Like <see cref="Ask"/>, but nobody sees what is typed: for tokens and passwords.</summary>
    public TSelf AskSecret(StyledLine? question = null)
    {
        Ask(question);
        Last(nameof(AskSecret)).IsSecret = true;
        return Self;
    }

    /// <summary>The words that are allowed for the option or argument before. Tab offers them.</summary>
    public TSelf OneOf(params string[] words)
    {
        OneOf(() => words);
        Last(nameof(OneOf)).ChoicesChange = false;
        return Self;
    }

    /// <summary>The words that are allowed for the option or argument before, looked up when they are needed.</summary>
    public TSelf OneOf(Func<IEnumerable<string>> words)
    {
        Parameter last = Last(nameof(OneOf));
        last.Choices = words;
        last.OnlyChoices = last.ChoicesChange = true;
        return Self;
    }

    /// <summary>Words that Tab offers for the option or argument before. Others are allowed too.</summary>
    public TSelf Suggest(Func<IEnumerable<string>> words)
    {
        Parameter last = Last(nameof(Suggest));
        last.Choices = words;
        last.OnlyChoices = false;
        return Self;
    }

    /// <summary>The value before is the path of a file: Tab completes files. With <paramref name="exists"/> it must be there.</summary>
    public TSelf File(bool exists = false) => Path(PathKind.File, exists);

    /// <summary>The value before is the path of a folder: Tab completes folders. With <paramref name="exists"/> it must be there.</summary>
    public TSelf Folder(bool exists = false) => Path(PathKind.Folder, exists);

    private TSelf Path(PathKind kind, bool exists)
    {
        Parameter last = Last(kind.ToString());
        last.Path = kind;
        last.MustExist = exists;
        if (last.ValueName == "text") last.ValueName = kind == PathKind.File ? "file" : "folder";
        return Self;
    }

    // ------------------------------------------------------------------ the whole program

    /// <summary>
    /// Gives the program its own shell: started without arguments it asks for one command after the other, with suggestions, colors and a history that
    /// stays. An error does not end it. Ctrl+C takes the line away, "exit" or Ctrl+D ends it. In a pipe every line is a command:
    /// <c>return UI.App("shop", "Manages a small shop").Command(…).Shell("shop> ").Run(args);</c>
    /// </summary>
    /// <param name="prompt">What stands before the line. Without it, it is the name of the program.</param>
    public TSelf Shell(StyledLine? prompt = null)
    {
        Definition.Root.Shell = prompt.Or(Definition.Root.Name + ">");
        return Self;
    }

    /// <summary>
    /// Adds the option <c>--json</c> for all commands, behind one command only for that one. Then tables, lists and trees come out as JSON for other
    /// programs and for agents, and all other texts go to the error stream.
    /// </summary>
    public TSelf Json()
    {
        DataOutput.Offer(Definition);
        return Self;
    }

    /// <summary>
    /// Adds the command <c>mcp</c>: AI agents use the others as tools then, over the Model Context Protocol. Behind one command it offers only
    /// that one and those below it.
    /// </summary>
    public TSelf Mcp()
    {
        ToolCommand.Offer(Definition);
        return Self;
    }

    /// <summary>Promises that this command and those below it change nothing, so an AI agent may use them without asking. See <see cref="Mcp"/>.</summary>
    public TSelf ReadOnly()
    {
        Definition.IsReadOnly = true;
        return Self;
    }

    /// <summary>Runs after every command. Gets the exit code and gives back the one to use.</summary>
    public TSelf After(Func<int, int> work)
    {
        Definition.Root.After = work;
        return Self;
    }

    /// <summary>
    /// Handles exceptions that no command caught. The result is the exit code; null shows the exception as usual.
    /// </summary>
    public TSelf OnError(Func<Exception, int?> handle)
    {
        Definition.Root.OnError = handle;
        return Self;
    }
}
