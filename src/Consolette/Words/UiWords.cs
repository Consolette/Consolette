using System.Globalization;

namespace Consolette;

/// <summary>
/// The texts that the library itself shows, such as "Please type a number" and "Enter choose". Use it through <c>UI.Words</c>.
/// They are English. The indexer changes one of them, <see cref="Add"/> brings another language and <see cref="UI.Language"/> chooses it.
/// </summary>
public sealed class UiWords
{
    private readonly record struct Known(Dictionary<string, string> Words, Func<long, int> Form);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, string> _own = [];
    private readonly Dictionary<string, Known> _languages = [];

    private string _language = "en";

    internal UiWords()
    {
    }

    /// <summary>The languages that <see cref="UI.Language"/> can choose: "en" and the ones that you added.</summary>
    public IReadOnlyList<string> Languages
    {
        get
        {
            lock (_lock) return ["en", .. _languages.Keys.Where(name => name != "en")];
        }
    }

    /// <summary>
    /// One text of the library, by its English words. Set it to say something else, in every language: <c>UI.Words["move"] = "go"</c>.
    /// Null gives the old text back. It reads the texts that you added for your own program too.
    /// </summary>
    public string? this[string text]
    {
        get => Said(text ?? throw new ArgumentNullException(nameof(text)));
        set
        {
            ArgumentNullException.ThrowIfNull(text);
            lock (_lock)
            {
                if (value is null) _own.Remove(text);
                else _own[text] = Checked(text, value);
                Refresh();
            }
        }
    }

    /// <summary>
    /// Adds a language, or changes words of one that is there: <c>UI.Words.Add("es", new() { ["move"] = "mover" })</c>.
    /// The English text is the key, {0} and {1} stand for values. The word for a number has its forms in the same place:
    /// <c>["and {0} more rows"] = "y {0} {0|fila|filas} más"</c>.
    /// </summary>
    /// <param name="language">The short name of the language, such as "sl" or "de-AT".</param>
    /// <param name="words">The English texts and their translations. A text that is not here stays English.</param>
    /// <param name="form">Which form stands at a number, the first one is 0. Only needed when the library counts wrong in your language.</param>
    public UiWords Add(string language, Dictionary<string, string> words, Func<long, int>? form = null)
    {
        ArgumentNullException.ThrowIfNull(words);
        string name = NameOf(language);
        lock (_lock)
        {
            Known? known = Find(name);
            Dictionary<string, string> all = known is { } old ? new(old.Words) : [];
            foreach ((string text, string said) in words) all[text] = Checked(text, said ?? throw new ArgumentException($"\"{text}\" has no translation.", nameof(words)));
            _languages[name] = new Known(all, form ?? known?.Form ?? PluralForms.Of(name));
            Refresh();
        }

        return this;
    }

    internal string Language
    {
        get => _language;
        set
        {
            lock (_lock)
            {
                _language = NameOf(value);
                Refresh();
            }
        }
    }

    private void Refresh()
    {
        Known? known = WordsOf(_language);
        if (known is null && _own.Count == 0)
        {
            Phrases.Now = null;
            return;
        }

        Dictionary<string, string> words = known?.Words ?? _own;
        if (known is not null && _own.Count > 0)
        {
            words = new(words);
            foreach ((string text, string said) in _own) words[text] = said;
        }

        Phrases.Now = new Phrases(_language, words, known?.Form ?? PluralForms.Of(_language));
    }

    /// <summary>The words of "de-AT" are the ones of "de", with its own ones above them.</summary>
    private Known? WordsOf(string language)
    {
        string wide = BaseOf(language);
        if (Find(language) is not { } own) return Find(wide);
        if (wide == language || Find(wide) is not { } known) return own;
        Dictionary<string, string> words = new(known.Words);
        foreach ((string text, string said) in own.Words) words[text] = said;
        return own with { Words = words };
    }

    private Known? Find(string language) => _languages.TryGetValue(language, out Known known) ? known : null;

    private static string BaseOf(string language) => language.Split('-')[0];

    private static string NameOf(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        return LanguageName.Read(language) ?? throw new ArgumentException($"\"{language}\" is not the name of a language. Use its short name, such as \"sl\" or \"de-AT\".", nameof(language));
    }

    /// <summary>
    /// A translation can leave a value out, but it cannot have one that the English text does not have. A list of names, such
    /// as the months, needs all of them.
    /// </summary>
    private static string Checked(string text, string said)
    {
        int names = text.AsSpan().Count(", ");
        if (names >= 6 && said.AsSpan().Count(", ") != names) throw new ArgumentException($"\"{said}\" needs {names + 1} names with \", \" between them, like \"{text}\".");
        for (int open = said.IndexOf('{'); open >= 0; open = said.IndexOf('{', open + 1))
        {
            int end = said.AsSpan(open).IndexOfAny('}', '|');
            if (end > 0 && int.TryParse(said.AsSpan(open + 1, end - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) && !text.Contains($"{{{number}}}", StringComparison.Ordinal))
                throw new ArgumentException($"The text \"{text}\" has no value {{{number}}}, but its translation \"{said}\" uses it.");
        }

        return said;
    }
}
