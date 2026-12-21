using System.Globalization;

namespace Consolette;

/// <summary>
/// One line of a stack trace. It is read from the text that .NET writes, so it works in trimmed programs too and for
/// errors that came from another computer.
/// </summary>
internal readonly record struct StackLine(string Raw, string Space, string Type, string Method, string Parameters, string File, int Line)
{
    /// <summary>True for a line that nobody wrote: one of <see cref="UI.App"/> between the program and its command, or of the compiler around "await".</summary>
    public bool IsRunner { get; private init; }

    /// <summary>True for a line of this library.</summary>
    public bool IsLibrary { get; private init; }

    /// <summary>True for a line of .NET itself.</summary>
    public bool IsFramework { get; private init; }

    /// <summary>True for a line of the program.</summary>
    public bool IsOwn => !IsFramework && !IsLibrary && !IsRunner;

    /// <summary>The namespace, the type and the method: "Shop.Cart.Pay". A constructor is "new Cart".</summary>
    public string FullName
    {
        get
        {
            if (Type.Length == 0 || Method.StartsWith("new ", StringComparison.Ordinal)) return Method;
            return Space.Length > 0 ? $"{Space}.{Type}.{Method}" : $"{Type}.{Method}";
        }
    }

    /// <summary>Reads one line. What cannot be understood is kept as it is.</summary>
    public static StackLine Parse(string raw)
    {
        // "at Shop.Checkout.Pay(Order order) in /src/Checkout.cs:line 42"
        string text = raw.StartsWith("at ", StringComparison.Ordinal) ? raw[3..] : raw;
        int open = text.IndexOf('('), close = open < 0 ? -1 : Closing(text, open);
        if (close < 0) return new StackLine(raw, string.Empty, string.Empty, text, string.Empty, string.Empty, 0);

        (string file, int number) = Place(text[(close + 1)..]);
        (string space, string type, string method) = Names(text[..open]);
        return new StackLine(raw, space, type, method, text[(open + 1)..close], file, number)
        {
            IsRunner = text[..open].EndsWith(".<Main>", StringComparison.Ordinal)
                || (space == nameof(Consolette) && (type.StartsWith(nameof(CommandRunner), StringComparison.Ordinal) || type.StartsWith(nameof(UiCommand), StringComparison.Ordinal))),
            IsLibrary = space is nameof(Consolette) or "Consolette.Rendering",
            IsFramework = Is(space, "System") || Is(space, "Microsoft") || Is(space, "Internal") || (space.Length == 0 && type.StartsWith("Interop", StringComparison.Ordinal))
                || (type.Length == 0 && method.StartsWith("lambda_method", StringComparison.Ordinal)), // made by .NET while the program runs
        };

        static bool Is(string space, string name) => space == name || (space.StartsWith(name, StringComparison.Ordinal) && space[name.Length] == '.');
    }

    private static int Closing(string text, int open)
    {
        int depth = 0;
        for (int i = open; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')' && --depth == 0) return i;
        }

        return -1;
    }

    /// <summary>Reads " in /src/Checkout.cs:line 42". The word "line" can be in another language.</summary>
    private static (string File, int Line) Place(string text)
    {
        int start = text.IndexOf(" in ", StringComparison.Ordinal), colon = text.LastIndexOf(':');
        if (start < 0) return (string.Empty, 0);
        start += 4;
        int digits = text.Length;
        while (digits > start && char.IsAsciiDigit(text[digits - 1])) digits--;
        bool number = colon > start + 1 && digits > colon && int.TryParse(text.AsSpan(digits), NumberStyles.None, CultureInfo.InvariantCulture, out _);
        return number ? (text[start..colon], int.Parse(text.AsSpan(digits), NumberStyles.None, CultureInfo.InvariantCulture)) : (text[start..], 0);
    }

    /// <summary>
    /// Splits "Shop.Checkout.Pay". The compiler writes strange names for functions without a name:
    /// "Shop.Program.&lt;&gt;c.&lt;Main&gt;b__0_1" is a function inside of "Program.Main".
    /// </summary>
    private static (string Space, string Type, string Method) Names(string name)
    {
        var parts = new List<string>();
        int start = 0, depth = 0;
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (c is '<' or '[') depth++;
            else if (c is '>' or ']') depth--;
            else if (c is '.' or '+' && depth <= 0 && i > start)
            {
                parts.Add(name[start..i]);
                start = i + 1;
                if (start < name.Length && name[start] == '.') i++; // "..ctor"
            }
        }

        parts.Add(name[start..]);
        string method = parts[^1];
        parts.RemoveAt(parts.Count - 1);
        string outer = string.Empty;
        while (parts.Count > 0 && parts[^1].StartsWith('<'))
        {
            if (Source(parts[^1]) is { Length: > 0 } inside) outer = inside; // "<>c" has no name
            parts.RemoveAt(parts.Count - 1);
        }

        string type = parts.Count > 0 ? parts[^1] : string.Empty;
        string space = parts.Count > 1 ? string.Join('.', parts[..^1]) : string.Empty;
        return (space, Generic(type), Plain(method, outer, type));
    }

    private static string Plain(string method, string outer, string type)
    {
        if (method is ".ctor" or ".cctor") return type.Length > 0 ? "new " + Generic(type) : method;
        if (method == "MoveNext" && outer.Length > 0) return outer;
        return Generic(Source(method));
    }

    /// <summary>
    /// The name in the source of a name of the compiler: "&lt;Pay&gt;b__0" is "Pay lambda", "&lt;Pay&gt;g__Check|0_1" is "Check" and
    /// "&lt;Pay&gt;d__4" is "Pay". A program without a Main method has names in names: "&lt;&lt;Main&gt;$&gt;b__0_2".
    /// </summary>
    private static string Source(string name)
    {
        if (!name.StartsWith('<')) return name;
        int depth = 0, end = 0;
        while (end < name.Length)
        {
            if (name[end] == '<') depth++;
            else if (name[end] == '>' && --depth == 0) break;
            end++;
        }

        if (end >= name.Length) return name;
        string around = Source(name[1..end]);
        ReadOnlySpan<char> kind = name.AsSpan(end + 1);
        if (kind.StartsWith("b__")) return around + " lambda";
        if (!kind.StartsWith("g__")) return around;
        int bar = kind.IndexOf('|');
        return bar < 0 ? around : kind[3..bar].ToString(); // a function inside of a method has its own name
    }

    /// <summary>"List`1" is "List", "Read[T]" is "Read&lt;T&gt;".</summary>
    private static string Generic(string name)
    {
        int tick = name.IndexOf('`'), open = name.IndexOf('[');
        if (tick > 0) name = name[..tick] + (open > tick ? name[open..] : string.Empty);
        return name.Replace('[', '<').Replace(']', '>');
    }

    /// <summary>The parameters with C# words: "String name, List`1 items" is "string name, List items".</summary>
    public string ShortParameters()
    {
        if (Parameters.Length == 0) return string.Empty;
        string[] all = Parameters.Split(", ");
        for (int i = 0; i < all.Length; i++)
        {
            int space = all[i].LastIndexOf(' ');
            string type = space < 0 ? all[i] : all[i][..space], name = space < 0 ? string.Empty : all[i][space..];
            int array = type.IndexOf('[');
            string end = array > 0 && type.EndsWith("[]", StringComparison.Ordinal) ? "[]" : string.Empty;
            int tick = type.IndexOf('`');
            string plain = tick > 0 ? type[..tick] : end.Length > 0 ? type[..^2] : type;
            all[i] = TypeNames.Short(plain) + end + name;
        }

        return string.Join(", ", all);
    }
}
