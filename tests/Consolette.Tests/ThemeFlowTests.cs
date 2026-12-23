using Xunit;

namespace Consolette.Tests;

/// <summary>A theme for one part of a program belongs to the flow that asked for it.</summary>
public sealed class ThemeFlowTests : IDisposable
{
    private readonly UiTheme _before = UI.Theme;

    public ThemeFlowTests() => UI.Theme = UiThemes.Aurora;

    public void Dispose() => UI.Theme = _before;

    [Fact]
    public void Two_threads_do_not_change_each_other()
    {
        using var step = new Barrier(2);
        UiTheme? seen = null;
        var other = new Thread(() =>
        {
            using (ThemeManager.Use(UiThemes.Paper))
            {
                step.SignalAndWait(); // 1: this one has its theme
                step.SignalAndWait(); // 2: the other one too
                seen = UI.Theme;
            }

            step.SignalAndWait(); // 3: this one has ended, the other one goes on
        });
        other.Start();
        step.SignalAndWait();
        using (ThemeManager.Use(UiThemes.Nord))
        {
            step.SignalAndWait();
            step.SignalAndWait();
            Assert.Equal("Nord", UI.Theme.Name);
        }

        other.Join();
        Assert.Equal("Paper", seen!.Name);
        Assert.Equal("Aurora", UI.Theme.Name);
    }

    [Fact]
    public void Pictures_made_at_the_same_time_have_their_own_colors()
    {
        UiTheme[] themes = [.. UiThemes.All];
        string[] expected = [.. themes.Select(Draw)];
        int wrong = 0;
        Parallel.For(0, 2000, i =>
        {
            if (Draw(themes[i % themes.Length]) != expected[i % themes.Length]) Interlocked.Increment(ref wrong);
        });
        Assert.Equal(0, wrong);
        Assert.Equal("Aurora", UI.Theme.Name);

        static string Draw(UiTheme theme)
        {
            using (ThemeManager.Use(theme)) return new Pane("text").Title("Title").ToHtml(30);
        }
    }

    [Fact]
    public async Task The_theme_goes_with_async_work()
    {
        using (ThemeManager.Use(UiThemes.Paper))
        {
            await Task.Yield();
            Assert.Equal("Paper", UI.Theme.Name);
            Assert.Equal("Paper", await Task.Run(() => UI.Theme.Name));
        }

        Assert.Equal("Aurora", UI.Theme.Name);
    }

    [Fact]
    public async Task Work_that_goes_on_after_the_end_gets_the_theme_of_the_program()
    {
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<string> later;
        using (ThemeManager.Use(UiThemes.Paper))
        using (ThemeManager.Use(UiThemes.Nord))
        {
            later = Task.Run(async () =>
            {
                await ended.Task;
                return UI.Theme.Name;
            });
        }

        ended.SetResult();
        Assert.Equal("Aurora", await later);
    }

    [Fact]
    public void Themes_inside_of_each_other_come_back_one_by_one()
    {
        using (ThemeManager.Use(UiThemes.Paper))
        {
            IDisposable inner = ThemeManager.Use(UiThemes.Nord);
            Assert.Equal("Nord", UI.Theme.Name);
            inner.Dispose();
            inner.Dispose(); // twice is not an error
            Assert.Equal("Paper", UI.Theme.Name);
        }

        Assert.Equal("Aurora", UI.Theme.Name);
        Assert.Throws<ArgumentNullException>(() => ThemeManager.Use(null!));
        Assert.Equal("Aurora", UI.Theme.Name);
    }

    [Fact]
    public void A_theme_that_is_set_is_for_the_whole_program()
    {
        using (ThemeManager.Use(UiThemes.Paper))
        {
            UI.Theme = UiThemes.Ember;
            Assert.Equal("Ember", UI.Theme.Name); // who sets it sees it
            string other = string.Empty;
            var thread = new Thread(() => other = UI.Theme.Name);
            thread.UnsafeStart(); // knows nothing of this flow
            thread.Join();
            Assert.Equal("Ember", other);
        }

        Assert.Equal("Ember", UI.Theme.Name);
    }
}
