#!/usr/bin/env python3
"""Prints components the way a user does (one call, no sizes) and looks at the result.

  python3 tests/terminal/print_check.py [--show]     build the solution first (Release)

Each case runs a small program in a terminal of a given size, or through a pipe, and compares
what is on the screen between the lines "A" and "B" with what a user expects.
"""
import multiprocessing, os, shutil, subprocess, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
import re, signal, time
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc

PROGRAM = r'''
using Consolette; using Consolette.Rendering;
var items = Enumerable.Range(1, 20).Select(i => new Item($"bar{i:00}", i)).ToList();
BarChart Chart(int n) { var c = new BarChart(); foreach (var x in items.Take(n)) c.Add(x.Name, x.V); return c; }
StyledLine Line() => UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms");
string address = "https://example.com/a/very/long/address/that/does/not/fit";
void WaitForTheCheck() { if (Environment.GetEnvironmentVariable("GO") is { } go) while (!File.Exists(go)) Thread.Sleep(10); }
string text = "The deployment of version 2.4.1 needs about five minutes on every server";
Console.WriteLine("A");
switch (args[0])
{
    case "line": Line().Print(); break;
    case "printline": UI.Print(Line()); break;
    case "chart": UI.Print(Chart(20)); break;
    case "panetext": UI.Print(new Pane().Title("Info").Add(text)); break;
    case "panelines": UI.Print(new Pane().Title("Info").Add("one\ntwo")); break;
    case "panechart": UI.Print(new Pane().Title("Info").Add(Chart(3))); break;
    case "confirm": Console.WriteLine("answer " + UI.Confirm("Deploy version 2.4.1 of the billing service now?")); break;
    case "measure": Console.WriteLine(Chart(6).Measure(100).Height); break;
    case "grow":
        void Draw(ScreenBuffer b) { b.WriteText(0, 0, "hello", UiStyle.Plain); b.WriteText(0, 1, "world", UiStyle.Plain); b.WriteText(100, 0, "far", UiStyle.Plain); b.WriteText(0, 30, "deep", UiStyle.Plain); }
        var small = ScreenBuffer.Create(); Draw(small);
        var full = ScreenBuffer.Create(103, 31); Draw(full);
        int wrong = 0;
        for (int row = 0; row < 31; row++) for (int col = 0; col < 103; col++) if (small.ReadCell(col, row).Rune != full.ReadCell(col, row).Rune) wrong++;
        Console.WriteLine($"{small.Width}x{small.Height} wrong {wrong}"); break;
    case "growrows":
        long before = GC.GetTotalAllocatedBytes();
        var list = ScreenBuffer.Create();
        for (int i = 0; i < 200; i++) list.WriteText(0, i, $"row {i}", UiStyle.Plain);
        long megabytes = (GC.GetTotalAllocatedBytes() - before) / 1_000_000;
        int bad = Enumerable.Range(0, 200).Count(i => list.ReadCell(4, i).Rune.ToString() != i.ToString()[..1]);
        Console.WriteLine($"{list.Width}x{list.Height} wrong {bad} {(megabytes < 10 ? "ok" : megabytes + " MB")}"); break;
    case "growprint":
        var steps = ScreenBuffer.Create();
        for (int i = 0; i < 5; i++) steps.WriteText(i, i, $"row {i}", UiStyle.Plain);
        steps.Print(); break;
    case "growfill":
        void Paint(ScreenBuffer b) { b.WriteText(0, 0, "x", UiStyle.Plain); b.WriteText(20, 5, "y", UiStyle.Plain); b.WriteText(0, 10, "z", UiStyle.Plain); b.Fill(1, 1, 4, 2, new System.Text.Rune('#'), UiStyle.Plain); b.Fill(6, 1, 4, 2, new System.Text.Rune(0), UiStyle.Plain); }
        var grown = ScreenBuffer.Create(); Paint(grown);
        var plain = ScreenBuffer.Create(21, 11); Paint(plain);
        int different = 0;
        for (int row = 0; row < 11; row++) for (int col = 0; col < 21; col++) if (grown.ReadCell(col, row).Rune != plain.ReadCell(col, row).Rune) different++;
        Console.WriteLine($"{grown.Width}x{grown.Height} wrong {different}"); break;
    case "latin": UI.Table(new[] { "one", "two" }, TableStyles.Rounded); UI.Ok("Done"); break;
    case "json":
        UI.App("shop", "A small shop").Json().Command("list", "Shows all", c => c.Do(() =>
        {
            UI.Ok("Here they are");
            UI.Table(["Name", "Town", "Free space"], [["Zoë", "東京", 1.5]]);
        })).Run(["list", "--json"]); break;
    case "latinwide": UI.Print(new Pane("✅ Build", "語 wide", "plain").Title("Jobs")); break;
    case "widecell": new Table("Text", "N").Row(string.Join(' ', Enumerable.Repeat("word", 30)), 1).Print(); break;
    case "lineindent": UI.Line("  - ").Accent("build").Print(); break;
    case "linebreak": UI.Line("one\ntwo ").Accent("three").Print(); break;
    case "lineempty": UI.Line("").Print(); break;
    case "panelongword": UI.Print(new Pane().Title("Link").Add("See " + address + " for details")); break;
    case "paneindent": UI.Print(new Pane().Title("Steps").Add("Steps:\n  - build\n  - test").Expand()); break;
    case "panetitle": UI.Print(new Pane().Title("A rather long title for a small pane").Add("x")); break;
    case "confirmlong": Console.WriteLine("answer " + UI.Confirm("Open " + address + " now?")); break;
    case "live": UI.Live(live => { for (int i = 0; i < 4; i++) { live.Show(new Pane().Title("Job").Add($"step {i}")); Thread.Sleep(50); } }); break;
    case "livehigh": UI.Live(live => { foreach (string word in new[] { "old", "new" }) live.Show(new Stack(Enumerable.Range(0, 40).Select(i => UI.Line($"{word} {i}")).ToArray())); }); break;
    case "tasks": UI.TabProgress = true; UI.Progress(p =>
        {
            var one = p.Add("One", 100); var two = p.Add("Two"); var three = p.Add("Three", 5).Later();
            for (int i = 0; i < 20; i++)
            {
                one.Advance(5); Thread.Sleep(30);
                if (i == 5) UI.Say("said"); if (i == 8) { Console.Write("wri"); Console.WriteLine("tten"); } if (i == 10) Console.Error.WriteLine("to the error stream");
            }
            WaitForTheCheck(); two.Fail("no answer"); three.Skip("not needed");
        }); break;
    case "tasksfast": UI.Progress("Fast", 30_000_000, t => { var end = DateTime.UtcNow.AddSeconds(1.5); while (DateTime.UtcNow < end) for (int i = 0; i < 1000; i++) t.Advance(); t.Done(); }); break;
    case "tasksmany": UI.Progress(p =>
        {
            var tasks = Enumerable.Range(1, 30).Select(i => p.Add($"task {i:00}", 4)).ToList();
            Parallel.ForEach(tasks, t => { for (int i = 0; i < 4; i++) { Thread.Sleep(10); t.Advance(); UI.Say($"line of {t.Name}"); } });
        }); break;
    case "status": { using var status = UI.Status("Connecting"); Thread.Sleep(300); status.Ok("Connected"); status.Text("Loading"); Thread.Sleep(300); status.Error("No answer"); } break;
    case "statusask": UI.Status("Working", s => { Thread.Sleep(200); Console.WriteLine("answer " + UI.Confirm("Go on now?")); Thread.Sleep(600); }); break;
    case "steps": new TaskList().Add("Build", s => { s.Text("12 projects"); Thread.Sleep(200); }).Group("Test", g => g.Together().Add("a", () => Thread.Sleep(150)).Add("b", () => Thread.Sleep(100))).Add("Upload", () => throw new Exception("no answer")).Add("Restart", () => { }).Run(); break;
    case "write": UI.Write("Copying ... "); UI.Write($"<success>{3}</> files of {1500:bytes} "); Thread.Sleep(600); UI.Say("done"); break; // so slow is a busy computer
    case "writelive": UI.Status("Working", s => { Thread.Sleep(150); UI.Write("wri"); Thread.Sleep(150); UI.Write($"<b>tt</>en\n"); Thread.Sleep(150); }); break;
    case "log": UI.Log.From("Web").Info("Server started and it is ready for a lot of people now", ("port", 5000)); break;
    case "stopped": case "crash": case "exit": UI.TabProgress = true; UI.Progress("Copy", 100, t =>
        {
            t.Advance(40); Thread.Sleep(300);
            if (args[0] == "crash") throw new InvalidOperationException("it broke");
            WaitForTheCheck();
            if (args[0] == "exit") Environment.Exit(3);
            Thread.Sleep(20_000);
        }); break;
    case "flow": UI.Markdown("```mermaid\nflowchart LR\nBuild --> Test\nTest -->|ok| Deploy\nTest -->|failed| Fix\n```"); break;
    case "hex": UI.Hex("Hello, London!!!"u8.ToArray()); break;
    case "skeleton": UI.Live(live => { live.Show(new Skeleton(2)); Thread.Sleep(700); WaitForTheCheck(); live.Show("12 orders"); }); break;
    // A program that shows a message and a table must not load the parts of .NET for JSON, the web and forms: that is time at every start.
    case "loads":
        UI.Say($"<b>Ready</> in <success>23 ms</>");
        UI.Table(new[] { new Item("api", 41.5) });
        Console.WriteLine("too much: " + string.Join(" ", AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).Where(name =>
            name!.StartsWith("System.Text.Json") || name.StartsWith("System.Net") || name.StartsWith("System.Component") || name.StartsWith("System.Data") || name.StartsWith("System.Xml") || name.Contains("Regular"))));
        break;
    case "growwide": var wide = ScreenBuffer.Create(); wide.WriteText(0, 0, "日本語", UiStyle.Plain); Console.WriteLine(wide.Width); break;
}
Console.WriteLine("B");
record Item(string Name, double V);
'''
SENTENCE = "Connected to db-prod in 23 ms"
WORDS = "The deployment of version 2.4.1 needs about five minutes on every server".split()
ADDRESS = "https://example.com/a/very/long/address/that/does/not/fit"
QUESTION = "? Deploy version 2.4.1 of the billing service now? [y/N]"


def between(lines):
    lines = [l.rstrip() for l in lines]
    start = lines.index("A") + 1 if "A" in lines else 0
    end = lines.index("B") if "B" in lines else len(lines)
    return lines[start:end]


def framed(lines, width):
    return len(lines) > 2 and all(len(l) == width and l[0] in "╭│╰" and l[-1] in "╮│╯" for l in lines)


def joined(lines):
    return "".join(l.strip("│ ") for l in lines)


def words(lines):
    return " ".join(" ".join(l.strip("│┃║| ") for l in lines).split())


# name, argument, rows and columns (None: through a pipe), test of the lines between A and B, explanation
CASES = [
    ("UI.Line is one line", "line", (24, 80), lambda l: l == [SENTENCE], "one sentence must be one line, without empty lines below it"),
    ("UI.Line wraps at 20 columns", "line", (24, 20), lambda l: words(l) == SENTENCE and len(l) == 2, "two full lines expected, wrapped between words"),
    ("UI.Print(UI.Line)", "printline", (24, 80), lambda l: l == [SENTENCE], "must show the same as .Print()"),
    ("UI.Write stays in the line", "write", (24, 80), lambda l: l == ["Copying ... 3 files of 1.5 kB done"], "two UI.Write and one UI.Say are one line"),
    ("UI.Write through a pipe", "write", None, lambda l: l == ["Copying ... 3 files of 1.5 kB done"], "the same line, without codes"),
    ("UI.Write while something moves", "writelive", (24, 80), lambda l: l.count("written") == 1 and not any("wri" in x and x != "written" for x in l), "the line waits above the moving one until it is whole"),
    ("A message and a table load nothing else", "loads", None, lambda l: l[-1] == "too much:", "parts of .NET are loaded that a message and a table do not need"),
    ("UI.Line through a pipe", "line", None, lambda l: l == [SENTENCE], "plain text in one line, no escape codes"),
    ("UI.Print(chart) has no empty lines", "chart", (40, 100), lambda l: len(l) == 20 and all("bar" in x for x in l), "20 bars must be 20 lines"),
    ("UI.Print(chart) through a pipe", "chart", None, lambda l: len(l) == 20 and "\x1b" not in "".join(l), "20 plain lines, no escape codes"),
    ("Measure of a chart", "measure", (24, 80), lambda l: l == ["6"], "6 bars are 6 rows"),
    ("Pane with long text", "panetext", (24, 40), lambda l: all(w in words(l).split() for w in WORDS), "the text must wrap inside the pane, no word may be lost"),
    ("Pane with two lines", "panelines", (24, 40), lambda l: len(l) == 4 and "one" in l[1] and "two" in l[2], "\\n must start a new line in the pane"),
    ("Pane with a chart", "panechart", (24, 60), lambda l: len(l) == 5, "3 bars and 2 border lines are 5 lines"),
    ("Pane through a pipe", "panelines", None, lambda l: "\x1b" not in "".join(l), "no escape codes in a pipe"),
    ("UI.Confirm at 30 columns", "confirm", (24, 30), lambda l: words(l).startswith(QUESTION), "the whole question and [y/N] must be visible"),
    ("UI.Confirm at 20 columns", "confirm", (24, 20), lambda l: words(l).startswith(QUESTION), "the whole question and [y/N] must be visible"),
    ("ScreenBuffer.Create() keeps every cell", "grow", (24, 80), lambda l: l == ["103x31 wrong 0"], "after growing, every cell must be where it was written"),
    ("ScreenBuffer.Create() with wide characters", "growwide", (24, 80), lambda l: l == ["6"], "three characters of width 2 are 6 columns"),
    ("ScreenBuffer.Create() with 200 rows", "growrows", (24, 80), lambda l: l == ["7x200 wrong 0 ok"], "200 short rows are a few KB, and every row must be there"),
    ("ScreenBuffer.Create().Print()", "growprint", (24, 80), lambda l: l == [" " * i + f"row {i}" for i in range(5)], "all five rows must be printed"),
    ("ScreenBuffer.Create() and Fill", "growfill", (24, 80), lambda l: l == ["21x11 wrong 0"], "Fill must hit the same cells as in a buffer with a fixed size"),
    ("UI.Line keeps the indentation", "lineindent", (24, 80), lambda l: l == ["  - build"], "spaces at the start belong to the text"),
    ("UI.Line with a line break", "linebreak", (24, 80), lambda l: l == ["one", "two three"], "\\n must start a new line"),
    ("UI.Line without text", "lineempty", (24, 80), lambda l: l == [""], "one empty line, like Console.WriteLine() and like the pipe"),
    ("Pane with a word that is too long", "panelongword", (24, 40), lambda l: framed(l, 40) and ADDRESS in joined(l), "the word must be broken, the right border must stay and nothing may be lost"),
    ("Pane keeps the indentation", "paneindent", (24, 40), lambda l: framed(l, 40) and any(x.startswith("│   - build") for x in l), "spaces at the start of a line belong to the text"),
    ("Pane with a title that is too long", "panetitle", (24, 24), lambda l: framed(l, 24) and "A rather" in l[0] and "  " not in l[0], "the title must be shortened, the border must stay"),
    ("UI.Live leaves the last picture", "live", (24, 40), lambda l: len(l) == 3 and "step 3" in l[1], "every picture must replace the one before"),
    ("UI.Live through a pipe", "live", None, lambda l: len(l) == 3 and "step 3" in l[1] and "\x1b" not in "".join(l), "a pipe gets only the last picture"),
    ("UI.Live higher than the window", "livehigh", (10, 40), lambda l: l == [f"new {i}" for i in range(32, 40)], "at the end all 40 rows are written, so the last ones stand in the window"),
    ("A flow chart beside each other", "flow", (24, 80), lambda l: len(l) == 6 and "Build" in l[3] and "Test" in l[3] and "▶│ Fix" in l[4], "with room the boxes go from left to right"),
    ("A flow chart in a narrow window", "flow", (24, 30), lambda l: len(l) == 13 and "Build" in l[1] and "Fix" in l[11] and max(map(len, l)) <= 30, "without room they go from the top to the bottom"),
    ("UI.Hex at 40 columns", "hex", (24, 40), lambda l: l == ["0000  48 65 6C 6C 6F 2C 20 4C │ Hello, L", "0008  6F 6E 64 6F 6E 21 21 21 │ ondon!!!"], "eight bytes fill the row to its last column"),
    ("A skeleton makes room for the content", "skeleton", (24, 40), lambda l: l == ["12 orders"], "nothing of the bars may stay"),
    ("A skeleton through a pipe", "skeleton", None, lambda l: l == ["12 orders"], "a pipe gets only the content"),
    ("UI.Confirm with a word that is too long", "confirmlong", (24, 24), lambda l: ADDRESS in joined(l).replace(" ", "") and "[y/N]" in joined(l), "the word must be broken, nothing may be lost"),
]


# Things that move. name, argument, size (None: a pipe), keys or a signal, test of the whole run, explanation
def lines_of(run):
    return between(run.lines())


def given_back(run):
    """The cursor is visible and the tab of the terminal shows no progress any more."""
    tab = re.findall(rb"\x1b\]9;4;(\d)", run.screen.raw)
    return run.screen.visible and (not tab or tab[-1] == b"0")


def tasks_end(l):
    return (len(l) == 6 and l[:3] == ["said", "written", "to the error stream"] and re.fullmatch(r"✓ One    ━+  100%  \d\.\d s", l[3])
            and l[4] == "✗ Two    no answer" and l[5] == "– Three  skipped: not needed")


PLAIN_TASKS = r"▸ One\n▸ Two\n(▸ One: \d+%.*\n)*said\n(▸ One: \d+%.*\n)*written\n(▸ One: \d+%.*\n)*✓ One in \d+(\.\d)? m?s\n✗ Two: no answer in .*s\n– Three: skipped, not needed"
LATIN = ["+-------+", "| Value |", "+-------+", "| one   |", "| two   |", "+-------+", "v Done"]
MOVING = [
    ("Tasks: text goes above, one row stays for each", "tasks", (24, 60), None, lambda r: tasks_end(lines_of(r)),
     "three lines of text, then one row for every task"),
    ("Tasks: the cursor and the tab", "tasks", (24, 60), lambda r: b"\x1b]9;4;1;" in r.screen.raw, lambda r: given_back(r) and b"\x1b]9;4;1;" in r.screen.raw, "the tab shows the progress, and at the end both are given back"),
    ("Tasks in a small window", "tasks", (6, 60), None, lambda r: lines_of(r)[-3:][0].startswith("✓ One") and given_back(r), "the picture must stay whole while it scrolls"),
    ("Tasks through a pipe", "tasks", None, None, lambda t: re.fullmatch(PLAIN_TASKS, t) and "\x1b" not in t and "\r" not in t, "short lines without control characters"),
    ("Tasks through a pipe with FORCE_COLOR", "tasks", None, {"FORCE_COLOR": "1"},
     lambda t: "\x1b[" in t and re.fullmatch(PLAIN_TASKS, re.sub(r"\x1b\[[\d;]*m", "", t)), "colors, but nothing may move"),
    ("A very fast task", "tasksfast", (24, 60), None, lambda r: len(lines_of(r)) == 1 and lines_of(r)[0].startswith("✓ Fast") and len(r.screen.raw) < 12_000,
     "at most 20 pictures in a second, and only what changed"),
    ("30 tasks on many threads in 12 rows", "tasksmany", (12, 60), None,
     lambda r: sorted(re.findall(r"line of task \d\d", r.screen.raw.decode("utf-8", "ignore"))) == sorted(f"line of task {i:02}" for i in range(1, 31) for _ in range(4))
     and [l[:9] for l in lines_of(r)] == [f"✓ task {i:02}" for i in range(21, 31)][-len(lines_of(r)):] and given_back(r), "every line is written once, and at the end every task has its row"),
    ("The light of a skeleton moves by itself", "skeleton", (24, 40), lambda r: len(set(re.findall(rb"38;2;[\d;]*|38;5;\d+", r.screen.raw))) > 3, lambda r: len(set(re.findall(rb"38;2;[\d;]*|38;5;\d+", r.screen.raw))) > 3 and lines_of(r) == ["12 orders"] and given_back(r),
     "one Show is enough, the colors of the bars change"),
    ("UI.Status", "status", (24, 60), None, lambda r: [re.sub(r"  \d.*", "", l) for l in lines_of(r)] == ["✓ Connected", "✗ No answer"] and given_back(r), "one line for each step"),
    ("A question inside UI.Status", "statusask", (24, 60), "y", lambda r: [re.sub(r"  \d.*", "", l) for l in lines_of(r) if l][-2:] == ["answer True", "✓ Working"]
     and sum("Go on now?" in l for l in lines_of(r)) == 1 and given_back(r), "the question must not be mixed with the spinner"),
    ("TaskList", "steps", (24, 60), None, lambda r: [l.split("  ")[0] if l[0] != " " else l.split()[0] for l in lines_of(r)] == ["✓ Build", "✓ Test", "✓", "✓", "✗ Upload", "no", "– Restart"]
     and given_back(r), "one row for every step, the error below its step"),
    ("TaskList through a pipe", "steps", None, None, lambda t: "✗ Upload: no answer" in t and "– Restart: did not run" in t and "\x1b" not in t and "\r" not in t, "a line for every start and end"),
    ("UI.Log wraps below the text", "log", (24, 50), None, lambda r: len(lines_of(r)) > 1 and all(l.startswith(" " * 17) for l in lines_of(r)[1:]), "the second row must begin below the text"),
    ("UI.Log through a pipe", "log", None, None, lambda t: re.fullmatch(r"\d\d:\d\d:\d\d  info   Web       Server started and it is ready for a lot of people now  port=5000", t), "one row for one line"),
    ("Ctrl+C while something moves", "stopped", (24, 60), signal.SIGINT, lambda r: given_back(r) and b"\x1b]9;4;1;40" in r.screen.raw and "40%" in "".join(r.lines()), "the cursor must come back"),
    ("The end from outside while something moves", "stopped", (24, 60), signal.SIGTERM, lambda r: given_back(r) and "40%" in "".join(r.lines()), "the cursor must come back"),
    ("A crash while something moves", "crash", (24, 100), None, lambda r: given_back(r) and any("✗ Copy  it broke" in l for l in r.lines()) and any("InvalidOperationException" in l for l in r.lines()),
     "the cursor must come back, and the error is readable"),
    ("A pipe that is not UTF-8", "latin", None, {"LC_ALL": "en_US.ISO8859-1"}, lambda t: t.split("\n") == LATIN, "ASCII signs instead of ?"),
    ("A terminal that is not UTF-8", "latin", (24, 60), {"LC_ALL": "en_US.ISO8859-1"}, lambda r: lines_of(r) == LATIN and r.screen.raw.isascii(), "ASCII signs instead of broken ones"),
    ("Wide signs in a terminal that is not UTF-8", "latinwide", (24, 60), {"LC_ALL": "en_US.ISO8859-1"},
     lambda r: lines_of(r) == ["+- Jobs ---+", "| v  Build |", "| ?  wide  |", "| plain    |", "+----------+"], "the frame stays straight"),
    ("Data for another program", "json", None, {"LC_ALL": "en_US.UTF-8"}, lambda t: t == '[{"name":"Zoë","town":"東京","freeSpace":1.5}]', "nothing but the data is in the result"),
    ("Data in a pipe that is not UTF-8", "json", None, {"LC_ALL": "en_US.ISO8859-1"}, lambda t: t == r'[{"name":"Zo\u00eb","town":"\u6771\u4eac","freeSpace":1.5}]', "every program reads the same names in it"),
    ("Data in a terminal", "json", (24, 60), {"LC_ALL": "en_US.UTF-8"},
     lambda r: lines_of(r) == ["✓ Here they are", "[", "  {", '    "name": "Zoë",', '    "town": "東京",', '    "freeSpace": 1.5', "  }", "]"] and len(set(re.findall(rb"38;2;[\d;]*|38;5;\d+", r.screen.raw))) > 2,
     "a person sees it with colors, one value in a row"),
    ("A terminal with UTF-8", "latin", (24, 60), {"LC_ALL": "en_US.UTF-8"}, lambda r: lines_of(r)[0] == "╭───────╮" and lines_of(r)[-1] == "✓ Done", "lines and signs"),
    ("A terminal without codes", "latin", (24, 60), {"LC_ALL": "en_US.UTF-8", "TERM": "dumb", "COLORTERM": ""},
     lambda r: lines_of(r)[0] == "╭───────╮" and lines_of(r)[-1] == "✓ Done" and b"\x1b" not in r.screen.raw, "with TERM=dumb codes would be seen as text"),
    ("A long cell in a wide pipe", "widecell", None, {"COLUMNS": "200", "TERM": "xterm-256color"}, lambda t: len(t.split("\n")) == 3 and t.endswith("word  1"), "one row, so that grep finds it"),
    ("Environment.Exit while something moves", "exit", (24, 60), lambda r: "40%" in "".join(r.lines()), lambda r: given_back(r) and "40%" in "".join(r.lines()), "the cursor must come back"),
]


class Tape(rc.Screen):
    """A screen that also keeps everything that was sent to it."""
    raw = b""

    def feed(self, data):
        self.raw += data
        super().feed(data)


def moving(item):
    index, app = item
    name, arg, size, extra, ok, why = MOVING[index]
    try:
        if size is None:
            env = {k: v for k, v in os.environ.items() if k not in ("FORCE_COLOR", "CLICOLOR_FORCE", "NO_COLOR")}
            out = subprocess.run([*app, arg], capture_output=True, text=True, encoding="utf-8", timeout=30, env={**env, **(extra or {})}).stdout
            shown = out.split("A\n", 1)[-1].rsplit("B\n", 1)[0].rstrip("\n")
            return name, None if ok(shown) else why, shown.split("\n")
        rc.Screen = Tape
        before, go = rc.sc.ENV, tempfile.mktemp(prefix="consolette-go-")
        rc.sc.ENV = {**before, **(extra if isinstance(extra, dict) else {}), **({"GO": go} if callable(extra) else {})}
        run = rc.Run([*app, arg], *size, limit=0.1)
        rc.sc.ENV = before
        if callable(extra):  # the program waits until the picture is really there, on a slow computer too
            rc.until(run, lambda: extra(run), 15)
            open(go, "w").close()
        elif isinstance(extra, str):
            rc.until(run, lambda: any("Go on now?" in l for l in run.lines()), 15)
            run.keys(extra)
        elif isinstance(extra, tuple):  # the program waits, because on a busy computer the first picture can come later than any fixed time
            rc.until(run, lambda: extra[0](run), 15)
            run.keys(extra[1])
        elif extra is not None and not isinstance(extra, dict):
            rc.until(run, lambda: any("40%" in l for l in run.lines()), 15)
            os.killpg(run.process.pid, extra)
        rc.until(run, lambda: run.process.poll() is not None, 15)
        ended = run.process.poll() is not None
        if os.path.exists(go):
            os.remove(go)
        run.wait(quiet=0.2, limit=1)
        lines = run.lines()
        good = ended and ok(run)
        codes = b" ".join(re.findall(rb"\x1b\[\?25[hl]|\x1b\]9;4;[\d;]*", run.screen.raw)).decode()
        run.close()
        return name, None if good else f"{why} (cursor and tab: {codes[:300]} ... {codes[-60:]})" if ended else "it does not end", [l for l in lines if l]
    except Exception as e:
        return name, f"{type(e).__name__}: {e}", []


def job(item):
    index, app = item
    name, arg, size, ok, why = CASES[index]
    try:
        if size is None:
            out = subprocess.run([*app, arg], capture_output=True, text=True, timeout=30).stdout
            lines = between(out.split("\n"))
        else:
            # The whole line, because "1.5 kB" has a B too, and the rest of that line comes later.
            run = rc.Run([*app, arg], *size, need="now?" if arg.startswith("confirm") else "\nB\n", limit=8)
            lines = between(run.lines())
            if arg.startswith("confirm"):
                lines = [l for l in lines if l.strip()]
            run.close()
        return name, None if ok(lines) else why, lines
    except Exception as e:
        return name, f"{type(e).__name__}: {e}", []


def main():
    # A shell starts background jobs (`&`, as in tools/check.sh) with SIGINT ignored, and the programs
    # under test inherit that, so Ctrl+C would do nothing. Set it back to normal.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    if not os.path.exists(rc.LIBRARY):
        sys.exit("print_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-print-"))
    with open(os.path.join(work, "printcheck.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                # A buffer that grows without limit must end with an error, not fill the memory of the computer.
                '<RuntimeHostConfigurationOption Include="System.GC.HeapHardLimit" Value="536870912" />'
                f'<Reference Include="Consolette"><HintPath>{rc.LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w") as f:
        f.write(PROGRAM)
    if os.path.exists(os.path.join(rc.ROOT, "global.json")):
        shutil.copy(os.path.join(rc.ROOT, "global.json"), work)
    r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if r.returncode:
        print(r.stdout[-2000:])
        sys.exit("print_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "printcheck.dll")]
    failed = 0
    with multiprocessing.get_context("fork").Pool(min(10, 2 * os.cpu_count())) as pool:
        results = [*pool.imap(job, [(i, app) for i in range(len(CASES))]), *pool.imap(moving, [(i, app) for i in range(len(MOVING))])]
        for name, why, lines in results:
            print(("FAIL " if why else "PASS ") + name)
            if why:
                failed += 1
                print("     ", why.replace("\x1b", "<ESC>"))
                shown = lines if SHOW else lines[:6]
                for l in shown:
                    print("      |" + l.replace("\x1b", "<ESC>")[:110])
                if len(lines) > len(shown):
                    print(f"      ... {len(lines)} lines")
    shutil.rmtree(work)
    print(f"print_check: {len(CASES) + len(MOVING)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
