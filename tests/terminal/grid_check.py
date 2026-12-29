#!/usr/bin/env python3
"""Checks tables, trees, JSON and the pager on the whole window (UI.Browse, UI.Pick, UI.PickMany, UI.Pager) in a real pseudo-terminal.

usage: python3 tests/terminal/grid_check.py [--show]

  1. the window comes back as it was, after an answer, q, Esc and Ctrl+C: the lines before, the cursor, the settings;
  2. chosen=$(tool): the table is on the terminal, only the answer is in the pipe;
  3. cat data | tool: the pipe is data, the keys come from the terminal;
  4. tool > file and TERM=dumb print a normal table or text and do not wait for a key;
  5. low and narrow windows; after another size the picture is the same as in a new window of that size.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import os, signal, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic  # it puts "-" before the arguments, so the next line can be imported too
import resize_check as rc
from input_check import CTRL_C, DOWN, END, ENTER, ESC, RIGHT, UP

LEFT = "\x1b[D"

PAGE_DOWN, CTRL_S = b"\x1b[6~", "\x13"
ic.PROGRAM = '''using Consolette;
var servers = Enumerable.Range(1, 300).Select(i => new Server($"srv-{i}", i % 3 == 0 ? "London" : "Leeds", i * 7 % 100, i % 2 == 0)).ToArray();
string log = string.Join("\\n", Enumerable.Range(1, 200).Select(i => i % 50 == 0 ? $"line {i} has an error" : $"line {i} is fine"));
if (Console.IsOutputRedirected == false) Console.WriteLine("line before");
switch (args[0])
{
    case "browse": UI.Browse("Servers", servers); Console.WriteLine("end"); break;
    case "pick": Console.WriteLine("got " + UI.Pick("Server", servers).Name); break;
    case "many": Console.WriteLine("got " + string.Join(" ", UI.PickMany("Servers", servers).Select(s => s.Name))); break;
    case "catch":
        try { UI.Pick("Server", servers); } catch (OperationCanceledException) { Console.WriteLine("cleaned up"); }
        break;
    case "csv": UI.Browse(Table.FromCsv(Console.In.ReadToEnd())); Console.WriteLine("end"); break;
    case "pager": UI.Pager("app.log", log); Console.WriteLine("end"); break;
    case "short": UI.Pager("app.log", "two\\nlines"); Console.WriteLine("end"); break;
    case "tree": UI.Browse(new Tree("shop").Add("src", s => { for (int i = 1; i <= 60; i++) s.Leaf($"file-{i}.cs"); }).Add("docs", d => d.Leaf("guide.md")).Leaf("README.md")); Console.WriteLine("end"); break;
    case "json": UI.Browse(JsonView.From(Console.In.ReadToEnd()).Depth(1)); Console.WriteLine("end"); break;
    case "less": UI.Pager(Console.In.ReadToEnd()); Console.WriteLine("end"); break;
}
record Server(string Name, string Region, double Load, bool Online);
'''


class Tool(ic.Tool):
    """The program in a window that can get another size."""
    size = staticmethod(rc.Run.size)
    resize = rc.Run.resize

    def all(self):
        return ["".join(row).rstrip() for row in self.screen.g]


def cases(app):
    def browse():
        t = Tool(app, "browse", need="all keys", cols=90)
        first = t.lines()
        t.keys(DOWN, DOWN, CTRL_S, CTRL_S, "?")
        help_ = t.lines()
        t.keys(ESC, "lon")
        typed = t.lines()
        t.keys(ESC, "q")
        t.end()
        return t.problems((first and first[0] == "Servers" and "1 of 300" in first[-1] and any(r.startswith("❯ srv-1 ") for r in first), f"wrong first picture: {first}"),
                          (any("── Keys" in r for r in help_) and any("▼" in r for r in help_), f"wrong picture after the keys: {help_}"),
                          ("/lon" in typed[-1] and "of 300" in typed[-1], f"typing does not filter: {typed}"),
                          (t.lines() == ["line before", "end"], "the window is not as it was before"), (t.process.returncode == 0, "wrong exit code"))

    def pick():
        t = Tool(app, "pick", need="srv-1 ")
        t.keys(DOWN, DOWN, ENTER)
        t.end()
        return t.problems((t.lines() == ["line before", "✓ Server  srv-3", "got srv-3"], "not exactly one line is left"),)

    def pick_with_a_filter_in_one_go():
        t = Tool(app, "pick", need="srv-1 ")
        t.keys("/27 lon\x1b[B\r")  # srv-27, srv-261 with a load of 27.0, srv-270
        t.end()
        return t.problems((t.lines() == ["line before", "✓ Server  srv-261", "got srv-261"], "keys typed ahead are lost"),)

    def choose_several():
        t = Tool(app, "many", need="srv-1 ")
        t.keys(" ", DOWN, DOWN, " ")
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((any("2 chosen" in r for r in shown), f"the number of the chosen rows is not visible: {shown}"), (t.lines()[-1] == "got srv-1 srv-3", "wrong rows"))

    def answer_in_a_pipe():
        t = Tool(app, "pick", stdout=False, need="srv-1 ")
        t.keys(DOWN, ENTER)
        t.end()
        return t.problems((t.out == "got srv-2\n", "the pipe has more than the answer"), (t.lines() == ["✓ Server  srv-2"], "wrong lines on the terminal"))

    def ctrl_c():
        t = Tool(app, "browse", need="srv-1 ")
        t.keys(DOWN, CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["line before"], "the window is not as it was before"))

    def ctrl_c_in_a_question():
        t = Tool(app, "pick", need="srv-1 ")
        t.keys("/lon", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["line before", "✗ Server  cancelled"], "wrong lines"))

    def interrupt_signal():
        t = Tool(app, "catch", need="srv-1 ")
        os.killpg(t.process.pid, signal.SIGINT)
        t.end()
        return t.problems((t.lines() == ["line before", "✗ Server  cancelled", "cleaned up"], "the program could not clean up"), (t.process.returncode == 0, "wrong exit code"))

    def data_from_a_pipe():
        t = Tool(app, "csv", stdin="City,People\nLondon,767131\nLeeds,160577\n", need="London")
        t.keys(RIGHT, CTRL_S)
        shown = t.lines()
        t.keys("q")
        t.end()
        return t.problems((any("▲ People" in r for r in shown), f"the keys do not come from the terminal: {shown}"), (t.lines() == ["line before", "end"], "the window is not as it was before"))

    def table_in_a_file():
        t = Tool(app, "browse", stdout=False, need=None)
        t.end()
        return t.problems(("srv-1 " in t.out and "srv-300" in t.out and t.out.endswith("end\n"), "not all rows are in the file"), ("\x1b" not in t.out and "❯" not in t.out, "it is not a normal table"),
                          (t.lines() == [], "something is on the terminal"))

    def an_empty_pipe_asks_on_the_terminal():
        t = Tool(app, "pick", stdin="", need="srv-1 ", env={"CI": ""})
        t.keys(DOWN, ENTER)
        t.end()
        return t.problems((any("srv-2" in line for line in t.lines()), "the row that was chosen is not there"), (b"needs an answer" not in t.raw, "an error"))

    def no_answer_on_a_build_server():
        t = Tool(app, "pick", stdin="", need="needs an answer", rows=40, env={"CI": "true"})
        t.end(limit=10)
        return t.problems(("needs an answer, but there is no terminal" in "".join(t.lines()), "no clear error"), (t.process.returncode != 0, "the exit code is 0"))

    def simple_terminal():
        t = Tool(app, "browse", env={"TERM": "dumb", "COLORTERM": ""}, need="end", rows=400)
        t.end()
        # The colors of a printed table are the business of UI.Print. Here: no window, and no waiting for a key.
        return t.problems((b"\x1b[?1049h" not in t.raw, "it uses the whole window"), (any("srv-300" in r for r in t.lines()), "not all rows are printed"))

    def low_windows():
        bad = []
        for rows in (1, 2, 3, 5, 8):
            t = Tool(app, "pick", rows=rows, cols=40, need="srv-1 ")
            t.keys(*[DOWN] * 11)
            shown = t.all()
            t.keys(ENTER)
            t.end()
            bad += [f"{rows} rows: the cursor is not visible: {shown}"] if not any(r.startswith("❯ srv-12 ") for r in shown) else []
            bad += t.problems((rows == 1 or t.lines()[-1:] == ["got srv-12"], f"{rows} rows: wrong end"))[0]
        return bad, ""

    def another_size(name, keys, sizes=((12, 40), (30, 100), (6, 24), (20, 70))):
        t = Tool(app, name, rows=20, cols=70, need="1")
        t.keys(*keys)
        bad = []
        for rows, cols in sizes:
            t.resize(rows, cols)
            t.wait(quiet=0.3)
            new = Tool(app, name, rows=rows, cols=cols, need="1")
            new.keys(*keys)
            new.wait(quiet=0.3)
            if t.all() != new.all():
                bad.append(f"{cols}x{rows}: the picture is not the same as in a new window\n" + "\n".join(f"      {a!r:<{cols + 4}} {b!r}" for a, b in zip(t.all(), new.all()) if a != b))
            new.keys("q")
            new.end()
            rc.Run.size(rows, cols)
        t.keys("q")
        t.end()
        more, picture = t.problems((t.lines()[-1:] == ["end"], "wrong end"))
        return bad + more, picture

    def grid_with_another_size():
        return another_size("browse", [DOWN, DOWN, CTRL_S])

    def tree():
        t = Tool(app, "tree", need="all keys", cols=70, rows=12)
        first = t.lines()
        t.keys(DOWN, LEFT)
        closed = t.lines()
        t.keys(RIGHT, END)
        last = t.lines()
        t.keys("-", "+", "\x1b[H")
        opened = t.lines()
        t.keys("q")
        t.end()
        return t.problems((first[:3] == ["▾ shop" + " " * 63 + "┃", "├─ ▾ src" + " " * 61 + "┃", "│  ├─ file-1.cs" + " " * 54 + "│"], f"wrong first picture: {first}"),
                          (closed[:4] == ["▾ shop", "├─ ▸ src  … 60", "├─ ▾ docs", "│  ╰─ guide.md"], f"the left arrow does not close: {closed}"),
                          (any(r.startswith("╰─ README.md") for r in last), f"End does not go to the end: {last}"), (opened[:2] == first[:2], f"+ does not open everything: {opened}"),
                          (t.lines() == ["line before", "end"], "the window is not as it was before"), (t.process.returncode == 0, "wrong exit code"))

    def tree_ctrl_c():
        t = Tool(app, "tree", need="all keys")
        t.keys(DOWN, CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["line before"], "the window is not as it was before"))

    def tree_with_another_size():
        return another_size("tree", [DOWN, DOWN])

    def tree_in_a_file():
        t = Tool(app, "tree", stdout=False, need=None)
        t.end()
        return t.problems((t.out.startswith("shop\n├─ src\n│  ├─ file-1.cs\n") and t.out.endswith("╰─ README.md\nend\n") and "\x1b" not in t.out, f"the file does not have the normal tree: {t.out[:80]}"),)

    def json_from_a_pipe():
        t = Tool(app, "json", stdin='{"id": 7, "customer": {"name": "Ann", "city": "London"}}', need="all keys")
        first = t.lines()
        t.keys(DOWN, DOWN, RIGHT)
        shown = t.lines()
        t.keys("q")
        t.end()
        return t.problems(("  ▸ \"customer\": { … 2 }" in first, f"wrong first picture: {first}"), (any("London" in r for r in shown), f"the keys do not come from the terminal: {shown}"),
                          (t.lines() == ["line before", "end"], "the window is not as it was before"))

    def pager_with_another_size():
        return another_size("pager", [])

    def pager_stays_at_its_line():
        t = Tool(app, "pager", rows=20, cols=70, need="search")
        t.keys(" ", " ")
        first = t.lines()[1 if t.lines()[0] == "app.log" else 0].split("  ")[0]
        shown = []
        for rows, cols in ((9, 30), (30, 90), (20, 70)):
            t.resize(rows, cols)
            t.wait(quiet=0.3)
            shown.append(any(r.startswith(first) for r in t.lines()[:3]))
        t.keys("q")
        t.end()
        return t.problems((all(shown), f"the reader has lost the place, {first!r} is not at the top any more: {shown}"), (t.lines()[-1:] == ["end"], "wrong end"))

    def pager():
        t = Tool(app, "pager", need="search")
        first = t.lines()
        t.keys(" ", PAGE_DOWN, UP)
        moved = t.lines()
        t.keys("/error", ENTER, "n")
        found = t.lines()
        t.keys(END)
        last = t.lines()
        t.keys("q")
        t.end()
        return t.problems((first and first[0] == "app.log" and "line 1 is fine" in first[1], f"wrong first picture: {first}"), (moved != first, "the keys do not scroll"),
                          (any("line 100 has an error" in r for r in found) and "2 of 4" in found[-1], f"the search does not work: {found}"), (any("line 200" in r for r in last), f"End does not work: {last}"),
                          (t.lines() == ["line before", "end"], "the window is not as it was before"))

    def pager_ctrl_c():
        t = Tool(app, "pager", need="search")
        t.keys(" ", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["line before"], "the window is not as it was before"))

    def short_text():
        t = Tool(app, "short", need="end")
        t.end()
        return t.problems((t.lines() == ["line before", "app.log", "two", "lines", "end"], "a text that fits is not simply printed"), (b"\x1b[?1049h" not in t.raw, "it uses the whole window"))

    def text_from_a_pipe():
        t = Tool(app, "less", stdin="".join(f"row {i}\n" for i in range(1, 90)), need="row 1")
        t.keys("G")
        shown = t.lines()
        t.keys("q")
        t.end()
        return t.problems((any("row 89" in r for r in shown), f"the keys do not come from the terminal: {shown}"), (t.lines() == ["line before", "end"], "the window is not as it was before"))

    def text_in_a_file():
        t = Tool(app, "pager", stdout=False, need=None)
        t.end()
        return t.problems((t.out.startswith("app.log\nline 1 is fine\n") and t.out.endswith("line 200 has an error\nend\n") and "\x1b" not in t.out, "the file does not have the text"),)

    return [value for name, value in locals().items() if callable(value) and name != "another_size"]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
