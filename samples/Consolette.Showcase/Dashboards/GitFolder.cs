using System.Diagnostics;
using System.Globalization;
using System.Text;
using Consolette.Playground.Dashboards;

namespace Consolette.Showcase.Dashboards;

/// <summary>Reads the history of the repository in a folder. It asks the program git, which has to be there.</summary>
public sealed class GitFolder(string folder)
{
    private const char Field = '\x1f';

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
        return _commits = [.. Ask(folder, "log", "--since=1.year", $"--pretty=format:%h{Field}%aI{Field}%an{Field}%s").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ToCommit)];
    }

    /// <summary>The files that a commit has changed.</summary>
    public IReadOnlyList<ChangedFile> FilesOf(Commit commit) =>
        [.. Ask(folder, "show", "--numstat", "--pretty=format:", commit.Id).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ToFile).OrderByDescending(file => file.Added + file.Removed)];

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

    private static string Ask(string folder, params string[] words)
    {
        try
        {
            // Names of files as they are: without the option, git writes "r\303\251sum\303\251.md" for a name with other letters.
            var start = new ProcessStartInfo("git", ["-C", folder, "-c", "core.quotepath=off", .. words])
            {
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
                RedirectStandardError = true,
            };
            using Process git = Process.Start(start)!;
            _ = git.StandardError.ReadToEndAsync();
            return git.StandardOutput.ReadToEnd();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return ""; // there is no git
        }
    }
}
