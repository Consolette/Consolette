using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A pager whose text gets longer.</summary>
public sealed class PagerFollowTests
{
    private static Pager Log(int lines)
    {
        Pager pager = new Pager().Follow();
        for (int i = 1; i <= lines; i++) pager.Add($"line {i}");
        return pager;
    }

    private static string Last(Recording window) => window.Text.Split('\n')[^1];

    [Fact]
    public void It_stays_at_the_end_until_the_user_goes_up()
    {
        Pager pager = Log(30);
        UI.Test(() => pager.Show(), keys => keys
            .See("line 30").Look(w => Assert.Contains("following", Last(w)))
            .Look(_ => pager.Add("line 31")).Type("x").See("line 31").Look(w => Assert.DoesNotContain("line 22 ", w.Text))
            .Up(2).See("line 29").Look(w => Assert.DoesNotContain("line 30", w.Text)).Look(w => Assert.DoesNotContain("new", Last(w)))
            .Look(_ => pager.Add("line 32")).Type("x").Look(w => Assert.Contains("1 new line", Last(w)))
            .Look(_ => Enumerable.Range(33, 1199).ToList().ForEach(i => pager.Add($"line {i}"))).Type("x")
            .Look(w => Assert.Contains("1,200 new lines", Last(w))).See("line 29").Look(w => Assert.DoesNotContain("line 30", w.Text))
            .Press(ConsoleKey.End).See("line 1231").Look(w => Assert.Contains("following", Last(w)))
            .Look(_ => pager.Add("line 1232")).Type("x").See("line 1232").Type("q"), 60, 10);
    }

    [Fact]
    public void The_search_finds_new_lines_too()
    {
        Pager pager = Log(30);
        UI.Test(() => pager.Show(), keys => keys.Type("/line 3").See("2 of").Look(_ => pager.Add("and line 3 again")).Escape().Type("/line 3").Look(w => Assert.Contains("of 3", Last(w)))
            .Look(_ => pager.Add("line 3!")).Enter().Look(w => Assert.Contains("of 4", Last(w))).Type("q"), 60, 10);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void Long_lines_wrap_and_another_width_keeps_the_text(int height)
    {
        Pager pager = new Pager().Follow().Add("one two three four five six seven eight nine ten").Add("\x1b[31mred\x1b[0m").Add(string.Empty).Add("last");
        Assert.Contains("last", UI.Test(() => pager.Show(), keys => keys.See("last").Type("q"), 20, height).FullScreen!.Text);
        string all = pager.ToText(20);
        Assert.StartsWith("one two three four\nfive six seven", all);
        Assert.Contains("\nred\n\nlast", all);
        Assert.Contains("one two three four five six seven eight nine ten", pager.ToText(80));
    }

    [Fact]
    public void Many_threads_can_add_lines()
    {
        Pager pager = new Pager().Follow();
        Parallel.For(0, 5000, i => pager.Add($"line {i}"));
        Assert.Contains("of 5,000", pager.ToText(60));
        Assert.Throws<InvalidOperationException>(() => new Pager("text").Add("more"));
    }

    [Fact]
    public void A_pipe_gets_the_lines()
    {
        Assert.Equal("line 1\nline 2\nline 3\n", UI.Capture(() => Log(3).Show()));
    }

    // ------------------------------------------------------------------ lines that come later

    private static async IAsyncEnumerable<string> Lines(int count, [EnumeratorCancellation] CancellationToken stop = default)
    {
        for (int i = 1; i <= count; i++)
        {
            stop.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return $"line {i}";
        }
    }

    [Fact]
    public async Task Lines_of_a_source_are_printed_in_a_pipe()
    {
        var pipe = MemoryScreen.Pipe();
        await pipe.Run(() => UI.Pager("Log", Lines(3)));
        Assert.Equal("Log\nline 1\nline 2\nline 3", pipe.Text);
    }

    [Fact]
    public async Task Closing_stops_the_source()
    {
        var channel = Channel.CreateUnbounded<string>();
        channel.Writer.TryWrite("first");
        bool stopped = false;
        await UI.Test(() => UI.Pager("Log", Read()), keys => keys.Look(_ => { }).Type("q"), 60, 10);
        Assert.True(stopped);

        async IAsyncEnumerable<string> Read([EnumeratorCancellation] CancellationToken stop = default)
        {
            try
            {
                await foreach (string line in channel.Reader.ReadAllAsync(stop)) yield return line;
            }
            finally
            {
                stopped = true;
            }
        }
    }

    [Fact]
    public async Task An_error_of_the_source_comes_out()
    {
        var failed = new TaskCompletionSource();
        await Assert.ThrowsAsync<FormatException>(() => UI.Test(() => UI.Pager(Read()), keys => keys.Look(_ => failed.Task.Wait(5000)).Type("xxxxq"), 60, 10));

        async IAsyncEnumerable<string> Read()
        {
            yield return "first";
            await Task.Yield();
            failed.SetResult();
            throw new FormatException();
        }
    }
}

/// <summary>The headings of a Markdown text in a pager.</summary>
public sealed class PagerHeadingTests
{
    private static string Text => string.Join("\n\n", Enumerable.Range(1, 5).Select(i => $"# Part {i}\n\n" + string.Join("\n\n", Enumerable.Range(1, 6).Select(k => $"Words {i}.{k}")) + $"\n\n## Detail {i}\n\nMore about {i}"));

    private static string First(Recording window) => window.Text.Split('\n')[0];

    [Fact]
    public void Brackets_go_from_heading_to_heading()
    {
        foreach (MarkdownStyle style in MarkdownStyles.All)
        {
            UI.Test(() => new Pager(new Markdown(Text).Style(style)).Show(), keys => keys.Type("]").Type("]").Look(w => Assert.Contains("Part 2", string.Concat(w.Text.Split('\n').Take(2))))
                .Type("]").Look(w => Assert.Contains("Detail 2", string.Concat(w.Text.Split('\n').Take(2)))).Type("[").Look(w => Assert.Contains("Part 2", string.Concat(w.Text.Split('\n').Take(2)))).Type("q"), 60, 12);
        }
    }

    [Fact]
    public void A_list_shows_all_headings_and_filters()
    {
        UI.Test(() => new Pager(new Markdown(Text)).Show(), keys => keys.See("o headings").Type("o").See("❯ Part 1").See("    Detail 1").See("go there")
            .Down(2).Enter().Look(w => Assert.Contains("Part 2", First(w)))
            .Type("o").See("❯ Part 2").Type("detail 4").Enter().Look(w => Assert.Contains("Detail 4", First(w)))
            .Type("o").Escape().See("Detail 4").Type("?").See("next, previous heading").Type("xq"), 100, 14);
    }

    [Fact]
    public void The_list_of_headings_belongs_to_its_text()
    {
        var name = new TextBox("Name");
        Pager text = new Markdown(Text).Scroll();
        IKeyTaker keysOfText = text;
        UI.Test(() => UI.FullScreen(() => new Stack(text, name), own => own.Mouse()), keys => keys
            .Look(_ => Assert.True(keysOfText.HasFocus)).Type("o").See("❯ Part 1").Look(_ => Assert.True(keysOfText.HasFocus))
            .Click("Detail 2", 2).Look(w => Assert.Contains("Detail 2", First(w))).Look(w => Assert.DoesNotContain("❯", w.Text))
            .Type("o").See("❯   Detail 2").Tab().Look(_ => Assert.False(keysOfText.HasFocus)).Look(w => Assert.Contains("Detail 2", First(w)))
            .Type("Ann").Look(_ => Assert.Equal("Ann", name.Text)).Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift)
            .Type("o").Down().Enter().Look(w => Assert.Contains("Part 3", First(w))).Type("q"), 100, 16);
    }

    [Fact]
    public void Other_texts_have_no_headings()
    {
        UI.Test(() => new Pager(string.Join('\n', Enumerable.Range(1, 60))).Show(), keys => keys.Type("o]").Look(w => Assert.DoesNotContain("headings", w.Text)).Type("q"), 100, 14);
    }
}
