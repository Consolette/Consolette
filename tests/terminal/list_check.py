#!/usr/bin/env python3
"""Checks lists that do more (own keys, items from a server, branches, an order, long names) in a real pseudo-terminal.

usage: python3 tests/terminal/list_check.py [--show]

  1. a key of the program can print and ask in the middle of a list, and the list comes back below it;
  2. items from a server come while the user types, Enter waits for them, and Esc and Ctrl+C work at once;
  3. a blank belongs to the filter while a name goes on with it, and Tab always chooses;
  4. Ctrl with an arrow, Ctrl+S and Ctrl+D arrive as keys and not as signals or flow control;
  5. a roomy list in a low window always shows the current item, and a list without items asks nobody.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import os, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import CTRL_C, DOWN, ENTER, ESC, Tool

RIGHT, UP, TAB, CTRL_D, CTRL_R, CTRL_S, CTRL_UP = "\x1b[C", "\x1b[A", "\t", "\x04", "\x12", "\x13", "\x1b[1;5A"
ic.PROGRAM = '''using Consolette;
string[] cities = ["New Delhi", "New York", "Newark", "Oxford"], users = ["ann", "anton", "brenda", "bruno"];
switch (args[0])
{
    case "own":
        Console.WriteLine("got " + new Select<string>("Branch").Items("main", "fix/login", "old").On("Ctrl+D", "delete", (list, x) =>
        {
            if (!UI.Confirm($"Delete {x}?")) return;
            UI.Ok($"{x} is gone");
            list.Remove(x);
        }).Ask());
        break;
    case "server":
        int wait = int.Parse(args[1]);
        Console.WriteLine(new SearchBox<string>("User").Source(async (text, stop) => { await Task.Delay(wait, stop); return users.Where(u => u.StartsWith(text)); })
            .TryAsk(out string? user) ? "got " + user : "nothing");
        break;
    case "many": Console.WriteLine("got " + string.Join("+", UI.SelectMany("City", cities))); break;
    case "folded": Console.WriteLine("got " + new Select<string>("City").Items(cities).GroupBy(c => c[..1]).Folded().Ask()); break;
    case "order": Console.WriteLine("got " + string.Join(" ", UI.Arrange("First", ["one", "two", "three"]))); break;
    case "cards":
        Console.WriteLine("got " + new Select<int>("Server").Items(Enumerable.Range(1, 40), i => $"srv-{i}").Describe(i => i % 5 == 0 ? string.Join(' ', Enumerable.Repeat("words", 30)) : "short").Style(SelectStyles.Cards).Ask());
        break;
    case "empty": Console.WriteLine(new Select<string>("Server").Items().WhenEmpty("No servers yet.").TryAsk(out _)); break;
    case "grid":
        Console.WriteLine("got " + new DataGrid<City>("City", cities.Select((c, i) => new City(c, 9 - i))).On("Ctrl+R", "remove", (grid, city) =>
        {
            if (!UI.Confirm($"Remove {city.Name}?")) return;
            UI.Ok($"{city.Name} is gone");
            grid.Remove(city);
        }).Ask().Name);
        break;
}
record City(string Name, int Size);
'''


def cases(app):
    def own_key_asks_in_the_middle():
        t = Tool(app, "own", need="Branch")
        t.keys(DOWN, CTRL_D)
        asked = t.lines()
        t.keys("y")
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((any("Delete fix/login?" in r for r in asked) and not any("❯" in r for r in asked), f"the list is still there while the key asks: {asked}"),
                          (shown[:3] == ["✓ Delete fix/login?  Yes", "✓ fix/login is gone", "? Branch"] and "❯ old" in shown, f"wrong picture after the key: {shown}"),
                          (t.lines()[-2:] == ["✓ Branch  old", "got old"], "wrong end"))

    def ctrl_c_in_the_question_of_a_key():
        t = Tool(app, "own", need="Branch")
        t.keys(DOWN, CTRL_D, CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode} and not 130"),)

    def items_from_a_server():
        t = Tool(app, "server", "200", need="User")
        t.wait("❯ ann", limit=4)
        t.keys("br")
        t.wait("❯ brenda", limit=4)
        shown = t.lines()
        t.keys(DOWN, ENTER)
        t.end()
        return t.problems(("  bruno" in shown and not any("ann" in r and "brenda" not in r for r in shown), f"wrong items: {shown}"), (t.lines() == ["✓ User  bruno", "got bruno"], "wrong end"))

    def enter_waits_for_the_items():
        t = Tool(app, "server", "300", need="User")
        t.keys("bru\r")
        t.end()
        return t.problems((t.lines() == ["✓ User  bruno", "got bruno"], "Enter did not wait for the items of the typed text"),)

    def nobody_waits_for_a_slow_server():
        bad = []
        for key, code, last in ((ESC, 0, "nothing"), (CTRL_C, 130, "✗ User  cancelled")):
            t = Tool(app, "server", "60000", need="loading")
            start = time.time()
            t.keys(key)
            t.end()
            bad += t.problems((time.time() - start < 4, "it waits for the server"), (t.process.returncode == code, f"the exit code is {t.process.returncode} and not {code}"), (t.lines()[-1] == last, "wrong end"))[0]
        return bad, ""

    def a_blank_in_the_filter():
        t = Tool(app, "many", need="City")
        t.keys("new york", TAB)
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((shown[0] == "? City  new york" and "❯ ■ New York" in shown, f"wrong picture: {shown}"), (t.lines()[-1] == "got New York", "wrong answer"))

    def branches():
        t = Tool(app, "folded", need="City")
        first = t.lines()
        t.keys(RIGHT, DOWN, DOWN)
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems(("❯ ▸ N  3" in first, f"the groups are not closed: {first}"), ("❯     New York" in shown and "  ▸ O  1" in shown, f"wrong picture: {shown}"), (t.lines()[-1] == "got New York", "wrong answer"))

    def an_order():
        t = Tool(app, "order", need="First")
        t.keys(DOWN, DOWN, CTRL_UP, " ", UP)
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems(("↕ 1. three" in shown, f"the item does not move: {shown}"), (t.lines()[-1] == "got three one two", "wrong order"))

    def roomy_list_in_low_windows():
        bad = []
        for rows in (4, 6, 9, 14, 30):
            t = Tool(app, "cards", need="Server", rows=rows, cols=40)
            for _ in range(24):
                t.keys(DOWN)
            shown = t.lines()
            t.keys(ENTER)
            t.end()
            bad += t.problems((any(r.startswith("▌ srv-25") for r in shown), f"{rows} rows: the current item is not visible: {shown}"), (t.lines() == ["✓ Server  srv-25", "got 25"], f"{rows} rows: wrong end"))[0]
        return bad, ""

    def without_items():
        t = Tool(app, "empty", need="False")
        t.end()
        return t.problems((t.lines() == ["✗ Server  No servers yet.", "False"], "somebody is asked without items"),)

    def typing_in_a_grid():
        t = Tool(app, "grid", need="Oxford")
        t.keys(RIGHT, CTRL_S, "new")
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((any("▲ Size" in r for r in shown), f"Ctrl+S does not sort: {shown}"), ("/new" in shown[-1] and "3 of 4" in shown[-1], f"typing does not filter: {shown}"), (t.lines()[-1] == "got Newark", "wrong row"))

    def own_key_in_a_grid():
        t = Tool(app, "grid", need="Oxford")
        t.keys("york", CTRL_R)
        asked = t.lines()
        t.keys("y")
        shown = t.lines()
        t.keys(ESC, ENTER)
        t.end()
        return t.problems((any("Remove New York?" in r for r in asked), f"the key does not ask: {asked}"), (any("0 of 3" in r for r in shown), f"the row is still there: {shown}"),
                          (t.lines()[-2:] == ["✓ City  New Delhi", "got New Delhi"], "wrong end"))

    return [value for value in list(locals().values()) if callable(value)]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
