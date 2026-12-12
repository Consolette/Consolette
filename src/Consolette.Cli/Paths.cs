using System.Diagnostics;
using System.IO.Enumeration;

namespace Consolette.Cli;

/// <summary>The files or folders below a folder, near ones first.</summary>
internal static class Paths
{
    private const int Most = 50_000;
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(1.5);
    private static readonly string[] Skipped = [".git", "node_modules"];

    /// <summary>
    /// Relative paths. A very large folder is not read to the end: nobody wants to wait for the question.
    /// Links to folders are shown but not followed, so there are no circles.
    /// </summary>
    public static List<string> Below(string start, bool hidden, bool folders, string? only)
    {
        var found = new List<string>();
        var open = new Queue<string>([""]);
        long began = Stopwatch.GetTimestamp();
        while (open.TryDequeue(out string? folder) && found.Count < Most && Stopwatch.GetElapsedTime(began) < Longest)
        {
            FileSystemInfo[] items;
            try
            {
                items = new DirectoryInfo(Path.Combine(start, folder)).GetFileSystemInfos();
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                continue; // no permission, or it is gone in the meantime
            }

            foreach (FileSystemInfo item in items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (!hidden && (item.Name.StartsWith('.') || item.Attributes.HasFlag(FileAttributes.Hidden))) continue;
                string path = Path.Combine(folder, item.Name);
                bool isFolder = item is DirectoryInfo;
                if (isFolder == folders && (only is null || FileSystemName.MatchesSimpleExpression(only, item.Name))) found.Add(path);
                if (isFolder && !Skipped.Contains(item.Name) && item.LinkTarget is null) open.Enqueue(path);
            }
        }

        return found;
    }
}
