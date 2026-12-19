using Xunit;

namespace Consolette.Tests;

/// <summary>Markdown that arrives in pieces ends as the same picture as the whole text.</summary>
public sealed class MarkdownStreamTests
{
    private const string Sample = """
        # A title

        Some **bold words** and `code` in a paragraph
        that goes on in a second line.

        ### Small heading

        Text close to it.

        1. one
        2. two

           with a paragraph

        3. three

        - a
          - b

        ```csharp
        int a = 1;

        // more
        ```

        > [!NOTE]
        > A note

        | a | b |
        |---|--:|
        | 1 | 2 |

        <!-- a comment

        over lines -->

        ***

        The end with a [link](https://example.com).
        """;

    private static async IAsyncEnumerable<string> Pieces(string text, int most, Action? each = null)
    {
        var random = new Random(most);
        for (int i = 0; i < text.Length;)
        {
            int length = Math.Min(text.Length - i, random.Next(1, most));
            yield return text.Substring(i, length);
            i += length;
            each?.Invoke();
            await Task.Yield();
        }
    }

    [Theory]
    [InlineData(70, 200, 2)]
    [InlineData(70, 200, 9)]
    [InlineData(70, 200, 80)]
    [InlineData(24, 200, 9)]
    public async Task The_picture_at_the_end_is_the_one_of_the_whole_text(int width, int height, int most)
    {
        string text = Sample.ReplaceLineEndings("\n"), whole = string.Empty;
        var screen = new MemoryScreen(width, height);
        await screen.Run(async () => whole = await UI.Markdown(Pieces(text, most, () => screen.Wait(0.05))));
        Assert.Equal(text, whole);
        Assert.Equal(Trimmed(new Markdown(text).ToText(width)), Trimmed(screen.Text));
        Film.IsGivenBack(screen);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(12)]
    public async Task Every_width_works(int width)
    {
        var screen = new MemoryScreen(width, 400);
        await screen.Run(() => UI.Markdown(Pieces(Sample.ReplaceLineEndings("\n"), 9, () => screen.Wait(0.05))));
        Assert.EndsWith("Theendwithalink.", screen.Text.Replace("\n", "").Replace(" ", ""));
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task A_pipe_gets_plain_text()
    {
        string text = Sample.ReplaceLineEndings("\n");
        var pipe = MemoryScreen.Pipe(70);
        await pipe.Run(() => UI.Markdown(Pieces(text, 9)));
        Assert.Equal(Trimmed(new Markdown(text).ToText(70)), Trimmed(pipe.Text));
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Fact]
    public async Task Finished_paragraphs_are_written_once()
    {
        string[] words = [.. Enumerable.Range(10, 30).Select(i => $"paragraph-{i}")];
        var screen = new MemoryScreen(40, 8);
        await screen.Run(() => UI.Markdown(Pieces(string.Join("\n\n", words), 40, () => screen.Wait(0.2))));
        Assert.EndsWith("paragraph-39", screen.Text);
        // While it moved and once more when it moved up, but never again after that.
        Assert.All(words, word => Assert.InRange(Film.Count(screen.Codes, word), 0, 2));
    }

    [Fact]
    public async Task Half_a_word_with_signs_is_bold_already()
    {
        var screen = new MemoryScreen(40, 8);
        var seen = new List<string>();
        await screen.Run(() => UI.Markdown(One("an **important word** and `code` too", () =>
        {
            screen.Wait(0.05);
            seen.Add(screen.Text);
        })));
        Assert.DoesNotContain(seen, text => text.Contains('*') || text.Contains('`'));
        Assert.Equal("an important word and code too", screen.Text);
    }

    [Fact]
    public async Task Signs_in_code_stay()
    {
        var screen = new MemoryScreen(40, 8);
        bool seen = false;
        await screen.Run(() => UI.Markdown(One("```\nx = 2 **3", () =>
        {
            screen.Wait(0.05);
            seen |= screen.Text.EndsWith("x = 2 **", StringComparison.Ordinal);
        })));
        Assert.True(seen);
    }

    [Fact]
    public async Task A_block_higher_than_the_window_shows_its_end_and_is_whole_at_last()
    {
        string code = "```\n" + string.Join("\n", Enumerable.Range(1, 20).Select(i => $"line-{i}")) + "\n```";
        var screen = new MemoryScreen(40, 8);
        bool last = false;
        await screen.Run(() => UI.Markdown(Pieces(code, 20, () =>
        {
            screen.Wait(0.1);
            last |= screen.Text.Contains("line-19") && !screen.Text.Contains("line-5");
        })));
        Assert.True(last);
        Assert.All(Enumerable.Range(1, 20), i => Assert.Contains($"line-{i}", screen.Codes));
    }

    [Fact]
    public async Task What_came_before_an_error_stays()
    {
        var screen = new MemoryScreen(40, 8);
        await Assert.ThrowsAsync<IOException>(() => screen.Run(() => UI.Markdown(Broken())));
        Assert.Equal("first\n\nsecond", screen.Text);
        Film.IsGivenBack(screen);

        static async IAsyncEnumerable<string> Broken()
        {
            yield return "first\n\nsec";
            await Task.Yield();
            yield return "ond";
            throw new IOException("the line is dead");
        }
    }

    [Fact]
    public async Task An_empty_answer_leaves_nothing()
    {
        var screen = new MemoryScreen(40, 8);
        await screen.Run(() => UI.Markdown(Pieces("", 2)));
        Assert.Equal("", screen.Text);
    }

    private static async IAsyncEnumerable<string> One(string text, Action each)
    {
        foreach (char c in text)
        {
            yield return c.ToString();
            each();
            await Task.Yield();
        }
    }

    private static string Trimmed(string text) => string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(row => row.TrimEnd())).TrimEnd('\n');
}
