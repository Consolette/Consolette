using System.Text.RegularExpressions;

namespace Consolette.Tests;

/// <summary>What the program does in a window of <see cref="UI.Plain"/>: its own keys, its messages and questions in front, and rows that come.</summary>
public sealed class SpokenProgramTests : IDisposable
{
    public SpokenProgramTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;

    [Fact]
    public void What_a_key_of_the_program_changes_is_said()
    {
        int count = 0;
        Heard.Is("""
            Apples
            There are 0.
            +: one more, ?: all keys, q: close
            ["+"]
            There are 1.
            ["+"]
            There are 2.
            """, () => new Stack("Apples", $"There are {count}."), keys => keys.On("+", "one more", () => count++));
    }

    [Fact]
    public void A_key_that_changes_nothing_says_nothing() => Heard.Is("""
        Apples
        +: one more, ?: all keys, q: close
        ["+"]
        ["x"]
        [Down]
        """, (UiComponent)"Apples", keys => keys.On("+", "one more", () => { }));

    [Fact]
    public void The_last_words_come_before_the_window_closes()
    {
        string state = "not saved";
        Recording all = UI.Test(() => UI.FullScreen(() => state, keys => keys.On("s", "save", () =>
        {
            state = "saved";
            keys.Close();
        })), keys => keys.Type("s"));
        Assert.Equal("""
            not saved
            s: save, ?: all keys, q: close
            saved
            """, all.Text.Trim('\n'));
    }

    [Fact]
    public void A_message_in_front_is_said_once() => Heard.Is("""
        Apples
        c: copy, ?: all keys, q: close
        ["c"]
        ok Copied
        ["c"]
        ok Copied
        """, (UiComponent)"Apples", keys => keys.On("c", "copy", () => UI.Toast("Copied")));

    [Fact]
    public void All_keys_are_said_on_demand() => Heard.Is("""
        Town
        > London
        Leeds
        up/down: move, /: to filter
        s: save, Ctrl+R: load again, ?: all keys, q: close
        ["?"]
        s: save
        Ctrl+R: load again
        up/down: move
        /: to filter
        Ctrl+P: find a command
        Ctrl+L: say all of it again
        ?: all keys
        q: close
        [Down]
        > Leeds
        """, Towns(), keys => keys.On("s", "save", () => { }).On("Ctrl+R", "load again", () => { }));

    /// <summary>Who sees a window tries q and Esc. Who only hears it has to be told, also when the program has no keys of its own.</summary>
    [Fact]
    public void A_window_without_keys_of_the_program_says_how_it_is_closed()
    {
        Assert.Equal("""
            Town
            > London
            Leeds
            up/down: move, type: to filter
            ?: all keys, q: close
            > Leeds
            """, Talk(() => UI.FullScreen(Towns()), keys => keys.Down().Type("q")));
        Assert.Equal("""
            Apples
            ?: all keys, q: close
            Ctrl+L: say all of it again
            ?: all keys
            q: close
            """, Talk(() => UI.FullScreen(() => "Apples", every: TimeSpan.FromSeconds(1)), keys => keys.Type("?").Escape()));
        Assert.Equal("""
            Apples
            ?: all keys, q: close
            """, Talk(() => UI.FullScreen(screen => screen.Run(() => "Apples")), keys => keys.Type("q")));
    }

    /// <summary>The library does not know how such a window is closed. The part that has the keys says what it does with them, and the others say nothing.</summary>
    [Fact]
    public void Where_the_program_takes_the_keys_itself_the_active_part_names_its_own()
    {
        var page = new Stack(Towns(), new DataGrid<string>(["Ann", "Evan"]));
        Assert.Equal("""
            > Town
            > London
            Leeds
            up/down: move, Enter: choose, Esc: cancel, type: to filter
            Ann
            Evan
            > Leeds
            > Ann
            Enter: take, Esc: cancel, type: to filter, Ctrl+S: sort by Value, ?: all keys
            > Evan
            """, Talk(() => UI.FullScreen(() => page, key => key.Key != ConsoleKey.F12), keys => keys.Down().Tab().Down().Press(ConsoleKey.F12)));
    }

    [Fact]
    public void The_number_of_chosen_items_does_not_say_the_keys_again()
    {
        MultiSelect<string> extras = new MultiSelect<string>("Extras").Items("Mail", "Log").Min(1);
        Assert.Equal("""
            Extras
            > Mail
            Log
            Space: choose, Enter: done, up/down: move, Esc: cancel, Ctrl+A: all, type: to
            filter
            error: Please choose at least one
            > Mail, chosen
            > Log
            > Log, chosen
            """, Talk(() => UI.FullScreen(() => extras, key => key.Key != ConsoleKey.F12), keys => keys.Enter().Space().Down().Space().Press(ConsoleKey.F12)));
    }

    private static Select<string> Towns() => new Select<string>("Town").Items(["London", "Leeds"]);

    private static string Talk(Action program, Action<UiKeys> keys) => UI.Test(program, keys).Text.Trim('\n');

    [Fact]
    public void New_rows_of_a_log_are_said_with_the_next_key()
    {
        var day = new DateTime(2027, 1, 4, 9, 5, 0);
        LogView log = new LogView().Add(LogKind.Info, "started", day);
        Heard.Is("""
            09:05:00  info   started
            following
            /: search
            n: next, ?: all keys, q: close
            ["n"]
            09:06:00  warn   slow
            ["n"]
            09:07:00  warn   slow
            """, log.Scroll(), keys => keys.On("n", "next", () => log.Add(LogKind.Warning, "slow", day = day.AddMinutes(1))));
    }

    [Fact]
    public void A_file_is_found_like_an_item_of_a_list() => Heard.Is("""
        File
          /
        > pictures/
        notes.txt
        tasks.txt
        up/down: move, Enter: choose, /: to filter
        s: save, ?: all keys, q: close
        [Down]
        > notes.txt
        ["/"]
        File:
        up/down: move, Enter: choose, Esc: show all
        s: save, F1: all keys
        ["ta"]
        File: t
        > tasks.txt
        notes.txt
        pictures/
        3 of 3
        File: ta
        1 of 3
        [Esc]
        File
        pictures/
        notes.txt
        up/down: move, Enter: choose, /: to filter
        s: save, ?: all keys, q: close
        """, new FilePicker("File").From(new FileItem("notes.txt"), new FileItem("pictures/cat.png"), new FileItem("tasks.txt")).OnAnswer(_ => { }), keys => keys.On("s", "save", () => { }));

    public static TheoryData<string> Kinds => FullScreenPartsTests.Kinds;

    /// <summary>A narrow window breaks the rows and says an answer without its question, but no key is silent there that says something in a wide one.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_width_says_what_a_key_has_done(string kind)
    {
        string wide = Words(80);
        // Only the folder of a file question is cut.
        if (kind != "file") Assert.All([36, 45, 120, 200], width => Assert.Equal(wide, Words(width)));
        Assert.All([1, 2, 3, 5, 8, 13, 21, 34], width => Assert.Equal(Turns(wide), Turns(Words(width))));

        string Words(int width)
        {
            UiComponent question = FullScreenPartsTests.QuestionOf(kind);
            string talk = Heard.After(["Down", "Right", "Space", "End", "Enter"], () => question, null, width, 4000);
            return string.Concat(talk.Where(c => !char.IsWhiteSpace(c)));
        }

        static string Turns(string talk) => string.Join(' ', Regex.Split(talk, @"\[(?:Down|Right|Space|End|Enter)\]").Select(said => said.Length > 0 ? "said" : "silent"));
    }
}
