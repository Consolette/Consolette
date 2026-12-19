namespace Consolette.Playground;

/// <summary>Every component to try out: <c>Playbook.Open("Table")</c>.</summary>
public static partial class Playbook
{
    private static readonly Play[] All = [.. Texts, .. Data, .. Code, .. Charts, .. Work, .. Input, .. Layout, .. Pictures, .. More];

    /// <summary>The names of the components, in the order of the catalog.</summary>
    public static IReadOnlyList<string> Components { get; } = [.. All.Select(play => play.Component)];

    /// <summary>Begins to play with a component. Throws <see cref="ArgumentException"/> when there is none with this name.</summary>
    public static PlaySession Open(string component) =>
        new(Find(component) ?? throw new ArgumentException($"There is no component \"{component}\".", nameof(component)));

    internal static Play? Find(string component) => All.FirstOrDefault(play => play.Component.Equals(component, StringComparison.OrdinalIgnoreCase));
}
