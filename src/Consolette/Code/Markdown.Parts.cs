namespace Consolette;

public sealed partial class Markdown
{
    private MarkdownPictures? _pictures;

    private List<TextBlock> Read()
    {
        lock (_gate) return _blocks ??= MarkdownParser.Read(CodeText.Clean(_text));
    }

    /// <summary>
    /// Shows pictures that lie in this folder and stand alone in a paragraph: PNG and BMP files. Others stay a text with
    /// their name, and nothing is ever loaded from the web.
    /// </summary>
    public Markdown Pictures(string folder = ".")
    {
        ArgumentNullException.ThrowIfNull(folder);
        _pictures = new MarkdownPictures(folder);
        return this;
    }

    /// <summary>The headings of the text as a tree: a table of contents, down to this level.</summary>
    public Tree Contents(int levels = 3)
    {
        var tree = new Tree();
        var open = new List<(int Level, TreeNode Node)>();
        foreach (TextBlock block in Read())
        {
            if (block.Kind != BlockKind.Heading || block.Level > levels) continue;
            string title = string.Concat(block.Text.Select(span => span.Text));
            while (open.Count > 0 && open[^1].Level >= block.Level) open.RemoveAt(open.Count - 1);
            open.Add((block.Level, open.Count == 0 ? tree.Add(title) : open[^1].Node.Add(title)));
        }

        return tree;
    }
}

/// <summary>Loads the pictures of a <see cref="Markdown"/> text from one folder. Every file is read once.</summary>
internal sealed class MarkdownPictures(string folder)
{
    private const int Largest = 8 * 1024 * 1024, Rows = 20;

    private readonly Dictionary<string, Picture?> _loaded = [];

    /// <summary>The rows of a paragraph that is one picture, with its text below. Null when it is something else.</summary>
    public List<Row>? Draw(TextBlock block, int width, UiTheme theme)
    {
        if (block.Text is not [{ Mark: TextMark.Image, Address: { Length: > 0 } address } span] || Find(address) is not { } picture) return null;
        const string lead = "[image: ";
        string about = span.Text.StartsWith(lead, StringComparison.Ordinal) ? span.Text[lead.Length..^1] : string.Empty;
        List<Row> rows = picture.Describe(about.Length > 0 ? about : address).RowsFor(width);
        if (about.Length > 0 && !UI.Plain) rows.AddRange(TextLayout.Wrap(RowKit.Of(about, theme.MutedStyle.Italic()), width));
        return rows;
    }

    private Picture? Find(string address)
    {
        lock (_loaded)
        {
            if (!_loaded.TryGetValue(address, out Picture? picture)) _loaded.Add(address, picture = Load(address));
            return picture;
        }
    }

    /// <summary>
    /// Only paths that begin in the folder. A whole path could point to another computer, and opening it tells
    /// that one who reads the text.
    /// </summary>
    private Picture? Load(string address)
    {
        if (address.Contains(':') || address[0] is '/' or '\\') return null;
        int end = address.AsSpan().IndexOfAny('?', '#');
        string name = Uri.UnescapeDataString(end < 0 ? address : address[..end]);
        if (name.Length == 0 || name.Contains(':') || name[0] is '/' or '\\') return null;
        try
        {
            var file = new FileInfo(Path.Combine(folder, name));
            return file.Exists && file.Length <= Largest && file.Extension.ToLowerInvariant() is ".png" or ".bmp" ? Picture.Load(file.FullName).MaxHeight(Rows) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            return null; // the name of the picture stays in the text
        }
    }
}
