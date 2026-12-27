using System.Reflection;

namespace Consolette.Cli;

/// <summary>The commands about the tool itself.</summary>
internal static class ToolCommands
{
    private enum Shell
    {
        Zsh,
        Bash,
        Fish,
        Powershell,
    }

    public static void Add(UiCommand cui)
    {
        cui.AddCommand("themes", "Shows every theme", c => c
            .Arguments<string>("names", "Only these").OneOf(() => ThemeNames.All.Select(t => t.Name))
            .Do(Themes)
            .Example("export CUI_THEME=Dracula", "Use one for everything"));

        cui.AddCommand("styles", "Shows every look of a command", c => c
            .Argument<string>("command", "The command").OneOf(() => Samples.All.Where(s => s.Looks().Any()).Select(s => s.Command).Distinct())
            .Do(Looks)
            .Example("cui styles table", "All tables"));

        cui.AddCommand("examples", "Shows what cui can do, with a line to copy for each", c => c
            .Argument<string?>("command", "Only this command, without the list", null).OneOf(() => Samples.All.Select(s => s.Command).Distinct())
            .Do(Examples)
            .Example("cui examples", "A list with pictures. Enter prints the line and copies it")
            .Example("cui examples table", "The examples of one command")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("init", "Prints Tab completion and functions for your shell", c => c
            .Argument<Shell>("shell", "Your shell")
            .Flag("keys", "Also set keys: Ctrl+R finds an old command, Alt+C goes to a folder")
            .Do(Init)
            .Example("eval \"$(cui init zsh)\"", "zsh, in ~/.zshrc")
            .Example("eval \"$(cui init bash)\"", "bash, in ~/.bashrc")
            .Example("cui init fish | source", "fish, in ~/.config/fish/config.fish")
            .Example("cui init powershell | Out-String | Invoke-Expression", "PowerShell, in $PROFILE"));
    }

    private static void Themes(string[] names)
    {
        var themes = ThemeNames.All.Where(t => names.Length == 0 || names.Contains(t.Name)).ToList();
        if (UI.Output.Colors == ColorMode.None)
        {
            foreach (var (name, _) in themes) Program.Raw(name); // for scripts
            return;
        }

        var table = new Table("Theme", "For", "Colors").Style(TableStyles.Borderless);
        foreach (var (name, theme) in themes)
        {
            StyledLine colors = UI.Line();
            foreach (UiColor color in theme.Series) colors.Styled("██", color);
            table.Row(name, theme.IsLight ? "light" : "dark", colors.Text("  ")
                .Styled("accent ", theme.AccentStyle).Styled("ok ", theme.SuccessStyle).Styled("warning ", theme.WarningStyle).Styled("error", theme.ErrorStyle));
        }

        Program.Print(table);
    }

    private static void Looks(string command)
    {
        Sample sample = Samples.All.First(s => s.Command == command);
        foreach (string name in sample.Looks())
        {
            UI.Heading(name);
            sample.Print(name);
            UI.Say();
        }
    }

    // ------------------------------------------------------------------ examples

    private static void Examples(string? command)
    {
        if (command is not null || !LiveCommands.Screen.IsInteractive)
        {
            foreach (var (i, sample) in Samples.All.Where(s => command is null || s.Command == command).Index())
            {
                if (i > 0) UI.Say();
                UI.Muted("# " + sample.What);
                Program.Raw(sample.Line);
                UI.Say();
                sample.Print(null);
            }

            return;
        }

        var pictures = new Dictionary<Sample, UiComponent>();
        Sample chosen = new SearchBox<Sample>("Examples").Items(Samples.All, s => s.Command).GroupBy(s => s.Section).Describe(s => s.What)
            .MaxRows(20).Placeholder("type to search, Enter copies the line").Preview(PictureOf).Answer();
        Program.Raw(chosen.Line);
        if (UI.Output.IsInteractive && UI.Copy(chosen.Line)) UI.Muted("Copied. Paste it into your shell.");

        // The list draws the picture again with every key, and it is always the same one.
        UiComponent PictureOf(Sample sample) => pictures.TryGetValue(sample, out UiComponent? known) ? known : pictures[sample] = new Stack(
            UI.Line().Bold(sample.What), UI.Line(sample.Line).Highlight(), "", UI.Ansi(Source.Lines(UI.Capture(() => sample.Print(null), 60, LiveCommands.Screen.Colors))));
    }

    private static void Init(Shell shell, bool keys)
    {
        string name = shell.ToString().ToLowerInvariant();
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"cui.{name}")
            ?? throw new InvalidOperationException($"The functions for {name} are missing.");
        using var reader = new StreamReader(stream);
        string[] parts = reader.ReadToEnd().ReplaceLineEndings("\n").Split("# --keys\n", 2);
        Program.Raw(Program.App().CompletionScript(name) + "\n" + parts[0] + (keys ? "\n" + parts[1].TrimEnd('\n') : ""));
    }
}
