using Consolette.Playground.Dashboards;

namespace Consolette.Playground;

/// <summary>Every component to try out: <c>Playbook.Open("Table")</c>. The dashboards are there too: <c>Playbook.Open("monitor")</c>.</summary>
public static partial class Playbook
{
    private static readonly Play[] All = [.. Texts, .. Data, .. Code, .. Charts, .. Work, .. Input, .. Layout, .. Pictures, .. More];

    /// <summary>The names of the components, in the order of the catalog.</summary>
    public static IReadOnlyList<string> Components { get; } = [.. All.Select(play => play.Component)];

    /// <summary>
    /// Begins to play with a component, or with one of the <see cref="LiveDashboard.All"/> by its name. Throws <see cref="ArgumentException"/>
    /// when there is none with this name.
    /// </summary>
    public static PlaySession Open(string component) =>
        new(Find(component) ?? (LiveDashboard.Find(component) is { } info ? new DashboardPlay(info) : throw new ArgumentException($"There is no component \"{component}\".", nameof(component))));

    internal static Play? Find(string component) => All.FirstOrDefault(play => play.Component.Equals(component, StringComparison.OrdinalIgnoreCase));

    /// <summary>A dashboard has nothing to choose, and its code is a program of its own.</summary>
    private sealed class DashboardPlay(DashboardInfo info) : Play(info.Name)
    {
        public override string Code(Knobs k) => string.Empty;

        public override Stage Start(Knobs k) => new DashboardStage(info);
    }
}
