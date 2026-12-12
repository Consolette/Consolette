using System.Text;

namespace Consolette.Cli;

/// <summary>The command <c>cui</c>: Consolette for zsh, bash, fish and PowerShell.</summary>
internal static class Program
{
    private static string _color = "auto";
    private static int? _width;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        return App().Run(args);
    }

    /// <summary>The whole program. The tests use it too.</summary>
    public static UiCommandBase App()
    {
        return UI.App("cui", "Beautiful output and questions for your shell")
            .Option<UiTheme?>("theme", "Colors, see \"cui themes\"", null).OneOf(ThemeNames.All.Select(t => KeyValuePair.Create(t.Name, (UiTheme?)t.Theme))).Called("name").FromEnvironment("CUI_THEME")
            .Option("color", "When to use colors", "auto").OneOf("auto", "always", "never")
            .Option<int?>("width", "The largest width", null).Check(w => w > 0, "must be more than 0").Called("columns")
            .Before(Prepare)
            .Section("Data").Commands(DataCommands.Add)
            .Section("Charts").Commands(ChartCommands.Add)
            .Section("Text").Commands(TextCommands.Add)
            .Section("Code").Commands(CodeCommands.Add)
            .Section("Ask").Commands(AskCommands.Add)
            .Section("Wait").Commands(LiveCommands.Add)
            .Section("Tool").Commands(ToolCommands.Add);
    }

    private static void Prepare(UiTheme? theme, string color, int? width)
    {
        (_color, _width) = (color, width);
        if (theme is not null) UI.Theme = theme;
        UI.Prompts.Input = PromptInput.Terminal; // the pipe is data: "ls | cui select"
        UI.Output = color switch
        {
            "always" => UiOutput.Console.WithColors(ColorMode.TrueColor),
            "never" => UiOutput.Console.WithColors(ColorMode.None),
            _ => UiOutput.Console,
        };
    }

    /// <summary>Runs another command inside this one, with the same colors and width.</summary>
    public static int Run(string line) => App().Run([.. line.Split(' '), "--color", _color, .. _width is { } width ? ["--width", $"{width}"] : Array.Empty<string>()]);

    /// <summary>Prints a component, not wider than <c>--width</c>.</summary>
    public static void Print(UiComponent component) => UI.Print(_width is { } width ? new Place(component).Width(width) : component);
}
