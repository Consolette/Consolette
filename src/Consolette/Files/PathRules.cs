namespace Consolette;

/// <summary>
/// How paths are written on Unix and on Windows. Only text, so the rules of Windows can be used and tested on every system.
/// On Windows an empty path stands for the list of the drives.
/// </summary>
internal sealed record PathRules(char Sign, bool HasDrives)
{
    public static PathRules Unix { get; } = new('/', false);

    public static PathRules Windows { get; } = new('\\', true);

    /// <summary>The highest place of all.</summary>
    public string Top => HasDrives ? string.Empty : "/";

    public static bool StartsWithDrive(string path) => path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':';

    public bool IsSign(char c) => c == Sign || c == '/';

    /// <summary>The place after the last sign between two folders, or 0.</summary>
    public int AfterLastSign(string text)
    {
        for (int i = text.Length; i > 0; i--)
        {
            if (IsSign(text[i - 1])) return i;
        }

        return 0;
    }

    public string Join(string folder, string name) =>
        folder.Length == 0 ? (StartsWithDrive(name) && name.Length == 2 ? name + Sign : name)
        : folder[^1] == Sign ? folder + name : folder + Sign + name;

    /// <summary>The folder that holds this one, or null at the top.</summary>
    public string? Parent(string path)
    {
        int root = RootLength(path);
        if (path.Length <= root) return HasDrives && path.Length > 0 ? string.Empty : null;
        int at = path.LastIndexOf(Sign);
        return at < root ? path[..root] : path[..at];
    }

    /// <summary>The last part of a path.</summary>
    public string NameOf(string path)
    {
        string bare = path.TrimEnd(Sign);
        return bare.Length == 0 ? path : bare[(bare.LastIndexOf(Sign) + 1)..];
    }

    /// <summary>The whole path for something that the user typed in this folder: "../a", "~/b", "/c" or "d:\e".</summary>
    public string Full(string folder, string typed, string home)
    {
        if (HasDrives) typed = typed.Replace('/', Sign);
        string at = folder;
        int root = RootLength(typed);
        if (typed == "~" || (typed.StartsWith('~') && IsSign(typed[1]))) (at, typed) = (home, typed[1..]);
        else if (root > 0) (at, typed) = (Rooted(typed[..root]), typed[root..]);
        else if (HasDrives && typed.StartsWith(Sign)) at = folder[..RootLength(folder)];
        foreach (string part in typed.Split(Sign, StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..") at = Parent(at) ?? at;
            else if (part != ".") at = Join(at, part);
        }

        return at;
    }

    private string Rooted(string root) => HasDrives && StartsWithDrive(root) ? char.ToUpperInvariant(root[0]) + ":" + Sign : root;

    /// <summary>The length of "/", "C:\" or "\\server\share".</summary>
    private int RootLength(string path)
    {
        if (!HasDrives) return path.StartsWith('/') ? 1 : 0;
        if (StartsWithDrive(path)) return path.Length > 2 && IsSign(path[2]) ? 3 : 2;
        if (!path.StartsWith(@"\\", StringComparison.Ordinal)) return 0;
        int share = path.IndexOf(Sign, 2);
        if (share < 0) return path.Length;
        int end = path.IndexOf(Sign, share + 1);
        return end < 0 ? path.Length : end;
    }
}
