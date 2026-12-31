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
    private Dictionary<string, Phrases?>? _others; // the words of the people who have a language of their own, only of languages that were added
    private int _changes; // of the words for everybody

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
    /// Null gives the old text back. It reads the texts that you added for your own program too. A program that somebody uses in a page of
    /// <c>UI.Serve</c> sets it for this person alone.
    /// </summary>
    public string? this[string text]
    {
        get => Said(text ?? throw new ArgumentNullException(nameof(text)));
        set
        {
            ArgumentNullException.ThrowIfNull(text);
            if (Visitor.Now is { } person)
            {
                string page = PageText.Words();
                lock (_lock)
                {
                    Put(person.Words ??= []);
                    person.Change = Visitor.Changed;
                }

                if (PageText.Words() != page) TellPage(person);
                return;
            }

            lock (_lock)
            {
                Put(_own);
                Refresh();
            }

            void Put(Dictionary<string, string> own)
            {
                if (value is null) own.Remove(text);
                else own[text] = Checked(text, value);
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
        get => Visitor.Now?.Language ?? _language;
        set
        {
            string name = NameOf(value);
            if (Visitor.Now is { } person)
            {
                lock (_lock) (person.Language, person.Change) = (name, Visitor.Changed);
                TellPage(person);
                return;
            }

            lock (_lock)
            {
                _language = name;
                Refresh();
            }
        }
    }

    /// <summary>
    /// The best one of the languages that a browser names, such as "de-AT,de;q=0.9,en;q=0.8": the first that has words here, else the first.
    /// </summary>
    internal string BestOf(string? wanted)
    {
        string? first = null;
        foreach (string part in (wanted ?? string.Empty).Split(','))
        {
            if (LanguageName.Read(part.Split(';')[0]) is not { } name) continue;
            first ??= name;
            lock (_lock)
            {
                if (BaseOf(name) == "en" || WordsOf(name) is not null) return name;
            }
        }

        return first ?? "en";
    }

    /// <summary>The words for somebody at the other end of a connection, or null for English as it stands in the source.</summary>
    internal Phrases? Of(Visitor person)
    {
        lock (_lock)
        {
            if (person.Change == _changes) return person.Phrases;
            string language = person.Language ?? _language;
            Phrases? words;
            // A browser can name any language. What nobody has added is kept with the person and leaves with them.
            if (person.Words is { Count: > 0 } theirs) words = Make(language, theirs);
            else if (Find(language) is null) words = Make(language);
            else if (!(_others ??= []).TryGetValue(language, out words)) _others[language] = words = Make(language);
            (person.Phrases, person.Change) = (words, _changes);
            return words;
        }
    }

    /// <summary>So many languages are kept for the people at the other end of a connection.</summary>
    internal int Kept
    {
        get
        {
            lock (_lock) return _others?.Count ?? 0;
        }
    }

    /// <summary>A page has some texts of its own, for example on its buttons. They speak as the program does.</summary>
    private static void TellPage(Visitor person) => person.Terminal.TellPage($"\e]777;words;{UI.Language};{PageText.Words()}\e\\");

    private void Refresh()
    {
        _changes++;
        (Phrases.Now, _others) = (Make(_language), null);
    }

    /// <param name="language">The language that has to be spoken.</param>
    /// <param name="theirs">The words that are only for one person. They win over the ones for everybody.</param>
    private Phrases? Make(string language, Dictionary<string, string>? theirs = null)
    {
        Known? known = WordsOf(language);
        if (known is null && _own.Count == 0 && theirs is null) return null;

        Dictionary<string, string> words = known?.Words ?? _own;
        if (_own.Count > 0 || theirs is not null) words = new(words); // other threads read it while the next word comes
        foreach ((string text, string said) in _own) words[text] = said;
        if (theirs is not null) foreach ((string text, string said) in theirs) words[text] = said;
        return new Phrases(language, words, known?.Form ?? PluralForms.Of(language));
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
