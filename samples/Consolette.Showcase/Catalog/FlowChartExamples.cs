namespace Consolette.Showcase.Catalog;

/// <summary>Boxes and arrows.</summary>
public static class FlowChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("FlowChart", "A way with a branch", "Link takes two names, and the boxes come by themselves. The text on the arrow is optional.",
            () => new FlowChart()
                .Link("Build", "Test")
                .Link("Test", "Deploy", "ok")
                .Link("Test", "Fix", "failed")),
        Example.Of("FlowChart", "A text that others know too", "Reads graph and flowchart of Mermaid, as many README files have them. Markdown shows such blocks by itself.",
            () => FlowChart.FromMermaid("""
                flowchart TD
                  A([Order]) --> B{In stock?}
                  B -->|yes| C[Pack]
                  B -->|no| D[Buy]
                  D --> C
                  C --> E([Send])
                """)),
        Example.Of("FlowChart", "Kinds and colors", "Box gives a box a text, a tone and a kind. It may come before or after the links.",
            () => new FlowChart()
                .Box("Ask", "Paid?", shape: FlowShape.Decision)
                .Box("Send", tone: Tone.Success, shape: FlowShape.End)
                .Box("Remind", tone: Tone.Warning)
                .Link("Order", "Ask")
                .Link("Ask", "Send", "yes")
                .Link("Ask", "Remind", "no")),
        Example.Of("FlowChart", "The way back", "An arrow may go back to a box before, for example for another try.",
            () => new FlowChart()
                .Link("Write", "Review")
                .Link("Review", "Merge", "good")
                .Link("Review", "Write", "change it", Tone.Warning)),
        Example.Of("FlowChart", "From your objects", "From takes a list, the name and the names of the next ones.",
            () => FlowChart.From(
                [
                    (Name: "Plan", Next: new[] { "Design", "Budget" }, Ready: true),
                    (Name: "Design", Next: ["Build"], Ready: true),
                    (Name: "Budget", Next: ["Build"], Ready: false),
                    (Name: "Build", Next: [], Ready: false),
                ], step => step.Name, step => step.Next, step => step.Ready ? Tone.Success : Tone.Default)),
        Example.Of("FlowChart", "From the top to the bottom", "Down fits a long way into a narrow window. Without it the chart turns by itself when there is no room.",
            () => new FlowChart()
                .Link("Browser", "Gateway")
                .Link("Gateway", "Orders")
                .Link("Gateway", "Users")
                .Link("Orders", "Database")
                .Link("Users", "Database")
                .Down()),
        .. Presets.Examples<FlowChartStyle>("FlowChart", typeof(FlowChartStyles),
            style => new FlowChart().Link("Build", "Test").Link("Test", "Deploy", "ok").Link("Test", "Fix", "failed").Style(style)),
    ];
}
