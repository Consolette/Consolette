using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Reference;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The lists of names on the website: every emoji, tag, format, key, language and text. The library must know what stands there.</summary>
public sealed partial class NameListTests
{
    [GeneratedRegex("`([^`]+)`")] private static partial Regex Code();

    private static NameList List(string id) => NameLists.All.Single(list => list.Id == id);

    /// <summary>The names in the text about a name, such as "also `Return`".</summary>
    private static IEnumerable<string> Also(KnownName name) => name.About.StartsWith("also ", StringComparison.Ordinal) || name.About.Contains(", also ", StringComparison.Ordinal) ? Code().Matches(name.About).Select(match => match.Groups[1].Value) : [];

    [Fact]
    public void Every_emoji_is_there_once_with_all_its_names()
    {
        NameList list = List("names");
        Assert.Equal(Emoji.All.Keys.Order(StringComparer.Ordinal), list.Names.SelectMany(name => name.About.Split(' ', StringSplitOptions.RemoveEmptyEntries).Prepend(name.Write)).Select(name => name.Trim(':')).Order(StringComparer.Ordinal));
        Assert.All(list.Names, name => Assert.Equal(Emoji.Find(name.Write), name.Shows));
        Assert.Equal($"All {list.Names.Count()} emojis", list.Title);
        Assert.Equal(":thumbsup: :+1:", list.Names.Single(name => name.Write == ":thumbs_up:").About);

        // Every group begins with the name that NameLists says, so a new picture cannot move into a wrong one.
        Assert.Equal(["Faces and people", "Hands", "Hearts", "Signs"], list.Groups.Take(4).Select(group => group.Title));
        Assert.Equal(19, list.Groups.Count);
        Assert.Contains(list.Groups.Single(group => group.Title == "Animals").Names, name => name.Write == ":fox:");
        Assert.Contains(list.Groups.Single(group => group.Title == "Flags").Names, name => name.Write == ":checkered_flag:");
    }

    [Fact]
    public void The_library_knows_every_tag()
    {
        foreach (KnownName name in List("tags").Names)
            foreach (string tag in Also(name).Concat(name.Color is null ? [] : name.About.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Prepend(name.Write).Where(tag => !tag.StartsWith("<link>http", StringComparison.Ordinal)))
                Assert.Equal("https://example.com", UI.Markup(tag + "https://example.com</>").PlainText); // an unknown one would stay in the text

        // And the other way round: no color is missing.
        string all = string.Join(' ', List("tags").Names.Select(name => $"{name.Write} {name.About}"));
        Assert.All(UiColor.Names, color => Assert.Contains($"<{color}>", all));
    }

    [Fact]
    public void A_format_shows_what_the_library_writes()
    {
        Dictionary<string, string> formats = List("formats").Names.ToDictionary(name => name.Write, name => name.Shows);
        Assert.Equal("4.4 MB", formats["bytes"]);
        Assert.Equal("1 min 23 s", formats["duration"]);
        Assert.Equal("12.5k", formats["short"]);
        Assert.Equal("1,234.50 €", formats["money €"]);
        Assert.Equal("$1,234.50", formats["money $"]);
        Assert.Equal("2027-03-31", formats["yyyy-MM-dd"]);
    }

    [Fact]
    public void Somebody_can_press_every_key()
    {
        foreach (KnownName name in List("keys").Names)
            foreach (string key in Also(name).Prepend(name.Write))
                Assert.Equal(key, new PaletteCommand("Do it", key, () => { }).Keys); // it throws for a name that is no key
    }

    [Fact]
    public void All_languages_of_code_have_their_other_names()
    {
        Dictionary<string, string> languages = List("languages").Names.ToDictionary(name => name.Write, name => name.About);
        Assert.Empty(languages.Keys.Except(CodeLanguages.All));
        // An example of the showcase adds "harbor", and tests add two more. They are not languages of the library, so the list must not have them.
        Assert.Empty(CodeLanguages.All.Except(languages.Keys).Except(["harbor", "tide", "sharper"]));
        Assert.DoesNotContain("harbor", languages.Keys);
        Assert.Equal("also `cs`, `c#`, `csx`", languages["csharp"]);
        Assert.Equal("", languages["java"]);
    }

    [Fact]
    public void All_texts_of_the_library_are_there()
    {
        NameList list = List("texts");
        Assert.Equal($"All {list.Names.Count()} texts of the library", list.Title);
        Assert.True(list.Names.Count() > 400);
        Assert.Contains(list.Names, name => name.Write == "Did you mean {0}?");
    }

    [Fact]
    public void Every_list_stands_on_a_page_that_exists() => Assert.All(NameLists.All, list => Assert.Contains(list.Page, Catalog.Catalog.Entries.Select(entry => entry.Name)));
}
