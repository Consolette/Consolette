#!/usr/bin/env python3
"""Checks a marked text in a real pseudo-terminal. Ctrl+C is the difficult part: it copies as long as something is marked, although a terminal
makes a signal of it that goes to every program of a pipe.

usage: python3 tests/terminal/mark_check.py [--show]

  1. Shift and the arrows mark, Ctrl+C copies and ends nothing, the next one cancels; in a question, a form, a long text and a window;
  2. what is copied goes to the clipboard of the terminal, never into a pipe;
  3. while something is marked no other program of the pipe and no handler of this one hears Ctrl+C, and without a mark they do as always;
  4. a program that a window has started gets Ctrl+C, also while a text of the window is marked;
  5. Ctrl+Z and back keeps the mark, a signal from another program ends the question all the same;
  6. in a window the mouse marks: it is dragged over the text, two clicks take a word and three the line, Shift and a click everything up to there,
     and a long text scrolls while the pointer rests below it;
  7. rows of a table are marked and copied in the same ways, with tabs between the cells;
  8. the terminal has the same settings after it as before.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import base64, os, signal, subprocess, sys, termios, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import BACK, CTRL_C, DOWN, END, ENTER, ESC, HOME, LEFT, RIGHT, TAB, UP, Tool
import resize_check as rc
import fullscreen_check as fc
from fullscreen_check import as_in_a_shell, is_stopped
import screen_check as sc

S_LEFT, S_RIGHT, S_UP, S_DOWN, S_HOME, S_END = (b"\x1b[1;2" + letter for letter in (b"D", b"C", b"A", b"B", b"H", b"F"))
CTRL_A, CTRL_V, CTRL_X, CTRL_D, CTRL_Z = b"\x01", b"\x16", b"\x18", b"\x04", b"\x1a"
KEYS = "Ctrl+C copy   Ctrl+X cut"
ic.PROGRAM = '''using System.Diagnostics;
using Consolette;
if (args.Contains("tty")) UI.Prompts.Input = PromptInput.Terminal;
int heard = 0;
switch (args[0])
{
    case "ask": Console.WriteLine($"got {UI.Ask("Name")}"); break;
    case "data": Console.WriteLine($"got {Console.In.ReadToEnd().Trim()} {UI.Ask("Name")}"); break;
    case "text": Console.WriteLine($"got {UI.AskText("Name").Replace("\\n", "|")}"); break;
    case "form":
        FormAnswers user = new Form("User").Text("name", "Name").Text("town", "Town").Ask();
        Console.WriteLine($"got {user.Text("name")} {user.Text("town")}");
        break;
    case "secret": Console.WriteLine($"got {UI.AskPassword("Name").Length}"); break;
    case "handler":
        Console.CancelKeyPress += (_, e) => heard++;
        try { UI.Ask("Name"); } catch (OperationCanceledException) { Console.WriteLine($"cancelled, heard {heard}"); }
        break;
    case "window":
        var box = new TextBox("Name");
        bool ok = UI.FullScreen(() => new Stack(box, $"runs {heard}"), keys => keys
            .On("F5", "sleep", () => { using (UI.Pause()) Sleep(); })
            .On("F6", "quiet", Sleep)
            .On("Ctrl+X", "close", () => heard = 100));
        Console.WriteLine($"closed {ok} with {box.Text}, runs {heard}");
        break;
    case "mouse":
        var name = new TextBox("Name").StartWith("Ann, Evan and Joe");
        UI.FullScreen(() => name, keys => keys.Mouse().On("F5", "close", keys.Close));
        Console.WriteLine($"closed with {name.Text}");
        break;
    case "notes":
        var notes = new TextArea("Notes").StartWith(string.Join('\\n', Enumerable.Range(1, 60).Select(i => $"row {i}.")));
        UI.FullScreen(() => notes, keys => keys.Mouse().On("F5", "close", keys.Close));
        Console.WriteLine($"closed with {notes.Text.Length}");
        break;
    case "table": UI.Browse("Rows", Rows(3)); Console.WriteLine("closed"); break;
    case "rows":
        var table = new DataGrid<Line>("Rows", Rows(60));
        UI.FullScreen(() => table, keys => keys.Mouse().On("F5", "close", keys.Close));
        Console.WriteLine($"closed at {table.CurrentItem!.Name}");
        break;
}

static Line[] Rows(int count) => [.. Enumerable.Range(1, count).Select(i => new Line($"row {i}.", i))];

void Sleep()
{
    Console.WriteLine("asleep");
    using Process other = Process.Start("sleep", "20");
    other.WaitForExit();
    heard++;
}

record Line(string Name, int Size);
'''


def clipboard(text):
    return b"\x1b]52;c;" + base64.b64encode(text.encode()) + b"\x1b\\"


def cases(app):
    def shows(t, *expected):
        """Waits for these lines, because a busy computer needs a while."""
        rc.until(t, lambda: t.lines() == list(expected), 5)
        return t.lines() == list(expected), f"the terminal does not show {expected} but {t.lines()}"

    def ctrl_c_copies():
        t = Tool(app, "ask")
        t.keys("Ann", S_HOME)
        marked = shows(t, "? Name  Ann", "  " + KEYS)
        t.keys(CTRL_C)
        copied = shows(t, "? Name  Ann")
        t.keys(END, CTRL_V, CTRL_V, ENTER)
        t.end()
        return t.problems(marked, copied, (clipboard("Ann") in t.raw, "the clipboard of the terminal gets nothing"), (t.lines() == ["✓ Name  AnnAnnAnn", "got AnnAnnAnn"], "Ctrl+V does not put it in"))

    def the_next_ctrl_c_cancels():
        t = Tool(app, "ask")
        t.keys("Ann", S_LEFT, CTRL_C, CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "not only one line is left"))

    def two_ctrl_c_at_once():
        t = Tool(app, "ask")
        t.keys("Ann", S_LEFT)
        marked = shows(t, "? Name  Ann", "  " + KEYS)
        t.keys(CTRL_C + CTRL_C)
        t.end()
        return t.problems(marked, (t.process.returncode == 130, "the exit code is not 130"), (clipboard("n") in t.raw, "the first one copies nothing"), (t.lines() == ["✗ Name  cancelled"], "not only one line is left"))

    def cut_and_everything():
        t = Tool(app, "ask")
        t.keys("Ann Evan", CTRL_A, CTRL_A, CTRL_X, "x", CTRL_V, S_LEFT, S_LEFT, "y", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  xAnn Evy", "got xAnn Evy"], "wrong answer"))

    def esc_takes_the_mark_away():
        t = Tool(app, "ask")
        t.keys("Ann", S_LEFT, ESC)
        first = shows(t, "? Name  Ann")
        t.keys(ESC)
        t.end()
        return t.problems(first, (t.lines() == ["✗ Name  cancelled"], "the second Esc does not cancel"))

    def in_a_form():
        t = Tool(app, "form", rows=14)
        t.keys("Ann", S_HOME, CTRL_C, TAB, CTRL_V, "e", ENTER, ENTER)
        t.end()
        return t.problems((t.out == "" and t.lines()[-1] == "got Ann Anne", "wrong answer"))

    def in_a_long_text():
        t = Tool(app, "text")
        t.keys("Ann", ENTER, "Evan", ENTER, "Joe", S_UP, S_UP, CTRL_C, CTRL_V, S_LEFT, BACK, CTRL_D)
        t.end()
        return t.problems((clipboard("\nEvan\nJoe") in t.raw, "the clipboard of the terminal gets something else"), (t.lines()[-1] == "got Ann|Evan|Jo|Evan|Joe", "wrong answer"))

    def a_password_is_not_copied():
        t = Tool(app, "secret")
        t.keys("Ann", S_HOME, CTRL_C)
        note = shows(t, "? Name  •••", "  ! A secret text is not copied")
        t.keys(ENTER)
        t.end()
        return t.problems(note, (b"\x1b]52" not in t.raw, "the clipboard gets something"), (t.lines()[-1] == "got 3", "wrong answer"))

    def the_answer_goes_into_a_pipe():
        t = Tool(app, "ask", stdout=False)
        t.keys("Ann", S_HOME, CTRL_C, END, CTRL_V, ENTER)
        t.end()
        return t.problems((t.out == "got AnnAnn\n", "the pipe has more than the answer"), (clipboard("Ann") in t.raw, "the clipboard of the terminal gets nothing"), (t.lines() == ["✓ Name  AnnAnn"], "not exactly one line is left"))

    def the_keys_come_from_the_device():
        t = Tool(app, "data", "tty", stdin="one\n")
        t.keys("Ann", S_HOME, CTRL_C, END, CTRL_V, ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  AnnAnn", "got one AnnAnn"], "wrong answer"))

    def the_device_and_the_next_ctrl_c():
        t = Tool(app, "data", "tty", stdin="one\n")
        t.keys("Ann", S_HOME, CTRL_C, CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "not only one line is left"))

    def the_handler_of_the_program_hears_only_the_second():
        t = Tool(app, "handler")
        t.keys("Ann", S_HOME, CTRL_C)
        copied = shows(t, "? Name  Ann")
        t.keys(CTRL_C)
        t.end()
        return t.problems(copied, (t.lines() == ["✗ Name  cancelled", "cancelled, heard 1"], "the handler hears something else"))

    def a_signal_from_another_program_ends_it():
        t = Tool(app, "ask")
        t.keys("Ann", S_HOME)
        marked = shows(t, "? Name  Ann", "  " + KEYS)
        time.sleep(0.7)
        os.killpg(t.process.pid, signal.SIGINT)
        t.end()
        return t.problems(marked, (t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "it goes on"))

    def without_colors():
        t = Tool(app, "ask", env={"NO_COLOR": "1"})
        t.keys("Ann")
        before = len(t.raw)
        t.keys(S_HOME)
        marked = shows(t, "? Name  Ann", "  " + KEYS)
        shown = t.raw[before:]
        t.keys(ENTER)
        t.end()
        return t.problems(marked, (b"7mnn" in shown, f"nobody sees what is marked: {shown}"))

    def in_a_window():
        t = Tool(app, "window")
        t.keys("Ann", S_HOME)
        rc.until(t, lambda: "Ctrl+X cut" in t.lines()[-1], 5)
        marked = "Ctrl+X cut" in t.lines()[-1], f"the last line does not name the keys: {t.lines()[-1]}"
        t.keys(CTRL_C)
        rc.until(t, lambda: "Ctrl+X close" in t.lines()[-1], 5)
        copied = "Ctrl+X close" in t.lines()[-1], f"the keys of the program are not back: {t.lines()}"
        t.keys(END, CTRL_V, CTRL_X, CTRL_C)
        t.end()
        return t.problems(marked, copied, (clipboard("Ann") in t.raw, "the clipboard of the terminal gets nothing"), (t.lines() == ["closed False with AnnAnn, runs 100"], "wrong end"))

    def a_signal_from_another_program_ends_a_window():
        t = Tool(app, "window")
        t.keys("Ann", S_HOME)
        rc.until(t, lambda: "Ctrl+X cut" in t.lines()[-1], 5)
        marked = "Ctrl+X cut" in t.lines()[-1], f"nothing is marked: {t.lines()}"
        time.sleep(0.7)
        os.killpg(t.process.pid, signal.SIGINT)
        t.end()
        return t.problems(marked, (t.lines() == ["closed False with Ann, runs 0"], "it goes on"))

    def mouse(t, *steps):
        """What a terminal sends: "+" presses the button on the first letter of this text, ">" goes there with the button down, "-" lets it go there.
        "++" and "+++" are the last press of two and three clicks, "^+" is one with Shift. A place can also be (column, row)."""
        for kind, to in steps:
            if isinstance(to, str):
                y = next((y for y, row in enumerate(t.screen.g) if to in "".join(row)), None)
                if y is None:
                    raise AssertionError(f"'{to}' is not on the screen: {t.lines()}")
                to = ("".join(t.screen.g[y]).index(to), y)
            code, last = {"+": (0, "M"), "^+": (4, "M"), ">": (32, "M"), "-": (0, "m"), "++": (0, "M"), "+++": (0, "M")}[kind]
            place = f"{to[0] + 1};{to[1] + 1}"
            # Two and three clicks are sent at once: on a busy computer there would be too much time between them.
            t.keys((f"\x1b[<0;{place}M\x1b[<0;{place}m" * (len(kind) - 1) if kind in ("++", "+++") else "") + f"\x1b[<{code};{place}{last}")

    def marks(t, names=True):
        """Waits until the last line names the keys for a marked text, or does not any more."""
        rc.until(t, lambda: (KEYS.split("   ")[1] in t.lines()[-1]) == names, 5)
        return (KEYS.split("   ")[1] in t.lines()[-1]) == names, f"{'nothing' if names else 'something'} is marked: {t.lines()}"

    def the_mouse_is_dragged_over_a_text():
        t = Tool(app, "mouse")
        asked = b"\x1b[?1002h" in t.raw, "the terminal is not asked for the way of the pointer"
        mouse(t, ("+", "Evan"), (">", "van"), (">", "and"))
        marked = marks(t)
        mouse(t, ("-", "and"))
        t.keys(CTRL_C)
        copied = marks(t, False)
        mouse(t, ("+", "Joe"), (">", "Ann"), ("-", "Ann"))
        t.keys("Marty", CTRL_V, b"\x1b[15~")
        t.end()
        off = t.raw.rfind(b"\x1b[?1002l") > t.raw.rfind(b"\x1b[?1002h"), "after the program the terminal still tells the way of the pointer"
        return t.problems(asked, marked, copied, off, (clipboard("Evan a") in t.raw, "the clipboard gets something else"), (t.lines() == ["closed with MartyEvan aoe"], "wrong text"))

    def two_clicks_take_a_word_and_three_the_line():
        t = Tool(app, "mouse")
        mouse(t, ("++", "van"), ("-", "van"))
        word = marks(t)
        t.keys(CTRL_C)
        copied = marks(t, False)
        mouse(t, ("+++", "and"), ("-", "and"))
        line = marks(t)
        t.keys(CTRL_X)
        cut = marks(t, False)
        t.keys("x", CTRL_V, b"\x1b[15~")
        t.end()
        return t.problems(word, copied, line, cut, (clipboard("Evan") in t.raw, "two clicks do not take the word"), (clipboard("Ann, Evan and Joe") in t.raw, "three clicks do not take the line"),
                          (t.lines() == ["closed with xAnn, Evan and Joe"], "wrong text"))

    def shift_and_a_click():
        t = Tool(app, "mouse")
        mouse(t, ("+", "Evan"), ("-", "Evan"), ("^+", " Joe"), ("-", " Joe"))
        marked = marks(t)
        t.keys(CTRL_C)
        copied = marks(t, False)
        t.keys(CTRL_C)
        t.end()
        return t.problems(marked, copied, (clipboard("Evan and") in t.raw or clipboard("Evan and ") in t.raw, "the clipboard gets something else"), (t.lines() == ["closed with Ann, Evan and Joe"], "wrong end"))

    def a_long_text_scrolls_while_the_pointer_rests():
        t = Tool(app, "notes", need="row 1.", rows=12)
        t.keys(b"\x1b[1;5H")  # Ctrl+Home
        rc.until(t, lambda: any("row 1." in line for line in t.lines()), 5)
        mouse(t, ("+", "row 3."), (">", (6, 11)))
        rc.until(t, lambda: any("row 60." in line for line in t.lines()), 10)
        below = any("row 60." in line for line in t.lines()), f"the text does not go on below the pointer: {t.lines()}"
        mouse(t, (">", "row 58."), ("-", "row 58."))
        time.sleep(0.3)
        t.wait()
        stays = any("row 58." in line for line in t.lines()), f"the text goes on although the button is up: {t.lines()}"
        t.keys(CTRL_C)
        copied = marks(t, False)
        t.keys(CTRL_C)
        t.end()
        whole = "\n".join(f"row {i}." for i in range(3, 58)) + "\n"
        return t.problems(below, stays, copied, (clipboard(whole + "r") in t.raw, "the clipboard gets something else"))

    def has_marked(t, count):
        rc.until(t, lambda: any(f"{count} marked" in line for line in t.lines()), 5)
        return any(f"{count} marked" in line for line in t.lines()), f"{count} rows are not marked: {t.lines()}"

    def has_copied(t, count):
        rc.until(t, lambda: any(f"{count} rows copied" in line for line in t.lines()), 5)
        return any(f"{count} rows copied" in line for line in t.lines()), f"nobody says that {count} rows are copied: {t.lines()}"

    def rows_of_a_table():
        t = Tool(app, "table", need="row 3.")
        t.keys(S_DOWN)
        marked = has_marked(t, 2)
        t.keys(CTRL_C)
        copied = has_copied(t, 2)
        t.keys(CTRL_A)
        everything = has_marked(t, 3)
        t.keys(CTRL_C, "q")
        t.end()
        return t.problems(marked, copied, everything, (clipboard("row 1.\t1\nrow 2.\t2") in t.raw, "the clipboard gets something else"),
                          (clipboard("row 1.\t1\nrow 2.\t2\nrow 3.\t3") in t.raw, "Ctrl+A does not take all rows"), (t.lines() == ["closed"], "wrong end"))

    def rows_with_the_mouse():
        t = Tool(app, "rows", need="row 1.", rows=14)
        mouse(t, ("+", "row 2."), (">", "row 3."), (">", "row 4."), ("-", "row 4."))
        marked = has_marked(t, 3)
        t.keys(CTRL_C)
        copied = has_copied(t, 3)
        mouse(t, ("+", "row 3."), (">", (6, 13)))
        rc.until(t, lambda: any("row 60." in line for line in t.lines()), 15)
        below = any("row 60." in line for line in t.lines()), f"the table does not go on below the pointer: {t.lines()}"
        mouse(t, (">", "row 58."), ("-", "row 58."))
        stays = has_marked(t, 56)
        t.keys(CTRL_C)
        long = has_copied(t, 56)
        t.keys(b"\x1b[15~")
        t.end()
        many = "\n".join(f"row {i}.\t{i}" for i in range(3, 59))
        return t.problems(marked, copied, below, stays, long, (clipboard("row 2.\t2\nrow 3.\t3\nrow 4.\t4") in t.raw, "the clipboard gets something else"),
                          (clipboard(many) in t.raw, "the clipboard does not get the rows that were scrolled"), (t.lines() == ["closed at row 58."], "wrong end"))

    def job(*command, rows=20):
        return rc.Run([*fc.JOB, *command], rows, 70, need="Name", limit=20)

    def ended(r, *checks, code=0):
        rc.until(r, lambda: r.process.poll() is not None, 8)
        r.wait(quiet=0.2, limit=1)
        bad = [why for ok, why in checks if not ok]
        if r.process.poll() != code:
            bad.append(f"the exit code is {r.process.poll()}, not {code}")
        picture = "\n".join("      |" + line for line in r.lines() if line)
        r.close()
        return bad, picture

    def until(r, ok, why, seconds=8):
        rc.until(r, ok, seconds)
        return ok(), why + ": " + " / ".join(line for line in r.lines() if line)

    def has(r, text):
        return lambda: any(text in line for line in r.lines())

    def nobody_else_hears_it():
        # The other program of the pipe, and the shell with both.
        r = job("sh", "-c", 'trap "echo shell heard it" INT; dotnet "$0" ask | sh -c \'trap "echo pipe heard it" INT; while ! read -r line; do :; done; echo "$line"\'; echo end', app)
        r.keys("Ann\x1b[1;2H")
        checks = [until(r, has(r, KEYS), "nothing is marked")]
        r.keys("\x03")
        checks.append(until(r, lambda: not has(r, KEYS)(), "nothing is copied"))
        checks.append((not has(r, "heard")(), "another program hears Ctrl+C"))
        r.keys("\x1b[F\x16\r")
        checks.append(until(r, has(r, "got AnnAnn"), "the answer does not come"))
        return ended(r, *checks)

    def without_a_mark_they_do():
        r = job("sh", "-c", 'trap "echo shell heard it" INT; dotnet "$0" ask | sh -c \'trap "echo pipe heard it" INT; cat; sleep 0.3\'; echo end', app)
        r.keys("Ann\x1b[1;2H")
        checks = [until(r, has(r, KEYS), "nothing is marked")]
        r.keys("\x03")
        checks.append(until(r, lambda: termios.tcgetattr(r.master)[6][termios.VINTR] == b"\x03", "Ctrl+C is still a key"))
        checks.append((not has(r, "heard")(), "another program hears the first Ctrl+C"))
        r.keys("\x03")
        checks += [until(r, has(r, text), f"after the second Ctrl+C there is no '{text}'") for text in ("cancelled", "shell heard it", "pipe heard it")]
        return ended(r, *checks)

    def a_started_program_gets_it():
        r = job("dotnet", app, "window")
        r.keys("Ann\x1b[1;2H")
        checks = [until(r, has(r, "Ctrl+X cut"), "nothing is marked")]
        r.keys("\x1b[15~")
        checks.append(until(r, lambda: r.screen.alt is None and has(r, "asleep")(), "the other program does not begin"))
        time.sleep(0.3)
        checks.append((termios.tcgetattr(r.master)[6][termios.VINTR] == b"\x03", "the other program would not get Ctrl+C"))
        r.keys("\x03")
        checks.append(until(r, lambda: r.screen.alt is not None and has(r, "runs 1")(), "Ctrl+C does not end the other program, or it ends the window too"))
        checks.append(until(r, has(r, "Ctrl+X cut"), "the mark is gone"))
        time.sleep(0.5)  # until then Ctrl+C can still be the one that was for the other program
        r.keys("\x03")
        checks.append(until(r, has(r, "Ctrl+X close"), "it does not copy after that"))
        r.keys("\x03")
        checks.append(until(r, has(r, "closed False with Ann, runs 1"), "the next one does not end the window"))
        return ended(r, *checks)

    def a_quiet_program_gets_it_too():
        r = job("dotnet", app, "window")
        r.keys("Ann\x1b[1;2H")
        checks = [until(r, has(r, "Ctrl+X cut"), "nothing is marked")]
        r.keys("\x1b[17~")
        time.sleep(0.5)
        r.keys("\x03")  # it ends the other program and copies, but it does not end the window
        checks.append(until(r, has(r, "runs 1"), "Ctrl+C does not end the other program"))
        checks.append(until(r, has(r, "Ctrl+X close"), "it does not copy"))
        r.keys("\x03")
        checks.append(until(r, has(r, "closed False with Ann, runs 1"), "the next one does not end the window"))
        return ended(r, *checks)

    def ctrl_z_and_back():
        r = job("dotnet", app, "ask")
        r.keys("Ann\x1b[1;2H")
        checks = [until(r, has(r, KEYS), "nothing is marked")]
        for questions in (2, 3):
            os.write(r.master, CTRL_Z)
            checks.append(until(r, lambda: is_stopped(r), "Ctrl+Z does not stop it"))
            as_in_a_shell(r)
            r.process.send_signal(signal.SIGCONT)
            checks.append(until(r, lambda: not is_stopped(r), "it does not go on"))
            # The old question stays where it was, as above the text of a shell. The new one below it has the same mark.
            checks.append(until(r, lambda: sum(KEYS in line for line in r.lines()) == questions, "the question is not there again"))
            # At the next look for a key Ctrl+C is a key again.
            checks.append(until(r, lambda: termios.tcgetattr(r.master)[6][termios.VINTR] != b"\x03", "Ctrl+C would be a signal now"))
        r.keys("\x03")
        checks.append(until(r, lambda: [line for line in r.lines() if line][-1] == "? Name  Ann" and r.process.poll() is None, "it does not copy after that"))
        r.keys("\x1b[F\x16\r")
        checks.append(until(r, has(r, "got AnnAnn"), "the answer does not come"))
        return ended(r, *checks)

    return [value for name, value in locals().items() if callable(value) and name not in ("shows", "mouse", "marks", "has_marked", "has_copied", "job", "ended", "until", "has")]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
