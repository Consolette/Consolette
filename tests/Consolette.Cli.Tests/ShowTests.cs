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
    public void Large_letters_can_be_seen_in_every_look()
    {
        string list = Run("banner", "Hi", "--list");
        foreach (string name in Styles.Of<BannerStyle>(typeof(BannerStyles)).Select(s => s.Key))
        {
            Assert.Contains(name + "\n", list);
            Assert.Contains(Run("banner", "Hi", "--style", name).TrimEnd(), list);
        }

        Assert.Contains("Slant\n", Run("banner", "-l"));
    }

    [Fact]
    public void Large_letters_that_move_are_finished_at_once_in_a_pipe()
    {
        Assert.Equal(Run("banner", "Hi", "--style", "Thin"), Run("banner", "Hi", "--style", "Thin", "--move", "Write"));
        Assert.Contains("Possible: light, write, flow", Wrong(2, "banner", "Hi", "--move", "xx"));
    }

    [Fact]
    public void A_picture_can_be_a_gif_and_in_a_pipe_it_stands_still()
    {
        // Two pictures of 2 × 2 pixels: the first one is white, the second one black.
        const string gif = "R0lGODlhAgACAPAAAP///wAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQACgAAACwAAAAAAgACAAACAoRRACH5BAAKAAAALAAAAAACAAIAAAICjFMAOw==";
        string path = Path.Combine(Path.GetTempPath(), $"cui-{Guid.NewGuid():N}.gif");
        File.WriteAllBytes(path, Convert.FromBase64String(gif));
        try
        {
            Assert.Contains("38;2;255;255;255", UI.Record(() => Program.App().Run(["picture", path])).ToAnsi());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_picture_can_be_cut_turned_and_put_on_a_color()
    {
        // 4 × 2 pixels: the left half is red, the right half is transparent.
        string path = Path.Combine(Path.GetTempPath(), $"cui-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAACCAYAAAB/qH1jAAAAE0lEQVR4nGP4z8DwH4QZYABdAACnegf5wTo2swAAAABJRU5ErkJggg=="));
        try
        {
            string[] Lines(params string[] more) => Run(["picture", path, .. more]).TrimEnd('\n').Split('\n').Select(l => l.TrimEnd()).ToArray();
            Assert.Equal(["██"], Lines());
            Assert.Equal(["█"], Lines("--cut", "1,0,2,2"));
            Assert.Equal(["██"], Lines("--turn", "90"));
            Assert.Equal(["", "██"], Lines("--turn", "270"));
            Assert.Equal(["ff@@"], Lines("--on", "white")); // without colors letters show light and dark
            Assert.Contains("inside the picture. It has 4 x 2 pixels.", Wrong(2, "picture", path, "--cut", "3,0,2,2"));
            foreach (string part in new[] { "1,2,3", "a,b,c,d", "-1,0,2,2", "1,1,1,99999999999" }) Assert.Contains("Write four numbers", Wrong(2, "picture", path, "--cut", part));
            Assert.Contains("must be 90, 180 or 270", Wrong(2, "picture", path, "--turn", "45"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Pictures_that_cannot_be_read_are_explained()
    {
        Assert.Contains("This is not a picture file.", WithFile("a.png", "text", path => Wrong(1, "picture", path)));
        Assert.Contains("There is no file", Wrong(2, "picture", "nothing.png"));
        Assert.Contains("too long for a QR code", Wrong(2, "qr", new string('x', 5000)));
    }
}
