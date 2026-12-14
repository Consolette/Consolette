using System.Collections.Frozen;

namespace Consolette;

/// <summary>The words and signs of a programming language.</summary>
internal sealed class Grammar
{
    [Flags]
    public enum Traits
    {
        None = 0,

        /// <summary>"\n" and "\"" inside of a string.</summary>
        Escapes = 1,

        /// <summary>'text' is a string too.</summary>
        SingleQuotes = 2,

        /// <summary>'x' is one character.</summary>
        Characters = 4,

        /// <summary>`text` over several lines.</summary>
        Backticks = 8,

        /// <summary>The code in `${…}` has colors.</summary>
        Templates = 16,

        /// <summary>"""text""" over several lines.</summary>
        TripleQuotes = 32,

        /// <summary>$"…", @"…" and $@"…".</summary>
        CSharpStrings = 64,

        /// <summary>f"…{code}…".</summary>
        PythonStrings = 128,

        /// <summary>r#"…"#, 'lifetime, macro! and #[attribute].</summary>
        Rust = 256,

        /// <summary>@name in front of a function or a class.</summary>
        Decorators = 512,

        /// <summary>#name at the start of a line.</summary>
        Directives = 1024,

        /// <summary>/pattern/ is a string.</summary>
        Patterns = 2048,

        /// <summary>A name with a capital letter is a type.</summary>
        CapitalTypes = 4096,

        /// <summary>'' inside of a string is one quote.</summary>
        DoubledQuotes = 8192,
    }

    public required FrozenSet<string> Keywords { get; init; }
    public FrozenSet<string> Types { get; init; } = FrozenSet<string>.Empty;
    public FrozenSet<string> Literals { get; init; } = FrozenSet<string>.Empty;
    public string LineComment { get; init; } = "//";
    public string BlockStart { get; init; } = "/*";
    public string BlockEnd { get; init; } = "*/";
    public Traits Has { get; init; }

    private static FrozenSet<string> Words(string words, bool anyCase = false) =>
        words.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToFrozenSet(anyCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public static readonly Grammar CSharp = new()
    {
        Keywords = Words("abstract as async await base break case catch checked class const continue default delegate do else enum event " +
            "explicit extern file finally fixed for foreach from get global goto group if implicit in init interface internal into is join let lock " +
            "nameof namespace new not and or operator orderby out override params partial private protected public readonly record ref required " +
            "return sealed select set sizeof stackalloc static struct switch this throw try typeof unchecked unsafe using var virtual volatile when " +
            "where while with yield"),
        Types = Words("bool byte char decimal double dynamic float int long nint nuint object sbyte short string uint ulong ushort void"),
        Literals = Words("true false null"),
        Has = Traits.Escapes | Traits.Characters | Traits.CSharpStrings | Traits.TripleQuotes | Traits.Directives | Traits.CapitalTypes,
    };

    public static readonly Grammar JavaScript = new()
    {
        Keywords = Words("abstract as async await break case catch class const continue debugger declare default delete do else enum export " +
            "extends finally for from function get if implements import in instanceof interface is keyof let namespace new of private protected " +
            "public readonly return satisfies set static super switch this throw try type typeof var void while with yield"),
        Types = Words("any bigint boolean never number object string symbol unknown"),
        Literals = Words("true false null undefined NaN Infinity"),
        Has = Traits.Escapes | Traits.SingleQuotes | Traits.Backticks | Traits.Templates | Traits.Decorators | Traits.Patterns | Traits.CapitalTypes,
    };

    public static readonly Grammar Python = new()
    {
        Keywords = Words("and as assert async await break case class continue def del elif else except finally for from global if import in is " +
            "lambda match nonlocal not or pass raise return try while with yield"),
        Types = Words("bool bytes dict float int list object set str tuple type"),
        Literals = Words("True False None self cls"),
        LineComment = "#",
        BlockStart = "",
        BlockEnd = "",
        Has = Traits.Escapes | Traits.SingleQuotes | Traits.TripleQuotes | Traits.PythonStrings | Traits.Decorators | Traits.CapitalTypes,
    };

    public static readonly Grammar Go = new()
    {
        Keywords = Words("break case chan const continue default defer else fallthrough for func go goto if import interface map package range " +
            "return select struct switch type var"),
        Types = Words("any bool byte comparable complex128 complex64 error float32 float64 int int16 int32 int64 int8 rune string uint uint16 uint32 uint64 uint8 uintptr"),
        Literals = Words("true false nil iota"),
        Has = Traits.Escapes | Traits.Characters | Traits.Backticks,
    };

    public static readonly Grammar Rust = new()
    {
        Keywords = Words("as async await break const continue crate dyn else enum extern fn for if impl in let loop match mod move mut pub ref " +
            "return static struct super trait type unsafe use where while"),
        Types = Words("bool char f32 f64 i128 i16 i32 i64 i8 isize str u128 u16 u32 u64 u8 usize"),
        Literals = Words("true false self Self"),
        Has = Traits.Escapes | Traits.Characters | Traits.Rust | Traits.CapitalTypes,
    };

    public static readonly Grammar Sql = new()
    {
        Keywords = Words("add all alter and any as asc begin between by case cast check column commit constraint create cross database default delete desc distinct drop " +
            "else end except exists explain fetch first for foreign from full function grant group having if in index inner insert intersect into is join key last left " +
            "like limit natural not null offset on only or order outer over partition primary procedure references returning revoke right rollback row " +
            "rows select set table then to top transaction trigger truncate union unique update using values view when where with", anyCase: true),
        Types = Words("bigint bit blob boolean bool char date datetime decimal double float int integer interval json jsonb money numeric nvarchar " +
            "real serial smallint text time timestamp timestamptz tinyint uuid varchar", anyCase: true),
        Literals = Words("true false", anyCase: true),
        LineComment = "--",
        Has = Traits.SingleQuotes | Traits.DoubledQuotes,
    };

    public static readonly Grammar Shell = new()
    {
        Keywords = Words("case do done elif else esac export fi for function if in local readonly return select set shift source then trap unset until while"),
        LineComment = "#",
        BlockStart = "",
        BlockEnd = "",
    };

    public static readonly Grammar PowerShell = new()
    {
        Keywords = Words("begin break catch class continue data do dynamicparam else elseif end enum exit filter finally for foreach from function " +
            "hidden if in param process return static switch throw trap try until using while", anyCase: true),
        LineComment = "#",
        BlockStart = "<#",
        BlockEnd = "#>",
    };
}

/// <summary>The names of the languages, with the short forms that people write.</summary>
internal static class CodeLanguage
{
    public enum Kind { Plain, CSharp, JavaScript, Python, Go, Rust, Sql, Shell, PowerShell, Json, Xml, Yaml, Diff }

    /// <summary>One name for every language, for lists.</summary>
    public static readonly string[] Names =
        ["csharp", "json", "xml", "html", "yaml", "sql", "shell", "powershell", "python", "javascript", "typescript", "go", "rust", "diff", "plain"];

    private static readonly FrozenDictionary<string, Kind> Known = new (Kind Kind, string Names)[]
    {
        (Kind.CSharp, "csharp cs c# csx"),
        (Kind.JavaScript, "javascript js jsx mjs cjs node typescript ts tsx mts cts"),
        (Kind.Python, "python py python3 pyi"),
        (Kind.Go, "go golang"),
        (Kind.Rust, "rust rs"),
        (Kind.Sql, "sql tsql postgres postgresql mysql sqlite psql"),
        (Kind.Shell, "shell sh bash zsh console terminal shellsession"),
        (Kind.PowerShell, "powershell ps1 pwsh ps psm1 psd1"),
        (Kind.Json, "json jsonc json5 jsonl ndjson"),
        (Kind.Xml, "xml html htm xhtml svg xaml axaml csproj props targets slnx config resx razor vue"),
        (Kind.Yaml, "yaml yml"),
        (Kind.Diff, "diff patch"),
    }.SelectMany(known => known.Names.Split(' ').Select(name => (name, known.Kind))).ToFrozenDictionary(k => k.name, k => k.Kind, StringComparer.OrdinalIgnoreCase);

    /// <summary>Finds a language by "csharp", ".cs", "Program.cs" or the first word of "csharp title=x". Unknown names are plain text.</summary>
    public static Kind Find(string? name)
    {
        ReadOnlySpan<char> word = name.AsSpan().Trim();
        int end = word.IndexOfAny(" \t,{:");
        if (end >= 0) word = word[..end];
        var known = Known.GetAlternateLookup<ReadOnlySpan<char>>();
        if (known.TryGetValue(word, out Kind kind)) return kind;
        int dot = word.LastIndexOf('.');
        return dot >= 0 && known.TryGetValue(word[(dot + 1)..], out kind) ? kind : Kind.Plain;
    }
}
