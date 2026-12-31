using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Programs as a page in the browser.</summary>
public static class BrowserExamples
{
    private const string Address = "http://192.168.1.20:8080/#k3VtQ9sYw2Lh7RzXc5BnMa";

    private static void Shop()
    {
        string name = UI.Ask("Your name?");
        string fruit = UI.Select("What do you want?", ["Apple", "Pear", "Plum"]);
        UI.Ok($"One {fruit} for {name}");
    }

    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Played("Browser", "A program as a page", "One line around your program, and it works on a page as in a terminal: keys, mouse, colors and size. Everybody who opens the page gets a run of their own.",
            """
            await UI.Serve(() => Shop.Run());

            static class Shop
            {
                public static void Run()
                {
                    string name = UI.Ask("Your name?");
                    string fruit = UI.Select("What do you want?", ["Apple", "Pear", "Plum"]);
                    UI.Ok($"One {fruit} for {name}");
                }
            }
            """,
            Shop,
            (keys, look) => keys.Look(look).Type("Ann").Look(look).Enter().Look(look).Down().Look(look).Enter(), still: 3),
        Example.Of("Browser", "For phones too", "Only this computer can open the page until you say Network. Then the terminal shows an address with a secret key, and a phone reads it from the picture.",
            () => new Stack(Lines.Ok($"Shop  {Address}"), new QrCode(Address), Lines.Muted("Everybody with this address can come in. What they type is not encrypted, so use it only in a network that you trust."), Lines.Muted("Ctrl+C ends it.")),
            code: """
                await UI.Serve(() => UI.Ok($"Hello {UI.Ask("Your name?")}"), server => server
                    .Network()                              // phones and other computers too
                    .Title("Shop")                          // the name in the tab
                    .Port(8080)                             // or the next one that is free
                    .MaxPeople(20)                          // 100 at the same time
                    .MaxIdle(TimeSpan.FromMinutes(10)));    // one hour without a key
                """),
        Movie.Example("Browser", "When somebody goes", "Who closes the page ends their program: the next question or the next text does it. For work that only waits there is a token.",
            """
            await UI.Serve(async token =>
            {
                UI.Heading("New orders");
                for (int number = 1041; ; number++)
                {
                    await Task.Delay(1000, token); // ends when the page is closed
                    UI.Ok($"Order {number}");
                }
            });
            """,
            wait =>
            {
                UI.Heading("New orders");
                for (int number = 1041; number < 1045; number++)
                {
                    wait(1);
                    UI.Ok($"Order {number}");
                }
            }, still: 1),
        Movie.Played("Browser", "With the mouse", "Rows, tabs, menus and the lines of a window take the mouse as on a website, and every text can be marked and copied. On a phone it is a finger.",
            "await UI.Serve(() => UI.Browse(servers));",
            () => UI.Browse(servers),
            (keys, look) => keys.Look(look).Click(4, 3).Look(look).Click(4, 7).Look(look).Click(4, 0).Look(look).Press(ConsoleKey.Escape), still: 1),
        Example.Of("Browser", "In the terminal too", "The same program for both. Whoever starts it says where they want to see it.",
            () => UI.App("shop", "Sells fruit").Flag("page|p", "Shows it in the browser").Do(_ => { }).Help(),
            code: """
                Action shop = () => UI.Ok($"One {UI.Select("What do you want?", ["Apple", "Pear", "Plum"])}");
                UI.App("shop", "Sells fruit")
                    .Flag("page|p", "Shows it in the browser")
                    .Do(async page =>
                    {
                        if (page) await UI.Serve(shop);
                        else shop();
                    })
                    .Run(["--help"]);
                """),
    ];
}
