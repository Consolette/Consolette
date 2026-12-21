using Xunit;

namespace Consolette.Tests;

public sealed class LogTests
{
    private static MemoryScreen Play(Action<UiLog, MemoryScreen> work, int width = 60, bool terminal = true)
    {
        MemoryScreen screen = terminal ? new MemoryScreen(width, 40) : MemoryScreen.Pipe(width);
        screen.Run(() => work(UI.Log.Copy(), screen));
        return screen;
    }

    [Fact]
    public void Lines_have_time_kind_name_text_and_values()
    {
        MemoryScreen screen = Play((log, s) =>
        {
            log.Info("Server started", ("port", 5000), ("mode", "test run"), ("user", null));
            s.Wait(61);
            UiLog orders = log.From("Orders").With("id", 4711);
            orders.Debug("Reading");
            orders.Ok("Saved", ("total", 19.9));
            orders.Warn("Slow");
            orders.Error("Broken");
        });
        Film.Shows("""
            09:00:00  info   Server started  port=5000  mode="test run"
                             user=null
            09:01:01  debug  Orders    Reading  id=4711
            09:01:01  ok     Orders    Saved  id=4711  total=19.9
            09:01:01  warn   Orders    Slow  id=4711
            09:01:01  error  Orders    Broken  id=4711
            """, screen);
    }

    [Fact]
    public void A_text_is_exact_and_values_are_never_tags()
    {
        string name = "<b>Ann</>";
        MemoryScreen screen = Play((log, _) =>
        {
            log.Style(LogStyles.Signs);
            log.Info(name);
            log.Info($"<accent>{name}</> is here");
        });
        Film.Shows("i <b>Ann</>\ni <b>Ann</> is here", screen);
    }

    [Fact]
    public void Codes_in_a_value_cannot_change_the_terminal()
    {
        MemoryScreen screen = Play((log, _) => log.Info("Name", ("name", "a\x1b[2Jb")));
        Film.Shows("09:00:00  info   Name  name=ab", screen);
        Assert.DoesNotContain("\x1b[2J", screen.Codes);
    }

    [Fact]
    public void Only_important_lines_when_you_say_so()
    {
        MemoryScreen screen = Play((log, _) =>
        {
            log.Level(LogKind.Warning);
            Assert.False(log.Shows(LogKind.Info));
            log.Info("no");
            log.From("X").Warn("yes");
        });
        Assert.DoesNotContain("no", screen.Text);
        Assert.Contains("yes", screen.Text);
        Assert.True(UI.Log.Shows(LogKind.Info)); // a copy has settings of its own
    }

    [Fact]
    public void An_error_stands_below_the_text()
    {
        var error = new InvalidOperationException("The order was not saved", new IOException("disk full"));
        MemoryScreen screen = Play((log, _) => log.Style(LogStyles.Short).Error("Saving failed", error, ("id", 1)));
        Film.Shows("""
            09:00  E Saving failed  id=1
                     InvalidOperationException: The order was not saved
                     caused by IOException: disk full
            """, screen);
    }

    private sealed class Traced(string message, string trace) : Exception(message)
    {
        public override string StackTrace => trace;
    }

    [Fact]
    public void An_error_shows_the_places_of_the_program()
    {
        var error = new Traced("no answer", "   at System.Net.Socket.Send()\n   at Program.<>c.<<Main>$>b__0_0(Int32 port) in /src/shop/Program.cs:line 8\n   at Program.<Main>$(String[] args) in /src/shop/Program.cs:line 3");
        Film.Shows("""
            i Started
            ✗ Not sent
              Traced: no answer
              at Program.Main lambda(int port) in Program.cs:8
              at Program.Main(string[] args) in Program.cs:3
              … 1 more
            """, Play((log, _) =>
        {
            log.Style(LogStyles.Signs).Info("Started");
            log.Error("Not sent", error);
        }));
    }

    [Fact]
    public void A_file_gets_one_row_for_a_line_however_long_it_is()
    {
        string text = string.Join(' ', Enumerable.Repeat("word", 60));
        MemoryScreen pipe = Play((log, _) =>
        {
            log.Info(text);
            log.Style(LogStyles.Side).Info(text);
            log.Style(LogStyles.Fields).Info("a \"b\"\nc", ("x", "1=2"));
        }, terminal: false);
        Film.Shows($"09:00:00  info   {text}\n▌ 09:00:00  {text}\ntime=2026-01-01T09:00:00 level=info text=\"a \\\"b\\\"\\nc\" x=\"1=2\"", pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(40)]
    [InlineData(24)]
    [InlineData(9)]
    [InlineData(2)]
    [InlineData(1)]
    public void Every_look_fits_every_width(int width)
    {
        foreach (LogStyle style in LogStyles.All)
        {
            var view = new LogView(100, new MemoryScreen().Clock).Style(style);
            view.Log.From("A part with a long name").Error("Saving 語 failed for a reason that is long", new IOException("disk full"), ("id", 4711));
            view.Log.Info("ok");
            Assert.All(Shown.Text(view, width).Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width));
            Assert.True(view.Measure(width).Width <= width);
        }
    }

    [Fact]
    public void A_view_shows_the_last_lines()
    {
        var view = new LogView(3).Style(LogStyles.Signs);
        Shown.Is("no lines yet", view);
        for (int i = 1; i <= 5; i++) view.Add(LogKind.Info, $"line {i}");
        Shown.Is("i line 3\ni line 4\ni line 5", view);
        view.Add(LogKind.Warning, "a line that needs two rows");
        Shown.Is("i line 5\n! a line that needs\n  two rows", view, 22);
        Assert.Equal((20, 3), view.Clear().Fill().Measure(20)); // the room is there before the first line comes
    }

    [Fact]
    public void The_log_of_the_program_can_go_into_a_view()
    {
        var view = new LogView(3).Style(LogStyles.Signs);
        MemoryScreen screen = Play((log, _) =>
        {
            using (log.Into(view)) log.From("X").Info("inside");
            log.Style(LogStyles.Signs).Info("outside");
        });
        Shown.Is("i X: inside", view);
        Film.Shows("i outside", screen);
    }

    [Fact]
    public void Lines_go_above_a_moving_picture()
    {
        var screen = new MemoryScreen(50, 8);
        screen.Run(() => UI.Progress("Copy", 10, task =>
        {
            screen.Wait(0.1);
            UI.Log.Copy().Warn("Slow");
            screen.Wait(0.1);
            Assert.StartsWith("09:00:00  warn   Slow\n", screen.Text);
            task.Done();
        }));
        Assert.Equal(2, screen.Text.Split('\n').Length);
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<LogStyle>(typeof(LogStyles), style => new LogView()
        .Style(style)
        .Add(LogKind.Info, "Started", new DateTime(2026, 5, 4, 9, 12, 7), "Web", ("port", 5000))
        .Add(LogKind.Error, "Not saved", new DateTime(2026, 5, 4, 9, 12, 21), "Orders", ("id", 4712)));
}
