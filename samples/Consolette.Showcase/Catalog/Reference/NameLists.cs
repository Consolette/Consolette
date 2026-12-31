using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>Names that a program can write, and what they give: all pictures, all tags, all keys.</summary>
/// <param name="Page">The page on which the list stands.</param>
/// <param name="Id">Its address on this page.</param>
/// <param name="Title">The heading.</param>
/// <param name="About">What it is, in Markdown.</param>
/// <param name="Wish">What stands in the empty field that looks for a name.</param>
/// <param name="Words">What people type when they look for this list.</param>
/// <param name="Groups">The names.</param>
internal sealed record NameList(string Page, string Id, string Title, string About, string Wish, string[] Words, IReadOnlyList<NameGroup> Groups)
{
    /// <summary>It is what somebody looks for on this page, so it stands at the top.</summary>
    public bool IsFirst { get; init; }

    /// <summary>All names of all groups.</summary>
    public IEnumerable<KnownName> Names => Groups.SelectMany(group => group.Names);
}

/// <summary>Names that belong together.</summary>
internal sealed record NameGroup(string Title, IReadOnlyList<KnownName> Names)
{
    /// <summary>Many small ones stand beside each other, each with its picture or its color. All others have a row of their own.</summary>
    public bool IsWall => Names.All(name => name.IsPicture || name.Color is not null);
}

/// <summary>One name.</summary>
/// <param name="Write">What somebody writes.</param>
/// <param name="Shows">What comes out, or an empty text.</param>
/// <param name="About">More about it, for example other names for the same.</param>
internal sealed record KnownName(string Write, string Shows, string About = "")
{
    /// <summary>The color that has this name.</summary>
    public UiColor? Color { get; init; }

    /// <summary>What it shows is a picture and no text.</summary>
    public bool IsPicture { get; init; }
}

/// <summary>The lists of the library. What the library can say itself is asked from it, and a test reads everything else once more.</summary>
internal static class NameLists
{
    /// <summary>The first picture of every group, in the order of the library.</summary>
    private static readonly (string First, string Title)[] EmojiGroups =
    [
        ("smile", "Faces and people"), ("wave", "Hands"), ("heart", "Hearts"), ("check", "Signs"), ("red_circle", "Circles and squares"), ("arrow_up", "Arrows and buttons"),
        ("star", "Weather and sky"), ("cat", "Animals"), ("tree", "Plants"), ("apple", "Food and drinks"), ("rocket", "Travel and places"), ("computer", "Computers and tools"),
        ("lock", "Locks, bells and mail"), ("package", "Things of an office"), ("clock", "Time"), ("trophy", "Prizes and games"), ("soccer", "Sport and music"),
        ("headphones", "Clothes and the house"), ("flag", "Flags"),
    ];

    private static readonly Lazy<IReadOnlyList<NameList>> Lists = new(() => [Emojis(), Tags(), Formats(), Keys(), Languages(), Words()]);

    /// <summary>All lists.</summary>
    public static IReadOnlyList<NameList> All => Lists.Value;

    /// <summary>The lists of a page.</summary>
    public static IEnumerable<NameList> Of(string page) => All.Where(list => list.Page == page);

    private static NameList Emojis()
    {
        // The library has them in an order that fits together. Its own list "All" is made for finding and has none.
        string[] words = ((string)typeof(Emoji).GetField("Names", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var groups = new List<NameGroup>();
        var names = new List<KnownName>();
        foreach (string[] pair in words.Chunk(2))
        {
            if (Array.Find(EmojiGroups, group => group.First == pair[0]).Title is { } title) groups.Add(new NameGroup(title, names = []));
            int known = names.FindIndex(name => name.Shows == pair[1]);
            if (known >= 0) names[known] = names[known] with { About = names[known].About + (names[known].About.Length == 0 ? "" : " ") + $":{pair[0]}:" };
            else names.Add(new KnownName($":{pair[0]}:", pair[1]) { IsPicture = true });
        }

        int count = groups.Sum(group => group.Names.Count);
        return new NameList("Emoji", "names", $"All {count} emojis", "The name of an emoji stands between two colons, in every text that you print: `UI.Say($\"Ready :rocket:\")`.", "Find an emoji", ["all emojis", "emoji list", "list of emojis", "emoji names", "emoji picker", "smileys"], groups) { IsFirst = true };
    }

    private static NameList Tags() => new("Text", "tags", "All tags", "Several words can stand in one tag: `<bold orange on blue>`. `</>` ends the last one. A word that is not here stays a text, so `List<string>` breaks nothing. Your own names come from `UI.Tags.Add`.", "Find a tag or a color", ["color names", "colors in a text", "all colors", "list of colors", "tag names", "style names"],
    [
        new("What it means",
        [
            new("<accent>", "", "the color that the theme uses for the most important things"), new("<muted>", "", "less important"), new("<success>", "", "it worked, also `<ok>`"), new("<warning>", "", "somebody should look at it, also `<warn>`"),
            new("<error>", "", "it went wrong"), new("<info>", "", "good to know"),
        ]),
        new("How it looks",
        [
            new("<b>", "", "bold, also `<bold>`"), new("<i>", "", "italic, also `<italic>`"), new("<u>", "", "underlined, also `<underline>`"), new("<s>", "", "crossed out, also `<strike>`"),
            new("<dim>", "", "less bright"), new("<reverse>", "", "the color of the text and the one behind it change places"), new("<blink>", "", "not every terminal shows it"),
        ]),
        new("Colors", [.. Colors()]),
        new("Other colors",
        [
            new("<#ff8800>", "", "every color, also short: `<#f80>`"), new("<bold 208>", "", "one of the 256 colors of a terminal, beside another word"),
            new("<on blue>", "", "the color behind the text, with every name of these lists"),
        ]),
        new("Gradients", [new("<gradient>", "", "from color to color, the theme says which"), .. "sunset ocean neon forest fire rainbow traffic".Split(' ').Select(name => new KnownName($"<gradient={name}>", ""))]),
        new("Links", [new("<link=https://example.com>", "", "a click opens the address"), new("<link>", "", "the text itself is the address: `<link>https://example.com</>`")]),
    ]);

    private static IEnumerable<KnownName> Colors() => UiColor.Names.GroupBy(UiColor.Parse).Select(same =>
        new KnownName($"<{same.First()}>", same.Key.ToString(), string.Join(" ", same.Skip(1).Select(name => $"<{name}>"))) { Color = same.Key });

    private static NameList Formats() => new("Text", "formats", "Formats for values", "They stand behind a colon: `UI.Say($\"{size:bytes} in {time:duration}\")`. In a table it is `Format(\"bytes\")`.", "Find a format", ["format strings", "number format", "date format", "file size", "round a number"],
    [
        new("For reading",
        [
            Format("bytes", $"{4_404_019:bytes}", "the size of a file or of a memory"), Format("duration", $"{TimeSpan.FromSeconds(83):duration}", "how long something takes: a `TimeSpan` or a number of seconds"),
            Format("short", $"{12_480:short}", "a large number"), Format("money", $"{1234.5m:money}", "an amount, `UI.Culture` gives the sign"), Format("money €", $"{1234.5m:money €}", "with your sign or a word such as `money CHF`"),
            Format("money $", $"{1234.5m:money $}", "`$`, `£` and `¥` stand before the number"),
        ]),
        new("From .NET",
        [
            Format("N0", $"{1234567.891:N0}", "no decimals"), Format("0.00", $"{41.5:0.00}", "always two decimals"), Format("P1", $"{0.125:P1}", "a share"), Format("000", $"{7:000}", "zeros in front"), Format("X2", $"{255:X2}", "with the letters A to F"),
            Format("yyyy-MM-dd", $"{Evening:yyyy-MM-dd}", "a day"), Format("HH:mm", $"{Evening:HH:mm}", "a time"), Format("dddd", $"{Evening:dddd}", "the name of the day"),
        ]),
    ]);

    private static readonly DateTime Evening = new(2027, 3, 31, 18, 30, 0);

    /// <summary>The library itself writes the value, so what stands here is what a program shows.</summary>
    private static KnownName Format(string format, MarkupText written, string about) => new(format, UI.Markup(written).ToText(60).Trim(), about);

    private static NameList Keys()
    {
        (string Name, string About)[] named =
        [
            ("Enter", "also `Return`"), ("Esc", "also `Escape`"), ("Tab", ""), ("Space", ""), ("Backspace", ""), ("Del", "also `Delete`"), ("Ins", "also `Insert`"), ("Home", ""), ("End", ""), ("PgUp", "also `PageUp`"), ("PgDn", "also `PageDown`"),
            ("↑", "also `Up`"), ("↓", "also `Down`"), ("←", "also `Left`"), ("→", "also `Right`"), ("F1", "up to `F24`"),
        ];
        return new NameList("KeyHelp", "keys", "Names of keys", "These names work everywhere where a key has a name: in `keys.On(\"Ctrl+S\", …)`, in a palette and in `KeyHelp`. Upper and lower case are the same, only one letter alone is exact: `g` and `G` are two keys.", "Find a key", ["all keys", "key names", "list of keys", "function keys", "arrow keys"],
        [
            new("One character", [new("o", "", "what somebody types: a letter, a digit or a sign such as `?`, `/` and `+`")]),
            new("Keys with a name", [.. named.Select(key => new KnownName(key.Name, "", key.About))]),
            new("Together with another key", [new("Ctrl+S", "", "also `Control+S` and `Strg+S`"), new("Alt+Enter", "", "also `Option+Enter`"), new("Shift+Tab", ""), new("Ctrl+Alt+Del", "", "several of them")]),
            new("Several keys for the same", [new("F5 r", "", "with a blank between them")]),
        ]);
    }

    private static NameList Languages()
    {
        // The other names and the endings of files are only in the table inside of the library.
        FieldInfo table = typeof(CodeLanguages).Assembly.GetType("Consolette.CodeLanguage", throwOnError: true)!.GetField("BuiltIn", BindingFlags.NonPublic | BindingFlags.Static)!;
        IEnumerable<string[]> languages = ((Array)table.GetValue(null)!).Cast<ITuple>().Select(language => ((string)language[0]!).Split(' '));
        return new NameList("CodeBlock", "languages", "All languages", "The name is the second parameter: `new CodeBlock(code, \"csharp\")`. The name of a file such as `Program.cs` works too, and an unknown name gives plain text. Add your own with `CodeLanguages.Add`.", "Find a language", ["programming languages", "supported languages", "list of languages"],
            [new("", [.. languages.Select(names => new KnownName(names[0], "", names.Length == 1 ? "" : "also " + string.Join(", ", names.Skip(1).Select(name => $"`{name}`")))), new KnownName("plain", "", "no colors")])]);
    }

    private static NameList Words()
    {
        string[] lines = SiteGenerator.ReadEmbedded("WORDS.md").ReplaceLineEndings("\n").Split('\n');
        IEnumerable<string> texts = lines.SkipWhile(line => line != "```text").Skip(1).TakeWhile(line => line != "```");
        KnownName[] names = [.. texts.Select(text => new KnownName(text, ""))];
        return new NameList("Languages", "texts", $"All {names.Length.ToString(CultureInfo.InvariantCulture)} texts of the library", "Every text that Consolette shows by itself. Give another word with `UI.Words[\"move\"] = \"go\"`, or a whole language with `UI.Words.Add`. `{0}` is a value.", "Find a text", ["all texts", "translation", "strings of the library"], [new("", names)]);
    }
}
