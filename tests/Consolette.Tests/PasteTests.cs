using System.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>What arrives at a question besides single keys: a pasted text, and keys that are typed too early.</summary>
public sealed class PasteTests
{
    /// <summary>A terminal that puts its marks around a pasted text.</summary>
    private static string Pasted(string text) => $"\x1b[200~{text}\x1b[201~";

    /// <summary>A connection that sends this and is closed some time later.</summary>
    private sealed class Line(string sent, int closesAfter) : MemoryStream(Encoding.UTF8.GetBytes(sent))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int count = await base.ReadAsync(buffer, cancellationToken);
            if (count == 0) await Task.Delay(closesAfter, cancellationToken);
            return count;
        }
    }

    /// <summary>Runs code with a terminal that sends this. Later it is closed.</summary>
    private static string With(string sent, Action<IInputReader> run, int closesAfter = 30_000)
    {
        UiRecorder log = UiOutput.Record();
        UI.With(log, () => run(new StreamKeys(new Line(sent, closesAfter))));
        return log.Text;
    }

    [Fact]
    public void A_paste_with_lines_answers_nothing()
    {
        With(Pasted("Ann\rLeeds\ry\r") + "\rLondon\rn", keys =>
        {
            Assert.Equal("Ann Leeds y", new TextBox("Name", keys).Ask());
            Assert.Equal("London", new TextBox("City", keys).Ask());
            Assert.False(new Confirm("Delete all files?", keys).Ask());
        });
    }

    [Fact]
    public void The_question_says_that_lines_were_joined()
    {
        var box = new TextBox("Name");
        Paste(box, "Ann\r\nLeeds\n\n");
        Shown.Is("""
            ? Name  Ann Leeds
              ! 2 lines became one
            """, box);
        Assert.DoesNotContain("became one", box.Type("x").ToText());
        Paste(box, "one line\n");
        Assert.DoesNotContain("became one", box.ToText());
        Assert.Equal("Ann Leedsxone line", box.Text);
    }

    [Fact]
    public void Two_pasted_numbers_do_not_become_one()
    {
        With(Pasted("12\n345\n") + "\r", keys => Assert.ThrowsAny<OperationCanceledException>(() => new NumberBox("Number", keys).Ask()), closesAfter: 300);
        var box = new NumberBox("Number");
        Paste(box, "12\n345\n");
        Assert.Contains("✗ Please type a whole number", box.Press(ConsoleKey.Enter).ToText());
        Paste(new NumberBox("Number"), "about 12", box => Assert.Contains("about 12", box.ToText()));
        Paste(new NumberBox<decimal>("Price"), " 1,234.50\n", price => Assert.Equal(1234.5m, price.Press(ConsoleKey.Enter).Answer));
    }

    [Fact]
    public void A_pasted_letter_is_no_key()
    {
        With(Pasted("yes") + "\r", keys => Assert.False(new Confirm("Delete?", keys).Ask()));
        With(Pasted("y\r") + "n", keys => Assert.False(new Confirm("Delete?", keys).Ask()));
        With(Pasted("on\r") + "\r", keys => Assert.True(new Toggle("Dark mode", keys).Ask()));
        With(Pasted("any text") + "3", keys => Assert.Equal("c", new Select<string>("X", keys).Items("a", "b", "c").Style(SelectStyles.Numbered).Ask()));
    }

    [Fact]
    public void Keys_go_back_with_their_marks()
    {
        var keys = new StreamKeys(new Line(Pasted("a\r\nb") + "c", 30_000));
        var first = new PasteReader(keys);
        var read = new List<(ConsoleKeyInfo Key, int Paste)>();
        SpinWait.SpinUntil(keys.PeekKey);
        while (first.PeekKey() && first.TryReadKey(out ConsoleKeyInfo key, default)) read.Add((key, first.Paste));
        first.Return(read);
        var second = new PasteReader(keys);
        string again = string.Empty;
        while (second.PeekKey() && second.TryReadKey(out ConsoleKeyInfo key, default)) again += key == default ? string.Empty : $"{key.KeyChar}{(second.Paste > 0 ? 1 : 0)}";
        Assert.Equal("a1\n1b1c0", again);
    }

    [Fact]
    public void A_pasted_date_is_a_date_or_a_mistake()
    {
        DatePicker Day() => new DatePicker("Day").Today(new DateOnly(2027, 1, 11));
        Paste(Day(), "28. 12. 2026", box => Assert.Equal(new DateOnly(2026, 12, 28), box.Press(ConsoleKey.Enter).Answer));
        Paste(Day(), "March 5", box => Assert.Contains("✗ \"March 5\": Please type a date", box.Press(ConsoleKey.Enter).ToText()));
        Paste(Day(), "3/4", box => Assert.Contains("✗ \"3/4\" can be two days", box.Press(ConsoleKey.Enter).ToText()));
        Paste(new TimePicker("Time"), "2:30 pm", box => Assert.Equal(new TimeOnly(14, 30), box.Press(ConsoleKey.Enter).Answer));
        Paste(new Slider("Volume"), "2.5", box => Assert.Contains("✗", box.Press(ConsoleKey.Enter).ToText()));
        With(Pasted("2027-01-11 2027-01-15") + "\r", keys => Assert.Equal(5, new DateSpanPicker("Trip", keys).Ask().Days));
        With(Pasted("2027-01-11 14:30") + "\r", keys => Assert.Equal(new DateTime(2027, 1, 11, 14, 30, 0), new DateTimePicker("Start", keys).Ask()));
    }

    [Fact]
    public void A_paste_stays_in_its_field_and_in_a_long_text()
    {
        With(Pasted("one\ntwo\n") + "\t" + Pasted("three\nfour") + "\t\r", keys =>
        {
            FormAnswers answers = new Form("Note", keys).Text("title", "Title").Question("text", new TextArea("Text")).Ask();
            Assert.Equal("one two", answers.Text("title"));
            Assert.Equal("three\nfour", answers.Text("text"));
        });
    }

    [Fact]
    public void Keys_that_are_typed_while_an_answer_is_checked_wait()
    {
        With("Ann\rLeeds\r", keys =>
        {
            Assert.Equal("Ann", new TextBox("Name", keys).ValidateAsync(Slow(null)).Ask());
            Assert.Equal("Leeds", new TextBox("City", keys).Ask());
        });
    }

    [Fact]
    public void After_a_problem_they_do_not_get_into_the_wrong_field()
    {
        int times = 0;
        With("Ann\rLeeds\r", keys => Assert.ThrowsAny<OperationCanceledException>(() => new TextBox("Name", keys).ValidateAsync(async _ =>
        {
            times++;
            await Task.Delay(200);
            return "This name is taken";
        }).Ask()), closesAfter: 1500);
        Assert.Equal(1, times);
    }

    [Fact]
    public void A_dangerous_question_does_not_take_them()
    {
        With("Ann\ry", keys =>
        {
            Assert.Equal("Ann", new TextBox("Name", keys).ValidateAsync(Slow(null)).Ask());
            Assert.ThrowsAny<OperationCanceledException>(() => new Confirm("Delete?", keys).Style(ConfirmStyles.Danger).Ask());
        }, closesAfter: 1500);
    }

    private static Func<string, Task<string?>> Slow(string? problem) => async _ =>
    {
        await Task.Delay(200);
        return problem;
    };

    private static void Paste<TBox>(TBox box, string text, Action<TBox>? then = null) where TBox : IFormInput
    {
        KeyBurst.Paste = KeyBurst.NewPaste();
        foreach (char c in text) box.HandleKey(new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false));
        KeyBurst.End();
        box.HandleKey(default); // the mark behind the text
        then?.Invoke(box);
    }
}
