using System.Diagnostics.CodeAnalysis;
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
        // Every command is run with its words, except those that need a file, a person or time: they have a picture.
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
        ["line"] = ("3 7 4 9 12 8 10 14 9", () => Names(Styles.Of<LineChartStyle>(typeof(LineChartStyles)))),
        ["gauge"] = ("CPU=41 Memory=78", () => Names(Styles.Of<GaugeStyle>(typeof(GaugeStyles)))),
        ["heatmap"] = ("Day,8h,12h,16h,20h Mon,3,9,7,2 Tue,5,12,8,1 Wed,2,7,11,4", () => Names(Styles.Of<HeatmapStyle>(typeof(HeatmapStyles)))),
        ["calendar"] = ("2026-12 --mark 2026-12-24=Party", () => Names(Styles.Of<CalendarStyle>(typeof(CalendarStyles)))),
        ["timeline"] = ("08:30=Build 08:42=Tests 08:55=Deploy", () => Names(Styles.Of<TimelineStyle>(typeof(TimelineStyles)))),
        ["steps"] = ("Build Test Deploy --current Test", () => Names(Styles.Of<StepsStyle>(typeof(StepsStyles)))),
        ["banner"] = ("Hello", () => Names(Styles.Of<BannerStyle>(typeof(BannerStyles)))),
        ["quote"] = ("Hello! --by Ann", () => Names(Styles.Of<QuoteStyle>(typeof(QuoteStyles)))),
        ["qr"] = ("Consolette", () => Names(Styles.Of<QrStyle>(typeof(QrStyles)))),
        ["path"] = ("/home/ann/projects/shop/src/app.cs", () => Names(Styles.Of<PathStyle>(typeof(PathStyles)))),
        ["code"] = ("", () => Names(Styles.Of<CodeStyle>(typeof(CodeStyles)))),
        ["json"] = ("", () => Names(Styles.Of<JsonStyle>(typeof(JsonStyles)))),
        ["diff"] = ("", () => Names(Styles.Of<DiffStyle>(typeof(DiffStyles)))),
        ["markdown"] = ("", () => Names(Styles.Of<MarkdownStyle>(typeof(MarkdownStyles)))),
        ["picture"] = ("", () => Names(Styles.Of<PixelStyle>(typeof(PixelStyles)))),
        ["ask"] = ("", () => Names(Styles.Of<PromptStyle>(typeof(PromptStyles)))),
        ["confirm"] = ("", () => Names(Styles.Of<ConfirmStyle>(typeof(ConfirmStyles)))),
        ["select"] = ("", () => Names(Styles.Of<SelectStyle>(typeof(SelectStyles)))),
        ["spin"] = ("", () => Names(Styles.Of<SpinnerStyle>(typeof(SpinnerStyles)))),
        ["progress"] = ("", () => Names(Styles.Of<ProgressBarStyle>(typeof(ProgressBarStyles)))),
    };

    private static UiComponent Picture(string command, string style)
    {
        return command switch
        {
            "code" => new CodeBlock("int total = 0;\nforeach (int n in numbers) total += n; // the sum\nConsole.WriteLine($\"Total: {total}\");", "cs").Title("Sum.cs").Style(Named<CodeStyle>(typeof(CodeStyles))),
            "json" => JsonView.From("""{"name":"api","ready":true,"ports":[80,443],"owner":{"name":"Ann"}}""").Style(Named<JsonStyle>(typeof(JsonStyles))),
            "diff" => DiffView.Of("timeout: 30\nretries: 2\nlog: info", "timeout: 45\nretries: 2\nlog: info\ncolor: auto").Style(Named<DiffStyle>(typeof(DiffStyles))),
            "markdown" => new Markdown("# Release\nWith **new** charts and `cui`.\n\n- faster\n- smaller").Style(Named<MarkdownStyle>(typeof(MarkdownStyles))),
            "picture" => Consolette.Picture.From(48, 16, (x, y) => UiColor.Rgb((byte)(80 + x * 3), (byte)(60 + y * 8), (byte)(230 - x * 2))).Style(Named<PixelStyle>(typeof(PixelStyles))),
            "ask" => Still(() => new TextBox("Your name").Default("Ann").Style(Named<PromptStyle>(typeof(PromptStyles))).TryAsk(out _)),
            "confirm" => Still(() => new Confirm("Deploy to production?").Style(Named<ConfirmStyle>(typeof(ConfirmStyles))).TryAsk(out _)),
            "select" => Still(() => new Select<string>("Where to?").Items("dev", "staging", "production").Style(Named<SelectStyle>(typeof(SelectStyles))).TryAsk(out _)),
            "spin" => UI.Line(string.Join("  ", Named<SpinnerStyle>(typeof(SpinnerStyles)).Frames)),
            _ => new ProgressBar("Upload", 62).Style(Named<ProgressBarStyle>(typeof(ProgressBarStyles))),
        };

        TStyle Named<TStyle>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets) where TStyle : class =>
            Styles.Of<TStyle>(presets).First(s => s.Key == style).Value!;
    }

    /// <summary>What a question shows before the first key.</summary>
    private static Recording Still(Action ask)
    {
        Recording? shown = null;
        UI.Test(ask, keys => keys.Look(window => shown = window).Escape());
        return shown!;
    }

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
            if (sample.Length == 0)
            {
                Program.Print(Picture(command, name));
                UI.Write("");
                continue;
            }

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
