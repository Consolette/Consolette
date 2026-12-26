namespace Consolette;

/// <summary>What is known about a file beside its name.</summary>
internal readonly record struct FileFacts(long? Size, DateTime? Changed, string? LinkTo);

/// <summary>Where a <see cref="FilePicker"/> gets its files from: the disk, a list of paths or a function of the program.</summary>
internal abstract class FileSource
{
    public abstract PathRules Rules { get; }

    /// <summary>The folder at the beginning.</summary>
    public abstract string Start { get; }

    /// <summary>The folder that "~" stands for.</summary>
    public virtual string Home => Start;

    /// <summary>True when the paths are the ones of this computer.</summary>
    public virtual bool IsDisk => false;

    /// <summary>What is in a folder, in any order. Null when it cannot be read, and then the problem says why.</summary>
    public abstract List<FileItem>? Read(string folder, out string problem);

    /// <summary>Size, time and the target of a link. One call of the system for every file, so they are asked only for what is visible.</summary>
    public virtual FileFacts Facts(string path, FileItem item) => new(item.Size, item.Changed, item.LinkTo);

    /// <summary>The place a link leads to, or null when the path is not a link.</summary>
    public virtual string? LinkOf(string path) => null;

    /// <summary>The path without links in it. Two paths to the same folder are the same then.</summary>
    public virtual string Real(string path) => path;

    /// <summary>The path as the program knows it.</summary>
    public virtual string Answer(string path) => path;

    /// <summary>One file or folder, or null when it does not exist.</summary>
    public virtual FileItem? Find(string path)
    {
        if (Rules.Parent(path) is not { } folder) return new FileItem(path) { IsFolder = true };
        string name = Rules.NameOf(path);
        return Read(folder, out _)?.Find(item => item.Name == name);
    }
}

/// <summary>Files that are known as a list of paths, for example the content of an archive.</summary>
internal sealed class ListedFiles : FileSource
{
    private readonly Dictionary<string, List<FileItem>> _folders = [];
    private readonly Dictionary<string, string> _names = [];

    public ListedFiles(IEnumerable<FileItem> files)
    {
        List<FileItem> all = [.. files];
        Rules = all.Exists(file => PathRules.StartsWithDrive(file.Name) || file.Name.StartsWith(@"\\", StringComparison.Ordinal)) ? PathRules.Windows : PathRules.Unix;
        _folders[Rules.Top] = [];
        string? common = null;
        foreach (FileItem file in all)
        {
            // "a\b" without any "/" comes from a program on Windows.
            string name = !Rules.HasDrives && !file.Name.Contains('/') ? file.Name.Replace('\\', '/') : file.Name;
            bool isFolder = file.IsFolder || (name.Length > 0 && Rules.IsSign(name[^1]));
            string path = Rules.Full(Rules.Top, name, Rules.Top);
            if (Rules.Parent(path) is not { } folder || !_names.TryAdd(path, file.Name)) continue;
            AddFolder(folder);
            string last = Rules.NameOf(path);
            if (isFolder && !_folders.TryAdd(path, [])) _folders[folder].RemoveAll(other => other.Name == last);
            _folders[folder].Add(file with { Name = last, IsFolder = isFolder, IsHidden = file.IsHidden || last.StartsWith('.') });
            while (common is not null && folder != common && !folder.StartsWith(Rules.Join(common, string.Empty), StringComparison.Ordinal)) common = Rules.Parent(common) ?? Rules.Top;
            common ??= folder;
        }

        // Nobody has to open the folders that hold everything.
        Start = common ?? Rules.Top;
    }

    public override PathRules Rules { get; }

    public override string Start { get; }

    public override List<FileItem>? Read(string folder, out string problem)
    {
        problem = Said("there is no such folder");
        return _folders.TryGetValue(folder, out List<FileItem>? items) ? items : null;
    }

    public override string Answer(string path) => _names.GetValueOrDefault(path, path);

    private void AddFolder(string path)
    {
        if (_folders.ContainsKey(path) || Rules.Parent(path) is not { } above) return;
        AddFolder(above);
        _folders[path] = [];
        _folders[above].Add(new FileItem(Rules.NameOf(path)) { IsFolder = true, IsHidden = Rules.NameOf(path).StartsWith('.') });
    }
}

/// <summary>Files that a function of the program knows, folder by folder.</summary>
internal sealed class AskedFiles(Func<string, IEnumerable<FileItem>?> folder) : FileSource
{
    // The same folder is asked again for checks and for coming back to it, and the function can be slow.
    private (string Folder, List<FileItem>? Items)? _last;

    public override PathRules Rules => PathRules.Unix;

    public override string Start => "/";

    public override List<FileItem>? Read(string path, out string problem)
    {
        problem = Said("there is no such folder");
        if (_last is { } last && last.Folder == path) return last.Items;
        List<FileItem>? items = folder(path) is { } found ? [.. found] : null;
        _last = (path, items);
        return items;
    }
}
