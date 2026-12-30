using System.Text;

namespace Consolette.Cli;

/// <summary>The command <c>cui</c>: Consolette for zsh, bash, fish and PowerShell.</summary>
internal static class Program
{
    private static string _color = "auto";
    private static int? _width;

    public static int Main(string[] args)
    {
        // The command behind "--" gets the pipe as it is.
        if ((args.Contains("--plain") || args.Contains("--follow") || UI.Plain) && !args.Contains("--")) Pipe.MoveAside();
        Console.OutputEncoding = new UTF8Encoding(false);
        return App(args).Run(args);
    }

    /// <summary>The whole program, or only what this command line needs of it.</summary>
    public static UiCommandBase App(string[]? words = null) => QuickStart.For(words, () =>
        UI.App("cui", "Beautiful output and questions for your shell")
            .Option<UiTheme?>("theme", "Colors, see \"cui themes\"", null).ParseWith(Theme).OneOf(() => ThemeNames.All.Select(t => t.Name)).Called("name").FromEnvironment("CUI_THEME")
            .Option("color", "When to use colors", "auto").OneOf("auto", "always", "never")
            .Option<int?>("width", "The largest width", null).Check(w => w > 0, "must be more than 0").Called("columns")
            .Flag("plain", "Words and no drawings, for a screen reader")
            .Before(Prepare)
            .OnError(Explain)
            .Section("Data").Commands(ShowCommand.Add).Commands(DataCommands.Add)
            .Section("Charts").Commands(ChartCommands.Add)
            .Section("Text").Commands(TextCommands.Add).Commands(ReportCommands.Add)
            .Section("Files").Commands(CodeCommands.Add).Commands(ReadCommands.Add)
            .Section("Ask").Commands(AskCommands.Add).Commands(ListCommands.Add).Commands(FileCommands.Add).Commands(ValueCommands.Add).Commands(FormCommand.Add)
            .Section("Wait").Commands(LiveCommands.Add).Commands(TogetherCommand.Add)
            .Section("Tool").Commands(TerminalCommands.Add).Commands(ToolCommands.Add));

    private static UiTheme? Theme(string name) => ThemeNames.All.First(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Theme;

    private static void Prepare(UiTheme? theme, string color, int? width, bool plain)
    {
        (_color, _width) = (color, width);
        if (plain) UI.Plain = true;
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
    public static int Run(string[] words)
    {
        string[] all = [.. words, "--color", _color, .. _width is { } width ? ["--width", $"{width}"] : Array.Empty<string>()];
        return App(all).Run(all);
    }

    /// <summary>True when the user wants an own width.</summary>
    public static bool HasOwnWidth => _width is not null;

    /// <summary>True when somebody looks at the output, or wants a picture in a pipe or a file too: with <c>--color always</c> or <c>--width</c>.</summary>
    public static bool IsSeen => UI.Output.IsInteractive || _color == "always" || HasOwnWidth;

    /// <summary>The columns that there are, or that the user wants.</summary>
    public static int Width => Math.Min(_width ?? int.MaxValue, UI.Output.Width);

    // The names of the functions are not in the program that people get, so where it happened would be a list of numbers.
    private static int? Explain(Exception error)
    {
        UI.WriteTo(UiOutput.Error, () => UI.Error(error.Message));
        return 1;
    }

    /// <summary>Prints what somebody shows, not wider than <c>--width</c>.</summary>
    public static void Print(Action show)
    {
        if (HasOwnWidth) Drawn(UI.Capture(show, Width, UI.Output.Colors));
        else show();
    }

    /// <summary>Prints rows that are drawn already, with their colors.</summary>
    public static void Drawn(string rows)
    {
        if (rows.Length == 0) UI.Say();
        else UI.Print(UI.Ansi(Source.Lines(rows)));
    }

    /// <summary>Writes an answer for a script: exactly this text, and a long one stays in one line.</summary>
    public static void Raw(string text) => UI.WriteTo(UI.Output.WithColors(ColorMode.None), () => UI.Write(text + "\n"));

    /// <summary>Prints a component, not wider than <c>--width</c>.</summary>
    public static void Print(UiComponent component) => UI.Print(Placed(component));

    /// <summary>The component, not wider than <c>--width</c>.</summary>
    public static UiComponent Placed(UiComponent component) => _width is { } width ? new Place(component).Width(width) : component;
}
