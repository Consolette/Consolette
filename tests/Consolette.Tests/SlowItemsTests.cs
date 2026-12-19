using Xunit;

namespace Consolette.Tests;

/// <summary>A search box that gets its items from a server while the user types.</summary>
public sealed class SlowItemsTests
{
    private static readonly string[] Users = ["ann", "anton", "brenda", "bruno"];

    private static async Task<IEnumerable<string>> Find(string text, CancellationToken stop)
    {
        await Task.Delay(15, stop);
        return Users.Where(user => user.StartsWith(text, StringComparison.Ordinal));
    }

    [Fact]
    public void The_items_come_for_what_is_typed()
    {
        string? user = null;
        Recording shown = UI.Test(() => user = new SearchBox<string>("User").Source(Find).Ask(), keys => keys
            .See("❯ ann").See("bruno").Type("br").See("❯ brenda").Down().See("❯ bruno").Enter());
        Assert.Equal("bruno", user);
        Assert.Equal("✓ User  bruno", shown.Text);
    }

    [Fact]
    public void Enter_waits_for_the_items_of_the_typed_text()
    {
        string? user = null;
        UI.Test(() => user = new SearchBox<string>("User").Source(Find).Ask(), keys => keys.Type("bru").Enter());
        Assert.Equal("bruno", user);
    }

    [Fact]
    public void All_items_are_shown_as_they_come()
    {
        // The server may know more than the text, so nothing is thrown away and nothing is sorted.
        string? user = null;
        UI.Test(() => user = new SearchBox<string>("User").Source(_ => Task.FromResult(Users)).Ask(), keys => keys.Type("mail@").See("❯ ann").See("anton").Down().Enter());
        Assert.Equal("anton", user);
        Assert.Equal(Users, new SearchBox<string>("User").Source(_ => Users).Type("mail@").FilteredItems);
    }

    [Fact]
    public void An_older_request_is_stopped()
    {
        List<string> stopped = [];
        async Task<string[]> Slow(string text, CancellationToken stop)
        {
            try
            {
                await Task.Delay(text == "a" ? 5000 : 1, stop);
            }
            catch (OperationCanceledException)
            {
                lock (stopped) stopped.Add(text);
                throw;
            }

            return [text + "!"];
        }

        var items = new SlowItems<string>(async (text, stop) => await Slow(text, stop));
        items.Want("a");
        Assert.Null(items.Take(now: true));
        items.Want("ab");
        IReadOnlyList<string>? found = null;
        Assert.True(SpinWait.SpinUntil(() => (found = items.Take(now: true)) is not null, 5000));
        Assert.Equal(["ab!"], found!);
        Assert.True(SpinWait.SpinUntil(() => { lock (stopped) return stopped.Count == 1; }, 5000));
        Assert.Equal(["a"], stopped);
        Assert.False(items.IsWorking);
    }

    [Fact]
    public void It_waits_until_nobody_types()
    {
        int asked = 0;
        var items = new SlowItems<string>((text, _) =>
        {
            asked++;
            return Task.FromResult<IEnumerable<string>>([text]);
        });
        items.Want("a");
        Assert.Null(items.Take(now: false));
        items.Want("ab");
        Assert.Null(items.Take(now: false));
        Assert.Equal(0, asked);
        Assert.True(SpinWait.SpinUntil(() => items.Take(now: false) is ["ab"], 5000));
        Assert.Equal(1, asked);
    }

    [Fact]
    public void An_error_is_shown_and_enter_tries_again()
    {
        int calls = 0;
        string? user = null;
        UI.Test(() => user = new SearchBox<string>("User").Source(async (text, stop) =>
        {
            if (++calls == 1) throw new HttpRequestException("No connection to the server");
            return await Find(text, stop);
        }).Ask(), keys => keys.See("✗ No connection to the server").See("Enter tries again").Enter().See("❯ ann").Enter());
        Assert.Equal("ann", user);
    }

    [Fact]
    public void It_says_that_it_is_loading_and_a_picture_does_not_wait()
    {
        var never = new TaskCompletionSource<string[]>();
        Shown.Is("""
            ? User  type to search ⠋
              ⠋ loading
              ↑↓ move   Enter choose   Esc cancel
            """, new SearchBox<string>("User").Source(_ => never.Task));
        UI.Test(() => Assert.False(new Form("F").Question("User", new SearchBox<string>("User").Source(Find)).TryAsk(out _)), keys => keys.See("ann").Type("bru").See("bruno").Escape());
    }

    [Fact]
    public void In_a_pipe_the_line_is_the_text() => PipeTests.With("bru\nann\nxyz\n", () =>
    {
        Assert.Equal("bruno", new SearchBox<string>("User").Source(Find).Ask());
        Assert.Equal("ann", new SearchBox<string>("User").Source(_ => Task.FromResult(Users)).Ask());
        Assert.Contains("xyz", Assert.Throws<InvalidOperationException>(() => new SearchBox<string>("User").Source(Find).Ask()).Message);
    });
}
