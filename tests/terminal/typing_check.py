#!/usr/bin/env python3
"""Checks typing (UI.Ask, TextBox, TextArea, the shell of a program) in a real pseudo-terminal.

usage: python3 tests/terminal/typing_check.py [--show]

  1. a key code that nobody knows never ends a question, and no letter of it appears in the text;
  2. the real cursor stands where the user types, also after wide characters, and nowhere below the picture;
  3. every picture is one write that begins with a hidden cursor and ends with a visible one, so nothing flickers;
  4. a pasted text with several lines stays in one question, and no letter of it is a key;
  5. keys that are typed while an answer is checked reach the next question, but not a dangerous one;
  6. with TERM=dumb Enter takes what is shown, and without colors a suggestion does not look like typed text.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import os, re, shutil, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import CTRL_C, DOWN, ENTER, ESC, LEFT, RIGHT, TAB, UP, Tool

ic.PROGRAM = '''using Consolette;
if (args.Contains("tty")) UI.Prompts.Input = PromptInput.Terminal;
switch (args[0])
{
    case "ask": Console.WriteLine("got " + UI.Ask("Name")); break;
    case "command": Console.WriteLine("got " + new TextBox("Name").Suggest(("add", "Adds an item"), ("address", "Shows the place"), ("list", "Shows all items")).History(args[1]).Ask()); break;
    case "chat": Console.WriteLine("got " + new TextArea("Name").EnterSends().Ask().Replace("\\n", "|")); break;
    case "form": Console.WriteLine("got " + new Form("Name").Text("first", "First").Text("last", "Last").Ask().Text("last")); break;
    case "shell":
        return UI.App("shop", "Manages a small shop")
            .Command("add", "Adds an item", c => c.Argument<string>("name", "Its name").Do(name => Console.WriteLine("added " + name)))
            .Command("ask", "Asks something", c => c.Do(() => Console.WriteLine("hello " + UI.Ask("Who"))))
            .Command("wait", "Waits", c => c.Do(async stop => { Console.WriteLine("waits"); await Task.Delay(20000, stop); }))
            .Command("login", "Signs in", c => c.Option<string>("token", "The token").AskSecret().Do(token => Console.WriteLine("in")))
            .Shell("shop> ").Run([]);
    case "list": Console.WriteLine("got " + UI.Select("Name", ["Red", "Green", "Blue"])); break;
    case "two": Console.WriteLine(FormattableString.Invariant($"got {UI.Ask("Name")}|{UI.Ask<decimal>("Price")}|{UI.Confirm("Delete all?")}")); break;
    case "check":
        // The answer is checked until the test makes this file. So what it types before that is early on a slow computer, too.
        string first = new TextBox("Name").ValidateAsync(async _ => { while (!File.Exists(args[1])) await Task.Delay(20); return null; }).Ask();
        Console.WriteLine($"got {first}|{(args.Contains("danger") ? new Confirm("Delete?").Style(ConfirmStyles.Danger).Ask() : UI.Ask("City"))}");
        break;
    case "taken": Console.WriteLine("got " + new TextBox("Name").ValidateAsync(async x => { await Task.Delay(50); return x == "ann" ? "This name is taken" : null; }).Ask()); break;
    case "enter":
        var start = UI.PickTime("Start", new TimeOnly(9, 0));
        Console.WriteLine($"got {start:HH:mm}|{UI.Confirm("Name ok?")}|{UI.Select("Color", ["Red", "Green"])}|{UI.Slide("Volume", 0, 100)}");
        break;
    case "fields": Console.WriteLine("got " + UI.Fill<Days>("Name")); break;
    case "screen":
        string answer = "";
        UI.FullScreen(screen => { screen.Show("text"); answer = UI.Ask("Name"); });
        Console.WriteLine("got " + answer);
        break;
}

return 0;

public sealed class Days : System.ComponentModel.DataAnnotations.IValidatableObject
{
    public int From { get; set; } = 1;
    public int To { get; set; } = 5;
    public IEnumerable<System.ComponentModel.DataAnnotations.ValidationResult> Validate(System.ComponentModel.DataAnnotations.ValidationContext context) =>
        To < From ? [new("To is before From", ["To"])] : [];
    public override string ToString() => $"{From}-{To}";
}
'''

# Codes that a terminal can send and that mean nothing here: keys of other keyboards, "the window has the focus", the mouse.
UNKNOWN = [b"\x1b[57;5u", b"\x1b[I", b"\x1b[O", b"\x1b[99;3~", b"\x1b[<0;10;5M", b"\x1bOz", b"\x1b[1;5R", b"\x1b[27;5;57~"]


PASTE, PASTED = b"\x1b[200~", b"\x1b[201~"
DUMB = {"TERM": "dumb", "COLORTERM": ""}
SHIFT = {"TERM": "xterm-kitty", "TMUX": "", "STY": ""}
SIMPLE = {"TERM_PROGRAM": "", "KITTY_WINDOW_ID": "", "TMUX": "", "STY": ""}
HIDE, SHOW, CODE = b"\x1b[?25l", b"\x1b[?25h", re.compile(rb"\x1b(\[[?>=<\d;]*[ -/]*[@-~]|\][^\x07\x1b]*(\x07|\x1b\\)|[^\[\]])")


def flicker(raw):
    """What is written while the cursor can be seen, from the first question to the end of the last one."""
    parts = re.split(b"(" + re.escape(HIDE) + b"|" + re.escape(SHOW) + b")", raw[raw.find(HIDE) : raw.rfind(SHOW) + len(SHOW)])
    hidden, seen = False, []
    for part in parts:
        if part in (HIDE, SHOW):
            hidden = part == HIDE
        elif not hidden and CODE.sub(b"", part).strip(b"\r\n"):
            seen.append(part)
    return seen


def cases(app):
    def place(t, column, row):
        s = t.screen
        return (s.visible and (s.x, s.y) == (column, row), f"the cursor is at {(s.x, s.y)}, visible={s.visible}, and not at {(column, row)}")

    def calm(t):
        return (not flicker(t.raw), f"written with a visible cursor: {flicker(t.raw)[:2]}")

    def cursor_in_the_line():
        t = Tool(app, "ask")
        checks = [place(t, 8, 0)]
        t.keys("ab")
        checks.append(place(t, 10, 0))
        t.keys("日本")
        checks.append(place(t, 14, 0))
        t.keys(LEFT)
        checks.append(place(t, 12, 0))
        t.keys(b"\x01")
        checks.append(place(t, 8, 0))
        t.keys(ENTER)
        t.end()
        return t.problems(*checks, calm(t), (t.lines() == ["✓ Name  ab日本", "got ab日本"], f"wrong: {t.lines()}"))

    def cursor_with_a_list_below():
        t = Tool(app, "command", os.path.join(tempfile.gettempdir(), f"typing-{os.getpid()}-a"))
        t.keys("ad")
        checks = [place(t, 10, 0), (t.lines()[1:] == ["    add      Adds an item", "    address  Shows the place"], f"the list: {t.lines()}")]
        t.keys(TAB, TAB)
        checks.append(place(t, 15, 0))
        t.keys(ENTER)
        t.end()
        return t.problems(*checks, calm(t), (t.lines() == ["✓ Name  address", "got address"], f"wrong: {t.lines()}"))

    def cursor_in_a_form():
        t = Tool(app, "form", need="Submit")
        x, y = t.screen.x, t.screen.y
        checks = [(t.screen.visible and "First" in t.lines()[y], "the cursor is not in the first field")]
        t.keys("Ann", TAB, "Li")
        checks.append((t.screen.visible and "Last" in t.lines()[t.screen.y] and t.screen.x == x + 2, f"the cursor is not behind the letters: {(t.screen.x, t.screen.y)}"))
        t.keys(TAB)
        checks.append((not t.screen.visible, "the cursor can be seen on the button"))
        t.keys(ENTER)
        t.end()
        return t.problems(*checks, calm(t), (t.lines()[-1] == "got Li", f"wrong: {t.lines()}"))

    def cursor_on_a_full_screen():
        t = Tool(app, "screen")
        t.keys("ab")
        row = next((i for i, line in enumerate("".join(r) for r in t.screen.g) if "Name" in line), -1)
        line = "".join(t.screen.g[t.screen.y])
        checks = [(t.screen.visible and line[: t.screen.x].endswith("ab"), f"the cursor is at {(t.screen.x, t.screen.y)}, the question in row {row}")]
        t.keys(ENTER)
        t.end()
        return t.problems(*checks, calm(t), (t.lines() == ["got ab"], f"wrong: {t.lines()}"))

    def no_cursor_without_a_field():
        t = Tool(app, "list")
        t.keys(DOWN)
        checks = [(not t.screen.visible, "a list shows the cursor")]
        t.keys(ENTER)
        t.end()
        return t.problems(*checks, calm(t), (t.lines()[-1] == "got Green", f"wrong: {t.lines()}"))

    def ctrl_c_in_the_middle():
        t = Tool(app, "command", os.path.join(tempfile.gettempdir(), f"typing-{os.getpid()}-b"))
        t.keys("ad", CTRL_C)
        t.end()
        return t.problems((t.lines() == ["✗ Name  cancelled"], f"wrong: {t.lines()}"), (t.process.returncode == 130, f"exit code {t.process.returncode}"))

    def undo_takes_a_word():
        t = Tool(app, "ask")
        t.keys(*"one two", b"\x1f", "2", b"\x1bz", b"\x1bZ", ENTER)
        t.end()
        return t.problems((t.lines()[-1] == "got one 2", f"wrong: {t.lines()}"),)

    def undo_takes_a_paste():
        t = Tool(app, "ask")
        t.keys("a", "one two three", b"\x1f", "b", ENTER)
        t.end()
        return t.problems((t.lines()[-1] == "got ab", f"wrong: {t.lines()}"),)

    def history_in_a_file():
        path = os.path.join(tempfile.mkdtemp(prefix="consolette-history-"), "my history")
        try:
            for text in ("first one", "second"):
                t = Tool(app, "command", path)
                t.keys(text, ENTER)
                t.end()
            mode = os.stat(path).st_mode & 0o777
            t = Tool(app, "command", path)
            t.keys(b"\x12", "fir")
            found = t.lines()
            t.keys(ENTER, "!", ENTER)
            t.end()
            return t.problems((mode == 0o600, f"others can read the file: {mode:o}"), ("    first one" in found, f"the search shows {found}"),
                              (t.lines()[-1] == "got first one!", f"wrong: {t.lines()}"), (open(path).read() == "first one\nsecond\nfirst one!\n", "the file is wrong"))
        finally:
            shutil.rmtree(os.path.dirname(path), ignore_errors=True)

    def chat_sends_with_enter():
        t = Tool(app, "chat", env=SHIFT)
        t.keys("one", b"\x1b[13;2u", "two", b"\x1b\r", "three", b"\n", "four")
        checks = [place(t, 6, 4)]
        t.keys(ENTER)
        t.end()
        on, off = t.raw.count(b"\x1b[>1u"), t.raw.count(b"\x1b[<u")
        return t.problems(*checks, calm(t), ((on, off) == (1, 1), f"the codes for Shift+Enter: {on} on, {off} off"), (t.lines()[-1] == "got one|two|three|four", f"wrong: {t.lines()}"))

    def chat_asks_nothing_of_a_simple_terminal():
        t = Tool(app, "chat", env=SIMPLE)
        t.keys("one", b"\n", "two", ENTER)
        t.end()
        return t.problems((b"\x1b[>1u" not in t.raw, "a code that this terminal does not know"), (t.lines()[-1] == "got one|two", f"wrong: {t.lines()}"))

    def chat_with_ctrl_c_gives_the_keys_back():
        t = Tool(app, "chat", env=SHIFT)
        t.keys("one", b"\x1b[99;5u")
        t.end()
        return t.problems((t.raw.count(b"\x1b[<u") == 1, "the codes for Shift+Enter stay on"), (t.process.returncode == 130, f"exit code {t.process.returncode}"))

    def unknown_keys():
        t = Tool(app, "ask")
        t.keys("An", *UNKNOWN, "n", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann", "got Ann"], f"wrong: {t.lines()}"),)

    def unknown_keys_from_the_device():
        t = Tool(app, "ask", "tty", stdin="1")
        t.keys("An", *UNKNOWN, "n", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann", "got Ann"], f"wrong: {t.lines()}"),)

    def esc_alone_cancels():
        t = Tool(app, "ask")
        t.keys("An", ESC)
        t.end()
        return t.problems((t.lines() == ["✗ Name  cancelled"], f"wrong: {t.lines()}"),)

    def alt_and_arrows():
        # Some terminals send Esc before the code of the arrow for Alt.
        t = Tool(app, "ask")
        t.keys("one two", b"\x1b\x1b[D", "X", b"\x1b[1;3D", b"\x1b[1;3D", "Y", ENTER)
        t.end()
        return t.problems((t.lines()[-1] == "got Yone Xtwo", f"wrong: {t.lines()}"),)

    def shell(*keys, stdin=None, simple=False, **more):
        """Runs the shell with a home folder of its own. Returns the tool and the lines of the history."""
        home = tempfile.mkdtemp(prefix="consolette-home-")
        try:
            t = Tool(app, "shell", stdin=stdin, need="shop>" if stdin is None else None, env={"HOME": home, "XDG_DATA_HOME": home, "CI": "", **({"TERM": "dumb"} if simple else {})}, cols=80, **more)
            t.keys(*keys)
            t.end()
            files = [os.path.join(folder, name) for folder, _, names in os.walk(home) for name in names if name == "shop.txt"]
            return t, open(files[0]).read().splitlines() if files else []
        finally:
            shutil.rmtree(home, ignore_errors=True)

    HELLO = ["shop  Manages a small shop", "Type help to see the commands, and exit to leave."]

    def shell_runs_commands():
        t, kept = shell("add apple", ENTER, "ad pear", ENTER, UP, UP, ENTER, "exit", ENTER)
        want = [*HELLO, "shop> add apple", "added apple", "shop> ad pear", '✗ "shop" has no command "ad". Did you mean shop add?', "Help: shop --help", "shop> add apple", "added apple", "shop> exit"]
        return t.problems((t.lines() == want, f"wrong: {t.lines()}"), (kept == ["add apple", "ad pear", "add apple"], f"the history: {kept}"), (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def shell_with_ctrl_c_and_ctrl_d():
        t, kept = shell("add pe", CTRL_C, "add fig", ENTER, CTRL_C, ESC, b"\x04")
        return t.problems((t.lines() == [*HELLO, "shop> add fig", "added fig", "shop> exit"], f"wrong: {t.lines()}"), (kept == ["add fig"], f"the history: {kept}"),
                          (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def shell_goes_on_after_a_cancelled_command():
        t, _ = shell("wait", ENTER, CTRL_C, "ask", ENTER, "An", CTRL_C, "ask", ENTER, "Ann", ENTER, b"\x04")
        want = [*HELLO, "shop> wait", "waits", "shop> ask", "✗ Who  cancelled", "shop> ask", "✓ Who  Ann", "hello Ann", "shop> exit"]
        lines = [line.replace("^C", "") for line in t.lines()]
        return t.problems(([line for line in lines if line] == want, f"wrong: {t.lines()}"), (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def shell_suggests():
        t, _ = shell("a", TAB, TAB, " pie", ENTER, "lo", TAB, " --token abc", ENTER, b"\x04")
        t2, kept = shell("login --token abc", ENTER, b"\x04")
        return t.problems((t.lines()[2:5] == ["shop> ask pie", '✗ "pie" is one word too many. A text with spaces needs quotes.', "Help: shop ask --help"], f"wrong: {t.lines()}"),
                          ("shop> login --token abc" in t.lines(), f"Tab does not finish the word: {t.lines()}"), (kept == [], f"a secret is in the history: {kept}"))

    def shell_from_a_pipe():
        t, _ = shell(stdin="# a comment\nadd one\nadd two three\nadd 'two three'\n", stdout=False, stderr=False)
        return t.problems((t.out == "added one\nadded two three\n", f"wrong: {t.out!r}"), ("one word too many" in t.error, f"no error: {t.error!r}"), (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def shell_into_a_file():
        t, _ = shell("add one", ENTER, b"\x04", stdout=False)
        return t.problems((t.out == "added one\n", f"wrong: {t.out!r}"), (t.lines() == [*HELLO, "shop> add one", "shop> exit"], f"wrong: {t.lines()}"))

    def shell_on_a_simple_terminal():
        t, _ = shell("add one\r", b"\x04", simple=True)
        return t.problems((t.lines() == [*HELLO, "shop> add one", "added one", "shop>"], f"wrong: {t.lines()}"), (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def shell_with_an_empty_pipe():
        t, _ = shell(stdin="", stdout=False, stderr=False)
        return t.problems(("Usage" in t.out, f"no help: {t.out!r}"), (t.process.returncode == 0, f"exit code {t.process.returncode}"))

    def paste_of_several_lines():
        t = Tool(app, "two")
        t.keys(PASTE + b"Ann\rLeeds\ry\r" + PASTED)
        first = t.lines()
        t.keys(ENTER, PASTE + b"1,234.50\n" + PASTED)
        second = t.lines()
        t.keys(ENTER, PASTE + b"y\n" + PASTED, ENTER)
        t.end()
        return t.problems((first == ["? Name  Ann Leeds y", "  ! 3 lines became one"], f"wrong: {first}"), (second[1:] == ["? Price  1,234.50"], f"wrong: {second}"),
                          (t.lines()[-1] == "got Ann Leeds y|1234.50|False", f"wrong: {t.lines()}"))

    def paste_with_the_answer_in_a_pipe():
        t = Tool(app, "two", stdout=False)
        t.keys(PASTE + b"Ann\ny\n" + PASTED, ENTER, "2.5", ENTER, ENTER)
        t.end()
        return t.problems((t.out == "got Ann y|2.5|False\n", f"wrong: {t.out!r}"),)

    def keys_while_an_answer_is_checked(early, *more, **streams):
        with tempfile.TemporaryDirectory() as folder:
            over = os.path.join(folder, "over")
            t = Tool(app, "check", over, *more, **streams)
            t.send(b"Ann\r")
            t.wait(need="checking", quiet=0, limit=10)  # the sign moves, so it is never quiet
            waits = any("checking" in line for line in t.lines())
            t.send(early)
            t.wait(quiet=1, limit=0.4)  # the program reads them meanwhile
            open(over, "w").close()
            t.wait(need="Delete?" if "danger" in more else "City", quiet=0.5 * t.slow, limit=10)
            shown = t.lines()
            t.keys("n" if "danger" in more else ENTER)
            t.end()
            return t, shown if waits else ["the answer is not checked"]

    def early_keys():
        t, shown = keys_while_an_answer_is_checked(b"Leeds")
        return t.problems((shown == ["✓ Name  Ann", "? City  Leeds"], f"not in the next question: {shown}"), (t.lines()[-1] == "got Ann|Leeds", f"wrong: {t.lines()}"))

    def early_keys_with_an_empty_pipe():
        t, shown = keys_while_an_answer_is_checked(b"Leeds", "tty", stdin="", stdout=False)
        return t.problems((shown == ["✓ Name  Ann", "? City  Leeds"], f"not in the next question: {shown}"), (t.out == "got Ann|Leeds\n", f"wrong: {t.out!r}"))

    def early_keys_and_a_dangerous_question():
        t, shown = keys_while_an_answer_is_checked(b"y\r", "danger")
        return t.problems((any("▐No▌" in line for line in shown), f"it was answered by an early key: {shown}"), (t.lines()[-1] == "got Ann|False", f"wrong: {t.lines()}"))

    def enter_on_a_simple_terminal():
        t = Tool(app, "enter", need="Start", env=DUMB, rows=40)
        t.keys("\n", "\n", "\n", "\n")
        t.end()
        return t.problems((t.lines()[-1] == "got 09:00|False|Red|0", f"wrong: {t.lines()}"), (any("Enter takes what is shown" in line for line in t.lines()), "nobody says what Enter does"),
                          (not any("↑↓" in line or "PgUp" in line for line in t.lines()), f"keys that do nothing here: {t.lines()}"))

    def fields_on_a_simple_terminal():
        t = Tool(app, "fields", need="From", env=DUMB, rows=40)
        t.keys("9\n", "3\n", "12\n")
        t.end()
        return t.problems((any("To is before From" in line for line in t.lines()), f"the check is not shown: {t.lines()}"), (t.lines()[-1] == "got 9-12", f"wrong: {t.lines()}"))

    def slow_check_on_a_simple_terminal():
        t = Tool(app, "taken", env=DUMB)
        t.keys("ann\n", "eva\n")
        t.end()
        return t.problems((any("This name is taken" in line for line in t.lines()), f"no message: {t.lines()}"), (t.lines()[-1] == "got eva", f"it is not asked again: {t.lines()}"))

    def suggestion_without_colors():
        t = Tool(app, "command", os.path.join(tempfile.gettempdir(), f"typing-{os.getpid()}-c"), env={"NO_COLOR": "1"})
        t.keys("li")
        shown = t.lines()[0]
        t.keys(RIGHT)
        after = t.lines()[0]
        t.keys(ENTER)
        t.end()
        return t.problems((shown == "? Name  li", f"it looks typed: {shown}"), (after == "? Name  list", f"the arrow does not take it: {after}"))

    return [value for name, value in locals().items() if callable(value) and name not in ("place", "calm", "shell", "keys_while_an_answer_is_checked")]


if __name__ == "__main__":
    ic.cases = cases
    ic.main()
