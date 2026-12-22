using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

#pragma warning disable CA1848, CA1873 // the short way of a program that wants to show something
namespace Consolette.Tests;

/// <summary>Where a log can go: JSON for programs, files, and the loggers of .NET.</summary>
public sealed class LogOutputTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("consolette-log-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A log keeps its file open until the program ends, and an old Windows does not delete a folder with such a file.
        }
    }

    private string Path(string name) => System.IO.Path.Combine(_folder, name);

    /// <summary>What a pipe gets.</summary>
    private static string[] Pipe(Action<UiLog> write)
    {
        var screen = MemoryScreen.Pipe();
        screen.Run(() => write(UI.Log.Copy().Style(LogStyles.Json)));
        return screen.Text.Split('\n');
    }

    // ------------------------------------------------------------------ JSON

    [Fact]
    public void A_line_of_json_has_everything_with_its_type()
    {
        string line = Assert.Single(Pipe(log => log.From("Orders").Info("Paid \"now\" 語", ("id", 7), ("total", 19.90m), ("rate", 1e30), ("ok", true), ("who", null),
            ("day", new DateOnly(2026, 5, 4)), ("tags", new[] { "a", "b" }), ("level", 3), ("nan", double.NaN))));
        Assert.StartsWith("{\"time\":\"2026-01-01T09:00:00.000", line);
        Assert.EndsWith("\"level\":\"info\",\"from\":\"Orders\",\"text\":\"Paid \\\"now\\\" 語\",\"id\":7,\"total\":19.90,\"rate\":1E+30,\"ok\":true,\"who\":null,"
            + "\"day\":\"2026-05-04\",\"tags\":[\"a\",\"b\"],\"level_\":3,\"nan\":\"NaN\"}", line);
        Assert.Equal(13, JsonDocument.Parse(line).RootElement.EnumerateObject().Count());
    }

    [Fact]
    public void Json_is_one_row_and_whole_however_long_it_is()
    {
        string text = new string('x', 70_000) + "\r\n\x1b[2J\t\0";
        JsonElement line = JsonDocument.Parse(Assert.Single(Pipe(log => log.Warn(text, ("a\nb", "c\u2028d"))))).RootElement;
        Assert.StartsWith("xxx", line.GetProperty("text").GetString());
        Assert.InRange(line.GetProperty("text").GetString()!.Length, 70_000, 70_010);
        Assert.Equal("c\u2028d", line.GetProperty("a\nb").GetString());
    }

    [Fact]
    public void An_error_in_json_has_its_causes()
    {
        JsonElement error = JsonDocument.Parse(Assert.Single(Pipe(log =>
        {
            try
            {
                throw new InvalidOperationException("Not saved", new IOException("The disk is full"));
            }
            catch (InvalidOperationException e)
            {
                log.Error("Broken", e);
            }
        }))).RootElement.GetProperty("error");
        Assert.Equal("System.InvalidOperationException", error.GetProperty("type").GetString());
        Assert.Equal("Not saved", error.GetProperty("message").GetString());
        Assert.Contains(nameof(LogOutputTests), error.GetProperty("places").GetString());
        Assert.Equal("The disk is full", error.GetProperty("cause").GetProperty("message").GetString());
    }

    [Fact]
    public void On_a_terminal_it_breaks_behind_a_comma()
    {
        var screen = new MemoryScreen(44, 9);
        screen.Run(() => UI.Log.Copy().Style(LogStyles.Json with { Time = "HH:mm" }).From("Orders").Info("Paid by card today", ("id", 7), ("total", 19.9)));
        Film.Shows("""
            {"time":"09:00","level":"info",
              "from":"Orders",
              "text":"Paid by card today","id":7,
              "total":19.9}
            """, screen);
        Assert.Equal(19.9, JsonDocument.Parse(screen.Text).RootElement.GetProperty("total").GetDouble());
    }

    [Fact]
    public void The_value_of_the_line_wins_and_no_name_is_there_twice()
    {
        string line = Assert.Single(Pipe(log => log.With("id", 1).Info("x", ("id", 2))));
        Assert.EndsWith("\"text\":\"x\",\"id\":2}", line);
    }

    [Fact]
    public void Data_is_only_for_programs()
    {
        var view = new LogView(9);
        UiLog log = view.Log.WithData(("trace", "00ab"), ("n", 1)).With("id", 7);
        foreach (LogStyle style in LogStyles.All)
        {
            view.Clear().Style(style);
            log.From("Web").Info("Paid");
            string text = Shown.Text(view, 400);
            Assert.Contains("7", text);
            Assert.Equal(style.Shape is LogShape.Json or LogShape.Fields, text.Contains("00ab"));
        }
    }

    // ------------------------------------------------------------------ files

    /// <summary>The lines of a file that the log still has open. On Windows such a file is only read by somebody who lets others write.</summary>
    private string[] Written(string name)
    {
        using var reader = new StreamReader(new FileStream(Path(name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        string text = reader.ReadToEnd().ReplaceLineEndings("\n");
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
        return text[..^1].Split('\n');
    }

    [Fact]
    public void A_file_gets_what_the_screen_does_not_show()
    {
        var screen = new MemoryScreen(60, 9);
        screen.Run(() =>
        {
            UiLog log = UI.Log.Copy().Style(LogStyles.Signs).Level(LogKind.Warning).AlsoTo(Path("new/app.log")).AlsoTo(Path("app.jsonl"), LogKind.Error);
            log.Debug("Reading", ("file", "a b"));
            log.From("Orders").Error("Not saved\nat all", new IOException("full"));
            Assert.True(log.Shows(LogKind.Debug));
        });
        Film.Shows("✗ Orders: Not saved\n  at all\n  IOException: full", screen);
        Assert.Equal("""
            2026-01-01 09:00:00.000  debug  Reading  file="a b"
            2026-01-01 09:00:00.000  error  Orders    Not saved
                at all
                IOException: full

            """.Replace("\r\n", "\n"), string.Concat(Written("new/app.log").Select(line => line + "\n")));
        Assert.Equal("Not saved\nat all", JsonDocument.Parse(Assert.Single(Written("app.jsonl"))).RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public void A_file_goes_on_at_its_end()
    {
        File.WriteAllText(Path("a.log"), "before\n");
        UiLog log = UI.Log.Copy().Level((LogKind)9).AlsoTo(Path("a.log"), style: LogStyles.Signs);
        log.Info("one");
        using (var other = new StreamWriter(new FileStream(Path("a.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite))) other.Write("another program\n");
        log.Info("two");
        Assert.Equal(["before", "i one", "another program", "i two"], Written("a.log"));
        log.AlsoTo(Path("a.log"), style: LogStyles.Short with { Time = "" }).Info("three"); // the same file is not written twice
        Assert.Equal(["I three"], Written("a.log")[4..]);
    }

    [Fact]
    public void Many_threads_write_whole_lines()
    {
        UiLog log = UI.Log.Copy().Level((LogKind)9).AlsoTo(Path("a.json"));
        Parallel.For(0, 400, i => log.Info(new string('x', i), ("i", i)));
        Assert.Equal(Enumerable.Range(0, 400), Written("a.json").Select(line => JsonDocument.Parse(line).RootElement.GetProperty("i").GetInt32()).Order());
    }

    [Fact]
    public void A_file_is_written_while_the_log_goes_into_a_view()
    {
        var view = new LogView(3).Style(LogStyles.Signs);
        UiLog log = UI.Log.Copy().AlsoTo(Path("a.log"), style: LogStyles.Signs);
        using (log.Into(view)) log.Info("inside");
        Shown.Is("i inside", view);
        Assert.Equal(["i inside"], Written("a.log"));
    }

    // ------------------------------------------------------------------ the loggers of .NET

    /// <summary>Runs a program with loggers and returns what is on the screen.</summary>
    private static string Net(Action<ILoggerFactory> program, LogStyle? style = null, bool fullNames = false, Action<ILoggingBuilder>? more = null, int width = 70)
    {
        var screen = new MemoryScreen(width, 20);
        screen.Run(() =>
        {
            using ILoggerFactory factory = LoggerFactory.Create(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Trace);
                more?.Invoke(builder);
                builder.AddConsolette(UI.Log.Copy().Style(style ?? LogStyles.Signs), fullNames);
            });
            program(factory);
        });
        return screen.Text;
    }

    [Fact]
    public void Loggers_have_their_name_and_every_level_has_a_kind()
    {
        string text = Net(factory =>
        {
            ILogger log = factory.CreateLogger("Shop.Orders.OrderService");
            foreach (LogLevel level in Enum.GetValues<LogLevel>()) log.Log(level, "{Level}", level);
        });
        Assert.Equal("· OrderService: Trace\n· OrderService: Debug\ni OrderService: Information\n! OrderService: Warning\n✗ OrderService: Error\n✗ OrderService: Critical", text);
        Assert.Equal("i Shop.Orders: x", Net(factory => factory.CreateLogger("Shop.Orders").LogInformation("x"), fullNames: true));
    }

    [Fact]
    public void Values_have_a_color_in_the_text_and_are_there_for_programs()
    {
        static void Program(ILoggerFactory factory) => factory.CreateLogger("Web").LogInformation("{{Order}} {Id} of {Name} took {Ms:0.0} ms", 7, "Ann Walker", 12.34);
        Assert.Equal("i Web: {Order} 7 of Ann Walker took 12.3 ms", Net(Program));
        string json = Net(Program, LogStyles.Json with { Time = "" }, width: 200);
        Assert.Equal("{\"level\":\"info\",\"from\":\"Web\",\"text\":\"{Order} 7 of Ann Walker took 12.3 ms\",\"Id\":7,\"Name\":\"Ann Walker\",\"Ms\":12.34}", json);
    }

    [Fact]
    public void Scopes_become_values()
    {
        string text = Net(factory =>
        {
            ILogger log = factory.CreateLogger("Web");
            using (log.BeginScope("job {Job}", 12))
            using (log.BeginScope(new Dictionary<string, object?> { ["user"] = "Ann", ["TraceId"] = "00ab" }))
            using (log.BeginScope("night")) log.LogWarning("Slow");
            log.LogWarning("Fast");
        });
        Assert.Equal("! Web: Slow  Job=12  user=Ann  scope=night\n! Web: Fast", text); // the numbers of .NET are for programs
    }

    [Fact]
    public void An_error_of_a_logger_stands_below_its_text()
    {
        Assert.Equal("✗ Web: Not saved\n  IOException: The disk is full", Net(factory => factory.CreateLogger("Web").LogError(new IOException("The disk is full"), "Not saved")));
    }

    [Fact]
    public void The_levels_of_the_program_count()
    {
        Assert.Equal("! Web: b", Net(factory =>
        {
            factory.CreateLogger("Web").LogInformation("a");
            factory.CreateLogger("Web").LogWarning("b");
            factory.CreateLogger("Noise").LogWarning("c");
        }, more: builder => builder.AddFilter("Web", LogLevel.Warning).AddFilter("Noise", LogLevel.None)));
    }

    [Fact]
    public void Adding_it_twice_writes_once()
    {
        Assert.Equal("i Web: a", Net(factory => factory.CreateLogger("Web").LogInformation("a"), more: builder => builder.AddConsolette(UI.Log.Copy().Style(LogStyles.Signs))));
    }

    [Fact]
    public void Lines_of_a_logger_go_above_a_moving_picture()
    {
        var screen = new MemoryScreen(50, 8);
        screen.Run(() =>
        {
            using ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddConsolette(UI.Log.Copy()));
            UI.Progress("Copy", 10, task =>
            {
                screen.Wait(0.1);
                factory.CreateLogger("Shop.Web").LogWarning("Slow");
                screen.Wait(0.1);
                Assert.StartsWith("09:00:00  warn   Web       Slow\n", screen.Text);
                task.Done();
            });
        });
    }

    [Fact]
    public void Two_loggers_for_the_console_become_one()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddConsolette().AddConsolette());
        Assert.Single(services, service => service.ServiceType == typeof(ILoggerProvider));
    }
}
