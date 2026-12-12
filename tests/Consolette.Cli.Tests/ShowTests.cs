using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>The commands for charts, days, code, changes and pictures.</summary>
public class ShowTests
{
    private static string Run(params string[] words)
    {
        UiAppResult result = Program.App().Test(words);
        Assert.True(result.ExitCode == 0, result.Errors);
        return result.Output.ReplaceLineEndings("\n");
    }

    private static string Wrong(int code, params string[] words)
    {
        UiAppResult result = Program.App().Test(words);
        Assert.Equal(code, result.ExitCode);
        return string.Join(' ', result.Errors.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)); // without the breaks of long lines
    }

    private static T WithFile<T>(string name, string text, Func<string, T> work)
    {
        string folder = Directory.CreateTempSubdirectory("cui-").FullName;
        try
        {
            string path = Path.Combine(folder, name);
            File.WriteAllText(path, text);
            return work(path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_first_column_that_only_grows_says_where_the_values_are()
    {
        string hours = WithFile("load.csv", "hour,cpu,mem\n8,3,5\n9,6,4\n10,2,8\n", path => Run("line", "--file", path));
        Assert.Contains("cpu", hours);
        Assert.Contains("mem", hours);
        Assert.DoesNotContain("hour", hours);
        Assert.Contains("9", hours.TrimEnd().Split('\n')[^1]);
        string two = WithFile("two.csv", "a,b\n8,3\n2,6\n5,2\n", path => Run("line", "--file", path));
        Assert.Matches("a .* b", two);
    }

    [Fact]
    public void Days_with_numbers_become_a_year()
    {
        string days = WithFile("days.csv", "2026-12-01,3\n2026-12-05,7\n2026-11-20,2\n", path => Run("heatmap", "--file", path, "--title", "Commits"));
        Assert.StartsWith("Commits\n", days);
        Assert.Contains("Nov", days);
        Assert.Contains("Mon", days);
        Assert.Contains("12h", Run("heatmap", "Day,8h,12h", "Mon,3,9", "Tue,5,12", "--style", "Numbers"));
    }

    [Fact]
    public void Days_can_be_marked()
    {
        string month = Run("calendar", "2026-12", "--mark", "2026-12-24=Party", "--mark", "2026-12-31");
        Assert.Contains("December 2026", month);
        Assert.Contains("24  Party", month);
        Assert.Contains("Write it like 2026-12.", Wrong(2, "calendar", "2026-13"));
        Assert.Contains("Write it like 2026-12-24.", Wrong(2, "calendar", "--mark", "24"));
    }

    [Fact]
    public void Steps_have_names_and_numbers()
    {
        Assert.Equal(Run("steps", "Build", "Test", "Deploy", "--current", "Test"), Run("steps", "Build", "Test", "Deploy", "--current", "2"));
        Assert.Contains("✗", Run("steps", "Build", "Test", "--failed", "Test"));
        string wrong = Wrong(2, "steps", "A", "B", "--current", "C");
        Assert.Contains("There is no step \"C\".", wrong);
        Assert.DoesNotContain("Did you mean", wrong);
    }

    [Fact]
    public void Events_have_a_time_or_none()
    {
        string events = Run("timeline", "08:30=Build", "Lunch", "--title", "Today");
        Assert.StartsWith("Today\n", events);
        Assert.Matches("08:30  . Build", events);
        Assert.Contains("Lunch", events);
    }

    [Fact]
    public void Code_shows_the_lines_that_were_asked_for()
    {
        string file = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"line{i}"));
        string part = WithFile("a.txt", file, path => Run("code", path, "--lines", "10-12", "--numbers"));
        Assert.Contains("10", part);
        Assert.Contains("line12", part);
        Assert.DoesNotContain("line13", part);
        Assert.Contains("line30", WithFile("a.txt", file, path => Run("code", path, "--lines", "29-")));
        Assert.DoesNotContain("line3\n", WithFile("a.txt", file, path => Run("code", path, "--lines", "-2") + "\n"));
        Assert.Contains("Write lines like 10-20.", WithFile("a.txt", file, path => Wrong(2, "code", path, "--lines", "x")));
        Assert.Contains("There is no file", Wrong(2, "code", "nothing.cs"));
    }

    [Fact]
    public void Json_hides_secrets_and_says_where_it_is_wrong()
    {
        string json = WithFile("a.json", """{"user":"ann","token":"s3cret"}""", path => Run("json", path, "--hide", "token"));
        Assert.Contains("ann", json);
        Assert.DoesNotContain("s3cret", json);
        Assert.Contains("▲", WithFile("a.json", """{"a":[1,2""", path => Run("json", path)));
    }

    [Fact]
    public void Two_files_are_compared()
    {
        string diff = WithFile("old.txt", "one\ntwo\nthree\n", before => WithFile("new.txt", "one\n2\nthree\n", after => Run("diff", before, after)));
        Assert.Matches(@"- +two", diff);
        Assert.Matches(@"\+ +2", diff);
        Assert.Contains("Give two files", WithFile("old.txt", "one", path => Wrong(2, "diff", path)));
    }

    [Fact]
    public void Large_letters_have_fonts_and_colors()
    {
        Assert.NotEqual(Run("banner", "Hi"), Run("banner", "Hi", "--font", "small"));
        Assert.Contains("38;2;0;0;255", UI.Record(() => Program.App().Run(["banner", "Hi", "--colors", "#0000ff"])).ToAnsi());
        Assert.Contains("a color like orange or #ff8800", Wrong(2, "banner", "Hi", "--colors", "blurple"));
        Assert.Contains("Possible: Big, Small", Wrong(2, "banner", "Hi", "--font", "xx"));
    }

    [Fact]
    public void Pictures_that_cannot_be_read_are_explained()
    {
        Assert.Contains("This is not a picture file.", WithFile("a.png", "text", path => Wrong(1, "picture", path)));
        Assert.Contains("There is no file", Wrong(2, "picture", "nothing.png"));
        Assert.Contains("too long for a QR code", Wrong(2, "qr", new string('x', 5000)));
    }
}
