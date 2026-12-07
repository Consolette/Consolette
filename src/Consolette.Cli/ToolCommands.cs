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

    /// <summary>Every command with looks: an example, and the names of the looks.</summary>
    private static readonly Dictionary<string, (string Sample, Func<IEnumerable<string>> Looks)> Samples = new()
    {
        ["table"] = ("Name,Region,Load api-1,London,41.5 worker-1,Durham,12.0", () => Names(Styles.Of<TableStyle>(typeof(TableStyles)))),
        ["list"] = ("Host=api-1 Region=London Load=41%", () => Names(Styles.Of<KeyValueListStyle>(typeof(KeyValueListStyles)))),
        ["tree"] = ("src/app/main.cs src/app/util.cs docs/index.md", () => Names(Styles.Of<TreeStyle>(typeof(TreeStyles)))),
        ["chart"] = ("api=41 worker=12 db=77", () => Names(Styles.Of<BarChartStyle>(typeof(BarChartStyles))).Union(Names(Styles.Of<ColumnChartStyle>(typeof(ColumnChartStyles))))),
        ["spark"] = ("3 7 4 9 12 8 10", () => Names(Styles.Of<SparklineStyle>(typeof(SparklineStyles)))),
        ["card"] = ("Visitors 12400 --change 8.2", () => Names(Styles.Of<StatCardStyle>(typeof(StatCardStyles)))),
        ["note"] = ("The certificate ends in 5 days.", () => Names(Styles.Of<CalloutStyle>(typeof(CalloutStyles)))),
        ["rule"] = ("Tests", () => Names(Styles.Of<RuleStyle>(typeof(RuleStyles)))),
        ["badge"] = ("build=passing stable", () => Names(Styles.Of<BadgeStyle>(typeof(BadgeStyles)))),
        ["pane"] = ("The certificate ends in 5 days.", () => Names(Styles.Of<PaneStyle>(typeof(PaneStyles)))),
        ["columns"] = ("First\\ntext Second\\ntext", () => Names(Styles.Of<ColumnsStyle>(typeof(ColumnsStyles)))),
    };

    private static IEnumerable<string> Names<TStyle>(IEnumerable<KeyValuePair<string, TStyle>> looks) => looks.Select(l => l.Key);

    public static void Add(UiCommand cui)
    {
        cui.Command("themes", "Shows every theme", c => c
            .Arguments<string>("names", "Only these").OneOf(() => ThemeNames.All.Select(t => t.Name))
            .Do(Themes)
            .Example("export CUI_THEME=Dracula", "Use one for everything"));

        cui.Command("styles", "Shows every look of a command", c => c
            .Argument<string>("command", "The command").OneOf([.. Samples.Keys])
            .Do(Looks)
            .Example("cui styles table", "All tables"));

        cui.Command("init", "Prints Tab completion and functions for your shell", c => c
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
            foreach (var (name, _) in themes) UI.Write(name); // for scripts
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

    private static int Looks(string command)
    {
        var (sample, looks) = Samples[command];
        foreach (string name in looks())
        {
            UI.Heading(name);
            // Some looks of charts are only for standing bars.
            bool standing = command == "chart" && Styles.Of<BarChartStyle>(typeof(BarChartStyles)).All(s => s.Key != name);
            int code = Program.Run($"{command} {sample} --style {name}{(standing ? " --standing" : "")}");
            if (code != 0) return code;
            UI.Write("");
        }

        return 0;
    }

    private static void Init(Shell shell, bool keys)
    {
        string name = shell.ToString().ToLowerInvariant();
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"cui.{name}")
            ?? throw new InvalidOperationException($"The functions for {name} are missing.");
        using var reader = new StreamReader(stream);
        string[] parts = reader.ReadToEnd().ReplaceLineEndings("\n").Split("# --keys\n", 2);
        UI.Write(Program.App().CompletionScript(name) + "\n" + parts[0] + (keys ? "\n" + parts[1].TrimEnd('\n') : ""));
    }
}
