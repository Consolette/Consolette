using System.Diagnostics;
using System.Globalization;
using System.Text;
using Consolette.Playground.Dashboards;

namespace Consolette.Showcase.Dashboards;

/// <summary>Reads the history of the repository in a folder. It asks the program git, which has to be there.</summary>
public sealed class GitFolder(string folder)
{
    private const char Field = '\x1f';
    private const int Most = 4000, Longest = 1000; // lines of a commit, and letters of a line. Nobody reads more, and there can be millions

    private string _head = "";
    private IReadOnlyList<Commit> _commits = [];

    /// <summary>The name of the repository, or null when the folder does not belong to one.</summary>
    public string? Name { get; } = Path.GetFileName(Ask(folder, "rev-parse", "--show-toplevel").Trim()) is { Length: > 0 } name ? name : null;

    /// <summary>The branch it stands on.</summary>
    public string Branch { get; } = Ask(folder, "rev-parse", "--abbrev-ref", "HEAD").Trim();

    /// <summary>The commits of the last year, the newest first. They are read again only when there is a new one.</summary>
    public IReadOnlyList<Commit> Read()
    {
        string head = Ask(folder, "rev-parse", "HEAD");
        if (head == _head) return _commits;
        _head = head;
        return _commits = [.. Lines(folder, "log", "--since=1.year", $"--pretty=format:%h{Field}%aI{Field}%an{Field}%s").Where(line => line.Length > 0).Select(ToCommit)];
    }

    /// <summary>What a commit has changed: the files, the largest first, and the lines. A merge shows what it has brought.</summary>
    public Changes ChangesOf(Commit commit) => ToChanges(Lines(folder,
        "show", "--first-parent", "-m", "--numstat", "--patch", "--no-color", "--no-ext-diff", "--src-prefix=a/", "--dst-prefix=b/", "--pretty=format:", commit.Id).Take(Most).Select(line => line.Length > Longest ? line[..Longest] + "…" : line));

    /// <summary>The numbers come first and look like "12	3	src/Table.cs". The lines follow after an empty one.</summary>
    internal static Changes ToChanges(IEnumerable<string> lines)
    {
        string[] all = [.. lines.SkipWhile(line => line.Length == 0)];
        int end = Array.FindIndex(all, line => line.StartsWith("diff --", StringComparison.Ordinal));
        string[] numbers = end < 0 ? all : all[..end];
        return new Changes([.. numbers.Where(line => line.Length > 0).Select(ToFile).OrderByDescending(file => file.Added + file.Removed)], end < 0 ? [] : all[end..]);
    }

    internal static Commit ToCommit(string line)
    {
        string[] parts = line.Split(Field, 4);
        return new Commit(parts[0], DateTimeOffset.Parse(parts[1], CultureInfo.InvariantCulture).LocalDateTime, parts[2], parts[3]);
    }

    /// <summary>"12	3	src/Table.cs", and "-	-	logo.png" for a file that is not a text.</summary>
    internal static ChangedFile ToFile(string line)
    {
        string[] parts = line.Split('\t', 3);
        return new ChangedFile(parts[2], int.TryParse(parts[0], out int added) ? added : 0, int.TryParse(parts[1], out int removed) ? removed : 0);
    }

    private static string Ask(string folder, params string[] words) => string.Join('\n', Lines(folder, words));

    /// <summary>Asks git, line by line. Who has read enough can stop, and git has ended then.</summary>
    private static IEnumerable<string> Lines(string folder, params string[] words)
    {
        // Names of files as they are: without the option, git writes "r\303\251sum\303\251.md" for a name with other letters.
        var start = new ProcessStartInfo("git", ["-C", folder, "-c", "core.quotepath=off", .. words])
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            RedirectStandardError = true,
        };
        using Process? git = Start(start);
        if (git is null) yield break;
        _ = git.StandardError.ReadToEndAsync();
        try
        {
            while (git.StandardOutput.ReadLine() is { } line) yield return line;
        }
        finally
        {
            // It works in the folder until it has ended, and Windows lets nobody move or delete the folder before.
            git.StandardOutput.Close();
            if (!git.WaitForExit(1000)) git.Kill(entireProcessTree: true);
        }
    }

    private static Process? Start(ProcessStartInfo git)
    {
        try
        {
            return Process.Start(git);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // there is no git
        }
    }
}
