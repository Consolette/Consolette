using System.Text;

namespace Consolette.Tests;

/// <summary>
/// Two languages that nobody speaks. The library has only English texts, so the tests bring their own: one with a longer word for everything,
/// made from the source, and a small one whose words show which rule was used.
/// </summary>
internal static class TestLanguage
{
    /// <summary>Every text of the library is about a third longer and has accents. What stays English was forgotten.</summary>
    public const string Long = "qaa";

    /// <summary>It counts like many Slavic languages: 1 one, 2 few, 5 many.</summary>
    public const string Small = "uk";

    /// <summary>Texts that no call of <c>Said</c> has: the names of keys, dates and texts that are put together.</summary>
    public static readonly string[] Others =
    [
        "Ctrl", "Shift", "Space", "Home", "End", "PgUp", "PgDn", "arrows", "letter", "Palette", "MMM d",
        "of January, of February, of March, of April, of May, of June, of July, of August, of September, of October, of November, of December",
    ];

    private static readonly string[] Formats = ["MMMM yyyy", "MMM d", "d MMM", "d MMM yyyy", "ddd, d MMM yyyy"];

    private static readonly Dictionary<string, string> Words = new()
    {
        ["move"] = "go",
        ["choose"] = "take",
        ["cancel"] = "stop",
        ["Space"] = "Bar",
        ["and 1 more row"] = "1 one below",
        ["and {0} more rows"] = "{0} {0|one|few|many} below",
        ["Please type a number from {0} to {1}"] = "{1} is the most and {0} the least",
        ["{0} must be from {1} to {2}."] = "{1} to {2} is right for {0}.",
        ["{0} must be from {1} to {2}, not \"{3}\"."] = "\"{3}\" is wrong for {0}, {1} to {2} is right.",
        ["There is no {0} \"{1}\"."] = "\"{1}\" is no {0}.",
        ["Did you mean {0}?"] = "Or {0}?",
        ["Possible: {0}"] = "Ready: {0}",
        ["January, February, March, April, May, June, July, August, September, October, November, December"] = "Month1, Month2, Month3, Month4, Month5, Month6, Month7, Month8, Month9, Month10, Month11, Month12",
        ["of January, of February, of March, of April, of May, of June, of July, of August, of September, of October, of November, of December"] =
            "ofMonth1, ofMonth2, ofMonth3, ofMonth4, ofMonth5, ofMonth6, ofMonth7, ofMonth8, ofMonth9, ofMonth10, ofMonth11, ofMonth12",
        ["Jan, Feb, Mar, Apr, May, Jun, Jul, Aug, Sep, Oct, Nov, Dec"] = "M1, M2, M3, M4, M5, M6, M7, M8, M9, M10, M11, M12",
        ["Mon, Tue, Wed, Thu, Fri, Sat, Sun"] = "D1, D2, D3, D4, D5, D6, D7",
        ["Mo, Tu, We, Th, Fr, Sa, Su"] = "d1, d2, d3, d4, d5, d6, d7",
        ["MMMM yyyy"] = "yyyy, MMMM",
        ["ddd, d MMM yyyy"] = "ddd, d. MMM yyyy.",
        ["yes"] = "si",
        ["no"] = "nope",
        ["on"] = "lit",
        ["today"] = "thisday",
        ["tomorrow"] = "nextday",
        ["yesterday"] = "lastday",
        ["done:"] = "good:",
        ["error:"] = "bad:",
        ["Type a name or a number."] = "A name or a number, please.",
    };

    private static readonly Lazy<Dictionary<string, string>> LongWords = new(() => SaidTexts.All.Keys.Union(Others).ToDictionary(text => text, Longer));

    public static void Use(string language)
    {
        if (language == Small) UI.Words.Add(Small, Words);
        if (language == Long) UI.Words.Add(Long, LongWords.Value);
        UI.Language = language;
    }

    /// <summary>"Please type {0} or more" is "Pléeáasée týypée {0} óor móorée". The values and the formats of dates stay.</summary>
    private static string Longer(string text)
    {
        if (Formats.Contains(text)) return text;
        var said = new StringBuilder(text.Length * 2);
        int depth = 0;
        foreach (char letter in text)
        {
            depth += letter == '{' ? 1 : letter == '}' ? -1 : 0;
            int vowel = depth == 0 ? "aeiouy".IndexOf(letter) : -1;
            if (vowel >= 0) said.Append("áéíóúý"[vowel]);
            said.Append(letter);
        }

        return said.ToString();
    }
}
