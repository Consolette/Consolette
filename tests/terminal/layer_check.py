#!/usr/bin/env python3
"""Checks what lies on a picture in a real pseudo-terminal: dialogs, short messages, the list of commands, and the guide.

usage: python3 tests/terminal/layer_check.py [--show]

A real terminal shows here what a test in memory cannot: a new size while a question is open, Ctrl+C, real time and pipes.
"""
import os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic  # it puts "-" before the arguments, so the next line can be imported too
import resize_check as rc
from input_check import CTRL_C, DOWN, ENTER, ESC, RIGHT, Tool

ic.PROGRAM = '''using Consolette;
LayerProgram.Run(args);

static class LayerProgram
{
    static UiComponent Below(string text) => new Pane(text + "\\n" + string.Join("\\n", Enumerable.Repeat("0123456789 0123456789 0123456789", 30))).Title("Below").Expand();

    public static void Run(string[] args)
    {
        Console.WriteLine("line before");
        switch (args[0])
        {
            case "dialog": Console.WriteLine("got " + UI.Dialog("Delete 3 files?", "They cannot be restored.")); break;
            case "branches":
                var branches = new Dialog("Which branch?");
                for (int i = 1; i <= 20; i++) branches.Button($"{i:00} branch");
                Console.WriteLine("got " + branches.Ask());
                break;
            case "timed":
                UI.FullScreen(screen =>
                {
                    screen.Show(Below("open"));
                    string answer = new Dialog("Still there?").Button("Yes").Button("No").Default("No").Timeout(TimeSpan.FromSeconds(1.2)).Ask();
                    screen.Show(Below("answer " + answer));
                    screen.ReadKey();
                });
                break;
            case "over":
                UI.FullScreen(screen =>
                {
                    screen.Show(Below("open"));
                    bool ok = UI.Dialog("Go on?", "It takes a minute.");
                    screen.Show(Below("answer " + ok));
                    screen.ReadKey();
                });
                Console.WriteLine("line after");
                break;
            case "toast":
                UI.FullScreen(screen =>
                {
                    screen.Show(Below("open"));
                    while (screen.ReadKey().Key != ConsoleKey.Q) screen.Toast(new Toast("Saved").Stays(TimeSpan.FromSeconds(1.5)));
                });
                Console.WriteLine("line after");
                break;
            case "palette":
                string last = "nothing";
                var palette = new Palette().Add("Open file", "o", () => last = "opened").Add("Save", "Ctrl+S", () => last = "saved").Add("Next", "Alt+.", () => last = "next").Add("Close", () => last = "closed");
                UI.FullScreen(() => Below("last " + last), key => palette.Run(key) || key.Key != ConsoleKey.Q);
                Console.WriteLine("line after");
                break;
            case "guide":
                bool done = UI.Guide("Create a project", g =>
                {
                    string name = g.Ask("Name");
                    string kind = g.Select("Kind", ["Web", "Console", "Library"]);
                    g.Status("Creating files", _ => Thread.Sleep(700));
                    g.End($"{name} is ready");
                });
                Console.WriteLine("got " + done);
                break;
        }
    }
}
'''


class Window(Tool):
    """A program in a window that the user makes wider and narrower."""
    size = staticmethod(rc.Run.size)
    resize = rc.Run.resize

    def rows(self):
        return ["".join(row).rstrip() for row in self.screen.g]

    def until(self, ok, seconds=30):
        for _ in range(int(seconds * 10)):
            if ok():
                return True
            self.wait(quiet=0.05, limit=0.1)
        return ok()


def cases(app):
    def dialog_leaves_one_line():
        t = Window(app, "dialog", need="Esc no")
        shown = t.lines()
        t.keys(RIGHT, ENTER)
        t.end()
        return t.problems((any("▐ Yes ▌" in row for row in shown), f"no buttons: {shown}"),
                          (t.lines() == ["line before", "✓ Delete 3 files?  No", "got False"], "old lines are left"))

    def dialog_and_ctrl_c():
        t = Window(app, "dialog", need="Esc no")
        t.keys(CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["line before", "✗ Delete 3 files?  cancelled"], "not only one line is left"))

    def dialog_in_a_low_and_narrow_window():
        t = Window(app, "dialog", rows=6, cols=18, need="Yes")
        shown = t.lines()
        t.keys("y")
        t.end()
        return t.problems((any("Yes" in row for row in shown) and any("No" in row for row in shown), f"a button is not visible: {shown}"), (t.lines()[-1] == "got True", "wrong answer"))

    def dialog_with_many_buttons_in_a_low_window():
        t = Window(app, "branches", rows=9, cols=40, need="❯ 01 branch")
        first = t.lines()
        t.keys(*[DOWN] * 13)
        moved = t.lines()
        t.resize(5, 40)
        low = t.lines()
        t.resize(30, 40)
        high = t.lines()
        t.keys(ENTER)
        t.end()
        has = lambda rows, text: sum(text in row for row in rows) == 1
        return t.problems((has(first, "Which branch?") and has(first, "❯ 01 branch"), f"wrong at the start: {first}"), (has(moved, "Which branch?") and has(moved, "❯ 14 branch"), f"the button of Enter is not visible: {moved}"),
                          (has(low, "❯ 14 branch"), f"the button of Enter is not visible in a lower window: {low}"), (has(high, "  01 branch") and has(high, "❯ 14 branch") and has(high, "  20 branch"), f"not all buttons in a high window: {high}"),
                          (t.lines()[-1] == "got 14 branch", "wrong answer"))

    def dialog_follows_the_window():
        t = Window(app, "dialog", need="Esc no")
        t.resize(20, 26)
        narrow = t.lines()
        t.resize(20, 70)
        wide = t.lines()
        t.keys(ENTER)
        t.end()
        once = lambda rows, text: sum(text in row for row in rows) == 1
        return t.problems((once(narrow, "Delete") and max(map(len, narrow)) <= 26, f"wrong after it became narrower: {narrow}"),
                          (once(wide, "Delete 3 files?") and once(wide, "▐ Yes ▌") and once(wide, "line before"), f"wrong after it became wider: {wide}"),
                          (t.lines() == ["line before", "✓ Delete 3 files?  Yes", "got True"], "old lines are left"))

    def dialog_in_pipes():
        t = Window(app, "dialog", stdin="n\n", stdout=False, stderr=False, need=None)
        t.end()
        return t.problems((t.out == "line before\ngot False\n", "the pipe has more than the output of the program"), ("Delete 3 files?" in t.error and "╭" not in t.error, "the question is not in stderr"),
                          ("\x1b" not in t.error, "control codes in a pipe"))

    def dialog_with_its_answer_in_a_pipe():
        t = Window(app, "dialog", stdout=False, need="Esc no")
        t.keys(ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Delete 3 files?  Yes"], "the question is not on the terminal"), (t.out == "line before\ngot True\n", "wrong output"))

    def dialog_on_a_picture():
        t = Window(app, "over", need="Go on?")
        first = t.rows()
        t.resize(12, 44)
        small = t.rows()
        fresh = Window(app, "over", rows=12, cols=44, need="Go on?")
        same = fresh.rows()
        fresh.keys(ESC, "x")
        fresh.end()
        t.size(12, 44)
        t.keys(ENTER)
        after = t.rows()
        t.keys("x")
        t.end()
        return t.problems((len(first) == 20 and "Below" in first[0] and any("▐ Yes ▌" in row for row in first), f"no dialog on the picture: {first}"),
                          (small == same, f"another size gives another picture: {small} and not {same}"),
                          (any("answer True" in row for row in after) and not any("Go on?" in row for row in after), f"the picture is not given back: {after}"),
                          (t.lines() == ["line before", "line after"], "the terminal is not as before"))

    def ctrl_c_in_a_dialog_on_a_picture():
        t = Window(app, "over", need="Go on?")
        t.keys(CTRL_C)
        t.end()
        return t.problems((t.process.returncode in (0, 130), "wrong exit code"), (t.lines()[:1] == ["line before"] and not any("Below" in row for row in t.lines()), "the terminal is not as before"),
                          (t.screen.alt is None, "the second screen of the terminal is still open"))

    def time_limit_of_a_dialog_on_a_picture():
        t = Window(app, "timed", need="Still there?")
        answered = t.until(lambda: any("answer No" in row for row in t.rows()))
        rows = t.rows()
        t.keys("x")
        t.end()
        return t.problems((answered and not any("Still there?" in row for row in rows), f"the default was not taken: {rows}"), (t.lines() == ["line before"], "the terminal is not as before"))

    def message_goes_by_itself():
        t = Window(app, "toast", need="Below")
        t.until(lambda: t.rows()[-1].startswith("╰"))  # the whole picture, and not only its first rows
        before = t.rows()
        t.keys("s")
        shown = t.until(lambda: any("✓ Saved" in row for row in t.rows()), 1)
        gone = t.until(lambda: t.rows() == before)
        left = t.rows()
        t.keys("s", "q")
        t.end()
        return t.problems((shown, "the message does not come"), (gone, f"the message does not go, or the picture below it is damaged: {[pair for pair in zip(before, left) if pair[0] != pair[1]]}"), (t.lines() == ["line before", "line after"], "the terminal is not as before"))

    def list_of_commands():
        t = Window(app, "palette", need="Below")
        t.keys(b"\x10")
        opened = t.rows()
        t.resize(9, 30)
        small = t.rows()
        t.resize(20, 60)
        t.keys("sve", ENTER)
        ran = t.rows()
        t.keys("o")
        direct = t.rows()
        t.keys(b"\x1b.")
        sign = t.rows()
        t.keys(b"\x10", ESC, "q")
        t.end()
        has = lambda rows, text: any(text in row for row in rows)
        return t.problems((has(opened, "Commands") and has(opened, "Open file"), f"Ctrl+P does not open it: {opened}"), (has(small, "Open file") and max(map(len, small)) <= 30, f"wrong in a small window: {small}"),
                          (has(ran, "last saved") and not has(ran, "Commands"), f"the command did not run: {ran}"), (has(direct, "last opened"), f"the key of the command does not work: {direct}"),
                          (has(sign, "last next"), f"Alt with a sign does not work: {sign}"),
                          (t.lines() == ["line before", "line after"], "the terminal is not as before"))

    def guide_from_the_beginning_to_the_end():
        t = Window(app, "guide", need="Name")
        t.keys("shop", ENTER, DOWN)
        t.resize(20, 24)
        narrow = t.lines()
        t.resize(20, 60)
        t.keys(ENTER)
        t.wait(need="got", limit=4)
        t.end()
        rows = [re.sub(r"  [\d.]+ m?s$", "", row) for row in t.lines()]  # the time is never the same
        return t.problems((sum("Kind" in row for row in narrow) == 1 and all(row[:1] in "╭│├◆" for row in narrow[1:]), f"the line is broken in a narrow window: {narrow}"),
                          (rows == ["line before", "╭ Create a project", "│", "├ ✓ Name          shop", "├ ✓ Kind          Console", "│ ✓ Creating files", "│", "╰ shop is ready", "got True"], f"wrong rows: {rows}"))

    def guide_and_ctrl_c():
        t = Window(app, "guide", need="Name")
        t.keys("sh", CTRL_C)
        t.end()
        return t.problems((t.lines() == ["line before", "╭ Create a project", "│", "├ ✗ Name          cancelled", "│", "╰ Cancelled", "got False"], "wrong end"),)

    def guide_in_pipes():
        t = Window(app, "guide", stdin="shop\nweb\n", stdout=False, stderr=False, need=None)
        t.end()
        both = t.out + t.error
        return t.problems(("\x1b" not in both, "control codes in a pipe"), (t.out.endswith("╰ shop is ready\ngot True\n"), "wrong end"), ("├ ✓ Kind          Web" in t.error, "the answers are not in stderr"))

    return [value for value in locals().values() if callable(value)]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
