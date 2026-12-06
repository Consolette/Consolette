using System.Reflection;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Cli;

/// <summary>The command <c>cui</c>: Consolette for zsh, bash, fish and PowerShell.</summary>
internal static class Program
{
    /// <summary>Every command, in the order of the help.</summary>
    public static IReadOnlyList<Command> Commands { get; } =
    [
        .. ShowCommands.All,
        .. MoreCommands.All,
    ];

    /// <summary>The value of <c>--width</c>.</summary>
    public static int? Width { get; private set; }

    public static string Version { get; } =
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0";

    public static int Main(string[] words)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            return Run(words);
        }
        catch (UsageException e)
        {
            string[] lines = e.Message.Split('\n');
            UI.Output = UiOutput.Error;
            UI.Error(lines[0]);
            foreach (string line in lines.Skip(1)) UI.Muted(line);
            return Exit.Usage;
        }
        catch (OperationCanceledException)
        {
            return Exit.Cancelled;
        }
        catch (IOException) when (Console.IsOutputRedirected)
        {
            return Exit.Ok; // the reader of the pipe went away: "cui table | head -3"
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            UI.Output = UiOutput.Error;
            UI.Error(e.Message);
            return Exit.No;
        }
    }

    public static int Run(IReadOnlyList<string> words)
    {
        Width = null;
        if (words.Count == 0 || words[0] is "help" or "--help" or "-h")
        {
            Prepare(null);
            return words.Count > 1 ? Help.Of(Find(words[1])) : Help.All();
        }

        if (words[0] is "--version" or "-v" or "version")
        {
            Console.Out.WriteLine(Version);
            return Exit.Ok;
        }

        Command command = Find(words[0]);
        Arguments args = Arguments.Parse(command, [.. words.Skip(1)]);
        Prepare(args);
        return args.Has("help") ? Help.Of(command) : command.Run(args);
    }

    private static Command Find(string name) => Commands.FirstOrDefault(c => c.Name == name)
        ?? throw new UsageException($"There is no command \"{name}\".{Near.Hint(name, Commands.Select(c => c.Name), "cui ")}\nAll commands: cui help");

    // Theme and colors: the option wins, then the variable.
    private static void Prepare(Arguments? args)
    {
        Width = args?.Int("width") is { } width ? Math.Max(1, width) : null;
        UI.Output = Coloring(UiOutput.Console, args);
        string? theme = args?.Get("theme") ?? Environment.GetEnvironmentVariable("CUI_THEME");
        if (string.IsNullOrEmpty(theme)) return;
        UI.Theme = ThemeNames.All.FirstOrDefault(t => t.Name.Equals(theme, StringComparison.OrdinalIgnoreCase)).Theme
            ?? throw new UsageException($"CUI_THEME: there is no theme \"{theme}\".{Near.Hint(theme, ThemeNames.All.Select(t => t.Name), "")}");
    }

    public static UiOutput ErrorOutput(Arguments args) => Coloring(UiOutput.Error, args);

    private static UiOutput Coloring(UiOutput output, Arguments? args) => args?.Get("color") switch
    {
        "always" => output.WithColors(ColorMode.TrueColor),
        "never" => output.WithColors(ColorMode.None),
        _ => output,
    };
}
