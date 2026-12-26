using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Security;

namespace Consolette;

/// <summary>The files of this computer.</summary>
internal sealed partial class DiskFiles : FileSource
{
    private static readonly EnumerationOptions Everything = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    public static DiskFiles Shared { get; } = new();

    public override PathRules Rules { get; } = OperatingSystem.IsWindows() ? PathRules.Windows : PathRules.Unix;

    public override string Start
    {
        get
        {
            try
            {
                return Environment.CurrentDirectory;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return Home; // the folder of the program was deleted
            }
        }
    }

    public override string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public override bool IsDisk => true;

    public override List<FileItem>? Read(string folder, out string problem)
    {
        problem = string.Empty;
        try
        {
            if (folder.Length == 0) return [.. DriveInfo.GetDrives().Select(drive => new FileItem(drive.Name.TrimEnd('\\')) { IsFolder = true })];
            // The names come from one call of the system. Sizes and times would cost one call for every file, so they are asked later.
            return [.. new FileSystemEnumerable<FileItem>(folder, (ref FileSystemEntry entry) => Item(ref entry), Everything)];
        }
        catch (Exception e) when (e is UnauthorizedAccessException or SecurityException)
        {
            problem = Said("no permission");
        }
        catch (DirectoryNotFoundException)
        {
            problem = Said("there is no such folder");
        }
        catch (IOException)
        {
            problem = Said("it cannot be read");
        }

        return null;
    }

    private static FileItem Item(ref FileSystemEntry entry)
    {
        string name = entry.FileName.ToString();
        bool windows = OperatingSystem.IsWindows(), isHidden = windows ? (entry.Attributes & FileAttributes.Hidden) != 0 : name.StartsWith('.');
        // Asking is quick and never opens the folder. macOS would ask the user for permission when a program opens some of them.
        bool isClosed = !windows && entry.IsDirectory && access(entry.ToFullPath(), ReadAndEnter) != 0;
        return new FileItem(name) { IsFolder = entry.IsDirectory, IsHidden = isHidden, Closed = isClosed ? Said("no permission") : null };
    }

    public override FileFacts Facts(string path, FileItem item)
    {
        try
        {
            FileSystemInfo info = item.IsFolder ? new DirectoryInfo(path) : new FileInfo(path);
            string? link = info.LinkTarget;
            if (link is not null) info = info.ResolveLinkTarget(returnFinalTarget: true) ?? info;
            return info.Exists ? new FileFacts((info as FileInfo)?.Length, info.LastWriteTime, link) : new FileFacts(null, null, link);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new FileFacts(null, null, LinkOf(path));
        }
    }

    public override string? LinkOf(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public override FileItem? Find(string path) =>
        path.Length == 0 || Directory.Exists(path) ? new FileItem(Rules.NameOf(path)) { IsFolder = true }
        : File.Exists(path) && !IsBroken(path) ? new FileItem(Rules.NameOf(path)) : null;

    private bool IsBroken(string path)
    {
        if (LinkOf(path) is null) return false;
        try
        {
            return File.ResolveLinkTarget(path, returnFinalTarget: true) is not { Exists: true };
        }
        catch (IOException)
        {
            return true; // the link leads to itself
        }
    }

    public override string Real(string path)
    {
        // Every part of the path can be a link, and a link can lead to a path with other links.
        for (int round = 0; round < 40; round++)
        {
            string? next = null;
            for (string? at = path; at is { Length: > 0 }; at = Rules.Parent(at))
            {
                if (LinkOf(at) is not { } target) continue;
                next = Rules.Full(Rules.Parent(at) ?? at, target, Home) + path[at.Length..];
                break;
            }

            if (next is null) return path;
            path = next;
        }

        return path;
    }

    private const int ReadAndEnter = 5;

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int access(string path, int how);
}
