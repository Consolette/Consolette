using System.Text;
using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Lines, pairs and words, as other programs and people write them.</summary>
public class LineTests
{
    /// <summary>The names and numbers of a chart, without its bars.</summary>
    private static string Bars(string text, params string[] words) => Cui.File(text, file =>
        string.Join(" ", Cui.Run(["chart", .. words, "--file", file]).Split('\n').Select(row => string.Join("=", row.Split((char[])[' ', .. "▏▎▍▌▋▊▉█"], StringSplitOptions.RemoveEmptyEntries)))));

    private const string Du = "40\td40\n8\td8\n880\td900\n";

    [Theory]
    [InlineData(Du, "d900=880", "--sort", "-1", "--limit", "1")]
    [InlineData(Du, "d8=8 d40=40 d900=880", "--sort", "1")]
    [InlineData(Du, "d40=40 d8=8", "--limit", "2")]
    [InlineData(Du, "d900=880", "--columns", "2,1", "--sort", "-1", "--limit", "1")]
    [InlineData("   9 y\n  10 x\n  30 z\n", "z=30 x=10", "--sort", "-1", "--limit", "2")] // uniq -c
    [InlineData("  30 2024\n   9 2025\n", "2025=9 2024=30", "--sort", "1")]
    [InlineData("api 9\ndb 41\nweb 100\n", "web=100 db=41 api=9", "--sort", "-value")]
    [InlineData("name,load\napi,9\ndb,41\n", "db=41", "--sort", "-load", "--limit", "1")]
    [InlineData("5\n7\n", "1=5 2=7")]
    public void The_first_line_is_sorted_and_counted_when_it_is_data(string text, string expected, params string[] words) => Assert.Equal(expected, Bars(text, words));

    [Fact]
    public void A_table_without_a_header_sorts_all_its_rows() =>
        Assert.Equal("b  5\nc  3", Cui.File("a,1\nb,5\nc,3\n", file => Cui.Run("table", "--no-header", "--sort", "-2", "--limit", "2", "--file", file)));

    [Fact]
    public void Other_charts_sort_the_first_line_too()
    {
        Assert.Contains("1 ┤", Cui.File("3,1\n1,2\n2,3\n", file => Cui.Run("histogram", "--sort", "1", "--limit", "2", "--columns", "1", "--file", file)));
        string days = Cui.File("2026-03-03,4\n2026-01-01,3\n", file => Cui.Run("heatmap", "--sort", "1", "--limit", "1", "--file", file));
        Assert.DoesNotContain("Mar", days);
        string line = Cui.File("3,1\n1,2\n2,3\n", file => Cui.Run("line", "--sort", "1", "--limit", "2", "--file", file));
        Assert.DoesNotContain("3 ┤", line);
    }

    [Theory]
    [InlineData("note")]
    [InlineData("pane")]
    [InlineData("quote")]
    [InlineData("ok")]
    [InlineData("rule")]
    public void Signs_like_a_tag_are_shown_too(string command) => Assert.Contains("Vec<b> 1", Cui.Run(command, "Vec<b> 1"));

    [Theory]
    [InlineData("note", "x")]
    [InlineData("pane", "x")]
    [InlineData("table", "a,b", "1,2")]
    [InlineData("list", "a=1")]
    [InlineData("chart", "a=1")]
    [InlineData("tree", "a/b")]
    [InlineData("timeline", "a")]
    [InlineData("line", "1", "2")]
    [InlineData("histogram", "1", "2")]
    public void Titles_are_shown_as_they_are(params string[] words) => Assert.Contains("List<b> 1", Cui.Run([.. words, "--title", "List<b> 1"]));

    [Fact]
    public void Say_reads_tags_and_can_show_a_real_sign()
    {
        Assert.Equal("Vec 1", Cui.Run("say", "Vec<b> 1</>"));
        Assert.Equal("Vec<b> 1", Cui.Run("say", "Vec\\<b> 1"));
    }

    [Fact]
    public void The_value_of_a_fact_can_have_more_signs() => Assert.Equal("""
        URL ···· https://example.com/?q=1
        KEY ···· c2VjcmV0==
        Time ··· 08:30
        port ··· 80
        """.ReplaceLineEndings("\n"), Cui.Run("list", "URL=https://example.com/?q=1", "KEY=c2VjcmV0==", "Time: 08:30", "port:80"));

    [Fact]
    public void Lines_of_a_pipe_are_facts_too() => Assert.Equal("""
        HOME ···· /x
        A ······· b=c
        Date ···· Mon, 08:30
        plain ···
        """.ReplaceLineEndings("\n"), Cui.File("HOME=/x\nA=b=c\nDate: Mon, 08:30\nplain\n", file => Cui.Run("list", "--file", file)));

    [Theory]
    [InlineData("say")]
    [InlineData("ok")]
    [InlineData("warn")]
    [InlineData("note")]
    [InlineData("pane")]
    [InlineData("quote")]
    [InlineData("columns")]
    [InlineData("guide", "say")]
    public void Words_are_shown_as_they_are(params string[] command) => Assert.Contains(@"C:\new\names.txt", Cui.Run([.. command, @"C:\new\names.txt"]));

    [Fact]
    public void A_code_for_a_phone_has_the_path_as_it_is() => Assert.Equal(UI.Capture(() => UI.Print(new QrCode(@"C:\new"))).ReplaceLineEndings("\n").TrimEnd(), Cui.Run("qr", @"C:\new"));

    [Fact]
    public void Messages_keep_to_the_width()
    {
        const string Text = "a rather long text that needs to break somewhere";
        Assert.Equal("✓ a rather long text\n  that needs to\n  break somewhere", Cui.Run("ok", Text, "--width", "20"));
        Assert.Equal("! a rather long text\n  that needs to\n  break somewhere", Cui.Run("warn", Text, "--width", "20"));
    }

    [Fact]
    public void Text_of_a_file_has_no_tags()
    {
        string note = Cui.File("a <bold>b</> [c]", file => Cui.Run("note", "--file", file)), pane = Cui.File("a <bold>b</> [c]", file => Cui.Run("pane", "--file", file));
        Assert.Contains("a <bold>b</> [c]", note);
        Assert.Contains("a <bold>b</> [c]", pane);
    }

    [Fact]
    public void Items_with_several_lines_end_with_a_zero()
    {
        var (code, text) = Cui.File("for i in 1 2\ndo echo $i\ndone\0ls -la\0", file => Cui.Ask(keys => keys.See("for i in 1 2 ↵ do echo $i ↵ done").Enter(), "search", "--file", file));
        Assert.Equal(0, code);
        Assert.EndsWith("for i in 1 2\ndo echo $i\ndone", text);
    }

    // ------------------------------------------------------------------ files that cannot be read

    [Theory]
    [InlineData("code")]
    [InlineData("table", "--file")]
    [InlineData("chart", "--file")]
    [InlineData("hex")]
    [InlineData("picture")]
    [InlineData("highlight")]
    [InlineData("pager")]
    [InlineData("pager", "--follow")]
    [InlineData("banner", "Hi", "--font")]
    public void A_file_without_permission_is_explained(params string[] command)
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
        Cui.File("secret", file =>
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.None);
            UiAppResult result = Program.App(command).Test([.. command, file]);
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("cannot be read: you have no permission.", string.Join(' ', result.Errors.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
            Assert.DoesNotContain("Exception", result.Errors);
            return 0;
        });
    }

    [Fact]
    public void The_first_days_of_the_calendar_and_very_deep_paths_work()
    {
        Assert.Contains("■", Cui.Run("heatmap", "0001-01-01,4", "0001-01-02,3"));
        string deep = Cui.File(string.Join('/', Enumerable.Range(0, 20_000)), file => Cui.Run("tree", "--file", file));
        Assert.EndsWith("…", deep.TrimEnd());
    }

    // ------------------------------------------------------------------ the parts of a pipe

    /// <summary>A pipe that gives one part after the other.</summary>
    private sealed class Slow(params byte[][] parts) : MemoryStream
    {
        private int _next;

        public override int Read(Span<byte> buffer)
        {
            if (_next == parts.Length) return 0;
            parts[_next].CopyTo(buffer);
            return parts[_next++].Length;
        }
    }

    private static string Parts(params string[] parts) => Parts(parts.Select(Encoding.UTF8.GetBytes).ToArray());

    private static string Parts(byte[][] parts)
    {
        using var pipe = new Slow(parts);
        return string.Join(" | ", Pipe.Parts(pipe).Select(part => $"{part.Bytes.Length}:{string.Join(',', part.Lines)}"));
    }

    [Fact]
    public void A_pipe_gives_whole_lines_and_all_bytes()
    {
        Assert.Equal("4:a,b", Parts("a\nb\n"));
        Assert.Equal("1: | 3:abc | 1: | 0:d", Parts("a", "bc\n", "d"));
        Assert.Equal("2:a | 3:b | 1:", Parts("a\r", "\nb\r", "\n")); // "\r\n" is one end, also in two parts
        Assert.Equal("7:5%,10% | 1: | 0:x", Parts("5%\r10%\r", "x"));
    }

    [Fact]
    public void A_letter_can_come_in_two_parts()
    {
        byte[] letter = Encoding.UTF8.GetBytes("š\n");
        Assert.Equal("1: | 2:š", Parts([letter[..1], letter[1..]]));
    }
}
