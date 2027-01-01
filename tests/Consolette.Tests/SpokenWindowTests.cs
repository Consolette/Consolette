namespace Consolette.Tests;

/// <summary>A window in <see cref="UI.Plain"/> says where the user is, and after a key only what is new. In a talk <c>[Down]</c> is a key.</summary>
public sealed class SpokenWindowTests : IDisposable
{
    private static readonly string[] Three = ["London", "Leeds", "York"];

    public SpokenWindowTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;

    private sealed record Server(string Name, string Town, double Load);

    private static DataGrid<Server> Servers() => new DataGrid<Server>([new("api-1", "London", 41.5), new("api-2", "Leeds", 12), new("db-1", "York", 88.2)])
        .Column("Name", s => s.Name).Column("Town", s => s.Town).Column("Load", s => s.Load);

    private static Tree Files() => new Tree("shop").Add("src", x => { x.Add("App.cs"); x.Add("Text.cs"); }).Add("tests", x => x.Add("One.cs")).Add("README.md", _ => { });

    /// <summary>Twelve methods of five rows, so many rows have the same text.</summary>
    private static string Code => string.Join('\n', Enumerable.Range(0, 60).Select(i => (i % 5) switch { 0 => $"void Work{i / 5 + 1}()", 1 => "{", 4 => "}", _ => $"    Step({i});" }));

    private const string Book = """
        # First

        Hello there.

        ## Second

        More of it.

        ## Third

        The end.
        """;


    [Fact]
    public void A_list_says_the_item_that_the_user_comes_to() => Heard.Is("""
        Town
        > London
        Leeds
        York
        up/down: move, type: to filter
        ?: all keys, q: close
        [Down]
        > Leeds
        [Down]
        > York
        [Down]
        [Up]
        > Leeds
        [Home]
        > London
        """, new Select<string>("Town").Items(Three));

    [Fact]
    public void A_filter_says_what_is_left() => Heard.Is("""
        Town
        > London
        Leeds
        York
        up/down: move, type: to filter
        ?: all keys, q: close
        ["L"]
        Town: L
        2 of 3
        up/down: move, type: to filter, Esc: show all
        F1: all keys
        ["e"]
        Town: Le
        > Leeds
        1 of 3
        [Backspace]
        Town: L
        > London
        2 of 3
        [Esc]
        Town
        York
        up/down: move, type: to filter
        ?: all keys, q: close
        """, new Select<string>("Town").Items(Three));

    [Fact]
    public void A_long_list_is_read_page_by_page() => Heard.Is("""
        Number
        > 1
        2
        3
        4
        5
        6
        7
        8
        9
        10
        11
        12
        13
        14
        15
        16
        17
        18
        19
        20
        80 more below
        up/down: move, type: to filter
        ?: all keys, q: close
        [Down]
        > 2
        [PgDn]
        20 more above
        21
        > 22
        23
        24
        25
        26
        27
        28
        29
        30
        31
        32
        33
        34
        35
        36
        37
        38
        39
        40
        60 more below
        [End]
        80 more above
        81
        82
        83
        84
        85
        86
        87
        88
        89
        90
        91
        92
        93
        94
        95
        96
        97
        98
        99
        > 100
        [Home]
        > 1
        2
        3
        4
        5
        6
        7
        8
        9
        10
        11
        12
        13
        14
        15
        16
        17
        18
        19
        20
        80 more below
        """, new Select<int>("Number").Items(Enumerable.Range(1, 100)));

    [Fact]
    public void A_chosen_item_says_it() => Heard.Is("""
        Towns
        > London
        Leeds
        York
        Space: choose, up/down: move, Ctrl+A: all, type: to filter
        ?: all keys, q: close
        [Space]
        > London, chosen
        [Down]
        > Leeds
        [Space]
        > Leeds, chosen
        [Space]
        > Leeds
        """, new MultiSelect<string>("Towns").Items(Three));

    [Fact]
    public void A_switch_in_a_list_says_what_it_is() => Heard.Is("""
        Options
        > Mail, off
        Log, off
        Space: switch, up/down: move, Ctrl+A: all, type: to filter
        ?: all keys, q: close
        [Space]
        > Mail, on
        [Down]
        > Log, off
        [Space]
        > Log, on
        """, new Toggles("Options").Items("Mail", "Log"));

    [Fact]
    public void An_item_that_moves_says_its_place() => Heard.Is("""
        Order
        > 1. London
        2. Leeds
        3. York
        up/down: move, Space: take, type: to filter
        ?: all keys, q: close
        [Space]
        > 1. London, taken
        up/down: move, Space: put down
        [Down]
        1. Leeds
        > 2. London, taken
        [Space]
        > 2. London
        up/down: move, Space: take, type: to filter
        """, new Arrange<string>("Order").Items(Three));

    [Fact]
    public void An_item_with_items_below_says_whether_it_is_open() => Heard.Is("""
        File
        > src, closed
        README.md
        up/down: move, right: open, left: close, type: to filter
        ?: all keys, q: close
        [Right]
        > src
          App.cs
          Text.cs
        [Down]
        >   App.cs
        [Left]
        > src
        [Left]
        > src, closed
        """, new Select<string>("File").Children(name => name == "src" ? ["App.cs", "Text.cs"] : []).Items("src", "README.md").Folded());

    [Fact]
    public void A_list_without_items_says_it() => Heard.Is("""
        Town
        nothing to choose
        up/down: move, type: to filter
        ?: all keys, q: close
        [Down]
        """, new Select<string>("Town").Items([]));

    [Fact]
    public void A_text_of_several_rows_is_said_as_a_whole() => Heard.Is("""
        Town
        > London
        Leeds
        York
        up/down: move, type:
        to filter
        ?: all keys, q:
        close
        [Down]
        > Leeds
        ["L"]
        Town: L
        > London
        2 of 3
        up/down: move, type:
        to filter, Esc: show
        all
        F1: all keys
        [Esc]
        Town
        York
        up/down: move, type:
        to filter
        ?: all keys, q:
        close
        """, new Select<string>("Town").Items(Three), width: 20);

    [Fact]
    public void A_grid_says_the_row_and_how_it_is_sorted() => Heard.Is("""
        > api-1, Town: London, Load: 41.5
        api-2, Town: Leeds, Load: 12.0
        db-1, Town: York, Load: 88.2
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        [Down]
        > api-2, Town: Leeds, Load: 12.0
        [Ctrl+S]
        > api-1, Town: London, Load: 41.5
        sorted by Name up
        [Ctrl+S]
        > db-1, Town: York, Load: 88.2
        api-2, Town: Leeds, Load: 12.0
        api-1, Town: London, Load: 41.5
        sorted by Name down
        [Home]
        """, Servers());

    [Fact]
    public void A_grid_says_which_rows_are_marked() => Heard.Is("""
        > api-1, Town: London, Load: 41.5
        api-2, Town: Leeds, Load: 12.0
        db-1, Town: York, Load: 88.2
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        [Shift+Down]
        api-1, Town: London, Load: 41.5, marked
        > api-2, Town: Leeds, Load: 12.0, marked
        2 marked
        Ctrl+C: copy
        [Shift+Down]
        > db-1, Town: York, Load: 88.2, marked
        3 marked
        [Up]
        api-1, Town: London, Load: 41.5
        > api-2, Town: Leeds, Load: 12.0
        db-1, Town: York, Load: 88.2
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        """, Servers());

    [Fact]
    public void The_head_of_a_grid_says_the_column() => Heard.Is("""
        > api-1, Town: London, Load: 41.5
        api-2, Town: Leeds, Load: 12.0
        db-1, Town: York, Load: 88.2
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        [Up]
        > sort by Name
        Enter: sort by Name, left/right: column, down: back, Shift+up/down: mark
        [Right]
        > sort by Town
        Enter: sort by Town, left/right: column, down: back, Shift+up/down: mark
        [Enter]
        api-1, Town: London, Load: 41.5
        sorted by Town up
        [Down]
        > api-2, Town: Leeds, Load: 12.0
        type: to filter, Ctrl+S: sort by Town, Shift+up/down: mark
        """, Servers());

    [Fact]
    public void The_details_of_a_row_come_with_it() => Heard.Is("""
        > api-1, Town: London, Load: 41.5
        api-2, Town: Leeds, Load: 12.0
        db-1, Town: York, Load: 88.2

        Details
        Town:  London
        Owner: Ann
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        [Down]
        > api-2, Town: Leeds, Load: 12.0
        Town:  Leeds
        [Ctrl+D]
        > api-2, Town: Leeds, Load: 12.0
        [Up]
        > api-1, Town: London, Load: 41.5
        """, Servers().Details(s => new KeyValueList().Add("Town", s.Town).Add("Owner", "Ann")));

    [Fact]
    public void A_grid_without_rows_says_it() => Heard.Is("""
        no data
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        [Down]
        ["x"]
        filter: x, 0 of 0
        Esc: show all, up/down: move, Shift+up/down: mark
        F1: all keys
        [Esc]
        type: to filter, Ctrl+S: sort by Name, Shift+up/down: mark
        ?: all keys, q: close
        """, new DataGrid<Server>([]).Column("Name", s => s.Name));

    [Fact]
    public void A_tree_says_what_is_in_a_closed_group() => Heard.Is("""
        > shop
          src
            App.cs
            Text.cs
          tests
            One.cs
          README.md
        right: open, left: close, +: open all, -: close all, *: open all below
        ?: all keys, q: close
        [Down]
        >   src
        [Left]
        >   src, closed, 2 inside
        [Down]
        >   tests
        [Right]
        >     One.cs
        ["-"]
        >   tests, closed, 1 inside
        """, Files());

    [Fact]
    public void Data_say_what_is_in_them() => Heard.Is("""
        > 3 values
          id: 7
          customer: 1 value
            name: "Ann"
          towns: 3 items
            [0]: "York"
            [1]: "Leeds"
            ... 1 more
        right: open, left: close, +: open all, -: close all, *: open all below
        ?: all keys, q: close
        [Down]
        >   id: 7
        [Down]
        >   customer: 1 value
        [Left]
        >   customer: closed, 1 value
        [End]
        >     ... 1 more
        Enter: show more, left: up, +: open all, -: close all
        [Enter]
        >   towns: ["York", "Leeds", "Durham"]
        right: open, left: close, +: open all, -: close all, *: open all below
        """, JsonView.From("""{ "id": 7, "customer": { "name": "Ann" }, "towns": ["York", "Leeds", "Durham"] }""").MaxItems(2));

    [Fact]
    public void A_part_that_opens_says_it() => Heard.Is("""
        > Network, closed
        Sound, closed
        up/down: move, right: open, left: close
        ?: all keys, q: close
        [Enter]
        > Network
          Address:
        Tab: next part, ?: all keys, q: close
        [Tab]
        >   Address:
        Tab: next part, F1: all keys, Esc: close
        ["10"]
        >   Address: 1
        >   Address: 10
        [Tab]
        > Network
        up/down: move, right: open, left: close
        Tab: next part, ?: all keys, q: close
        [Down]
        > Sound, closed
        [Enter]
        > Sound
          Volume 5
        """, new Accordion().Add("Network", new TextBox("Address")).Add("Sound", "Volume 5"));

    [Fact]
    public void Tabs_say_which_one_is_open() => Heard.Is("""
        > One (open), Two

        Name:
        left/right: tab
        Tab: next part, ?: all keys, q: close
        [Right]
        One, Two (open)

        Nothing here
        ?: all keys, q: close
        [Left]
        > One (open), Two

        Name:
        Tab: next part, ?: all keys, q: close
        [Tab]
        > Name:
        Tab: next part, F1: all keys, Esc: close
        ["A"]
        > Name: A
        """, new TabBar().Add("One", new TextBox("Name")).Add("Two", "Nothing here"));

    [Fact]
    public void A_text_is_read_page_by_page_without_holes() => Heard.Is("""
        Work.cs
        void Work1()
        {
            Step(2);
            Step(3);
        }
        void Work2()
        {
            Step(7);
            Step(8);
        }
        void Work3()
        {
            Step(12);
            Step(13);
        }
        void Work4()
        {
            Step(17);
            Step(18);
        }
        page 1 of 3
        Space: next page, /: search
        ?: all keys, q: close
        [Space]
        void Work5()
        {
            Step(22);
            Step(23);
        }
        void Work6()
        {
            Step(27);
            Step(28);
        }
        void Work7()
        {
            Step(32);
            Step(33);
        }
        void Work8()
        {
            Step(37);
            Step(38);
        }
        page 2 of 3
        [Down]
        void Work9()
        [Up]
        void Work5()
        [End]
        void Work9()
        {
            Step(42);
            Step(43);
        }
        void Work10()
        {
            Step(47);
            Step(48);
        }
        void Work11()
        {
            Step(52);
            Step(53);
        }
        void Work12()
        {
            Step(57);
            Step(58);
        }
        page 3 of 3
        Home: start, /: search
        [Home]
        void Work1()
        {
            Step(2);
            Step(3);
        }
        void Work2()
        {
            Step(7);
            Step(8);
        }
        void Work3()
        {
            Step(12);
            Step(13);
        }
        void Work4()
        {
            Step(17);
            Step(18);
        }
        page 1 of 3
        Space: next page, /: search
        """, new Pager(Code).Title("Work.cs"));

    [Fact]
    public void A_search_says_the_row_that_it_finds() => Heard.Is("""
        One
        Two
        Three
        Two again
        /: search
        ?: all keys, q: close
        ["/"]
        search:
        Enter: go there, Esc: back
        F1: all keys
        ["Two"]
        > Two
        search: T, 1 of 3
        search: Tw, 1 of 2
        search: Two, 1 of 2
        [Enter]
        > Two
        "Two", 1 of 2
        n: next, N: previous, Esc: end search
        ?: all keys, q: close
        ["n"]
        > Two again
        "Two", 2 of 2
        ["n"]
        > Two
        "Two", 1 of 2
        [Esc]
        /: search
        """, new Pager("One\nTwo\nThree\nTwo again"));

    [Fact]
    public void The_headings_of_a_text_are_a_list() => Heard.Is("""
        First

        Hello there.

        Second

        More of it.

        Third

        The end.
        /: search, o: headings
        ?: all keys, q: close
        ["o"]
        > First
          Second
          Third
        Enter: go there, Esc: back
        F1: all keys
        [Down]
        >   Second
        [Enter]
        Second

        More of it.

        Third

        The end.
        /: search, o: headings
        ?: all keys, q: close
        ["["]
        First

        Hello there.

        Second

        More of it.

        Third

        The end.
        """, new Markdown(Book).Scroll());

    [Fact]
    public void Only_the_part_with_the_keys_has_the_mark() => Heard.Is("""
        > Where
        > Town
        > London
        Leeds
        York
        Who
        Name:
        up/down: move, type: to filter
        Tab: next part, ?: all keys, q: close
        [Down]
        > Leeds
        [Tab]
        > Who
        > Name:
        Tab: next part, F1: all keys, Esc: close
        ["Ann"]
        > Name: A
        > Name: An
        > Name: Ann
        [Tab]
        > Where
        > Town
        > Leeds
        up/down: move, type: to filter
        Tab: next part, ?: all keys, q: close
        """, new Stack(new Pane(new Select<string>("Town").Items(Three)).Title("Where"), new Pane(new TextBox("Name")).Title("Who")));

    [Fact]
    public void All_of_it_can_be_said_again() => Heard.Is("""
        Town
        > London
        Leeds
        York
        up/down: move, type: to filter
        ?: all keys, q: close
        [Down]
        > Leeds
        [Ctrl+L]
        Town
        London
        > Leeds
        York
        up/down: move, type: to filter
        ?: all keys, q: close
        [Down]
        > York
        """, new Select<string>("Town").Items(Three));
}
