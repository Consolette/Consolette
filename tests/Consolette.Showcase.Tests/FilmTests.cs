using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// The examples that move: every picture has the time that it had in the program, and one that needs a person stays until it is read.
/// The rules hold for the whole catalog, so a new example has to keep them too.
/// </summary>
public partial class FilmTests
{
    /// <summary>Somebody who presses keys sees each picture at least so long. A dialog once was over in half a second.</summary>
    private const int LeastAfterKeyMs = 1000;

    [GeneratedRegex(@"\p{L}{2,}")] private static partial Regex Word();

    private static IEnumerable<Example> Films => Catalog.Catalog.All.Where(example => example.Steps is not null);

    private static Example Of(string component, string name) => Catalog.Catalog.ForComponent(component).Single(example => example.Name == name);

    private static string Name(Example example) => $"{example.Component} / {example.Name}";

    private static string Text(ScreenBuffer picture, int width = 64) => new BufferView(picture).ToText(width);

    /// <summary>
    /// The work of a recording can run on other threads, but its pictures must not depend on which thread is faster. Every width is a recording of its own.
    /// </summary>
    [Fact]
    public void Work_on_other_threads_gives_the_same_film_every_time()
    {
        IReadOnlyList<Step> film = Of("Progress", "Many at the same time").Film(UiThemes.Aurora);
        string[] counts = [.. Enumerable.Range(60, 160).AsParallel().Select(width =>
            string.Join(' ', film.Select(step => DoneOfAll().Match(step.Picture.ToText(width)).Groups[1].Value)))];
        Assert.Single(counts.Distinct());
        Assert.Equal(["0", "1", "2", "3", "4", "5", "8"], counts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct());
    }

    [GeneratedRegex(@"(\d) of 8")] private static partial Regex DoneOfAll();

    // ------------------------------------------------------------------ the times of the catalog

    [Fact]
    public void A_picture_after_a_key_stays_until_it_is_read()
    {
        List<Example> withKeys = [.. Films.Where(example => example.Film(UiThemes.Aurora).Any(step => step.AfterKey))];
        Assert.Empty(new[] { "Dialog", "FullScreen", "Guide", "Palette", "Section" }.Except(withKeys.Select(example => example.Component)));
        foreach (Example example in withKeys)
        {
            IReadOnlyList<Step> film = example.Film(UiThemes.Aurora);
            Assert.All(film, step => Assert.True(step.Milliseconds >= LeastAfterKeyMs, $"{Name(example)}: a picture goes after {step.Milliseconds} ms"));
            Assert.True(film[^1].Milliseconds > film[0].Milliseconds, $"{Name(example)}: the end does not stay longer");
        }
    }

    [Fact]
    public void Every_word_of_a_film_can_be_read()
    {
        // This one also finds a film of keys that says it is a film of work: its words come and go with every picture.
        foreach (Example example in Films)
        {
            List<(HashSet<string> Words, int Milliseconds)> film = [.. example.DrawFilm(UiThemes.Aurora)
                .Select(step => (Word().Matches(Text(step.Picture)).Select(m => m.Value).ToHashSet(), step.Milliseconds))];
            foreach (string word in film.SelectMany(step => step.Words).Distinct().Where(word => !film.TrueForAll(step => step.Words.Contains(word))))
            {
                int seen = 0;
                foreach ((HashSet<string> words, int milliseconds) in film.Concat(film)) // the film goes round
                {
                    if (!words.Contains(word)) Assert.True(seen is 0 or >= 500, $"{Name(example)}: \"{word}\" is there for {seen} ms");
                    seen = words.Contains(word) ? seen + milliseconds : 0;
                }
            }
        }
    }

    [Fact]
    public void A_film_is_not_too_fast_for_a_screen_and_not_too_long_for_a_reader()
    {
        foreach (Example example in Films)
        {
            IReadOnlyList<Step> film = example.Film(UiThemes.Aurora);
            Assert.True(film.Count > 1, $"{Name(example)} does not move");
            Assert.All(film, step => Assert.InRange(step.Milliseconds, 50, 3000));
            Assert.InRange(film.Sum(step => step.Milliseconds), 300, 12_000);
        }
    }

    [Theory]
    [InlineData("Progress", "While work runs", 4_000)] // 40 times 0.1 seconds
    [InlineData("Status", "While work runs", 3_000)]
    [InlineData("LineChart", "While it runs", 23 * 200)]
    [InlineData("Toast", "Over a full screen", 6_500)]
    public void Recorded_work_has_its_real_speed(string component, string name, int work) =>
        Assert.Equal(work + Step.EndMs, Of(component, name).Film(UiThemes.Aurora).Sum(step => step.Milliseconds));

    [Fact]
    public void A_spinner_turns_with_its_own_speed()
    {
        foreach ((string name, SpinnerStyle style) in Presets.Of<SpinnerStyle>(typeof(SpinnerStyles)))
        {
            IReadOnlyList<Step> film = Of("Spinner", name).Film(UiThemes.Aurora);
            Assert.Equal(style.Frames.Length, film.Count);
            Assert.All(film, step => Assert.Equal(style.Interval, step.Milliseconds));
        }
    }

    [Theory]
    [InlineData("Dialog", "One line of code")]
    [InlineData("Progress", "Several tasks")]
    [InlineData("Toast", "Timer")]
    [InlineData("Skeleton", "In a pane")]
    public void A_film_is_the_same_in_every_theme_and_width(string component, string name)
    {
        int[] Times(UiTheme theme, int width) => [.. Of(component, name).DrawFilm(theme, width).Select(step => step.Milliseconds)];
        int[] times = Times(UiThemes.Aurora, 64);
        foreach (UiTheme theme in new[] { UiThemes.Paper, UiThemes.Aurora.WithAsciiGlyphs() }) Assert.Equal(times, Times(theme, 64));
        foreach (int width in new[] { 1, 9, 24, 200 }) Assert.Equal(times, Times(UiThemes.Aurora, width));
    }

    // ------------------------------------------------------------------ what moves by itself

    [Fact]
    public void What_moves_by_itself_in_a_program_moves_in_its_example_too()
    {
        // Every still example is shown in a living picture for two seconds. When it changes there, the catalog has to show it as a film.
        foreach (Example example in Catalog.Catalog.All.Where(example => example.Steps is null))
        {
            UiComponent component = example.Build(UiThemes.Aurora);
            var screen = new MemoryScreen(64, 60);
            var seen = new HashSet<string>();
            screen.Run(() => UI.Live(live =>
            {
                if (component is Toast toast) toast.Show();
                else live.Show(component);
                for (int i = 0; i < 20; i++)
                {
                    screen.Wait(0.1);
                    seen.Add(screen.Picture().ToHtml(64));
                }
            }));
            Assert.True(seen.Count == 1, $"{Name(example)} has {seen.Count} pictures in a program and one in the catalog. Add .Moves(…).");
        }
    }

    [Fact]
    public void The_line_of_a_message_gets_shorter_until_it_goes()
    {
        Example timer = Of("Toast", "Timer");
        IReadOnlyList<Step> film = timer.Film(UiThemes.Aurora);
        Assert.Equal(4000, film.Sum(step => step.Milliseconds)); // as long as a message stays

        string At(double seconds) => Text(timer.Draw(Step.At(film, TimeSpan.FromSeconds(seconds)), UiThemes.Aurora));
        Assert.Equal("""
            ╭──────────────────────╮
            │ ✓ Backup             │
            │   3 files were saved │
            ╰━━━━━━━━━━━━━━━━━━━━━━╯
            """, At(0));
        Assert.Equal("""
            ╭──────────────────────╮
            │ ✓ Backup             │
            │   3 files were saved │
            ╰━━━━━━━━━━━───────────╯
            """, At(2));
        Assert.Equal("""
            ╭──────────────────────╮
            │ ✓ Backup             │
            │   3 files were saved │
            ╰━─────────────────────╯
            """, At(3.95));
        Assert.Equal(At(0), At(4));
        Assert.Equal(10_000, Of("Toast", "Title, sign and time").Film(UiThemes.Aurora).Sum(step => step.Milliseconds)); // Stays(10 seconds)
    }

    // ------------------------------------------------------------------ the terminal and the website play with these times

    [Fact]
    public void The_showcase_shows_a_dialog_as_long_as_the_film_says()
    {
        var page = new CatalogPage(Catalog.Catalog.Entries.Single(entry => entry.Name == "Dialog"));
        var screen = new MemoryScreen(100, 40);
        using IDisposable theme = ThemeManager.Use(UiThemes.Aurora);
        screen.Run(() =>
        {
            string Now() => page.Draw(100, 40).ToHtml(100);
            string first = Now();
            screen.Wait(1.3);
            Assert.Equal(first, Now());
            screen.Wait(0.2);
            string second = Now();
            Assert.NotEqual(first, second);
            screen.Wait(1.2);
            Assert.Equal(second, Now());

            // Another example begins with its first picture.
            page.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.RightArrow, false, false, false));
            page.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.LeftArrow, false, false, false));
            Assert.Equal(first, Now());
            screen.Wait(1.3);
            Assert.Equal(first, Now());
        });
    }

    [Fact]
    public void Fewer_pictures_take_the_same_time()
    {
        IReadOnlyList<Step> film = Step.Work(100, [.. Enumerable.Range(0, 61).Select(i => UI.Line($"{i}"))]);
        foreach (int most in new[] { 2, 3, 14, 30, 60, 61, 100 })
        {
            IReadOnlyList<Step> fewer = Step.Fewer(film, most);
            Assert.Equal(Math.Min(most, 61), fewer.Count);
            Assert.Equal(film.Sum(step => step.Milliseconds), fewer.Sum(step => step.Milliseconds));
            Assert.Same(film[0].Picture, fewer[0].Picture);
            Assert.Same(film[^1].Picture, fewer[^1].Picture);
            Assert.Equal(Step.EndMs, fewer[^1].Milliseconds);
        }

        Assert.Single(Step.Fewer(film.Take(1).ToList(), 14));
    }

    // ------------------------------------------------------------------ the playground

    [Fact]
    public void A_message_that_shows_its_time_moves_in_the_playground()
    {
        PlaySession play = Playbook.Open("Toast");
        Assert.False(play.Moves);
        play.Set("Style", "Timer");
        Assert.True(play.Moves);
        string first = play.ToText();
        Assert.Equal("""
            ╭──────────────────────╮
            │ ✓ 3 files were saved │
            ╰━━━━━━━━━━━━━━━━━━━━━━╯
            """, first);
        play.Pass(2);
        Assert.Equal("""
            ╭──────────────────────╮
            │ ✓ 3 files were saved │
            ╰━━━━━━━━━━━───────────╯
            """, play.ToText());
        play.Pass(2);
        Assert.Equal(first, play.ToText()); // it comes again
        Assert.False(play.IsDone);

        play.Set("Seconds", "10");
        Assert.Equal(first, play.ToText());
        play.Pass(5);
        Assert.Contains("╰━━━━━━━━━━━───────────╯", play.ToText());
        Assert.Contains(".Stays(TimeSpan.FromSeconds(10))", play.Code);
        play.Pass(3600); // a person who asked for less motion sees it like this
        Assert.Equal(first, play.ToText());
    }

    [Fact]
    public void The_moving_message_of_the_playground_works_everywhere()
    {
        PlaySession play = Playbook.Open("Toast");
        play.Set("Style", "Timer");
        play.Set("Text", "語 3 files were saved 👩‍💻");
        foreach (string? theme in new[] { null, "Paper" })
        {
            play.Theme = theme;
            foreach (int width in new[] { 1, 2, 9, 24, 200 })
            {
                for (int i = 0; i < 50; i++)
                {
                    UiComponent picture = play.Picture(width);
                    Assert.InRange(picture.Measure(width).Width, 1, width);
                    Assert.Null(play.Problem);
                    play.Pass(0.1);
                }
            }
        }

        play.Theme = null;
        using (ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs())) Assert.Contains("+------", play.ToText());
        UI.Plain = true;
        try
        {
            play.Restart();
            Assert.Contains("3 files were saved", play.ToText());
        }
        finally
        {
            UI.Plain = false;
        }
    }
}
