using System.Text.RegularExpressions;
using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Data as it really is: with gaps, short rows, years as names and breaks inside of cells.</summary>
public class GapTests
{
    private static UiAppResult Try(string text, params string[] words)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, text);
            words = [.. words, "--file", path];
            return words[0] is "select" or "search" && Asks(words) is { } screen ? new UiAppResult(0, screen, "") : Program.App().Test(words);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>What a command shows that asks, when somebody presses Enter. Null when it ends without a question.</summary>
    private static string? Asks(string[] words)
    {
        int code = -1;
        try
        {
            string screen = UI.Test(() => code = Program.App().Run(words), keys => keys.Enter()).Text;
            Assert.Equal(0, code);
            return screen;
        }
        catch (InvalidOperationException e) when (e.Message.StartsWith("The program ended", StringComparison.Ordinal))
        {
            return null;
        }
    }

    private static string Run(string text, params string[] words)
    {
        UiAppResult result = Try(text, words);
        Assert.Equal("", result.Errors);
        return result.Output;
    }

    /// <summary>The names and numbers of a chart, without its bars.</summary>
    private static string Bars(string chart) => string.Join(" ", chart.Split('\n').Select(row => Regex.Replace(row, "[ ▏▎▍▌▋▊▉█]+", " ").Trim().Replace(' ', '=')));

    [Fact]
    public void A_name_can_be_a_number()
    {
        UiAppResult words = Program.App().Test(["chart", "2023=5", "2024=7", "2025=9"]);
        Assert.Equal("2023=5 2024=7 2025=9", Bars(words.Output));
        Assert.Equal("2023=5 2024=7", Bars(Run("2023=5\n2024=7\n", "chart")));
        Assert.Equal("2023=5 2024=7", Bars(Run("2023 = 5\n2024 = 7\n", "chart")));
        Assert.Equal("2023=5 2024=7", Bars(Run("year,visitors\n2023,5\n2024,7\n", "chart")));
        Assert.Equal("2023=5 2024=7", Bars(Run("2023,5\n2024,7\n", "chart")));
        Assert.Equal("2023=5 2024=7", Bars(Run("""[{"year":2023,"visitors":5},{"year":2024,"visitors":7}]""", "chart")));
    }

    [Fact]
    public void The_value_of_a_pair_must_be_a_number()
    {
        UiAppResult wrong = Program.App().Test(["chart", "2023=many", "2024=7"]);
        Assert.Equal(2, wrong.ExitCode);
        Assert.Contains("\"many\" is not a number.", wrong.Errors);
        Assert.Equal("0=5 1=7", Bars(Run("""[{"0":0,"1":5},{"0":1,"1":7}]""", "chart"))); // JSON has names, whatever they look like
    }

    [Fact]
    public void Commands_that_count_write_the_number_first()
    {
        Assert.Equal("2023=812 2024=40", Bars(Run("812\t2023\n40\t2024\n", "chart"))); // du -sk *
        Assert.Equal("2023=3 2024=7", Bars(Run("   3 2023\n   7 2024\n", "chart"))); // uniq -c
        Assert.Equal("a=b=3 c=7", Bars(Run("   3 a=b\n   7 c\n", "chart")));
        Assert.Equal("src=812 docs=40", Bars(Run("812\tsrc\n40\tdocs\n", "chart")));
        Assert.Equal("40=812 9=40", Bars(Run("812\t40\n40\t9\n", "chart", "--columns", "2,1"))); // the user says which one is the name
    }

    [Fact]
    public void A_year_can_be_the_name_of_a_column()
    {
        Assert.Equal("shop=7 web=8", Bars(Run("name,2025\nshop,7\nweb,8\n", "chart")));
        Assert.Equal("api=41 db=77", Bars(Run("api,41\ndb,77\n", "chart"))); // without names of columns
        string days = Run("service,2026-12-01,2026-12-02\napi,3,4\nweb,5,6\n", "heatmap", "--style", "Numbers");
        Assert.DoesNotContain("service", days);
        Assert.Matches(@"api +3 +4", days);
        Assert.Contains("2025", Run("name,2024,2025\nJan,7,1\nFeb,8,3\n", "line"));
    }

    [Fact]
    public void The_first_line_of_numbers_is_no_name() => Assert.Equal(4, Regex.Count(Run("1,40\n2,45\n3,41\n4,90\n", "line", "--style", "Dots"), "•"));

    [Fact]
    public void Missing_values_are_left_out()
    {
        Assert.Equal("2=3", Bars(Run("""[{"cpu":null},{"cpu":3}]""", "chart")));
        Assert.Equal("1=1 3=3", Bars(Run("[1,null,3]", "chart")));
    }

    [Fact]
    public void Nothing_to_choose_from_is_said()
    {
        foreach (string command in new[] { "select", "search" })
        {
            Assert.Contains("There is nothing to choose from.", Try("name,age\n", command, "--from", "csv").Errors);
            Assert.DoesNotContain("Exception", Try("name,age\nann\nbo,3\n", command, "--from", "csv").Errors);
        }
    }

    [Fact]
    public void Short_rows_have_empty_cells() => Assert.Equal(new UiAppResult(0, """
        name  age
        ─────────
        ann
        bo      3
        """.ReplaceLineEndings("\n"), "! Line 2 has 1 value, the head has 2"), Try("name,age\nann\nbo,3\n", "table", "--from", "csv"));

    public static TheoryData<string> Commands => ["table", "table --total", "list", "chart", "chart --share", "chart --standing", "line", "heatmap", "select", "search --columns 1"];

    [Theory]
    [MemberData(nameof(Commands))]
    public void No_data_gives_an_error_of_the_program_itself(string command)
    {
        string[] texts =
        [
            "", "\n", "[]", "{}", "null", "[null]", "[null,1]", "[[]]", "[{}]", "[{},{\"a\":1}]", "[{\"a\":null},{\"b\":2}]", "[1,\"x\",null]", "Day,Count", "Day,Count\n2026-12-01",
            "2026-12-01,3\n2026-12-02", "a,b,c\n1,2", "a,b\n1,2,3\n4", ",\n,", "\"\",\"\"\n1,2", "a\tb\n1", "1\n\n2", "x", "0,0\n0,0", "a=\nb=3", "=5", "NAME  SIZE\nx", "1e999,2\n3,4", "NaN\n1",
        ];
        foreach (string format in Data.Formats)
        {
            foreach (string text in texts)
            {
                UiAppResult result = Try(text, [.. command.Split(' '), "--from", format]);
                Assert.False(result.Errors.Contains("Exception"), $"{command} --from {format} with \"{text}\": {result.Errors}");
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(19)] // the first of these cells begins in line 20
    [InlineData(20)]
    public void A_large_csv_can_have_breaks_inside_of_cells(int every)
    {
        IEnumerable<string> rows = Enumerable.Range(1, 1500).Select(i => $"{i},{(i % every == 0 ? "\"first line\nsecond line\"" : "plain text")},London");
        Data data = Data.Parse("id,note,city\n" + string.Join('\n', rows));
        Assert.Equal(["id", "note", "city"], data.Headers);
        Assert.Equal(1500, data.Rows.Count);
    }

    [Fact]
    public void A_very_long_cell_is_still_csv() =>
        Assert.Equal(3, Data.Parse("id,note\n1,\"" + string.Join('\n', Enumerable.Repeat("a line of a long note, with a comma", 900)) + "\"\n2,b\n3,c").Rows.Count);

    [Fact]
    public void The_name_of_a_column_can_have_a_break() => Assert.Equal(["first\nname", "age"], Data.Parse("\"first\nname\",age\nann,3\n").Headers);

    [Fact]
    public void Only_real_line_ends_end_a_line()
    {
        Assert.Equal("a\u2028b", Assert.Single(Data.Parse("[{\"note\":\"a\u2028b\"}]").Rows)[0]);
        Assert.Equal("a\u0085b", Data.Parse("note,n\r\na\u0085b,1\rc,2").Rows[0][0]);
        Assert.Equal(2, Data.Parse("note,n\r\na\u0085b,1\rc,2").Rows.Count);
    }

    [Fact]
    public void Gauges_do_not_all_need_a_name() => Assert.Equal(0, Program.App().Test(["gauge", "CPU=41", "78", "--style", "Needle"]).ExitCode);
}
