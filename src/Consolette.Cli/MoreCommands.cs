using System.Reflection;

namespace Consolette.Cli;

/// <summary>The commands about the tool itself.</summary>
internal static class MoreCommands
{
    private static readonly string[] Shells = ["zsh", "bash", "fish", "powershell"];

    public static Command[] All { get; } =
    [
        new("Tool", "themes", "Show every theme", "cui themes [NAME]", Themes)
        {
            Examples = [("Use one for everything", "export CUI_THEME=Dracula")],
        },
        new("Tool", "styles", "Show every look of a command", "cui styles COMMAND", Looks)
        {
            Takes = Takes.CommandName,
            Examples = [("All tables", "cui styles table")],
        },
        new("Tool", "init", "Print the Tab completion and the functions for your shell", "cui init SHELL", Init)
        {
            Takes = Takes.Shell,
            Options = [new("keys", "Also set keys: Ctrl+R finds an old command, Alt+C goes to a folder")],
            Examples =
            [
                ("zsh, in ~/.zshrc", "eval \"$(cui init zsh)\""),
                ("bash, in ~/.bashrc", "eval \"$(cui init bash)\""),
                ("fish, in ~/.config/fish/config.fish", "cui init fish | source"),
                ("PowerShell, in $PROFILE", "cui init powershell | Out-String | Invoke-Expression"),
            ],
        },
    ];

    private static int Themes(Arguments args)
    {
        var themes = ThemeNames.All.Where(t => args.Words.Count == 0 || args.Words.Contains(t.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (themes.Count == 0) throw new UsageException($"There is no theme \"{args.Text}\".{Near.Hint(args.Text, ThemeNames.All.Select(t => t.Name), "")}");
        if (Console.IsOutputRedirected && !args.Has("color"))
        {
            foreach (var (name, _) in themes) Console.Out.WriteLine(name); // for scripts
            return Exit.Ok;
        }

        var table = new Table("Theme", "For", "Colors").Style(TableStyles.Borderless);
        foreach (var (name, theme) in themes)
        {
            StyledLine colors = UI.Line();
            foreach (UiColor color in theme.Series) colors.Styled("██", color);
            table.Row(name, theme.IsLight ? "light" : "dark", colors.Text("  ")
                .Styled("accent ", theme.AccentStyle).Styled("ok ", theme.SuccessStyle).Styled("warning ", theme.WarningStyle).Styled("error", theme.ErrorStyle));
        }

        return ShowCommands.Print(table);
    }

    private static int Looks(Arguments args)
    {
        Command? command = Program.Commands.FirstOrDefault(c => c.Name == args.Text);
        string[] names = [.. command?.AllOptions.FirstOrDefault(o => o.Name == "style")?.Choices?.Invoke() ?? []];
        if (names.Length == 0)
        {
            string[] with = [.. Program.Commands.Where(c => c.Options.Any(o => o.Name == "style")).Select(c => c.Name)];
            throw new UsageException($"Give a command that has looks: {string.Join(", ", with)}");
        }

        foreach (string name in names)
        {
            string[] sample = command!.Name switch
            {
                "table" => ["Name,Region,Load", "api-1,London,41.5", "worker-1,Durham,12.0"],
                "list" => ["Host=api-1", "Region=London", "Load=41%"],
                "tree" => ["src/app/main.cs", "src/app/util.cs", "docs/index.md"],
                "chart" => ["api=41", "worker=12", "db=77"],
                "spark" => ["3", "7", "4", "9", "12", "8", "10"],
                "card" => ["Visitors", "12400", "--change", "8.2"],
                "badge" => ["build=passing", "stable"],
                "columns" => ["First\\ntext", "Second\\ntext"],
                "rule" => ["Tests"],
                _ => ["The certificate ends in 5 days."],
            };
            UI.Heading(name);
            bool standing = command.Name == "chart" && !Styles.Names<BarChartStyle>(typeof(BarChartStyles)).Contains(name);
            command.Run(Arguments.Parse(command, [.. sample, "--style", name, .. standing ? ["--standing"] : Array.Empty<string>()]));
            UI.Write("");
        }

        return Exit.Ok;
    }

    private static int Init(Arguments args)
    {
        string shell = args.Text.ToLowerInvariant();
        if (shell is "pwsh") shell = "powershell";
        if (!Shells.Contains(shell))
            throw new UsageException(shell.Length == 0 ? $"Which shell? {string.Join(", ", Shells.Select(s => "cui init " + s))}" : $"\"{shell}\" is not supported.{Near.Hint(shell, Shells, "")}\nPossible: {string.Join(", ", Shells)}");
        string[] parts = Functions(shell).Split("# --keys\n", 2);
        Console.Out.Write(Completion.For(shell) + parts[0] + (args.Has("keys") ? "\n" + parts[1] : ""));
        return Exit.Ok;
    }

    private static string Functions(string shell)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"cui.{shell}")
            ?? throw new InvalidOperationException($"The functions for {shell} are missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
