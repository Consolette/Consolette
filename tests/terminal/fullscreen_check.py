#!/usr/bin/env python3
"""UI.FullScreen must always give the terminal back: after the normal end, an exception, Environment.Exit,
Ctrl+C, "kill" and Ctrl+Z. Meanwhile it fills the window and follows its size.

  python3 tests/terminal/fullscreen_check.py [--show]     build the solution first (Release)
"""
import multiprocessing, os, shutil, signal, subprocess, sys, tempfile, termios
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc

PROGRAM = r'''
using Consolette;
Console.WriteLine("line before");
var layout = Split.Rows("head", "main", "foot").Area("head", a => a.Size(1)).Area("foot", a => a.Size(1)).Area("main", a => a.Columns("menu", "body"));
int count = 0; string last = "-";
UiComponent Draw()
{
    layout.Show("head", $"width {UI.Output.Width}").Show("menu", new Stack("one", "two")).Show("body", $"key {count} {last}").Show("foot", "bottom line");
    return layout;
}
bool normal = args[0] == "every"
    ? UI.FullScreen(() => { count++; return Draw(); }, every: TimeSpan.FromMilliseconds(100))
    : UI.FullScreen(screen =>
    {
        while (true)
        {
            screen.Show(Draw);
            ConsoleKeyInfo key = screen.ReadKey();
            if (args[0] == "still") { if (key.Key == ConsoleKey.Q) return; continue; }
            count++;
            last = key.Key.ToString();
            switch (key.Key)
            {
                case ConsoleKey.Q: return;
                case ConsoleKey.X: throw new InvalidOperationException("boom in the work");
                case ConsoleKey.T: new Thread(() => throw new InvalidOperationException("boom in a thread")).Start(); Thread.Sleep(3000); break;
                case ConsoleKey.E: Environment.Exit(3); break;
                case ConsoleKey.A: last = "asked " + UI.Ask("Your name?"); break;
                case ConsoleKey.B: while (true) Thread.Sleep(50);
            }
        }
    });
try { Console.WriteLine("line after " + normal); }
catch (IOException) { return 7; } // the terminal is gone, but the library gave the program its way back
return 0;
'''


def check(job):
    name, app = job
    # The message of an exception has long lines and must not scroll away.
    r = rc.Run([*app, next((m for m in ("every", "still") if m in name), "keys")], *((30, 200) if "exception" in name else (14, 60)), "bottom line", limit=20)
    lines, count = r.lines, lambda t: sum(t in l for l in r.lines())
    if name.startswith("window closed"):
        if "question" in name:
            r.keys("a")
        os.close(r.master)
        try:
            code = r.process.wait(6)
            return name, [] if code in (0, 7, 130) else [f"it ended with the code {code}, not quietly"], ""
        except subprocess.TimeoutExpired:
            r.process.kill()
            r.process.wait()
            return name, ["the program goes on although its terminal is gone"], ""
    mode = lambda: termios.tcgetattr(r.master)[3] & (termios.ECHO | termios.ICANON)
    filled = lambda: "width" in lines()[0] and lines()[-1] == "bottom line" and lines()[1].startswith("─")
    problems = []

    def expect(ok, why, seconds=8):
        rc.until(r, ok, seconds)
        if not ok():
            problems.append(why)

    expect(filled, "the layout does not fill the window")
    expect(lambda: r.screen.alt is not None and not r.screen.visible, "not on the other screen, or the cursor is visible")
    code = 0
    if name == "keys and sizes":
        r.keys("<Down>")
        expect(lambda: count("key 1 DownArrow") == 1, "the key is not shown")
        for rows, cols in ((20, 90), (9, 33), (14, 60)):
            r.resize(rows, cols)
            expect(lambda: filled() and count(f"width {cols}") == 1, f"wrong picture in {cols}x{rows}")
        r.keys("q")
    elif name == "every":
        first = "\n".join(lines())
        expect(lambda: "\n".join(lines()) != first, "the picture does not change by itself")
        r.keys("q")
    elif name == "question":
        r.keys("a")
        expect(lambda: count("Your name?") == 1, "the question is not visible")
        r.keys("Ann<Enter>")
        expect(lambda: filled() and count("asked Ann") == 1 and count("Your name?") == 0, "the picture is not complete after the question")
        r.keys("q")
    elif name in ("exception", "exception in a thread"):
        r.keys("x" if name == "exception" else "t")
        code = -signal.SIGABRT
        expect(lambda: count("boom in") >= 1, "the message of the exception is not on the normal screen")
    elif name == "exit":
        r.keys("e")
        code = 3
    elif name == "ctrl+c":
        r.process.send_signal(signal.SIGINT)
    elif name == "ctrl+c twice, busy":
        r.keys("b")
        r.process.send_signal(signal.SIGINT)
        r.wait(quiet=0.5, limit=0.7)
        if r.process.poll() is not None:
            problems.append("the first Ctrl+C ended the program without asking the work")
        r.process.send_signal(signal.SIGINT)
        code = None
    elif name == "kill":
        r.process.send_signal(signal.SIGTERM)
        code = None
    elif name == "ctrl+z and back":
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and r.screen.visible, "the normal screen is not back while the program is stopped")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and filled(), "the picture is not back after fg")
        r.keys("q")

    # Read while it ends: macOS throws away what nobody has read when the last program closes the terminal.
    rc.until(r, lambda: r.process.poll() is not None, 12)
    if r.process.poll() is None:
        problems.append("the program did not end")
    r.wait(quiet=0.3, limit=1)
    if code is not None and r.process.returncode not in (code, 128 - code if code < 0 else code):
        problems.append(f"exit code {r.process.returncode} instead of {code}")
    ends = {"ctrl+c": "line after False", "keys and sizes": "line after True", "every": "line after True", "question": "line after True", "ctrl+z and back": "line after True"}
    expect(lambda: r.screen.alt is None, "still on the other screen", 1)
    expect(lambda: r.screen.visible, "the cursor is not visible", 1)
    expect(lambda: count("line before") == 1, "the normal screen was not given back", 1)
    expect(lambda: count("bottom line") == 0, "a part of the picture is left", 1)
    if name in ends:
        expect(lambda: count(ends[name]) == 1, f"'{ends[name]}' is missing", 1)
    if name not in ("ctrl+c twice, busy",) and mode() != (termios.ECHO | termios.ICANON):
        problems.append("the terminal does not show what is typed")
    picture = "\n".join("      |" + l for l in lines() if l.strip())
    r.close()
    return name, problems, picture


def safe(job):
    try:
        return check(job)
    except Exception as e:
        return job[0], [f"{type(e).__name__}: {e}"], ""


def main():
    # A shell starts background jobs (`&`, as in tools/check.sh) with SIGINT ignored, and the programs
    # under test inherit that, so Ctrl+C would do nothing. Set it back to normal.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    if not os.path.exists(rc.LIBRARY):
        sys.exit("fullscreen_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-fullscreen-"))
    with open(os.path.join(work, "full.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                f'<Reference Include="Consolette"><HintPath>{rc.LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w") as f:
        f.write(PROGRAM)
    if os.path.exists(os.path.join(rc.ROOT, "global.json")):
        shutil.copy(os.path.join(rc.ROOT, "global.json"), work)
    r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if r.returncode:
        print(r.stdout[-2000:])
        sys.exit("fullscreen_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "full.dll")]
    pipe = subprocess.run([*app, "keys"], capture_output=True, text=True, stdin=subprocess.DEVNULL, timeout=60)
    failed = int(not (pipe.returncode == 0 and "\x1b" not in pipe.stdout and pipe.stdout.count("bottom line") == 1 and "line after True" in pipe.stdout))
    print(("FAIL " if failed else "PASS ") + "pipe: one picture, no codes")
    if failed:
        print(repr(pipe.stdout), pipe.stderr)
    names = ["keys and sizes", "every", "question", "exception", "exception in a thread", "exit", "ctrl+c", "ctrl+c twice, busy", "kill", "ctrl+z and back",
             "window closed", "window closed, still", "window closed, every", "window closed, question"]
    with multiprocessing.get_context("fork").Pool(4) as pool:
        for name, problems, picture in pool.imap(safe, [(n, app) for n in names]):
            print(("FAIL " if problems else "PASS ") + name)
            for p in problems:
                print("     ", p)
            if problems and SHOW:
                print(picture)
            failed += bool(problems)
    shutil.rmtree(work)
    print(f"fullscreen_check: {len(names) + 1} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
