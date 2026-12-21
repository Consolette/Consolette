using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>UiOutput.To: the output of the library in a writer or a stream of the program.</summary>
public sealed class WriterOutputTests
{
    [Fact]
    public void A_writer_gets_plain_text_of_its_width()
    {
        var writer = new StringWriter();
        UI.WriteTo(UiOutput.To(writer, width: 30), () =>
        {
            UI.Ok("Saved 語");
            new Pane("a").Expand().Print();
            UI.Progress("Copying", 3, task => task.Advance(3));
        });
        string[] lines = writer.ToString().ReplaceLineEndings("\n").Split('\n');
        Assert.Equal("✓ Saved 語", lines[0]);
        Assert.Equal(30, CharacterWidth.Width(lines[1]));
        Assert.Contains("Copying", writer.ToString());
        Assert.DoesNotContain('\x1b', writer.ToString());
    }

    [Fact]
    public void Colors_come_when_you_ask_for_them()
    {
        var writer = new StringWriter();
        UI.WriteTo(UiOutput.To(writer, colors: ColorMode.TrueColor), () => UI.Ok("Saved"));
        Assert.Contains("38;2;", writer.ToString());
        Assert.DoesNotContain("\x1b[?", writer.ToString()); // no codes for a cursor
    }

    [Fact]
    public void A_stream_gets_utf8_at_once_and_stays_open()
    {
        using var stream = new MemoryStream();
        UiOutput output = UiOutput.To(stream);
        UI.WriteTo(output, () => UI.Ok("Zoë"));
        Assert.Equal("✓ Zoë" + Environment.NewLine, Encoding.UTF8.GetString(stream.ToArray()));
        UI.WriteTo(output, () => UI.Log.Copy().Style(LogStyles.Signs).Info(new string('x', 300))); // a line of a log has no width
        Assert.True(stream.CanWrite);
        Assert.Equal(2, Encoding.UTF8.GetString(stream.ToArray()).TrimEnd().Split('\n').Length);
    }

    [Fact]
    public async Task Two_answers_at_the_same_time_do_not_mix()
    {
        async Task<string> Answer(int number)
        {
            using var stream = new MemoryStream();
            await UI.WriteTo(UiOutput.To(stream, 20 + number), async () =>
            {
                for (int i = 0; i < 20; i++)
                {
                    new Pane($"{number}").Expand().Print();
                    await Task.Yield();
                }
            });
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        string[] answers = await Task.WhenAll(Enumerable.Range(1, 8).Select(n => Task.Run(() => Answer(n))));
        for (int n = 1; n <= 8; n++)
        {
            string[] rows = answers[n - 1].TrimEnd().ReplaceLineEndings("\n").Split('\n');
            Assert.Equal(60, rows.Length);
            Assert.All(rows, row => Assert.Equal(20 + n, row.Length));
            Assert.Equal(20, rows.Count(row => row.Contains($" {n} ")));
        }
    }

    [Fact]
    public void Several_threads_never_mix_their_rows()
    {
        var writer = new StringWriter();
        UiOutput output = UiOutput.To(writer, 20);
        Parallel.For(0, 200, i => UI.WriteTo(output, () => new Pane($"{i}").Print()));
        string[] rows = writer.ToString().TrimEnd().ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < rows.Length; i++) Assert.StartsWith(i % 3 == 0 ? "╭" : i % 3 == 1 ? "│" : "╰", rows[i]);
    }

    [Fact]
    public void Nothing_is_no_place()
    {
        Assert.Throws<ArgumentNullException>(() => UiOutput.To((TextWriter)null!));
        Assert.Throws<ArgumentNullException>(() => UiOutput.To((Stream)null!));
    }
}
