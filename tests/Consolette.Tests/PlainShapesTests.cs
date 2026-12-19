namespace Consolette.Tests;

/// <summary>What charts, bytes and chips say in plain mode.</summary>
public sealed class PlainShapesTests : IDisposable
{
    public PlainShapesTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;

    [Fact]
    public void A_flow_chart_is_a_list_of_ways() => Shown.Is("""
        From Build to Test
        From Test to Deploy: ok
        Alone
        """, new FlowChart().Link("Build", "Test").Link("Test", "Deploy", "ok").Box("Alone"));

    [Fact]
    public void A_flow_chart_in_a_Markdown_text_too() => Shown.Is("""
        The way

        From Code to Live: ok
        """, new Markdown("# The way\n```mermaid\nflowchart LR\nCode -->|ok| Live\n```"));

    [Fact]
    public void A_histogram_says_its_steps() => Shown.Is("""
        4 values, middle 2 ms, 95 of 100 up to 7.1 ms
        0 to 5 ms: 3
        5 to 10 ms: 1
        limit: 6 ms
        """, new Histogram(1, 2, 2, 8).Unit(" ms").Step(5).Mark(6, "limit").Summary());

    [Fact]
    public void Bytes_are_a_size_and_the_marks() => Shown.Is("""
        8 bytes
        word: Hello
        end: 0D 0A
        """, new HexView("Hello\0\r\n"u8.ToArray()).Mark(0, 5, "word").Mark(6, 2, "end"));

    [Fact]
    public void Chips_and_a_skeleton_are_words()
    {
        Shown.Is("Travel, Food (on)", new Chips("Travel", "Food").Selected("Food"));
        Shown.Is("loading ...", new Skeleton(5));
    }
}
