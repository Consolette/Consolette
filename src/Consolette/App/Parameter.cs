namespace Consolette;

internal enum ParameterKind
{
    Argument,
    Option,
    Flag,
    Count,
    Rest,
    Group,
}

internal enum PathKind
{
    None,
    File,
    Folder,
}

/// <summary>One argument, option or flag of a command.</summary>
internal abstract class Parameter
{
    private readonly string _help;

    protected Parameter(ParameterKind kind, string names, string help)
    {
        Kind = kind;
        _help = help;
        // "count|n": long names and letters in one text.
        foreach (string name in names.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string bare = name.TrimStart('-');
            if (bare.Length == 0 || bare.Any(c => char.IsWhiteSpace(c) || c is '=' or '"')) throw new ArgumentException($"\"{names}\" cannot be the name of an option or argument.");
            if (bare.Length == 1 && kind is not (ParameterKind.Argument or ParameterKind.Rest)) Letters.Add(bare[0]);
            else Names.Add(bare);
        }

        if (Names.Count == 0 && Letters.Count == 0 && kind != ParameterKind.Group) throw new ArgumentException("An option or argument needs a name.");
    }

    public ParameterKind Kind { get; }

    public List<string> Names { get; } = [];

    public List<char> Letters { get; } = [];

    public string Help => Says?.Invoke() ?? _help;

    /// <summary>The help of an option of the library, in the language of the moment.</summary>
    public Func<string>? Says { get; init; }

    /// <summary>The title in the help, null for the normal place.</summary>
    public string? Section { get; set; }

    public string Name => Names.Count > 0 ? Names[0] : Letters.Count > 0 ? Letters[0].ToString() : string.Empty;

    /// <summary>How a message calls it.</summary>
    public string Label => Kind == ParameterKind.Group ? Help : Kind is ParameterKind.Argument or ParameterKind.Rest ? $"<{Name}>" : Names.Count > 0 ? "--" + Name : "-" + Name;

    public bool IsNamed => Kind is ParameterKind.Option or ParameterKind.Flag or ParameterKind.Count;

    public bool TakesValue => Kind is ParameterKind.Option;

    /// <summary>Takes several values.</summary>
    public bool IsMany { get; init; }

    public int AtLeast { get; init; }

    /// <summary>True when there is a value for "not given".</summary>
    public bool HasFallback { get; init; }

    public string? Environment { get; set; }

    public bool IsHidden { get; set; }

    public string ValueName { get; set; } = "text";

    /// <summary>The words that are possible or that Tab offers.</summary>
    public Func<IEnumerable<string>>? Choices { get; set; }

    /// <summary>Only the choices are allowed; without this they are only offered.</summary>
    public bool OnlyChoices { get; set; }

    /// <summary>The choices are looked up when they are needed, so they can be other ones a moment later.</summary>
    public bool ChoicesChange { get; set; }

    public PathKind Path { get; set; }

    public bool MustExist { get; set; }

    /// <summary>The option may stand alone: <c>--port</c> and <c>--port=80</c>.</summary>
    public bool MayBeAlone { get; set; }

    /// <summary>What a person is asked when the value is not on the command line. Null: nothing is asked.</summary>
    public StyledLine? Question { get; set; }

    /// <summary>Nobody sees what is typed as the answer to <see cref="Question"/>.</summary>
    public bool IsSecret { get; set; }

    public abstract Type ValueType { get; }

    /// <summary>True when the program reads the word with a function of its own, so nobody else knows how it is written.</summary>
    public abstract bool IsReadByItself { get; }

    /// <summary>The smallest and the largest value that is allowed.</summary>
    public (object? Least, object? Most) Limits { get; protected set; }

    /// <summary>The value for "not given" as a word, empty when it is not worth a word or a secret.</summary>
    public abstract string FallbackText { get; }

    /// <summary>The value for the words that were given. A null word means: the option stood alone.</summary>
    public abstract object? Read(IReadOnlyList<string?> words);

    /// <summary>The value when nothing was given.</summary>
    public abstract object? Fallback { get; }

    /// <summary>
    /// The words for Tab, the help and a question. The function that looks them up is code of the program and can fail, without a network for
    /// example. Then there are none, and typing goes on. The words of a secret stay secret.
    /// </summary>
    public string[] Offered()
    {
        if (IsSecret || Choices is null) return [];
        try
        {
            return [.. Choices().Where(word => !string.IsNullOrEmpty(word))];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>The end of a message: what was typed. Of a secret it says nothing, because an error goes into logs that many people read.</summary>
    public UsageError Needs(string what, string? word) => new(IsSecret ? Said($"{Label} needs {what}.") : Said($"{Label} needs {what}, not \"{word}\"."));

    /// <summary>True when a rule is kept. The exception of a rule can have the value in its text, so for a secret it only means no.</summary>
    public static bool Holds(Func<bool> rule, bool secret)
    {
        try
        {
            return rule();
        }
        catch (Exception e) when (secret && IsAccident(e))
        {
            return false;
        }
    }

    /// <summary>True for an exception that is no message to the user.</summary>
    protected static bool IsAccident(Exception error) => error is not (UiAppException or OperationCanceledException);

    /// <summary>Is this what a user can do wrong when building the command? Found at the first run, not at the first use.</summary>
    public abstract void Validate();
}

internal sealed class Parameter<T> : Parameter
{
    private readonly T? _fallback;
    private readonly Type _word;
    private readonly Func<object?[], T>? _join;
    private readonly List<(Func<T, bool> Ok, Func<string?, string> Problem)> _checks = []; // the problem gets what was typed, or null for a secret
    private readonly Func<IEnumerable<string>>? _enumNames;
    private Func<string, object?>? _parse;
    private T? _alone;

    /// <param name="kind">What it is.</param>
    /// <param name="names">All names.</param>
    /// <param name="help">One sentence.</param>
    /// <param name="fallback">The value when it is not given.</param>
    /// <param name="word">The type of one word, when it is not <typeparamref name="T"/>.</param>
    /// <param name="join">Makes the value from several words.</param>
    public Parameter(ParameterKind kind, string names, string help, T? fallback = default, Type? word = null, Func<object?[], T>? join = null)
        : base(kind, names, help)
    {
        _fallback = fallback;
        _word = word ?? typeof(T);
        _join = join;
        HasFallback = kind == ParameterKind.Option && Nullable.GetUnderlyingType(typeof(T)) is not null; // the type says that the value may be missing
        ValueName = ValueText.NameOf(_word);
        if (ValueText.Choices(_word) is { } names2)
        {
            Choices = _enumNames = () => names2;
            OnlyChoices = true;
        }

        Path = _word == typeof(FileInfo) ? PathKind.File : _word == typeof(DirectoryInfo) ? PathKind.Folder : PathKind.None;
    }

    /// <summary>Makes a value from other parameters (a group of options).</summary>
    public Func<CommandValues, T>? Compute { get; init; }

    public override Type ValueType => _word;

    public override bool IsReadByItself => _parse is not null;

    public override object? Fallback => _fallback;

    public override string FallbackText => HasFallback && !IsSecret && Kind is not (ParameterKind.Flag or ParameterKind.Count) ? ValueText.Write(_fallback) : string.Empty;

    public void Check(Func<T, bool> ok, string message) =>
        _checks.Add((ok, typed => typed is null ? $"{Label} {message}." : Said($"{Label} {message}, not \"{typed}\".")));

    public void Range(T least, T most)
    {
        Limits = (least, most);
        _checks.Add((value => ValueText.IsBetween(value, least, most), typed => NotInRange(least, most, typed)));
    }

    /// <summary>The message is one sentence in every language, so it is made only when somebody has to read it.</summary>
    public string NotInRange(T least, T most, string? typed)
    {
        (string from, string to) = (ValueText.Write(least), ValueText.Write(most));
        return typed is null ? Said($"{Label} must be from {from} to {to}.") : Said($"{Label} must be from {from} to {to}, not \"{typed}\".");
    }

    public void ParseWith(Func<string, T> parse) => _parse = word => parse(word);

    public void Alone(T value)
    {
        MayBeAlone = true;
        _alone = value;
    }

    public override void Validate()
    {
        if (Compute is null && _parse is null && !ValueText.Knows(_word))
            throw new InvalidOperationException(_word.IsArray
                ? $"{Label} takes one value. For several use .{(IsNamed ? "Options" : "Arguments")}<{_word.GetElementType()!.Name}>(…)."
                : $"{Label}: a {_word.Name} cannot be read from a word. Add .ParseWith(text => …) or .OneOf(names with values).");
    }

    public override object? Read(IReadOnlyList<string?> words)
    {
        if (words.Count > 0 && words[^1] is null && _join is null) return _alone;
        T value;
        string shown;
        if (_join is not null)
        {
            object?[] values = [.. words.Select(w => One(w ?? string.Empty))];
            // An own parser gives the whole value for one word: a list with one item or with more.
            if (_parse is not null) values = [.. values.OfType<System.Collections.IEnumerable>().SelectMany(list => list.Cast<object?>())];
            value = _join(values);
            shown = string.Join(", ", words);
        }
        else
        {
            shown = words[^1]!;
            value = (T)One(shown)!;
        }

        foreach (var (ok, problem) in _checks)
            if (!Holds(() => ok(value), IsSecret)) throw new UsageError(problem(IsSecret ? null : shown));
        return value;
    }

    private object? One(string word)
    {
        // An enum also understands its name as it is in C#: DarkBlue and dark-blue.
        if (OnlyChoices && Choices is not null && !(Choices == _enumNames && ValueText.TryRead(_word, word, out _)))
        {
            string[] choices = [.. Choices()];
            word = choices.FirstOrDefault(c => c.Equals(word, StringComparison.OrdinalIgnoreCase))
                ?? throw (IsSecret ? Incorrect() : new UsageError(Said($"{Label} cannot be \"{word}\".") + Nearest.Hint(word, choices), Said($"Possible: {string.Join(", ", choices)}")));
        }

        object? value;
        if (_parse is not null)
        {
            try
            {
                value = _parse(word);
            }
            catch (Exception e) when (IsSecret && IsAccident(e))
            {
                throw Incorrect(); // its text can have the word in it
            }
            catch (Exception e) when (e is FormatException or ArgumentException or OverflowException or KeyNotFoundException)
            {
                throw new UsageError(Said($"{Label} cannot be \"{word}\": {e.Message}"));
            }
        }
        else if (!ValueText.TryRead(_word, word, out value))
        {
            throw Needs(ValueText.Expected(_word), word);
        }

        if (MustExist)
        {
            string path = ValueText.Home(word);
            if (Path == PathKind.Folder ? !Directory.Exists(path) : Path == PathKind.File ? !File.Exists(path) : !File.Exists(path) && !Directory.Exists(path))
                throw new UsageError((Path == PathKind.Folder, IsSecret) switch
                {
                    (true, true) => Said($"{Label}: there is no folder."),
                    (true, false) => Said($"{Label}: there is no folder \"{word}\"."),
                    (false, true) => Said($"{Label}: there is no file."),
                    _ => Said($"{Label}: there is no file \"{word}\"."),
                });
        }

        return value;
    }

    private UsageError Incorrect() => new(Said($"{Label} is not correct."));
}
