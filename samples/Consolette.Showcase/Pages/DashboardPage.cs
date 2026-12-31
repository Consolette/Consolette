using System.Diagnostics;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Dashboards;

namespace Consolette.Showcase;

/// <summary>
/// One of the <see cref="LiveDashboard.All"/>: a whole screen that goes on by itself. Its numbers are made up, but where the computer has
/// real ones they are shown as soon as somebody opens the page.
/// </summary>
/// <param name="info">Which one.</param>
/// <param name="real">Begins it with real numbers. Null when there are none.</param>
public sealed class DashboardPage(DashboardInfo info, Func<LiveDashboard?>? real = null) : ShowcasePage
{
    private readonly Stopwatch _clock = new();
    private LiveDashboard? _live;
    private int _second;

    public override string Name => info.Name;
    public override string Title => info.Title;
    public override string Description => info.Description;
    public override string Group => "Dashboards";
    public override bool IsAnimated => true;
    public override bool IsTyping => _live is { IsTyping: true };
    public override bool HandlesEscape => _live is { IsTyping: true } or { IsOpen: true };

    /// <summary>False when other people see the pages, as with <c>--serve</c>. What runs on this computer is not for them, so they get made-up numbers.</summary>
    public static bool ShowsThisComputer { get; set; } = true;

    /// <summary>All of them, for the menu.</summary>
    public static IEnumerable<DashboardPage> All =>
        LiveDashboard.All.Select(info => new DashboardPage(info, info.Name switch { "monitor" => ThisComputerNow, "commits" => ThisRepositoryNow, _ => null }));

    public override void Open()
    {
        if (!ShowsThisComputer || real?.Invoke() is not { } live) return;
        _live = live;
        _clock.Restart();
    }

    public override void HandleKey(ConsoleKeyInfo key) => _live?.Press(key);

    public override UiComponent Draw(int width, int height)
    {
        LiveDashboard live = Now();
        return new Split("page", "keys").Style(SplitStyles.None)
            .Area("keys", area => area.Size(1))
            .Show("page", live.Draw(width, Math.Max(1, height - 1)))
            .Show("keys", Keys(width, [.. live.Keys.Where(key => key.Key != "Esc"), ("t", "theme"), ("Esc", "back"), ("q", "quit")]));
    }

    public override UiComponent Preview(int width, int height) => Now().Draw(width, height);

    /// <summary>The dashboard with the moment of now. Every second is one.</summary>
    private LiveDashboard Now()
    {
        _live ??= info.Start();
        _clock.Start();
        if ((int)_clock.Elapsed.TotalSeconds is var second && second == _second) return _live;
        _second = second;
        _live.Next();
        return _live;
    }

    private static LiveDashboard ThisComputerNow()
    {
        var computer = new ThisComputer();
        return LiveDashboard.Of(new SystemMonitor(ThisComputer.Name, ThisComputer.About), monitor => monitor.Show(computer.Read()), 1);
    }

    private static LiveDashboard? ThisRepositoryNow()
    {
        var git = new GitFolder(Environment.CurrentDirectory);
        if (git.Name is not { } name || git.Read().Count == 0) return null;
        return LiveDashboard.Of(new GitHistory(name, git.Branch, git.ChangesOf), history => history.Show(DateTime.Now, git.Read()), 1);
    }
}
