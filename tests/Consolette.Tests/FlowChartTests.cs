namespace Consolette.Tests;

public sealed class FlowChartTests
{
    private static FlowChart Pipeline() => new FlowChart().Link("Build", "Test").Link("Test", "Deploy", "ok").Link("Test", "Fix", "failed");

    [Fact]
    public void Boxes_and_arrows_go_across_when_there_is_room() => Shown.Is("""
                                         ╭────────╮
                             ╭─ ok ─────▶│ Deploy │
        ╭───────╮   ╭──────╮ │           ╰────────╯
        │ Build ├──▶│ Test ├─┤           ╭─────╮
        ╰───────╯   ╰──────╯ ╰─ failed ─▶│ Fix │
                                         ╰─────╯
        """, Pipeline());

    [Fact]
    public void A_narrow_window_turns_the_chart() => Shown.Is("""
               ╭───────╮
               │ Build │
               ╰───┬───╯
                   ▼
               ╭──────╮
               │ Test │
               ╰───┬──╯
             ╭─────┴────╮
            ok       failed
             ▼          ▼
        ╭────────╮   ╭─────╮
        │ Deploy │   │ Fix │
        ╰────────╯   ╰─────╯
        """, Pipeline(), 30);

    [Fact]
    public void Without_room_for_boxes_it_is_a_list() => Shown.Is("""
        Build
        ╰▶ Test
        Test
        ├▶ ok: Deploy
        ╰▶ failed: Fix
        """, Pipeline(), 14);

    [Fact]
    public void An_arrow_can_go_back_and_a_box_can_wait_for_itself() => Shown.Is("""
        ╭───╮            ╭────────╮
        │ A ├───────────▶│   B    │
        │   │◀── again ──┤ ↺ wait │
        ╰───╯            ╰────────╯
        """, new FlowChart().Link("A", "B").Link("B", "A", "again").Link("B", "B", "wait"));

    [Fact]
    public void Long_and_wide_texts_keep_the_frames_straight()
    {
        Shown.Is("""
            ╭───────────────────────╮   ╭───╮
            │ A very long name that ├──▶│ B │
            │ has many words in it  │   ╰───╯
            ╰───────────────────────╯
            """, new FlowChart().Link("A very long name that has many words in it", "B"), 40);

        string[] rows = new FlowChart().Link("語言", "👩‍💻 Ann", "給").ToText(40).TrimEnd().Split('\n');
        Assert.All(rows, row => Assert.Equal(26, CharacterWidth.Width(row.TrimEnd())));
    }

    [Fact]
    public void Nothing_and_one_box()
    {
        Shown.Is("(no data)", new FlowChart());
        Shown.Is("╭───────╮\n│ Alone │\n╰───────╯", new FlowChart().Box("Alone"));
    }

    [Fact]
    public void A_box_may_come_before_or_after_its_links()
    {
        string before = new FlowChart().Box("a", "First", Tone.Success).Link("a", "b").ToAnsi(40);
        string after = new FlowChart().Link("a", "b").Box("a", "First", Tone.Success).ToAnsi(40);
        Assert.Equal(before, after);
        Assert.Contains("First", before);
    }

    [Fact]
    public void Down_and_Across_choose_the_direction()
    {
        Assert.True(Pipeline().Down().Measure(80).Height > Pipeline().Measure(80).Height);
        Assert.Equal(Pipeline().ToText(80), Pipeline().Down().Across().ToText(80));
    }

    [Fact]
    public void From_takes_any_objects()
    {
        var steps = new[] { (Id: 1, Next: new[] { 2 }), (Id: 2, Next: []) };
        Assert.Equal(new FlowChart().Link("step 1", "step 2").ToText(60),
            FlowChart.From(steps, s => $"step {s.Id}", s => s.Next.Select(id => $"step {id}")).ToText(60));
    }

    [Theory]
    [InlineData("graph LR\nA --> B", "A", "B")]
    [InlineData("flowchart LR; A[Build] --> B(Test)", "Build", "Test")]
    [InlineData("%% a note\nflowchart LR\n  A[\"Build (fast)\"] ==> B{Test?}", "Build (fast)", "◇ Test?")]
    [InlineData("---\ntitle: The way\n---\nflowchart LR\nA([Build]) -.-> B[[Test]]", "The way", "Test")]
    [InlineData("flowchart LR\nA[Build]:::fast --> B[Test]\nclassDef fast fill:#fff\nclick A \"https://example.com\"", "Build", "Test")]
    [InlineData("flowchart LR\nsubgraph One\nA[Build]\nend\nA --> B[Test]", "Build", "Test")]
    public void Mermaid_is_read(string text, params string[] words)
    {
        string shown = FlowChart.FromMermaid(text).ToText(80);
        Assert.All(words, word => Assert.Contains(word, shown));
        Assert.Contains("▶", shown);
        Assert.DoesNotContain("fast fill", shown);
    }

    [Fact]
    public void Mermaid_and_Link_draw_the_same() =>
        Assert.Equal(Pipeline().ToAnsi(80), FlowChart.FromMermaid("flowchart LR\nBuild --> Test\nTest -->|ok| Deploy\nTest -- failed --> Fix").ToAnsi(80));

    [Fact]
    public void Several_boxes_and_a_chain_stand_in_one_line_of_Mermaid() =>
        Assert.Equal(new FlowChart().Link("A", "C").Link("B", "C").Link("C", "D").ToText(60), FlowChart.FromMermaid("graph LR\nA & B --> C --> D").ToText(60));

    [Theory]
    [InlineData("flowchart LR\nA --> B\nB -->", "Line 3")]
    [InlineData("pie\n\"a\" : 3", "flowchart")]
    [InlineData("", "flowchart")]
    public void A_text_that_is_not_a_flow_chart_says_why(string text, string part) =>
        Assert.Contains(part, Assert.Throws<FormatException>(() => FlowChart.FromMermaid(text)).Message);

    [Fact]
    public void Any_chart_fits_into_any_window()
    {
        var random = new Random(7);
        for (int round = 0; round < 300; round++)
        {
            var chart = new FlowChart();
            int boxes = random.Next(1, 10);
            for (int i = random.Next(0, 14); i >= 0; i--) chart.Link($"n{random.Next(boxes)}", $"n{random.Next(boxes)}", random.Next(3) == 0 ? "label" : "");
            foreach (int width in (int[])[120, 60, 25, 7, 1])
            {
                string text = chart.ToText(width);
                Assert.All(text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, text));
                if (width == 120) Assert.Contains("n", text);
            }
        }
    }

    [Fact]
    public void A_very_big_chart_is_a_list_and_quick()
    {
        var chart = new FlowChart();
        for (int i = 0; i < 1000; i++) chart.Link($"n{i}", $"n{i * 7 % 1000}");
        Assert.StartsWith("n0", chart.ToText(100));
    }

    [Fact]
    public void The_looks_are_different() => Shown.Presets<FlowChartStyle>(typeof(FlowChartStyles), style => Pipeline().Style(style));
}
