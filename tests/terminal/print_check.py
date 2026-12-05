#!/usr/bin/env python3
"""Prints components the way a user does (one call, no sizes) and looks at the result.

  python3 tests/terminal/print_check.py [--show]     build the solution first (Release)

Each case runs a small program in a terminal of a given size, or through a pipe, and compares
what is on the screen between the lines "A" and "B" with what a user expects.
"""
import multiprocessing, os, shutil, subprocess, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc

PROGRAM = r'''
using Consolette; using Consolette.Layout; using Consolette.Rendering; using Consolette.Style;
var items = Enumerable.Range(1, 20).Select(i => new Item($"bar{i:00}", i)).ToList();
BarChart Chart(int n) { var c = new BarChart(); foreach (var x in items.Take(n)) c.Add(x.Name, x.V); return c; }
StyledLine Line() => UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms");
string address = "https://example.com/a/very/long/address/that/does/not/fit";
string text = "The deployment of version 2.4.1 needs about five minutes on every server";
Console.WriteLine("A");
switch (args[0])
{
    case "line": Line().Print(); break;
    case "printline": UI.Print(Line()); break;
    case "chart": UI.Print(Chart(20)); break;
    case "panetext": UI.Print(new Pane { Title = "Info" }.WithContent(text)); break;
    case "panelines": UI.Print(new Pane { Title = "Info" }.WithContent("one\ntwo")); break;
    case "panechart": UI.Print(new Pane { Title = "Info" }.WithContent(Chart(3))); break;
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
    case "lineindent": UI.Line("  - ").Accent("build").Print(); break;
    case "linebreak": UI.Line("one\ntwo ").Accent("three").Print(); break;
    case "lineempty": UI.Line("").Print(); break;
    case "panelongword": UI.Print(new Pane { Title = "Link" }.WithContent("See " + address + " for details")); break;
    case "paneindent": UI.Print(new Pane { Title = "Steps" }.WithContent("Steps:\n  - build\n  - test")); break;
    case "panetitle": UI.Print(new Pane { Title = "A rather long title for a small pane" }.WithContent("x")); break;
    case "confirmlong": Console.WriteLine("answer " + UI.Confirm("Open " + address + " now?")); break;
    case "live": UI.Live(live => { for (int i = 0; i < 4; i++) { live.Show(new Pane { Title = "Job" }.WithContent($"step {i}")); Thread.Sleep(50); } }); break;
    case "livehigh": UI.Live(live => { foreach (string word in new[] { "old", "new" }) live.Show(new Stack(Enumerable.Range(0, 40).Select(i => UI.Line($"{word} {i}")).ToArray())); }); break;
    case "growwide": var wide = ScreenBuffer.Create(); wide.WriteText(0, 0, "日本語", UiStyle.Plain); Console.WriteLine(wide.Width); break;
}
Console.WriteLine("B");
record Item(string Name, double V);
'''
SENTENCE = "Connected to db-prod in 23 ms"
WORDS = "The deployment of version 2.4.1 needs about five minutes on every server".split()
ADDRESS = "https://example.com/a/very/long/address/that/does/not/fit"
QUESTION = "Deploy version 2.4.1 of the billing service now? [y/N]"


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
    ("UI.Live higher than the window", "livehigh", (10, 40), lambda l: l == [f"new {i}" for i in range(1, 9)], "it must stay inside the window, old rows may not stay above"),
    ("UI.Confirm with a word that is too long", "confirmlong", (24, 24), lambda l: ADDRESS in joined(l).replace(" ", "") and "[y/N]" in joined(l), "the word must be broken, nothing may be lost"),
]


def job(item):
    index, app = item
    name, arg, size, ok, why = CASES[index]
    try:
        if size is None:
            out = subprocess.run([*app, arg], capture_output=True, text=True, timeout=30).stdout
            lines = between(out.split("\n"))
        else:
            run = rc.Run([*app, arg], *size, need="now?" if arg.startswith("confirm") else "B", limit=8)
            lines = between(run.lines())
            if arg.startswith("confirm"):
                lines = [l for l in lines if l.strip()]
            run.close()
        return name, None if ok(lines) else why, lines
    except Exception as e:
        return name, f"{type(e).__name__}: {e}", []


def main():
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
        for name, why, lines in pool.imap(job, [(i, app) for i in range(len(CASES))]):
            print(("FAIL " if why else "PASS ") + name)
            if why:
                failed += 1
                print("     ", why)
                shown = lines if SHOW else lines[:6]
                for l in shown:
                    print("      |" + l.replace("\x1b", "<ESC>")[:110])
                if len(lines) > len(shown):
                    print(f"      ... {len(lines)} lines")
    shutil.rmtree(work)
    print(f"print_check: {len(CASES)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
