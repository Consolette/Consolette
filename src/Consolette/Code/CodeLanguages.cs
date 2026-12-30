using System.Collections.Frozen;

namespace Consolette;

/// <summary>The languages that <see cref="CodeBlock"/>, <see cref="DiffView"/>, <see cref="Markdown"/> and <c>UI.Code</c> show in colors.</summary>
public static class CodeLanguages
{
    /// <summary>
    /// Adds a language of your own, once at the start of the program:
    /// <c>CodeLanguages.Add("hcl tf", l => l.Keywords("resource variable module").Comments("#", "/*", "*/"))</c>. The first name is
    /// for lists, the others are short forms and the endings of files.
    /// </summary>
    public static void Add(string names, Action<CodeLanguageBuilder> words)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(names);
        ArgumentNullException.ThrowIfNull(words);
        var language = new CodeLanguageBuilder();
        words(language);
        CodeLanguage.Add([.. names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(name => name.TrimStart('.'))], language.Make());
    }

    /// <summary>One name for every language, with your own ones.</summary>
    public static IReadOnlyList<string> All => CodeLanguage.Names;

    /// <summary>True when code gets colors in this language. A file name such as "Program.cs" works too.</summary>
    public static bool Has(string language) => CodeLanguage.Find(language) != CodeLanguage.Kind.Plain;
}

/// <summary>
/// Says which words and signs a language has. Numbers, names of functions and strings in double quotes are found without a word from you.
/// </summary>
public sealed class CodeLanguageBuilder
{
    private readonly List<string> _keywords = [], _types = [], _constants = [];
    private Grammar _like = new() { Keywords = [], LineComment = "", BlockStart = "", BlockEnd = "", Has = Grammar.Traits.Escapes | Grammar.Traits.CapitalTypes };
    private Grammar.Traits _strings;
    private (string Line, string Open, string Close)? _comments;
    private char? _variable;
    private bool _anyCase;

    internal CodeLanguageBuilder()
    {
    }

    /// <summary>Starts with everything of a known language: <c>l.Like("csharp").Keywords("page")</c>.</summary>
    public CodeLanguageBuilder Like(string language)
    {
        CodeLanguage.Kind kind = CodeLanguage.Find(language);
        if (kind.Reader != CodeLanguage.Reader.Code) throw new ArgumentException($"\"{language}\" is not a language with words, such as csharp, go or sql.", nameof(language));
        _like = kind.Words;
        return this;
    }

    /// <summary>Adds the words of the language. One text can have many of them: <c>.Keywords("if else for")</c>.</summary>
    public CodeLanguageBuilder Keywords(params string[] words) => Put(_keywords, words);

    /// <summary>Adds the names of types, for example <c>.Types("int string")</c>. Names with a capital letter are found without it.</summary>
    public CodeLanguageBuilder Types(params string[] words) => Put(_types, words);

    /// <summary>Adds words that are values, for example <c>.Constants("true false null")</c>.</summary>
    public CodeLanguageBuilder Constants(params string[] words) => Put(_constants, words);

    /// <summary>The signs of comments: up to the end of the line, and between two signs: <c>.Comments("//", "/*", "*/")</c>.</summary>
    public CodeLanguageBuilder Comments(string line, string open = "", string close = "")
    {
        _comments = (line ?? "", open ?? "", close ?? "");
        if (_comments.Value.Open.Length > 0 != _comments.Value.Close.Length > 0) throw new ArgumentException("A comment over several lines needs a sign for its start and one for its end.", nameof(close));
        return this;
    }

    /// <summary>The other quotes of strings beside ": <c>.Strings("'")</c>. A string in ` can have several lines.</summary>
    public CodeLanguageBuilder Strings(string quotes)
    {
        ArgumentNullException.ThrowIfNull(quotes);
        foreach (char quote in quotes)
        {
            _strings |= quote switch
            {
                '\'' => Grammar.Traits.SingleQuotes,
                '`' => Grammar.Traits.Backticks,
                '"' => Grammar.Traits.None,
                _ => throw new ArgumentException($"A string can be between \" ' or `, and not between {quote}.", nameof(quotes)),
            };
        }

        return this;
    }

    /// <summary>The sign before the name of a variable: <c>.Variables('$')</c>.</summary>
    public CodeLanguageBuilder Variables(char sign)
    {
        _variable = sign;
        return this;
    }

    /// <summary>IF, If and if are the same word.</summary>
    public CodeLanguageBuilder IgnoreCase()
    {
        _anyCase = true;
        return this;
    }

    private CodeLanguageBuilder Put(List<string> list, string[] words)
    {
        ArgumentNullException.ThrowIfNull(words);
        foreach (string word in words) list.AddRange(word.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return this;
    }

    internal Grammar Make()
    {
        (string line, string open, string close) = _comments ?? (_like.LineComment, _like.BlockStart, _like.BlockEnd);
        return new Grammar
        {
            Keywords = All(_like.Keywords, _keywords),
            Types = All(_like.Types, _types),
            Literals = All(_like.Literals, _constants),
            LineComment = line,
            BlockStart = open,
            BlockEnd = close,
            OtherComment = _comments is null ? _like.OtherComment : "",
            VariableSign = _variable ?? _like.VariableSign,
            Has = _like.Has | _strings,
        };
    }

    private FrozenSet<string> All(FrozenSet<string> known, List<string> own) =>
        known.Concat(own).ToFrozenSet(_anyCase ? StringComparer.OrdinalIgnoreCase : own.Count == 0 || known.Count > 0 ? known.Comparer : StringComparer.Ordinal);
}
