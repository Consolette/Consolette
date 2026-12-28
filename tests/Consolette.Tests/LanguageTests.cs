using System.Globalization;
using Consolette.Rendering;
using static Consolette.Wording;

namespace Consolette.Tests;

/// <summary>UI.Language and UI.Words: the texts of the library in other words.</summary>
public sealed class LanguageTests : IDisposable
{
    public void Dispose() => UI.Language = "en";

    // ---------- the texts ----------

    [Fact]
    public void The_source_says_many_texts()
    {
        Assert.InRange(SaidTexts.All.Count, 400, 900);
        foreach (string text in new[] { "move", "choose", "Please type a number", "Password", "{0} of {1}", "and {0} more rows", "find a command", "Working", "Hues" }) Assert.Contains(text, SaidTexts.All.Keys);
    }

    /// <summary>What a translator needs. After a new text in the source: <c>CONSOLETTE_WRITE=1 dotnet test --filter WORDS_md</c>.</summary>
    [Fact]
    public void WORDS_md_has_every_text_of_the_source()
    {
        string file = Path.Combine(SaidTexts.Root, "docs", "WORDS.md");
        const string Start = "```text\n", End = "```\n";
        string page = File.ReadAllText(file).ReplaceLineEndings("\n");
        int from = page.IndexOf(Start, StringComparison.Ordinal) + Start.Length, to = page.IndexOf(End, from, StringComparison.Ordinal);
        string[] texts = [.. SaidTexts.All.Keys.Concat(TestLanguage.Others).Distinct().Order(StringComparer.Ordinal)];
        if (Environment.GetEnvironmentVariable("CONSOLETTE_WRITE") == "1")
        {
            File.WriteAllText(file, page[..from] + string.Concat(texts.Select(text => text + "\n")) + page[to..]);
            return;
        }

        string[] written = page[from..to].Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Nothing(texts.Except(written).Select(text => $"missing: {text}").Concat(written.Except(texts).Select(text => $"left over: {text}")));
        Assert.Equal(texts, written);
    }

    /// <summary>The check above knows only what goes through Said. This one finds what does not: a sentence for a person that would stay English.</summary>
    [Fact]
    public void Every_message_to_a_person_goes_through_Said() => Nothing(SaidTexts.Unsaid(SaidTexts.Folder));

    /// <summary>The message has the whole list, so that nobody has to look for it.</summary>
    private static void Nothing(IEnumerable<string> texts)
    {
        string all = string.Join('\n', texts);
        Assert.True(all.Length == 0, all);
    }

    [Theory]
    [InlineData("en", "--max must be from 1 to 9, not \"50\".", "<size> must be from 1.5 to 2.5, not \"3\".", "--token must be from a to c.")]
    [InlineData(TestLanguage.Small, "\"50\" is wrong for --max, 1 to 9 is right.", "\"3\" is wrong for <size>, 1.5 to 2.5 is right.", "a to c is right for --token.")]
    public void The_message_of_a_range_is_one_sentence(string language, string option, string argument, string secret)
    {
        // Also when the language is chosen after the commands are made.
        UiCommandBase app = UI.App("a", "A").Option("max", "Max", 5).Range(1, 9).Argument("size", "Size", 2.0).Range(1.5, 2.5).Option("token", "Token", "b").AskSecret().Range("a", "c").Do((_, _, _) => { });
        TestLanguage.Use(language);
        Assert.Equal("✗ " + option, app.Test("--max 50").Errors.Split('\n')[0]);
        Assert.Equal("✗ " + argument, app.Test("3").Errors.Split('\n')[0]);
        Assert.Equal("✗ " + secret, app.Test("--token x").Errors.Split('\n')[0]);
    }

    [Fact]
    public void A_name_that_does_not_exist_has_its_message_in_every_language()
    {
        TestLanguage.Use(TestLanguage.Small);
        UiAppException error = UiAppException.Unknown("column", "sise", ["name", "size"]);
        Assert.Equal(("\"sise\" is no column. Or size?", "Ready: name, size"), (error.Message, error.More));
    }

    // ---------- the pictures ----------

    [Fact]
    public void A_question_in_another_language()
    {
        TestLanguage.Use(TestLanguage.Small);
        Shown.Is("""
            ? Fruit
            ❯ Apple
              Pear
              ↑↓ go   Enter take   Esc stop   type to filter
            """, new Select<string>("Fruit").Items("Apple", "Pear"), 80);
        Shown.Is("""
            ? Port (1 to 100)  999
            ✗ 100 is the most and 1 the least
            """, new NumberBox("Port").Range(1, 100).Type("999").Press(ConsoleKey.Enter), 80);
        Assert.Contains("Bar take", Shown.Text(new MultiSelect<string>("Fruit").Items("Apple", "Pear"), 80)); // the names of keys too
    }

    [Theory]
    [InlineData(TestLanguage.Small, 1, "1 one below"), InlineData(TestLanguage.Small, 2, "2 few below"), InlineData(TestLanguage.Small, 5, "5 many below"), InlineData(TestLanguage.Small, 11, "11 many below")]
    [InlineData(TestLanguage.Small, 21, "21 one below"), InlineData(TestLanguage.Small, 1204, "1,204 few below"), InlineData(TestLanguage.Small, 1212, "1,212 many below"), InlineData("en", 2, "and 2 more rows")]
    public void The_word_fits_to_the_number(string language, int more, string text)
    {
        TestLanguage.Use(language);
        var table = new Table("No");
        for (int i = 0; i <= more; i++) table.Row(i);
        Assert.Contains(text, Shown.Text(table.MaxRows(1)).Replace(more.ToString(CultureInfo.InvariantCulture) + " ", more.ToString("#,0", CultureInfo.InvariantCulture) + " "));
    }

    [Fact]
    public void Months_and_days_have_their_names()
    {
        TestLanguage.Use(TestLanguage.Small);
        string month = Shown.Text(new Calendar(2027, 3));
        Assert.Contains("2027, Month3", month);
        Assert.Contains("d1  d2  d3  d4  d5  d6  d7", month);
        Assert.StartsWith("? Day  D4, 11. M3 2027.\n", Shown.Text(new DatePicker("Day").Start(new DateOnly(2027, 3, 11))));
        Assert.Equal("3. ofMonth1", new DateTime(2027, 1, 3).ToString("d. MMMM", Phrases.Now!.Dates));
    }

    [Fact]
    public void The_culture_of_a_program_wins_over_the_language()
    {
        TestLanguage.Use(TestLanguage.Small);
        Assert.Contains("March 2027", Shown.Text(new Calendar(2027, 3).Culture(CultureInfo.InvariantCulture)));
    }

    /// <summary>Every line of keys has its most important keys in 80 columns, and nothing is wider than the window.</summary>
    [Fact]
    public void Longer_keys_fit_into_the_window()
    {
        UiComponent[] questions =
        [
            new Select<string>("A").Items("a", "b"), new MultiSelect<string>("A").Items("a", "b"), new SearchBox<string>("A").Items("a", "b"), new Arrange<string>("A").Items("a", "b"),
            new DatePicker("A"), new TimePicker("A"), new Slider("A"), new Toggle("A"), new Rating("A"), new ColorPicker("A"), new TextArea("A"), new Palette("A").Add("a", () => { }),
            new DataGrid<string>("A", ["a", "b"]), new Dialog("A").Button("Yes").Button("No"),
        ];
        foreach (UiComponent question in questions)
        {
            UI.Language = "en";
            string english = Shown.Text(question, 80).Split('\n')[^1];
            TestLanguage.Use(TestLanguage.Long);
            foreach (int width in new[] { 80, 40, 24, 12 }) Assert.All(Shown.Text(question, width).Split('\n'), row => Assert.InRange(CharacterWidth.Width(row), 0, width));
            string said = Shown.Text(question, 80).Split('\n')[^1];
            Assert.NotEqual(english, said);
            Assert.True(said.Split("   ").Length >= Math.Min(3, english.Split("   ").Length), $"{question.GetType().Name}: {said}");
        }
    }

    [Fact]
    public void Plain_texts_are_translated_too()
    {
        TestLanguage.Use(TestLanguage.Small);
        UI.Plain = true;
        try
        {
            var screen = new MemoryScreen(60, 10);
            screen.Run(() =>
            {
                UI.Ok("Connected");
                UI.Error("No room");
            });
            Film.Shows("""
                good: Connected
                bad: No room
                """, screen);
            Shown.Is("""
                Fruit
                1. Apple
                2. Pear
                A name or a number, please.
                """, new Select<string>("Fruit").Items("Apple", "Pear"));
        }
        finally
        {
            UI.Plain = false;
        }
    }

    // ---------- typed answers ----------

    [Theory]
    [InlineData(TestLanguage.Small, "si", true), InlineData(TestLanguage.Small, "s", true), InlineData(TestLanguage.Small, "NOPE", false), InlineData(TestLanguage.Small, "yes", true)]
    [InlineData(TestLanguage.Small, "n", false), InlineData(TestLanguage.Small, "lit", true), InlineData(TestLanguage.Small, "off", false), InlineData(TestLanguage.Small, "ja", null)]
    [InlineData(TestLanguage.Small, "", null), InlineData("en", "si", null), InlineData("en", "yes", true)]
    public void Yes_and_no_in_both_languages(string language, string typed, bool? answer)
    {
        TestLanguage.Use(language);
        Assert.Equal(answer, Answers.YesOrNo(typed));
    }

    [Theory]
    [InlineData(TestLanguage.Small, "thisday", 0), InlineData(TestLanguage.Small, "nextday", 1), InlineData(TestLanguage.Small, "lastday", -1), InlineData(TestLanguage.Small, "tomorrow", 1)]
    [InlineData(TestLanguage.Small, "15.1.2027", 4), InlineData("en", "tomorrow", 1)]
    public void Days_in_both_languages(string language, string typed, int days)
    {
        TestLanguage.Use(language);
        DateOnly today = new(2027, 1, 11);
        Assert.True(DateText.TryDay(typed, today, today, out DateOnly day));
        Assert.Equal(today.AddDays(days), day);
    }

    /// <summary>A translation can show dates as people write them there, so its examples have to be possible answers.</summary>
    [Fact]
    public void Dates_can_be_typed_with_points()
    {
        TestLanguage.Use(TestLanguage.Small);
        Assert.Equal(new DateOnly(2026, 12, 28), Typed<DateOnly>("28.12.2026"));
        Assert.Equal(new DateOnly(2026, 6, 5), Typed<DateOnly>("5.6.2026"));
        Assert.Equal(new DateTime(2026, 6, 5, 14, 30, 0), Typed<DateTime>("5.6.2026 14:30"));
        Assert.Equal(Typed<DateOnly>("nextday"), Typed<DateOnly>("tomorrow"));
    }

    private static T Typed<T>(string text) where T : IParsable<T>
    {
        Assert.True(Answers.TryParse(text, out T answer, out string problem), problem);
        return answer;
    }

    [Fact]
    public void English_answers_are_read_as_before()
    {
        Assert.Equal(DateOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime).AddDays(1), Typed<DateOnly>("tomorrow"));
        Assert.False(Answers.TryParse("nextday", out DateOnly _, out string problem));
        Assert.Equal("Please type a date like 2026-12-28", problem);
    }

    // ---------- own words ----------

    [Fact]
    public void One_word_can_be_changed()
    {
        try
        {
            UI.Words["move"] = "go";
            Assert.Contains("↑↓ go   Enter choose", Shown.Text(new Select<string>("A").Items("a", "b"), 80));
            Assert.Equal("go", UI.Words["move"]);
            UI.Words["move"] = "walk";
            TestLanguage.Use(TestLanguage.Small);
            Assert.Contains("↑↓ walk   Enter take", Shown.Text(new Select<string>("A").Items("a", "b"), 80));
        }
        finally
        {
            UI.Words["move"] = null;
        }

        Assert.Equal("go", UI.Words["move"]);
        UI.Language = "en";
        Assert.Null(Phrases.Now);
        Assert.Equal("move", UI.Words["move"]);
    }

    [Fact]
    public void A_program_adds_a_language()
    {
        Assert.DoesNotContain("sl", UI.Words.Languages);
        UI.Words.Add("sl", new() { ["move"] = "go", ["and {0} more rows"] = "and {0} {0|one|two|few|many}" });
        Assert.Contains("sl", UI.Words.Languages);
        UI.Language = "sl";
        Assert.Contains("↑↓ go   Enter choose", Shown.Text(new Select<string>("A").Items("a", "b"), 80));
        foreach ((int more, string word) in new[] { (2, "two"), (3, "few"), (5, "many"), (101, "one") }) Assert.Equal($"and {more} {word}", Said($"and {more} more rows"));
        UI.Words.Add("sl", new() { ["choose"] = "take" });
        Assert.Contains("↑↓ go   Enter take", Shown.Text(new Select<string>("A").Items("a", "b"), 80));
    }

    [Fact]
    public void A_wrong_translation_is_found_at_once()
    {
        Assert.Contains("{1}", Assert.Throws<ArgumentException>(() => UI.Words.Add("sk", new() { ["{0} chosen"] = "{1}" })).Message);
        Assert.Throws<ArgumentException>(() => UI.Words["{0} chosen"] = "{2|a|b}");
        Assert.Contains("7 names", Assert.Throws<ArgumentException>(() => UI.Words.Add("sk", new() { ["Mon, Tue, Wed, Thu, Fri, Sat, Sun"] = "Po, Ut" })).Message);
        Assert.Throws<ArgumentException>(() => UI.Language = "my language");
    }

    [Fact]
    public void A_language_nobody_knows_shows_English()
    {
        UI.Language = "xx";
        Assert.Equal("xx", UI.Language);
        Assert.Null(Phrases.Now);
        UI.Language = "en-GB";
        Assert.Equal("move", UI.Words["move"]);
    }

    [Fact]
    public void Austrian_words_stand_above_the_German_ones()
    {
        UI.Words.Add("de", new() { ["cancel"] = "abbrechen", ["January, February, March, April, May, June, July, August, September, October, November, December"] = "Januar, Februar, März, April, Mai, Juni, Juli, August, September, Oktober, November, Dezember" });
        UI.Words.Add("de-AT", new() { ["January, February, March, April, May, June, July, August, September, October, November, December"] = "Jänner, Februar, März, April, Mai, Juni, Juli, August, September, Oktober, November, Dezember" });
        UI.Language = "de-AT";
        Assert.Contains("Jänner 2027", Shown.Text(new Calendar(2027, 1)));
        Assert.Equal("abbrechen", UI.Words["cancel"]);
        UI.Language = "de-CH";
        Assert.Contains("Januar 2027", Shown.Text(new Calendar(2027, 1)));
    }

    [Theory]
    [InlineData("pl_PL.UTF-8", null, "de_DE", "pl-pl"), InlineData(null, "de_AT@euro", "pl_PL", "de-at"), InlineData(null, null, "it", "it"), InlineData("C", null, "pl_PL", "en"), InlineData("", "", "C.UTF-8", "en")]
    public void The_language_of_the_user(string? all, string? messages, string? lang, string language) =>
        Assert.Equal(language, LanguageName.OfUser(name => name switch { "LC_ALL" => all, "LC_MESSAGES" => messages, _ => lang }));

    /// <summary>English writes the text directly: no key, no search, no values in an array.</summary>
    [Fact]
    public void English_costs_nothing_more()
    {
        Assert.Null(Phrases.Now);
        int more = 1204;
        _ = Said($"and {more} more rows");
        _ = string.Create(UI.Culture, $"and {more} more rows");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _ = string.Create(UI.Culture, $"and {more} more rows");
        long plain = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _ = Said($"and {more} more rows");
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, plain);
        string fixedText = "move";
        Assert.Same(fixedText, Said(fixedText));
    }
}
