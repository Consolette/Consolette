using Consolette.Rendering;

namespace Consolette.Showcase.Catalog;

/// <summary>The texts of the library itself: change one of them, or bring the words of another language.</summary>
public static class LanguageExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Of("Change one word", "The English text is the key. Your word stands in every language. Null brings the old one back.",
            "en", () => new Select<string>("City").Items("London", "Leeds"), [("move", "go"), ("choose", "take it")],
            """
            UI.Words["move"] = "go";
            UI.Words["choose"] = "take it";
            new Select<string>("City").Items("London", "Leeds").Print();
            UI.Words["move"] = UI.Words["choose"] = null;
            """),
        Of("Change a message", "{0} and {1} are the values of the message, and they can stand in another order.",
            "en", () => new NumberBox("Port").Range(1, 100).Type("999").Press(ConsoleKey.Enter), [("Please type a number from {0} to {1}", "A port is between {0} and {1}")],
            """
            UI.Words["Please type a number from {0} to {1}"] = "A port is between {0} and {1}";
            int port = (int)new NumberBox("Port").Range(1, 100).Ask();
            """),
        Of("Add a language", "Texts without a translation stay English. {0} is a value, and {0|fila|filas} is the word for this number. docs/WORDS.md has all texts of the library.",
            "es", () => new Stack(new Select<string>("Ciudad").Items("Madrid", "Sevilla"), Table.From(["Madrid", "Sevilla", "Bilbao"]).Column("Ciudad", name => name).MaxRows(1)).Gap(1), [],
            """
            UI.Words.Add("es", new()
            {
                ["move"] = "mover",
                ["choose"] = "elegir",
                ["cancel"] = "cancelar",
                ["type"] = "escribir",
                ["to filter"] = "para filtrar",
                ["and {0} more rows"] = "y {0} {0|fila|filas} más",
            });
            UI.Language = "es";
            new Stack(
                new Select<string>("Ciudad").Items("Madrid", "Sevilla"),
                Table.From(["Madrid", "Sevilla", "Bilbao"]).Column("Ciudad", name => name).MaxRows(1))
                .Gap(1)
                .Print();
            """),
        Of("The right word for a number", "Some languages have three forms or more. The library knows the rule of the language and chooses the right one.",
            "pl", () => new Columns([.. new[] { 1, 2, 5 }.Select(more => Rows(more + 1))]), [],
            """
            UI.Words.Add("pl", new()
            {
                ["and 1 more row"] = "i jeszcze 1 wiersz",
                ["and {0} more rows"] = "i jeszcze {0} {0|wiersz|wiersze|wierszy}",
            });
            UI.Language = "pl";
            DataTable<int> Rows(int count) => Table.From(Enumerable.Range(1, count)).Column("Numer", n => n).MaxRows(1);
            new Columns(Rows(2), Rows(3), Rows(6)).Print();
            """),
        Of("Words for a screen reader", "UI.Plain says everything with words, and these can be other ones too.",
            "en", () => UI.Record(() => InPlain(() =>
            {
                UI.Ok("Connected");
                UI.Error("db-2 does not answer");
            }), width: 40), [("done:", "good news:"), ("error:", "bad news:")],
            """
            UI.Words["done:"] = "good news:";
            UI.Words["error:"] = "bad news:";
            UI.Plain = true;
            UI.Ok("Connected");
            UI.Error("db-2 does not answer");
            UI.Plain = false;
            """),
    ];

    private static void InPlain(Action report)
    {
        bool before = UI.Plain;
        try
        {
            UI.Plain = true;
            report();
        }
        finally
        {
            UI.Plain = before;
        }
    }

    private static Example Of(string name, string description, string language, Func<UiComponent> build, (string Text, string Said)[] own, string code) =>
        new() { Component = "Languages", Name = name, Description = description, Build = _ => new InLanguage(language, build, own), Code = code };

    private static DataTable<int> Rows(int count) => Table.From(Enumerable.Range(1, count)).Column("Numer", n => n).MaxRows(1);

    private static readonly Dictionary<string, Dictionary<string, string>> Languages = new()
    {
        ["es"] = new()
        {
            ["move"] = "mover",
            ["choose"] = "elegir",
            ["cancel"] = "cancelar",
            ["type"] = "escribir",
            ["to filter"] = "para filtrar",
            ["and {0} more rows"] = "y {0} {0|fila|filas} más",
        },
        ["pl"] = new()
        {
            ["and 1 more row"] = "i jeszcze 1 wiersz",
            ["and {0} more rows"] = "i jeszcze {0} {0|wiersz|wiersze|wierszy}",
        },
    };

    /// <summary>
    /// Draws a component in one language, and what stands around it keeps its own. A program does not need this: it sets
    /// UI.Language once at its beginning.
    /// </summary>
    private sealed class InLanguage(string language, Func<UiComponent> build, (string Text, string Said)[] own) : UiComponent
    {
        private UiComponent? _shown;

        private UiComponent Shown => _shown ??= build(); // a message is in the language of the moment when it was made

        public override (int Width, int Height) Measure(int availableWidth) => Use(() => Shown.Measure(availableWidth));

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) =>
            Use(() => Shown.RenderComponent(buffer, x, y, width, height));

        private T Use<T>(Func<T> draw)
        {
            string before = UI.Language;
            try
            {
                if (Languages.TryGetValue(language, out Dictionary<string, string>? words)) UI.Words.Add(language, words);
                UI.Language = language;
                foreach ((string text, string said) in own) UI.Words[text] = said;
                return draw();
            }
            finally
            {
                foreach ((string text, _) in own) UI.Words[text] = null;
                UI.Language = before;
            }
        }
    }
}
