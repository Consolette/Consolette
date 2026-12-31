using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// The page of docs/FEATURES.md: a table with one line of code for every task. It is a page of text like the others, only its rows know more.
internal sealed partial class SiteWriter
{
    private const string TasksFile = "features.html";

    /// <summary>Puts the mark behind every task that needs the next version, on the page and in its Markdown.</summary>
    /// <returns>True when a task has the mark.</returns>
    private bool MarkTasks(ref string html, ref string text)
    {
        List<(string Task, string Code)> tasks = [.. TasksIn(text).Where(row => _new.IsTask(row.Task, row.Code))];
        foreach (var (task, _) in tasks)
        {
            string cell = $"<tr><td>{SiteMarkdown.Inline(task)}";
            html = html.Replace($"{cell}</td>", $"{cell}{SoonHtml(true)}</td>", StringComparison.Ordinal);
            text = text.Replace($"\n| {task} |", $"\n| {task}{SoonText(true)} |", StringComparison.Ordinal);
        }

        return tasks.Count > 0;
    }

    /// <summary>The rows of the tables: what somebody wants to do, and the code for it. A task that cannot be done has no code.</summary>
    internal static IEnumerable<(string Task, string Code)> TasksIn(string text) => text.Split('\n')
        .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
        .Select(SiteMarkdown.Cells)
        .Where(cells => cells.Length == 3 && cells[1].StartsWith('`'))
        .Select(cells => (cells[0], cells[1].Trim('`')));
}
