using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Consolette.Tests;

/// <summary>UI.Film: a program in motion as a file. The times of keys are fixed, so nothing here depends on the speed of the computer.</summary>
public sealed class FilmTests
{
    private static void Greet()
    {
        string name = UI.Ask("Name");
        UI.Ok($"Hello {name}");
    }

    [Fact]
    public void Keys_are_typed_one_after_the_other()
    {
        var film = UI.Film(Greet, keys => keys.Type("Ann").Enter(), width: 30);
        Assert.InRange(film.Length.TotalSeconds, 1.2, 12); // 0.7 s to look, two quick keys, Enter
        List<string> seen = [];
        for (double at = 0; at < film.Length.TotalSeconds + 0.02; at += 0.01)
        {
            string text = film.At(at).Text;
            if (seen.Count == 0 || seen[^1] != text) seen.Add(text);
        }

        string[] steps = ["? Name", "? Name  A", "? Name  An", "? Name  Ann", "✓ Name  Ann\n✓ Hello Ann"];
        Assert.Equal(steps, seen.Where(text => steps.Contains(text))); // there can be a picture between the last two
        Assert.Equal("✓ Name  Ann\n✓ Hello Ann", film.ToString());
    }

    [Fact]
    public void Wait_takes_its_time_as_long_as_the_program_runs()
    {
        long began = Stopwatch.GetTimestamp();
        var film = UI.Film(Greet, keys => keys.Type("A").Wait(1).Enter().Wait(60), width: 30);
        Assert.InRange(Stopwatch.GetElapsedTime(began).TotalSeconds, 0.9, 30); // nothing can change after the end, so nobody waits for that
        Assert.InRange(film.Length.TotalSeconds, 61, 90);
        Assert.Equal("? Name  A", film.At(1.6).Text);
        Assert.Equal("✓ Name  A\n✓ Hello A", film.At(50).Text);
        double length = film.Length.TotalSeconds;
        Assert.Equal(length / 2, film.Speed(2).Length.TotalSeconds, precision: 3);
        Assert.Equal("? Name  A", film.At(0.8).Text);
        // A test has the same keys and does not wait at all.
        Assert.True(UI.Test(Greet, keys => keys.Type("A").Wait(60).Enter()).Contains("Hello A"));
    }

    [Fact]
    public void What_other_threads_do_meanwhile_is_in_the_film()
    {
        var orders = new DataGrid<string>("Orders", []).Column("Name", order => order).Follow();
        int drawn = 0, shown = 0;
        var work = new Thread(() =>
        {
            for (int i = 1; i <= 5; i++)
            {
                orders.Add($"order {i}");
                SpinWait.SpinUntil(() => Volatile.Read(ref shown) == i, 20_000);
                Thread.Sleep(100); // a picture that stands this long is in the film, however busy the computer is
            }
        });
        var film = UI.Film(() => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                drawn = orders.VisibleItems.Count;
                return orders;
            });
            work.Start();
            while (work.IsAlive)
            {
                screen.ReadKey(TimeSpan.FromMilliseconds(20));
                Volatile.Write(ref shown, drawn); // only now the picture is written, and to draw it can take long
            }
        }), keys => keys.Wait(60), width: 40, height: 10);
        var seen = Enumerable.Range(0, (int)(film.Length.TotalSeconds * 100)).Select(i => Regex.Count(film.At(i * 0.01).Text, @"order \d")).Distinct();
        Assert.Equal([1, 2, 3, 4, 5], seen.Where(count => count > 0)); // the window is empty at the start and at the end
    }

    [Fact]
    public async Task Who_stops_the_program_does_not_wait_for_the_film()
    {
        long began = Stopwatch.GetTimestamp();
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(0.3));
        Assert.ThrowsAny<OperationCanceledException>(() => UI.Film(() => new TextBox("Name").Ask(cancel.Token), keys => keys.Wait(60).Enter()));
        using var again = new CancellationTokenSource(TimeSpan.FromSeconds(0.3));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UI.Film(() => UI.FullScreen(async screen =>
        {
            screen.Show("Page");
            await screen.ReadKeyAsync(again.Token);
        }), keys => keys.Wait(60).Enter()));
        Assert.InRange(Stopwatch.GetElapsedTime(began).TotalSeconds, 0.6, 30);
    }

    [Fact]
    public void What_moves_moves_in_the_film()
    {
        // The work goes on when two pictures show how far it is. So a busy computer makes a longer film, and none without a step.
        int pictures = 0;
        var film = UI.Film(() => UI.Progress(p =>
        {
            ProgressTask task = p.Columns(c => c.Name().Bar().Percent().Text(_ =>
            {
                Interlocked.Increment(ref pictures);
                return "";
            })).Add("Copying", 4);
            for (int i = 0; i < 4; i++)
            {
                int before = Volatile.Read(ref pictures);
                Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref pictures) > before + 1, 20_000), "no picture comes any more");
                task.Advance();
            }
        }), width: 50);
        var steps = Enumerable.Range(0, (int)(film.Length.TotalSeconds * 200) + 2).Select(i => Regex.Match(film.At(i * 0.005).Text, @"\d+%").Value);
        Assert.Equal(["0%", "25%", "50%", "75%", "100%"], steps.Distinct());
        Assert.StartsWith("✓ Copying", film.ToString());
    }

    [Fact]
    public void A_full_screen_waits_in_the_time_of_the_film()
    {
        var film = UI.Film(() => UI.FullScreen(screen =>
        {
            screen.Show("one");
            screen.Wait(TimeSpan.FromSeconds(20));
            screen.Show("two");
            screen.Wait(TimeSpan.FromSeconds(20));
        }), width: 20, height: 3);
        Assert.StartsWith("one", film.At(10).Text);
        Assert.StartsWith("two", film.At(film.Length.TotalSeconds - 10).Text);
    }

    [Fact]
    public async Task A_program_with_await_is_filmed()
    {
        var film = await UI.Film(async () =>
        {
            UI.Ok("one");
            await Task.Delay(150);
            UI.Ok("two");
        }, width: 20);
        Assert.Equal("✓ one", film.At(0.02).Text);
        Assert.Equal("✓ one\n✓ two", film.ToString());
    }

    [Fact]
    public void The_picture_plays_by_itself_and_ends_with_the_last_picture()
    {
        string svg = UI.Film(Greet, keys => keys.Type("<&>").Enter(), width: 30).ToSvg("a <b>");
        XElement root = XDocument.Parse(svg).Root!;
        XNamespace ns = root.Name.Namespace;
        Assert.Equal("a <b>", root.Element(ns + "title")!.Value);
        Assert.DoesNotContain("<script", svg);
        Assert.Contains("prefers-reduced-motion", svg);
        // Without movement only the last picture is seen.
        string still = string.Concat(root.Descendants(ns + "g").Where(g => (string?)g.Attribute("style") is not null && g.Attribute("visibility") is null).Select(g => g.Value));
        Assert.Contains("Hello", still);
        Assert.DoesNotContain("?", still);
        // Every look has a rule, and no two films on a page share one.
        foreach (Match used in Regex.Matches(svg, "class=\"f\\S+ (l\\S+)\"")) Assert.Contains($"@keyframes {used.Groups[1].Value}{{", svg);
        Assert.NotEqual(Regex.Match(svg, "@keyframes l\\d+(\\S+?){").Groups[1].Value, Regex.Match(UI.Film(Greet, keys => keys.Type("B").Enter()).ToSvg(), "@keyframes l\\d+(\\S+?){").Groups[1].Value);
    }

    [Fact]
    public void What_comes_back_is_written_once()
    {
        string svg = UI.Film(() => UI.FullScreen(screen =>
        {
            for (int i = 0; i < 50; i++)
            {
                screen.Show(i % 2 == 0 ? "tick" : "tock");
                screen.Wait(TimeSpan.FromSeconds(1));
            }
        }), width: 40, height: 5).ToSvg();
        Assert.Equal(1, Regex.Count(svg, ">tick<"));
        Assert.True(Regex.Count(svg, "<use ") > 20);
    }

    [Fact]
    public void A_cast_has_a_head_and_the_codes_with_their_times()
    {
        string[] lines = UI.Film(Greet, keys => keys.Type("Ann").Enter(), width: 30, height: 9).ToCast("demo").TrimEnd('\n').Split('\n');
        JsonElement head = JsonDocument.Parse(lines[0]).RootElement;
        Assert.Equal((2, 30, 9, "demo"), (head.GetProperty("version").GetInt32(), head.GetProperty("width").GetInt32(), head.GetProperty("height").GetInt32(), head.GetProperty("title").GetString()));
        double before = 0;
        string codes = string.Empty;
        foreach (string line in lines[1..])
        {
            JsonElement[] part = [.. JsonDocument.Parse(line).RootElement.EnumerateArray()];
            Assert.Equal("o", part[1].GetString());
            Assert.True(part[0].GetDouble() >= before);
            before = part[0].GetDouble();
            codes += part[2].GetString();
        }

        Assert.InRange(before, 1, 12);
        Assert.Contains("Hello", codes);
    }

    [Fact]
    public void The_ending_of_the_file_says_how()
    {
        string folder = Directory.CreateTempSubdirectory("consolette-film-").FullName;
        try
        {
            var film = UI.Film(() => UI.Ok("Saved"));
            string svg = Path.Combine(folder, "new", "a.svg"), cast = Path.Combine(folder, "a.CAST");
            film.Save(svg);
            film.Save(cast);
            Assert.StartsWith("<svg", File.ReadAllText(svg));
            Assert.StartsWith("{\"version\":2", File.ReadAllText(cast));
            Assert.Contains(".cast", Assert.Throws<ArgumentException>(() => film.Save(Path.Combine(folder, "a.gif"))).Message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Mistakes_say_what_is_wrong()
    {
        Assert.Contains("the film has no more keys", Assert.Throws<InvalidOperationException>(() => UI.Film(Greet, keys => keys.Type("A"))).Message);
        Assert.Contains("the film has 1 more key", Assert.Throws<InvalidOperationException>(() => UI.Film(Greet, keys => keys.Enter().Enter())).Message);
        Assert.Throws<FormatException>(() => UI.Film(() => { int.Parse("a", System.Globalization.CultureInfo.InvariantCulture); }));
        Assert.Throws<ArgumentOutOfRangeException>(() => UI.Film(() => { }).Speed(0));
        Assert.Equal("", UI.Film(() => { }).ToString()); // a program that says nothing
        Assert.StartsWith("<svg", UI.Film(() => { }).ToSvg());
    }
}
