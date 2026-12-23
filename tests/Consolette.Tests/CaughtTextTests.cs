using System.Diagnostics;
using System.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>Text that a program writes to the console by itself while something moves. The rest is in tests/terminal/live_check.py.</summary>
public sealed class CaughtTextTests : IDisposable
{
    /// <summary>Notes the pieces that it gets.</summary>
    private sealed class Catcher : ITextCatcher
    {
        public List<string> Texts { get; } = [];

        public bool KeepsText { get; set; } = true;

        public bool Take(TextWriter writer, string text)
        {
            if (KeepsText) Texts.Add(text);
            return KeepsText;
        }
    }

    private readonly Catcher _catcher = new();
    private readonly StringWriter _window = new();
    private readonly CaughtConsole _console;

    public CaughtTextTests() => _console = new CaughtConsole(_catcher, _window, _window);

    public void Dispose()
    {
        _console.Dispose();
        _window.Dispose();
    }

    [Fact]
    public void Lines_are_handed_over_whole()
    {
        _console.Out!.Write("wri");
        _console.Out.Write("tten\nnext");
        Assert.Equal(["written\n"], _catcher.Texts);
        Assert.Equal("next", _console.Rest(40, 3));
        _console.HandOverRest();
        Assert.Equal(["written\n", "next"], _catcher.Texts);
        Assert.Equal("", _console.Rest(40, 3));
    }

    [Fact]
    public void Both_streams_stand_in_the_same_line()
    {
        _console.Out!.Write("Reading ... ");
        _console.Error!.Write("failed\n");
        Assert.Equal(["Reading ... ", "failed\n"], _catcher.Texts);
    }

    [Fact]
    public void Without_a_picture_text_goes_on_at_once()
    {
        _console.Out!.Write("Your ");
        _catcher.KeepsText = false;
        _console.Out.Write("name: ");
        Assert.Equal("Your name: ", _window.ToString());
        Assert.Equal("", _console.Rest(40, 3));
        _console.FlushRest();
        Assert.Equal("Your name: ", _window.ToString());
    }

    [Fact]
    public void A_rest_is_not_lost_when_the_picture_ends_in_the_same_moment()
    {
        _console.Out!.Write("bye");
        _catcher.KeepsText = false;
        _console.FlushRest();
        Assert.Equal("bye" + Environment.NewLine, _window.ToString());
    }

    [Fact]
    public void Only_the_last_rows_of_a_long_line_are_shown_and_they_begin_where_a_row_begins()
    {
        for (int i = 0; i < 1234; i++) _console.Out!.Write((char)('a' + i % 26));
        string rest = _console.Rest(10, 3);
        Assert.Equal(34, rest.Length);
        Assert.Equal((char)('a' + 1200 % 26), rest[0]);
    }

    [Fact]
    public void Many_small_pieces_of_one_line_are_fast()
    {
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 400_000; i++) _console.Out!.Write("."); // it was 27 seconds
        _console.Out!.Write("\n");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{watch.Elapsed}");
        Assert.Equal(400_001, Assert.Single(_catcher.Texts).Length);
    }

    // ------------------------------------------------------------------ the order of the texts

    private sealed class Still : LivePart
    {
        public bool Over { get; set; }

        internal override bool IsOver => Over;

        internal override List<List<TextSegment>> Rows(int width, int height) => [];
    }

    private static WaitingText Text(string text) => new(null, [], TextWriter.Null, text);

    private static WaitingText Codes(string text) => new(null, Encoding.UTF8.GetBytes(text), null, "");

    [Fact]
    public void A_line_without_an_end_waits_for_its_end()
    {
        var queue = new TextQueue();
        Assert.False(queue.Add(Text("not open")));
        queue.Open();
        queue.Add(Text("one\n"));
        queue.Add(Text("two "));
        queue.Add(Codes("\e]0;title\a"));
        Assert.Equal(["one\n"], queue.Take(all: false).Select(text => text.Text));
        Assert.False(queue.HasRows);
        queue.Add(Codes("is whole\r\n"));
        Assert.True(queue.HasRows);
        Assert.Equal(3, queue.Take(all: false).Length);
        queue.Add(Text("three"));
        Assert.False(queue.TryClose());
        Assert.Single(queue.Take(all: true));
        Assert.True(queue.TryClose());
        Assert.False(queue.IsOpen);
    }

    [Fact]
    public void Text_after_a_part_that_is_over_waits_for_its_last_rows()
    {
        var queue = new TextQueue();
        var part = new Still { Over = true };
        queue.Open();
        queue.Add(Text("above\n"));
        queue.Over(part);
        queue.Over(part);
        Assert.Null(queue.NextOver(now: false)); // nothing comes after it yet, so it can still change
        queue.Add(Text("below\n"));
        Assert.Same(part, queue.NextOver(now: false));
        Assert.Null(queue.NextOver(now: true)); // somebody does it already
        Assert.Equal("above\n", Assert.Single(queue.Take(all: true)).Text);
        queue.End(part, Text("the part\n"));
        Assert.Equal(["the part\n", "below\n"], queue.Take(all: false).Select(text => text.Text));
    }

    [Fact]
    public void A_part_that_has_left_leaves_no_place_behind()
    {
        var queue = new TextQueue();
        var part = new Still { Over = true };
        queue.Open();
        queue.End(part, null);
        queue.Over(part); // its task was used once more
        queue.Add(Text("a line\n"));
        Assert.Null(queue.NextOver(now: true));
        Assert.Single(queue.Take(all: true));
        Assert.True(queue.TryClose());
    }

    [Fact]
    public void A_part_that_goes_on_is_not_over()
    {
        var queue = new TextQueue();
        var part = new Still { Over = true };
        queue.Open();
        queue.Over(part);
        part.Over = false;
        queue.Add(Text("above\n"));
        Assert.Null(queue.NextOver(now: true));
        Assert.Single(queue.Take(all: false));
    }
}
