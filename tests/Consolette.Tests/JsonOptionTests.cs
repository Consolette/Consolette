using System.Collections;
using System.Data;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette.Tests;

/// <summary>.Json(): the data of every command for other programs, with <c>--json</c>.</summary>
public class JsonOptionTests
{
    private sealed record Server(string Name, string Town, double Cpu, long FreeSpace, bool Ok);

    private static readonly Server[] Servers =
    [
        new("api-1", "London", 41.5, 3_200_000_000, true),
        new("api-2", "Leeds", 93.25, 0, false),
        new("web-1", "London", 7, 512, true),
    ];

    private static UiCommand App(Action work) => UI.App("shop", "Manages a small shop").Json().Command("show", "Shows it", c => c.Do(work));

    /// <summary>Compares the whole result of the command, and everything that goes to the error stream.</summary>
    private static void Is(string json, Action work, string messages = "")
    {
        UiAppResult result = App(work).Test("show --json");
        Assert.Equal((json.ReplaceLineEndings("\n"), messages.ReplaceLineEndings("\n"), 0), (result.Output, result.Errors, result.ExitCode));
    }

    // ------------------------------------------------------------------ the option

    [Fact]
    public void Without_the_option_nothing_changes()
    {
        UiCommand app = App(() =>
        {
            UI.Ok("Here they are");
            UI.Table(["Name"], [["api-1"]]);
        });
        Assert.Equal("✓ Here they are\nName\n─────\napi-1", app.Test("show").Output);
        Assert.Equal(app.Test("show").Output, app.Test("show --no-json").Output);
        Assert.Equal("", app.Test("show").Errors);
    }

    [Fact]
    public void The_option_stands_in_front_of_the_command_and_behind_it()
    {
        UiCommand app = App(() => UI.Table(["Name"], [["api-1"]]));
        foreach (string line in new[] { "--json show", "show --json", "show --json=true", "show --no-json --json" }) Assert.Equal("[{\"name\":\"api-1\"}]", app.Test(line).Output);
    }

    [Fact]
    public void The_help_shows_the_option_and_a_typo_finds_it()
    {
        UiCommand app = App(() => { });
        Assert.Contains("      --json  Write the data as JSON", app.Test("--help").Output);
        Assert.Contains("      --json  Write the data as JSON", app.Test("show --help").Output);
        Assert.Contains("--json", app.Test("show --jsn").Errors);
        Assert.DoesNotContain("--json", UI.App("shop", "Shop").Command("show", "Shows it", c => c.Do(() => { })).Test("--help").Output);
    }

    [Fact]
    public void Behind_one_command_it_is_only_for_that_one_and_those_below_it()
    {
        void Show() => UI.Table(["Name"], [["api-1"]]);
        UiCommand app = UI.App("shop", "Shop")
            .Command("list", "Shows all", c => c.Option<string>("town", "Only this town").Json().Do(_ => Show()))
            .Command("user", "People", u => u.Json().Command("list", "Shows all people", c => c.Do(Show)))
            .Command("show", "Shows one", c => c.Do(Show));
        Assert.Equal("[{\"name\":\"api-1\"}]", app.Test("list --json --town Leeds").Output);
        Assert.Equal("[{\"name\":\"api-1\"}]", app.Test("user list --json").Output);
        Assert.Equal(2, app.Test("show --json").ExitCode);
        Assert.Contains("--json", app.Test("list --help").Output);
        Assert.Contains("--json", app.Test("user list --help").Output);
        Assert.DoesNotContain("--json", app.Test("--help").Output);
    }

    [Fact]
    public void An_option_of_the_command_with_the_same_name_wins()
    {
        string? file = null;
        UiCommand app = UI.App("shop", "Shop").Json().Command("save", "Saves it", c => c.Option<string>("json", "The file").Do(name =>
        {
            file = name;
            UI.Table(["Name"], [["api-1"]]);
        }));
        Assert.Equal("Name\n─────\napi-1", app.Test("save --json orders.json").Output);
        Assert.Equal("orders.json", file);
    }

    [Fact]
    public void A_program_that_has_the_option_already_hears_of_it() =>
        Assert.Contains("json", Assert.Throws<ArgumentException>(() => UI.App("shop", "Shop").Json().Json()).Message);

    [Fact]
    public void A_program_knows_that_somebody_wants_JSON()
    {
        var wants = new List<bool>();
        UiCommand app = App(() => wants.Add(UI.WantsJson));
        app.Test("show --json");
        app.Test("show");
        Assert.Equal([true, false], wants);
        Assert.False(UI.WantsJson);
        Is("{\"id\":7}", () =>
        {
            if (UI.WantsJson) UI.Json(new { Id = 7 });
            else UI.Table(["Item"], [["Apple"]]);
        });
    }

    // ------------------------------------------------------------------ what goes where

    [Fact]
    public void Only_the_data_is_in_the_result() => Is("""
        [{"name":"api-1","cpu":41.5}]
        [{"town":"Leeds"},
         {"town":"London"}]
        """, () =>
        {
            UI.Heading("Servers");
            UI.Table(["Name", "CPU"], [["api-1", 41.5]]);
            UI.Ok("One of them is quiet");
            new Table("Town").Title("Towns").Caption("Two of them").Row("Leeds").Row("London").Print();
            UI.Say("The end");
        }, """
        Servers
        ✓ One of them is quiet
        The end
        """);

    [Fact]
    public void What_the_program_writes_by_itself_stays_as_it_is() => Is("""
        Leeds
        [{"name":"api-1"}]
        """, () =>
        {
            Console.WriteLine("Leeds");
            Console.Error.WriteLine("careful");
            UI.WriteTo(UiOutput.Console, () => UI.Table(["Name"], [["api-1"]]));
            UI.WriteTo(UiOutput.Error, () => UI.Table(["Town"], [["London"]]));
        }, """
        careful
        Town
        ──────
        London
        """);

    [Fact]
    public void A_picture_as_text_is_still_a_picture()
    {
        string text = "";
        Is("", () => text = UI.Capture(() => UI.Table(["Name"], [["api-1"]])) + new Table("Town").Row("Leeds").ToText(40));
        Assert.Equal("Name\n─────\napi-1\nTown\n─────\nLeeds", text.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Charts_and_everything_that_moves_are_for_people()
    {
        UiAppResult result = App(() =>
        {
            new BarChart().Add("api-1", 41).Print();
            UI.Status("Loading", () => { });
            UI.Progress("Copying", 2, task => task.Advance(2));
            UI.Table(["Name"], [["api-1"]]);
        }).Test("show --json");
        Assert.Equal("[{\"name\":\"api-1\"}]", result.Output);
        Assert.Contains("api-1", result.Errors);
        Assert.Contains("✓ Loading", result.Errors);
        Assert.Contains("✓ Copying", result.Errors);
    }

    [Fact]
    public void An_error_goes_to_the_messages_and_the_data_before_it_stays()
    {
        UiAppResult result = App(() =>
        {
            UI.Table(["Name"], [["api-1"]]);
            throw new UiAppException("No connection to London");
        }).Test("show --json");
        Assert.Equal((1, "[{\"name\":\"api-1\"}]", "✗ No connection to London"), (result.ExitCode, result.Output, result.Errors));

        result = App(() => { }).Test("shwo --json");
        Assert.Equal((2, ""), (result.ExitCode, result.Output));
        Assert.Contains("show", result.Errors);
    }

    [Fact]
    public void Works_with_a_command_that_waits()
    {
        UiCommand app = UI.App("shop", "Shop").Json().Command("show", "Shows it", c => c.Do(async () =>
        {
            await Task.Yield();
            UI.Table(["Name"], [["api-1"]]);
            await Task.Run(() => UI.Ok("Done"));
        }));
        UiAppResult result = app.Test("show --json");
        Assert.Equal(("[{\"name\":\"api-1\"}]", "✓ Done"), (result.Output, result.Errors));
    }

    // ------------------------------------------------------------------ people

    [Fact]
    public void A_question_without_a_person_ends_with_a_sentence()
    {
        UiAppResult result = App(() => UI.Json(new { Name = UI.Ask("Name") })).Test("show --json");
        Assert.Equal((2, ""), (result.ExitCode, result.Output));
        Assert.Contains("Name", result.Errors);
    }

    [Fact]
    public void A_person_can_be_asked_and_sees_the_data_with_colors()
    {
        Recording shown = UI.Test(() => App(() =>
        {
            string name = UI.Ask("Name");
            UI.Table(["Name", "Count"], [[name, 3]]);
        }).Run(["show", "--json"]), keys => keys.Type("Ann").Enter());
        Assert.Equal("""
            ✓ Name  Ann
            [
              {
                "name": "Ann",
                "count": 3
              }
            ]
            """.ReplaceLineEndings("\n"), shown.Text);
        Assert.NotEqual(shown.ToSvg(), UI.Test(() => Console.WriteLine(shown.Text)).ToSvg());
    }

    [Fact]
    public void A_missing_argument_is_asked_for_as_always()
    {
        UiCommand app = UI.App("shop", "Shop").Json().Command("add", "Adds an item", c => c.Argument<string>("name", "Name of the item").Ask().Do(name => UI.Json(new { name })));
        Assert.Contains("\"name\": \"tea\"", UI.Test(() => app.Run(["add", "--json"]), keys => keys.Type("tea").Enter()).Text);
        UiAppResult result = app.Test("add --json");
        Assert.Equal((2, ""), (result.ExitCode, result.Output));
    }

    [Fact]
    public void A_full_window_and_a_table_to_browse_give_their_data()
    {
        Is("[{\"name\":\"api-1\"},\n {\"name\":\"api-2\"}]", () => new DataGrid<string>(["api-1", "api-2"]).Column("Name", x => x).Browse());
        Is("[{\"name\":\"api-1\"}]", () => UI.FullScreen(screen => screen.Run(() => new Pane(new Table("Name").Row("api-1")).Title("Servers"))));
    }

    [Fact]
    public void A_live_picture_gives_its_data_once_at_the_end() => Is("[{\"name\":\"api-1\"},\n {\"name\":\"api-2\"}]", () =>
    {
        Table table = new Table("Name").Row("api-1");
        UI.Live(table, () => { table.Row("api-2"); });
    });

    [Fact]
    public void A_guide_leaves_the_data_alone()
    {
        UiAppResult result = App(() => UI.Guide("Servers", guide =>
        {
            guide.Say("Here they are");
            UI.Table(["Name"], [["api-1"]]);
            guide.End("Ready");
        })).Test("show --json");
        Assert.Equal("[{\"name\":\"api-1\"}]", result.Output);
        Assert.Contains("│ Here they are", result.Errors);
        Assert.Contains("Ready", result.Errors);
    }

    [Fact]
    public void Other_colors_are_only_for_the_messages()
    {
        UiAppResult result = App(() => UI.WriteTo(UI.Output.WithColors(ColorMode.Ansi16), () =>
        {
            UI.Ok("Done");
            UI.Table(["Name"], [["api-1"]]);
            UI.Guide("Servers", _ => UI.Table(["Name"], [["api-2"]]));
        })).Test("show --json");
        Assert.Equal("[{\"name\":\"api-1\"}]\n[{\"name\":\"api-2\"}]", result.Output);
        Assert.Contains("\e[", result.Errors);
        Assert.Contains("Done", result.Errors);
    }

    [Fact]
    public void The_shell_of_a_program_has_the_option_too()
    {
        UiCommandBase app = App(() => UI.Table(["Name"], [["api-1"]])).Shell();
        string text = UI.Test(() => app.Run([]), keys => keys.Type("show --json").Enter().Type("show").Enter().Type("exit").Enter()).Text;
        Assert.Contains("\"name\": \"api-1\"", text);
        Assert.Contains("Name\n─────\napi-1", text);
    }

    // ------------------------------------------------------------------ places

    [Fact]
    public void In_another_culture_the_numbers_are_the_same()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        (other.NumberFormat.NumberDecimalSeparator, other.NumberFormat.NegativeSign, other.DateTimeFormat.TimeSeparator, other.DateTimeFormat.DateSeparator) = (",", "−", ".", "/");
        CultureInfo.CurrentCulture = other;
        try
        {
            Is("[{\"cpu\":-41.5,\"at\":\"2026-12-01T08:30:00\",\"day\":\"2026-12-01\",\"left\":\"-00:05:00\"}]",
                () => UI.Table(["CPU", "At", "Day", "Left"], [[-41.5, new DateTime(2026, 12, 1, 8, 30, 0), new DateOnly(2026, 12, 1), TimeSpan.FromMinutes(-5)]]));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Two_programs_at_the_same_time_do_not_mix()
    {
        UiCommand app = UI.App("shop", "Shop").Json().Command("show", "Shows it", c => c.Argument<int>("number", "A number").Do(number =>
        {
            for (int i = 0; i < 20; i++) UI.Table(["Number"], [[number]]);
        }));
        Parallel.For(0, 40, i =>
        {
            string[] rows = app.Test($"show {i}" + (i % 2 == 0 ? " --json" : "")).Output.Split('\n');
            Assert.Equal(i % 2 == 0 ? Enumerable.Repeat($"[{{\"number\":{i}}}]", 20) : Enumerable.Repeat(new[] { "Number", "──────", $"{i,6}" }, 20).SelectMany(x => x), rows);
        });
    }
}
