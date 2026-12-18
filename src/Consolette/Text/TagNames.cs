namespace Consolette;

/// <summary>
/// Your own names for tags in texts. Say once what a price looks like, and write <c>&lt;price&gt;</c> everywhere:
/// <code>
/// UI.Tags.Add("price", Tone.Success).Add("brand", "bold orange");
/// UI.Say($"&lt;brand&gt;Shop&lt;/&gt; sells it for &lt;price&gt;{price:money €}&lt;/&gt;");
/// </code>
/// A name can also take the place of one of the library, for example "error". Upper and lower case are the same.
/// </summary>
public sealed class TagNames
{
    // Every change makes a new list, so texts can be read on other threads at the same time.
    private volatile Dictionary<string, Markup.Paint> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();

    internal TagNames()
    {
    }

    /// <summary>A name for a tone. The color follows the theme.</summary>
    public TagNames Add(string name, Tone tone) => Add(name, new Markup.Paint(tone, default, null));

    /// <summary>A name for a style. A color is a style too: <c>.Add("hot", UiColor.Orange)</c>.</summary>
    public TagNames Add(string name, UiStyle style) => Add(name, new Markup.Paint(Tone.Default, style, null));

    /// <summary>A name for other tags: <c>.Add("title", "bold accent")</c>, <c>.Add("magic", "gradient=neon")</c>.</summary>
    public TagNames Add(string name, string tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tags);
        return Markup.TryWords(tags.Trim(), out Markup.Paint paint) ? Add(name, paint)
            : throw new ArgumentException($"\"{tags}\" is not a tag. Use words such as success, bold, dim, orange, #ff8800, \"on blue\" or gradient.", nameof(tags));
    }

    /// <summary>Removes a name. What it was before is back.</summary>
    public TagNames Remove(string name)
    {
        lock (_gate)
        {
            var names = new Dictionary<string, Markup.Paint>(_names, StringComparer.OrdinalIgnoreCase);
            if (names.Remove(name ?? string.Empty)) _names = names;
        }

        return this;
    }

    internal Markup.Paint? Find(string name) => _names.Count > 0 && _names.TryGetValue(name, out Markup.Paint paint) ? paint : null;

    private TagNames Add(string name, Markup.Paint paint)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0 || !char.IsAsciiLetter(name[0]) || name.AsSpan().ContainsAnyExcept(Allowed) || name.Equals("on", StringComparison.OrdinalIgnoreCase) || name.Equals("link", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"\"{name}\" cannot be the name of a tag. Use one word that begins with a letter, with letters, digits, - and _, such as \"price\".", nameof(name));
        lock (_gate) _names = new Dictionary<string, Markup.Paint>(_names, StringComparer.OrdinalIgnoreCase) { [name] = paint };
        return this;
    }

    private static readonly System.Buffers.SearchValues<char> Allowed =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_");
}
