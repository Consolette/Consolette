using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>What stands beside the list of files: a picture, the first lines of a text, or the facts about a file.</summary>
internal static class FilePreview
{
    private const int Lines = 12, Bytes = 8 * 1024, LargestPicture = 8 * 1024 * 1024;

    public static UiComponent? Of(FileSource files, string path, FileItem item)
    {
        var (size, changed, link) = files.Facts(path, item);
        if (files.IsDisk && !item.IsFolder && size > 0)
        {
            try
            {
                if (size <= LargestPicture && Path.GetExtension(path).ToLowerInvariant() is ".png" or ".bmp") return Picture.Load(path).MaxHeight(Lines);
                if (Text(path) is { } text) return new CodeBlock(text, Path.GetFileName(path)).Style(CodeStyles.Plain).Shorten();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A broken picture or a file that nobody may read: the facts are still known.
            }
        }

        var facts = new KeyValueList().Add(Said("Kind"), item.IsFolder ? Said("folder") : Path.GetExtension(path) is { Length: > 1 } kind ? kind[1..].ToUpperInvariant() : Said("file"));
        if (link is not null) facts.Add(Said("Link to"), link);
        if (size is { } bytes) facts.Add(Said("Size"), WorkText.Size(bytes));
        if (changed is { } time) facts.Add(Said("Changed"), time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        return facts;
    }

    /// <summary>The first lines, or null when the file is not a text.</summary>
    private static string? Text(string path)
    {
        using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] start = new byte[Bytes];
        int count = file.ReadAtLeast(start, Bytes, throwOnEndOfStream: false);
        if (start.AsSpan(0, count).Contains((byte)0)) return null;
        string text = Encoding.UTF8.GetString(start, 0, count);
        return string.Join('\n', text.Split('\n').Take(Lines));
    }
}
