#!/usr/bin/env python3
"""A program can give its terminal to another one and take it back: UI.Pause(), and the editor of a text. The other program must get
the whole terminal, with its normal settings and every key, and nobody may write into its picture. Then all is there as before.

  python3 tests/terminal/pause_check.py [--show] [name …]     build the solution first (Release)
"""
import multiprocessing, os, shutil, signal, subprocess, sys, tempfile, termios, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fullscreen_check as fc
from fullscreen_check import rc
SHOW, ONLY = fc.SHOW, fc.ONLY

PROGRAM = r'''
using System.Diagnostics;
using Consolette;
string mode = args[0], editor = args[1], said = "-";
int rounds = 0, pictures = 0, texts = 0, written = 0;
bool away = false;
Console.WriteLine("line before");
var notes = new TextArea("Notes").EditIn(editor);
var pages = new Select<string>("Pages").Items(["first", "second", "third"]);

// Another thread: it writes only while another program has the terminal, so the place of its text is known.
new Thread(() =>
{
    while (texts < 3)
    {
        Thread.Sleep(50);
        if (!Volatile.Read(ref away)) continue;
        texts++;
        if (texts == 2) UI.Ok($"thread {texts}.");
        else Console.WriteLine($"thread {texts}.");
        Volatile.Write(ref written, texts);
    }
}) { IsBackground = true }.Start();

UiComponent Page() => new Stack($"width {UI.Output.Width}", $"said {said}", $"round {rounds}", "bottom line");
UiComponent Parts() => Split.Rows("main", "foot").Area("foot", a => a.Size(1).Show("bottom line"))
    .Area("main", a => a.Show(Split.Columns("list", "text").Area("list", b => b.Size(14).Show(pages)).Show("text", notes)));

object? ok = mode switch
{
    "text" => UI.FullScreen(() => { away = true; return Parts(); }),
    "question" => UI.FullScreen(() => Page(), keys => keys.On("a", "ask", () => { away = true; said = notes.Ask(); })),
    "inner" => UI.FullScreen(() => Page(), keys => keys.On("i", "inner", () => { away = true; UI.FullScreen(() => Parts(), inner => inner.Mouse()); })),
    "status" => Status(() => { away = true; said = notes.Ask(); }),
    "moves" => Status(() => Pause(Edit)),
    "plain" => Plain(),
    "key" => UI.FullScreen(() => Page(), keys => keys.On("e", "edit", () => Pause(Edit)).On("f", "forget", Forget).On("x", "error", () => Pause(() => throw new InvalidOperationException("boom in the pause")))),
    "sleep" => UI.FullScreen(() => Page(), keys => keys.On("s", "sleep", () => Pause(() => said = $"code {Asleep()}"))),
    "await" => await Await(),
    "left" => await Left(),
    "task" => UI.FullScreen(screen =>
    {
        screen.Show(() => Page());
        screen.ReadKey();
        using var begun = new ManualResetEventSlim();
        _ = Task.Run(() => { using (UI.Pause()) { begun.Set(); Edit(); } });
        begun.Wait();
    }),
    "inside" => UI.FullScreen(Inside),
    "keys" => UI.FullScreen(Keys),
    "blank" => UI.FullScreen(Blank),
    "late" => Late(),
    "handler" => Handler(),
    "begins" => Begins(),
    "windows" => UI.FullScreen(() => new Stack("window 1", "bottom line"), one => one.On("n", "next", () =>
        UI.FullScreen(() => new Stack("window 2", "bottom line"), two => two.Mouse().On("n", "next", () =>
            UI.FullScreen(() => new Stack("window 3", "bottom line")))))),
    _ => null,
};
Console.WriteLine($"line after {ok}, said {said}");

void Pause(Action work)
{
    if (mode != "moves") Console.WriteLine("printed before");
    using (UI.Pause())
    {
        Console.WriteLine("printed in the pause");
        away = true;
        try { work(); }
        finally { away = false; rounds++; }
    }

    if (mode != "moves") Console.WriteLine("printed after");
}

void Forget()
{
    UI.Pause();
    Edit();
}

bool Status(Action work)
{
    UI.Status("Working", () => { Thread.Sleep(300); work(); Thread.Sleep(300); });
    return true;
}

bool Plain()
{
    Console.Write("begun ");
    using (UI.Pause()) { away = true; Edit(); away = false; }
    return true;
}

int Run(string file, params string[] arguments)
{
    using Process other = Process.Start(file, arguments);
    other.WaitForExit();
    return other.ExitCode;
}

// It says so itself. On a busy computer a key that comes before it has begun is not for it.
int Asleep() => Run("/bin/sh", "-c", "echo asleep; exec sleep 20");

void Edit()
{
    string file = Path.GetTempFileName();
    Run(editor, file);
    said = File.ReadAllText(file).Trim();
    File.Delete(file);
    while (Volatile.Read(ref away) && Volatile.Read(ref written) < 3) Thread.Sleep(10); // the other thread writes in the pause, and it can be late
}

// Everybody works at the same time: a clock wants new pictures, another thread shows messages, and the window waits for a key.
async Task<bool> Await() => await UI.FullScreen(async screen =>
{
    screen.Mouse();
    screen.Show(() => new Stack(Page(), $"picture {pictures}"));
    using var clock = new Timer(_ => { pictures++; screen.Refresh(); if (pictures % 10 == 0) UI.Toast("a message"); }, null, 20, 20);
    Task<ConsoleKeyInfo> other = Task.FromResult(default(ConsoleKeyInfo));
    while ((await screen.ReadKeyAsync()).Key != ConsoleKey.Q)
    {
        string file = Path.GetTempFileName();
        using (screen.Pause())
        {
            using Process program = Process.Start(editor, [file]);
            await program.WaitForExitAsync();
        }

        said = File.ReadAllText(file).Trim();
        File.Delete(file);
    }
});

// Nobody takes the terminal back, and the code of the window is over.
async Task<bool> Left() => await UI.FullScreen(async screen =>
{
    screen.Show(() => Page());
    await screen.ReadKeyAsync();
    screen.Pause();
    Console.WriteLine("left");
});

// The library reads keys in the pause, without a window.
void Keys(UiScreen screen)
{
    screen.Show(() => Page());
    screen.ReadKey();
    using (screen.Pause())
    {
        bool pressed = UI.WaitForKey("Press any key");
        int skipped = 0;
        UI.Progress(p =>
        {
            p.On("s", "skip", () => Interlocked.Increment(ref skipped)).Add("Copy");
            while (Volatile.Read(ref skipped) == 0) Thread.Sleep(10);
        });
        Edit();
        said = $"{pressed} {skipped} {said}";
    }

    screen.Show(() => Page());
    screen.ReadKey();
}

// A window without a picture shows what is printed.
void Blank(UiScreen screen)
{
    Console.WriteLine("printed before");
    using (screen.Pause()) Edit();
    Console.WriteLine("printed after");
    screen.ReadKey();
}

// Somebody else begins and ends something that moves while the other program has the terminal.
bool Late()
{
    using ManualResetEventSlim begin = new(), end = new();
    Thread[] others = [new(() => { begin.Wait(); UI.Status("Short", () => Thread.Sleep(50)); }), new(() => { begin.Wait(); UI.Status("Working", end.Wait); })];
    foreach (Thread other in others) other.Start();
    using (UI.Pause())
    {
        begin.Set();
        others[0].Join();
        Edit();
    }

    Thread.Sleep(600);
    end.Set();
    others[1].Join();
    return true;
}

// Nobody writes while the other program begins. Then both go on, and that one reads a line.
bool Begins()
{
    using LiveStatus status = UI.Status("Working");
    Thread.Sleep(300);
    Process other;
    using (status.Pause()) other = Process.Start(new ProcessStartInfo("sh", ["-c", "read x; echo got $x"]) { RedirectStandardOutput = true })!;
    said = other.StandardOutput.ReadToEnd().Trim();
    other.WaitForExit();
    status.Ok("Worked");
    return true;
}

// Ctrl+C ends the other program, and this one has something to say about it.
bool Handler()
{
    var heard = new ManualResetEvent(false);
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        Console.WriteLine("the program got ctrl+c");
        heard.Set();
    };
    using LiveStatus status = UI.Status("Working");
    Thread.Sleep(300);
    using (status.Pause())
    {
        said = $"code {Asleep()}";
    }

    heard.WaitOne(8000); // .NET calls it from the pool, and on a busy computer the other program ends earlier
    Thread.Sleep(300);
    status.Ok("Worked");
    return true;
}

void Inside(UiScreen screen)
{
    screen.Show(() => Page());
    Console.WriteLine("printed before");
    screen.ReadKey();
    using (screen.Pause())
    {
        away = true; // not earlier, or a text of the other thread can still come before the pause
        Console.WriteLine("printed in the pause");
        UI.Ok("the library in the pause");
        string name = UI.Ask("Name");
        UI.Status("Working", () => { Thread.Sleep(500); Console.WriteLine("above the work"); Thread.Sleep(500); });
        UI.Progress("Copy", 4, task => { for (int i = 0; i < 4; i++) { Thread.Sleep(100); task.Advance(); } });
        Console.Write("Line: ");
        string? line = Console.ReadLine();
        UI.FullScreen(other => { other.Show(new Stack("window in the pause", "bottom line")); Console.WriteLine("printed in this window"); other.ReadKey(); });
        Console.WriteLine("any key");
        said = $"{name}, {line}, {screen.ReadKey().Key}";
    }

    screen.Show(() => Page());
    screen.ReadKey();
}
'''

# Like a real editor: the other screen, the settings of the terminal, and the keys.
EDITOR = r'''#!/bin/sh
printf '\033[?1049h\033[2J\033[HEDITOR %s\r\n' "$(stty -a | tr ' ;' '\n\n' | grep -E '^-?(echo|icanon|isig)$' | sort | tr '\n' ' ')"
IFS= read -r line
printf '\033[?1049l'
printf '\nfrom the editor, %s\n' "$line" >> "$1"
'''
NORMAL = "EDITOR echo icanon isig"
OURS = {1000, 1002, 1003, 1006, 1007, 2004}  # the mouse, the wheel, and the marks around a pasted text


def check(job):
    name, app, editor = job
    mode = name.split(":")[0]
    r = rc.Run([*fc.JOB, *app, mode, editor], *((30, 200) if "error" in name else (40, 60)), limit=0.1)
    lines, count = r.lines, lambda t: sum(t in l for l in r.lines())
    flags = lambda: termios.tcgetattr(r.master)[3] & (termios.ECHO | termios.ICANON)
    problems = []

    def wrong(why):
        """The first problem comes with its picture. The others often only follow from it."""
        problems.append(why if problems else why + "\n" + "\n".join("        |" + l for l in lines() if l.strip()))

    def expect(ok, why, seconds=8):
        rc.until(r, ok, 1 if problems else seconds)
        if not ok():
            wrong(why)
        return not problems

    def stays(ok, why, seconds):
        """Looks at every moment of this time, because a wrong picture can be there only for a moment."""
        end = time.time() + seconds
        while time.time() < end:
            r.wait(quiet=0, limit=0.02)
            if not ok():
                wrong(why)
                return

    def shows(text, bottom=1):
        return lambda: r.screen.alt is not None and count(text) == 1 and count("bottom line") == bottom

    def edits(back, typed="typed"):
        """The editor has the terminal for itself, and then the window is there again."""
        if not expect(lambda: lines()[0].startswith("EDITOR"), "the other program is not there"):
            return
        alone = lambda text="": [l for l in lines() if l] == [l for l in (NORMAL, text) if l] and not r.screen.modes & OURS and r.screen.visible
        expect(alone, f"the other program does not have a normal terminal, its modes are {sorted(r.screen.modes)}", 1)
        stays(alone, "somebody writes into the picture of the other program", 0.5)
        for i, letter in enumerate(typed):
            os.write(r.master, letter.encode())
            expect(lambda: alone(typed[: i + 1]), f"the key {letter} does not come to the other program", 2)
            stays(lambda: alone(typed[: i + 1]), "somebody writes into the picture of the other program", 0.05)
        r.keys("<Enter>")
        expect(back, "the picture is not back after the other program")

    def quiet():
        return not flags() and 2004 in r.screen.modes

    code, last, order = 0, None, []
    if mode in ("text", "inner"):
        expect(shows("Pages" if mode == "text" else "said -"), "the window is not there")
        if mode == "inner":
            r.keys("i")
            expect(shows("Pages"), "the inner window is not there")
            expect(lambda: 1000 in r.screen.modes, "the inner window has no mouse")
        r.keys("<Tab>")
        r.keys("hello")
        expect(lambda: count("hello") == 1, "the text is not there")
        os.write(r.master, b"\x0f")
        edits(lambda: shows("Pages")() and count("hello") == 1 and count("from the editor, typed") == 1 and (mode == "text" or 1000 in r.screen.modes))
        expect(quiet, "after the other program the window does not have its settings any more")
        time.sleep(0.4)  # until then Ctrl+C can still be the one that was for the other program
        r.process.send_signal(signal.SIGINT)
        last, order = "line after False", ["line before", "thread 1.", "thread 2.", "thread 3."]
    elif mode == "question":
        expect(shows("said -"), "the window is not there")
        r.keys("a")
        expect(lambda: count("Notes") == 1, "the question is not there")
        r.keys("hello")
        os.write(r.master, b"\x0f")
        edits(lambda: shows("said -", bottom=1)() and count("Notes") == 1 and count("hello") == 1 and count("from the editor, typed") == 1)
        expect(quiet, "after the other program the question does not have its settings any more")
        os.write(r.master, b"\x04")
        expect(lambda: shows("said hello")() and count("Notes") == 0, "the answer does not come")
        r.keys("q")
        last, order = "line after True", ["line before", "thread 1.", "thread 2.", "thread 3."]
    elif mode in ("status", "moves"):
        if mode == "status":
            expect(lambda: count("Notes") == 1, "the question is not there")
            r.keys("hello")
            os.write(r.master, b"\x0f")
            edits(lambda: r.screen.alt is None and count("Notes") == 1 and count("hello") == 1 and count("from the editor, typed") == 1)
            os.write(r.master, b"\x04")
        else:
            edits(lambda: r.screen.alt is None and count("Working") == 1)
        last, order = "line after True", ["line before"] + (["printed in the pause"] if mode == "moves" else []) + ["thread 1.", "thread 2.", "thread 3.", "Working"]
    elif mode == "plain":
        edits(lambda: r.screen.alt is None and count("line after") == 1)
        last, order = "line after True", ["line before", "begun", "thread 1.", "thread 2.", "thread 3."]
    elif mode == "key":
        expect(shows("round 0"), "the window is not there")
        if "error" in name:
            r.keys("x")
            code = -signal.SIGABRT
            expect(lambda: count("boom in the pause") >= 1, "the message of the exception is not on the normal screen")
        elif "forgotten" in name:
            for _ in range(2):
                r.keys("f")
                edits(shows("said from the editor, typed"))
                expect(quiet, "after a pause that nobody has ended the window does not have its settings any more")
            r.keys("q")
        else:
            r.keys("e")
            if "size" in name:
                expect(lambda: lines()[0].startswith("EDITOR"), "the other program is not there")
                r.resize(30, 90, answer=0)  # the editor draws nothing
                edits(lambda: shows("round 1")() and count("width 90") == 1 and lines()[-1].endswith("q close"))
            elif "ctrl+z" in name:
                expect(lambda: lines()[0].startswith("EDITOR"), "the other program is not there")
                for _ in range(2):
                    r.process.send_signal(signal.SIGTSTP)
                    stays(lambda: lines()[0].startswith("EDITOR") and count("bottom line") == 0, "Ctrl+Z in the other program shows the window", 0.4)
                    r.process.send_signal(signal.SIGCONT)
                edits(shows("round 1"))
            else:
                edits(shows("round 1"))
            expect(quiet, "after the other program the window does not have its settings any more")
            r.keys("q")
            last = "line after True, said from the editor, typed"
            order = ["line before", "printed before", "printed in the pause", "thread 1.", "thread 2.", "thread 3.", "printed after"]
    elif mode == "sleep":
        expect(shows("round 0"), "the window is not there")
        for i in range(1, 2 if "kill" in name else 6):
            r.keys("s")
            expect(lambda: r.screen.alt is None and count("asleep") == i, "the other program does not begin")
            if "kill" in name:
                rc.until(r, lambda: False, 0.4)  # the other thread writes
                r.process.send_signal(signal.SIGTERM)
                order = ["line before", "printed before", "printed in the pause", "thread 1.", "thread 2.", "thread 3."]
                code = None
                break
            time.sleep(0.05 * i)
            os.write(r.master, b"\x03")
            expect(lambda: shows(f"round {i}")() and count("said code 130") == 1, f"after Ctrl+C number {i} for the other program the window is not back")
            expect(quiet, "after the other program the window does not have its settings any more")
        else:
            time.sleep(0.4)
            os.write(r.master, b"\x03") if flags() & termios.ISIG else r.process.send_signal(signal.SIGINT)
            last = "line after False"
    elif mode == "await":
        expect(shows("said -"), "the window is not there")
        for _ in range(3):
            r.keys("e")
            edits(lambda: shows("said from the editor, typed")() and 1000 in r.screen.modes)
            expect(quiet, "after the other program the window does not have its settings any more")
            before = "\n".join(lines())
            expect(lambda: "\n".join(lines()) != before, "after the other program the clock does not draw any more")
        r.keys("q")
        last = "line after True, said from the editor, typed"
    elif mode == "left":
        expect(shows("said -"), "the window is not there")
        r.keys("e")
        expect(lambda: r.screen.alt is None and count("left") == 1, "the normal screen is not there")
        for _ in range(2):
            r.process.send_signal(signal.SIGINT)
            time.sleep(0.3)
        code = None
    elif mode == "task":
        expect(shows("said -"), "the window is not there")
        r.keys("e")
        edits(lambda: r.screen.alt is None and count("line after") == 1)
        last = "line after True"
    elif mode == "inside":
        expect(shows("said -"), "the window is not there")
        r.keys("e")
        expect(lambda: r.screen.alt is None and count("the library in the pause") == 1 and count("Name") == 1, "the question in the pause is not on the normal screen")
        r.keys("Ann<Enter>")
        expect(lambda: count("Working") == 1 and count("above the work") == 1, "nothing moves in the pause")
        expect(lambda: count("Line:") == 1, "the program does not ask for a line")
        r.keys("words")
        expect(lambda: count("Line: words") == 1, "the terminal does not show what is typed in the pause")
        r.keys("<Enter>")
        expect(shows("window in the pause"), "the window in the pause is not there")
        r.keys("w")
        expect(lambda: r.screen.alt is None and count("any key") == 1, "after its window the normal screen is not there")
        r.keys("k")
        expect(shows("said Ann, words, K"), "the first window is not back")
        expect(quiet, "after the pause the window does not have its settings any more")
        r.keys("q")
        last = "line after True"
        order = ["line before", "printed before", "printed in the pause", "the library in the pause", "✓ Name", "above the work", "✓ Working", "✓ Copy", "Line: words", "printed in this window", "any key",
                 "thread 1.", "thread 2.", "thread 3."]
    elif mode == "keys":
        expect(shows("said -"), "the window is not there")
        r.keys("e")
        expect(lambda: r.screen.alt is None and count("Press any key") == 1, "the question for a key is not on the normal screen")
        r.keys("k")
        expect(lambda: count("Copy") == 1 and count("skip") == 1, "the progress in the pause is not there")
        r.keys("s")
        edits(shows("said True 1 from the editor, typed"))
        expect(quiet, "after the pause the window does not have its settings any more")
        r.keys("q")
        last, order = "line after True", ["line before", "Copy"]
    elif mode == "blank":
        edits(lambda: r.screen.alt is not None and count("printed after") == 1)
        r.keys("q")
        last, order = "line after True, said from the editor, typed", ["line before", "printed before", "printed after"]
    elif mode == "late":
        edits(lambda: r.screen.alt is None and count("Working") == 1 and count("✓ Short") == 1)
        last, order = "line after True, said from the editor, typed", ["line before", "✓ Short", "✓ Working"]
    elif mode == "handler":
        expect(lambda: count("asleep") == 1, "the other program does not begin")
        time.sleep(0.1)
        os.write(r.master, b"\x03")
        expect(lambda: count("the program got ctrl+c") == 1, "the handler of the program has said nothing")
        last, order = "line after True, said code 130", ["line before", "asleep", "the program got ctrl+c", "✓ Worked"]
    elif mode == "begins":
        expect(lambda: count("Working") == 1 and flags() == termios.ICANON, "the terminal gives no lines to the other program, or shows what is typed in the picture")
        stays(lambda: flags() == termios.ICANON, "somebody takes the lines away from the other program", 0.5)
        r.keys("words<Enter>")
        last, order = "line after True, said got words", ["line before", "✓ Worked"]
    elif mode == "windows":
        for i in range(1, 4):
            expect(shows(f"window {i}"), f"window {i} is not there")
            if i < 3:
                r.keys("n")
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and r.screen.visible and count("line before") == 1, "the normal screen is not back while the program is stopped")
        expect(lambda: not r.screen.modes & OURS, f"while the program is stopped the shell gets the modes {sorted(r.screen.modes & OURS)}")
        r.process.send_signal(signal.SIGCONT)
        expect(shows("window 3"), "the picture is not back after fg")
        for i in (2, 1):
            r.keys("q")
            expect(shows(f"window {i}"), f"window {i} is not back")
        r.keys("q")
        last = "line after True"

    # Read while it ends: macOS throws away what nobody has read when the last program closes the terminal.
    rc.until(r, lambda: r.process.poll() is not None, 12)
    if r.process.poll() is None:
        wrong("the program did not end")
    r.wait(quiet=0.3, limit=1)
    if code is not None and r.process.returncode not in (code, 128 - code if code < 0 else code):
        wrong(f"exit code {r.process.returncode} instead of {code}")
    expect(lambda: r.screen.alt is None and r.screen.visible, "still on the other screen, or the cursor is not visible", 1)
    expect(lambda: not r.screen.modes & OURS, f"the terminal still has the modes {sorted(r.screen.modes & OURS)}", 1)
    expect(lambda: flags() == (termios.ECHO | termios.ICANON), "the terminal does not show what is typed", 1)
    expect(lambda: count("line before") == 1 and count("bottom line") == 0, "the normal screen was not given back", 1)
    if last:
        expect(lambda: count(last) == 1, f"'{last}' is missing", 1)
        order = order and [*order, last]
    rows = [next((i for i, l in enumerate(lines()) if t in l), -1) for t in order]
    if -1 in rows or rows != sorted(set(rows)):
        wrong("a text is lost, not in its order, or two of them share a line: " + ", ".join(f"{t.strip()} {row + 1}" for t, row in zip(order, rows)))
    picture = "\n".join("      |" + l for l in lines() if l.strip())
    r.close()
    return name, problems, picture


def safe(job):
    try:
        return check(job)
    except Exception as e:
        return job[0], [f"{type(e).__name__}: {e}"], ""


NAMES = ["text", "question", "inner", "status", "moves", "plain", "key", "key: another size", "key: ctrl+z and back", "key: an error", "key: forgotten", "sleep: ctrl+c", "sleep: kill",
         "await", "left", "task", "inside", "keys", "blank", "late", "handler", "begins", "windows: ctrl+z and back"]


def main():
    signal.signal(signal.SIGINT, signal.default_int_handler)  # a shell starts background jobs with SIGINT ignored, and the programs would inherit it
    if not os.path.exists(rc.LIBRARY):
        sys.exit("pause_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-pause-"))
    with open(os.path.join(work, "pause.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                f'<Reference Include="Consolette"><HintPath>{rc.LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w") as f:
        f.write(PROGRAM)
    editor = os.path.join(work, "editor.sh")
    with open(editor, "w") as f:
        f.write(EDITOR)
    os.chmod(editor, 0o755)
    if os.path.exists(os.path.join(rc.ROOT, "global.json")):
        shutil.copy(os.path.join(rc.ROOT, "global.json"), work)
    r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if r.returncode:
        print(r.stdout[-2000:])
        sys.exit("pause_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "pause.dll")]
    failed, names = 0, ONLY or NAMES
    with multiprocessing.get_context("fork").Pool(4) as pool:
        for name, problems, picture in pool.imap(safe, [(n, app, editor) for n in names]):
            print(("FAIL " if problems else "PASS ") + name)
            for p in problems:
                print("     ", p)
            if problems and SHOW:
                print(picture)
            failed += bool(problems)
    shutil.rmtree(work)
    print(f"pause_check: {len(names)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
