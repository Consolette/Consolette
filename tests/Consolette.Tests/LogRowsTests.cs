using Xunit;

namespace Consolette.Tests;

/// <summary>What a log writes into a file or a pipe: nothing is lost, and the rows of an entry stay together.</summary>
public sealed class LogRowsTests
{
    private static string InFile(Action<UiLog> work, LogStyle? style = null)
    {
        UiRecorder file = UiOutput.Record();
        UI.WriteTo(file, () => work(UI.Log.Copy().Style((style ?? LogStyles.Signs) with { Time = string.Empty })));
        return file.Text;
    }

    [Fact]
    public void A_line_break_begins_a_new_row_below_the_text()
    {
        Assert.Equal("i first\n  second\n", InFile(log => log.Info("first\nsecond")));
        Assert.Equal("i first\n  second\n", InFile(log => log.Info("first\r\nsecond")));
        Assert.Equal("▌ first\n▌ second\n", InFile(log => log.Info("first\nsecond"), LogStyles.Side));
        Assert.Equal("""
            ✗ failed
              InvalidOperationException: Cannot open the file.
              Check the path.

            """.ReplaceLineEndings("\n"), InFile(log => log.Error("failed", new InvalidOperationException("Cannot open the file.\nCheck the path."))));
    }

    [Fact]
    public void A_line_break_at_the_end_of_a_text_is_no_row()
    {
        Assert.Equal("i done\ni next\n", InFile(log =>
        {
            log.Info("done\n");
            log.Info("next\r\n");
        }));
        Assert.Equal("i done  ms=12\n", InFile(log => log.Info("done\n", ("ms", 12))));
    }

    [Fact]
    public void A_tab_keeps_the_text_behind_it()
    {
        Assert.Equal("i a   b   c\n", InFile(log => log.Info("a\tb\tc")));
        Assert.Equal("i     a\n", InFile(log => log.Info("\ta")));
        var screen = new MemoryScreen(60, 6);
        screen.Run(() => UI.Log.Copy().Style(LogStyles.Signs).Info("GET\t/api/orders\t200", ("ms", 12)));
        Assert.Equal("i GET /api/orders 200  ms=12", screen.Text);
    }

    [Fact]
    public void Tabs_and_line_breaks_in_a_value_can_be_read_again()
    {
        Assert.Equal("level=info text=\"a\\tb\" user=ann ms=12\n", InFile(log => log.Info("a\tb", ("user", "ann"), ("ms", 12)), LogStyles.Fields));
        Assert.Equal("i x  a=\"1\\t2\"  b=\"1\\n2\"  c=\"1\\r2\"\n", InFile(log => log.Info("x", ("a", "1\t2"), ("b", "1\r\n2"), ("c", "1\r2"))));
    }

    [Fact]
    public void Every_value_below_the_text_has_one_row()
    {
        Assert.Equal("i x\n  ├ sql   select 1 from orders\n  └ path  a   b\n", InFile(log => log.Info("x", ("sql", "select 1\nfrom orders"), ("path", "a\tb")), LogStyles.Details));
    }

    [Fact]
    public void A_name_is_one_row_and_one_word()
    {
        Assert.Equal("i A B: x  the name=1\n", InFile(log => log.From("A\nB").Info("x", ("the\nname", 1))));
    }

    [Fact]
    public void A_long_text_is_complete()
    {
        string text = new string('x', 40_000) + "END";
        Assert.Equal($"i {text}\n", InFile(log => log.Info(text)));
        Assert.Equal($"i {text}  id=1\n", InFile(log => log.Info(text, ("id", 1))));
        Assert.Equal($"level=info text={text}\n", InFile(log => log.Info(text), LogStyles.Fields));
    }

    [Fact]
    public void Plain_mode_keeps_the_rows_too()
    {
        UI.Plain = true;
        try
        {
            Assert.EndsWith("  info   first\n                 second  x\n", InFile(log => log.Info("first\nsecond\tx")));
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Theory]
    [InlineData(ColorMode.None)]
    [InlineData(ColorMode.TrueColor)]
    public void The_rows_of_an_entry_stay_together_when_many_threads_write(ColorMode colors)
    {
        UiRecorder file = UiOutput.Record(colors: colors);
        UI.WriteTo(file, () =>
        {
            UiLog log = UI.Log.Copy().Style(LogStyles.Signs);
            Parallel.For(0, 1000, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => log.Error($"job {i}", new InvalidOperationException($"reason {i}")));
        });
        string[] rows = UI.Ansi(file.Text).ToText(200).Split('\n');
        Assert.Equal(2000, rows.Length);
        for (int i = 0; i < rows.Length; i += 2) Assert.EndsWith($": reason {rows[i][(rows[i].LastIndexOf(' ') + 1)..]}", rows[i + 1]);
    }

    [Fact]
    public void A_recorder_can_be_read_while_others_write()
    {
        UiRecorder file = UiOutput.Record();
        var writers = Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => UI.WriteTo(file, () =>
        {
            for (int i = 0; i < 3000; i++) UI.Write("a line that is written");
        }))));
        while (!writers.IsCompleted) Assert.All(file.Text.Split('\n')[..^1], row => Assert.Equal("a line that is written", row));
        Assert.Equal(9000, file.Text.Count(c => c == '\n'));
    }
}
