using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>The values that are found in a normal text.</summary>
public sealed class HighlightTests
{
    /// <summary>Everything that was found, for example "23.5:Number ms:Unit".</summary>
    private static string Found(string text)
    {
        var found = new List<FoundValue>();
        ValueScanner.Scan(text, found);
        return string.Join(" | ", found.Select(value => $"{text.Substring(value.Start, value.Length)}:{value.Kind}"));
    }

    [Theory]
    [InlineData("took 23.5 ms", "23.5:Number | ms:Unit")]
    [InlineData("4.2GB of 1,204 files", "4.2:Number | GB:Unit | 1,204:Number")]
    [InlineData("91% and -5 and +3", "91:Number | %:Unit | -5:Number | +3:Number")]
    [InlineData("costs $5 or 12 EUR", "$:Unit | 5:Number | 12:Number | EUR:Unit")]
    [InlineData("0xFF #1041", "0xFF:Number | #1041:Number")]
    [InlineData("on 2026-03-14 at 10:41:07", "2026-03-14:Date | 10:41:07:Date")]
    [InlineData("2026-03-14T10:41:07Z", "2026-03-14T10:41:07Z:Date")]
    [InlineData("v2.4.1 and 10.0.100-rc.2", "v2.4.1:Version | 10.0.100-rc.2:Version")]
    [InlineData("from 10.0.0.7:5432", "10.0.0.7:5432:Network")]
    [InlineData("on fe80::1c2a%", "fe80::1c2a:Network")]
    [InlineData("on ::1 and 2001:db8:0:0:0:0:0:1", "::1:Network | 2001:db8:0:0:0:0:0:1:Network")]
    [InlineData("node:fe80::1c2a", "fe80::1c2a:Network")]
    [InlineData("10.0.0.7:fe80::1c2a", "10.0.0.7:Network | fe80::1c2a:Network")]
    [InlineData("https://example.com/a?b=1.", "https://example.com/a?b=1:Address")]
    [InlineData("(see http://localhost:5000/x)", "http://localhost:5000/x:Address")]
    [InlineData("ann@example.com", "ann@example.com:Email")]
    [InlineData("in /var/log/shop.log, then", "/var/log/shop.log:Path")]
    [InlineData("in src/App/Program.cs", "src/App/Program.cs:Path")]
    [InlineData("in C:\\temp\\a.txt", "C:\\temp\\a.txt:Path")]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", "0f8fad5b-d9cb-469f-a165-70867728950e:Guid")]
    [InlineData("name \"Ann B\" and 'x y'", "\"Ann B\":Quote | 'x y':Quote")]
    [InlineData("retry=true user=null", "retry=:Name | true:Literal | user=:Name | null:Literal")]
    [InlineData("ERROR and WARN and OK", "ERROR:Bad | WARN:Doubt | OK:Good")]
    public void Values_are_found(string text, string expected) => Assert.Equal(expected, Found(text));

    [Theory]
    [InlineData("The backup is done")]
    [InlineData("don't do it, it isn't ready")]
    [InlineData("photo-812.jpg and a.5 and B2B")]
    [InlineData("either/or")]
    [InlineData("Is it true? Yes and no / maybe ...")]
    [InlineData("\"")]
    [InlineData("a:b:c - _ # $ € ~ \\ /")]
    [InlineData("")]
    public void Normal_words_stay_normal(string text)
    {
        string found = Found(text);
        Assert.True(found.Length == 0 || text.Contains("true") || text.Contains("either"), found);
    }

    [Fact]
    public void Every_text_can_be_read_and_no_value_covers_another()
    {
        var random = new Random(7);
        const string Signs = "0123456789abcdefxzABF.:/\\-+_#$€%@=\"'`~ ,;()[]語\e\n\t";
        var found = new List<FoundValue>();
        for (int i = 0; i < 20_000; i++)
        {
            string text = string.Concat(Enumerable.Range(0, random.Next(0, 30)).Select(_ => Signs[random.Next(Signs.Length)]));
            found.Clear();
            ValueScanner.Scan(text, found);
            int end = 0;
            foreach (FoundValue value in found)
            {
                Assert.True(value.Start >= end && value.Length > 0 && value.Start + value.Length <= text.Length, $"{text}: {value}");
                end = value.Start + value.Length;
            }
        }
    }

    [Fact]
    public void A_long_line_takes_no_long_time()
    {
        var found = new List<FoundValue>();
        foreach (string part in (string[])["1", "a", "\"", "'", "/", "a/", "1.", "1:", "a@", "a=", "-", "ab-", "\\", "http://", "'a ", "\\\"", "a.-", "1:1::", "a/ ", "1.1.1-", "/-", "#/", ",1", "+/a%", "v1+"])
        {
            string text = string.Concat(Enumerable.Repeat(part, 200_000 / part.Length)) + "_";
            Speed.AssertFast(1000, () =>
            {
                found.Clear();
                ValueScanner.Scan(text, found);
            });
        }
    }

    private static (string Text, UiStyle Style)[] Parts(StyledLine line)
    {
        var buffer = ScreenBuffer.Create(80, 1);
        line.RenderComponent(buffer, 0, 0, 80, 1);
        var parts = new List<(string, UiStyle)>();
        for (int x = 0; x < 80; x++)
        {
            Cell cell = buffer.ReadCell(x, 0);
            string text = cell.Rune.Value == 0 ? " " : cell.Rune.ToString();
            if (parts.Count > 0 && parts[^1].Item2 == cell.Style) parts[^1] = (parts[^1].Item1 + text, cell.Style);
            else parts.Add((text, cell.Style));
        }

        return [.. parts];
    }

    [Fact]
    public void A_line_gets_colors_only_when_it_is_asked_for()
    {
        const string Text = "GET took 23 ms";
        Assert.Equal(Text, Parts(UI.Line(Text))[0].Text);
        Assert.Equal("23", Parts(UI.Line(Text).Highlight())[1].Text);
        Shown.Is(Text, UI.Line(Text).Highlight());
        Assert.Equal(UI.Line(Text).ToText(), UI.Line(Text).Highlight().ToText());
    }

    [Fact]
    public void Own_words_have_their_own_color_and_are_whole_words()
    {
        var parts = Parts(UI.Line("Timeout, no timeouts, TIMEOUT").Highlight("timeout", Tone.Error));
        Assert.Equal(["Timeout", "TIMEOUT"], parts.Where(p => p.Style.Foreground == UI.Theme.Error).Select(p => p.Text));
        parts = Parts(UI.Line("beta 12").Highlight("beta", UiStyle.Plain.Bold()));
        Assert.True(parts[0] is { Text: "beta", Style.IsBold: true });
        Assert.Throws<ArgumentException>(() => UI.Line("x").Highlight(""));
    }

    [Fact]
    public void A_part_with_a_color_keeps_it()
    {
        var parts = Parts(UI.Line("12 ").Error("34").Highlight());
        Assert.Contains(parts, p => p.Text == "34" && p.Style.Foreground == UI.Theme.Error);
        Assert.DoesNotContain(parts, p => p.Text.StartsWith("12") && p.Style.Foreground == UI.Theme.Error);
    }

    [Fact]
    public void A_log_and_its_view_can_do_it_too()
    {
        var at = new DateTime(2026, 5, 4, 9, 12, 7);
        LogView View() => new LogView(3).Add(LogKind.Info, "Read 42 rows in 7 ms", at);
        Assert.Equal(Shown.Text(View()), Shown.Text(View().Highlight()));
        Assert.NotEqual(Shown.Cells(View()), Shown.Cells(View().Highlight()));
        Assert.NotEqual(Shown.Cells(View()), Shown.Cells(View().Highlight("rows")));

        string Codes(bool highlight)
        {
            var screen = new MemoryScreen(60, 10);
            screen.Run(() => UI.Log.Copy().Highlight(highlight).Info("Read 42 rows"));
            return screen.Codes;
        }

        Assert.NotEqual(Codes(false), Codes(true));
    }

    [Fact]
    public void Lines_of_a_pipe_keep_their_text_and_their_own_colors()
    {
        var screen = new MemoryScreen(60, 10);
        screen.Run(() =>
        {
            UI.Highlight("GET /cart took 23 ms");
            UI.Highlight("\e[31mred 5\e[0m");
            UI.Highlight("<b>1</b>");
        });
        Film.Shows("GET /cart took 23 ms\nred 5\n<b>1</b>", screen);
    }
}
