#!/usr/bin/env python3
"""Exactly one question or window has the keys, and the terminal belongs to the shell while the program is stopped.

Two questions at once, questions of a key and of another thread on a window, text of other threads behind a window, a pager whose
source never ends, a program behind a spinner that reads a line, also in a slow terminal, TERM=dumb, and Ctrl+Z and "fg" in a real shell for questions, lists, tables, windows and what moves.

  python3 tests/terminal/turn_check.py [--show]     build the solution first (Release)
"""
import multiprocessing, os, re, shutil, signal, subprocess, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc

PROGRAM = r'''
using Consolette;
Console.WriteLine("line before");
switch (args[0])
{
    case "ask": Console.WriteLine("got " + UI.Ask("Name")); break;
    case "select": Console.WriteLine("got " + UI.Select("City", ["London", "Leeds", "Bolton"])); break;
    case "pick": Console.WriteLine("got " + UI.Pick("Which", new[] { "one", "two", "three" })); break;
    case "window": UI.FullScreen(() => new Pane("Items").Title("Shop").Expand(), keys => keys.On("a", "add", () => Console.WriteLine("got " + UI.Ask("Text")))); break;
    case "progress": UI.Progress("Copying", 40, task => { for (int i = 0; i < 40; i++) { task.Advance(); Thread.Sleep(150); } }); Console.WriteLine("got all"); break;
    case "pager": await UI.Pager("log", Lines()); Console.WriteLine("got here"); break;
    case "dumb": UI.FullScreen(new Pane("Hello").Expand()); Console.WriteLine("got here"); break;
    case "two":
        var one = Task.Run(() => UI.Ask("First"));
        Thread.Sleep(300);
        var two = Task.Run(() => UI.Ask("Second"));
        Task.WaitAll(one, two);
        Console.WriteLine($"got {one.Result} and {two.Result}");
        break;
    case "words":
        UI.Plain = true;
        var waits = Task.Run(() => UI.WaitForKey("Press a key"));
        Thread.Sleep(300);
        var asked = Task.Run(() => UI.Ask("First"));
        Task.WaitAll(waits, asked);
        Console.WriteLine($"got {asked.Result}");
        break;
    case "browse" or "text":
        using (new Timer(_ => { UI.Ok("tick"); Console.WriteLine("tock"); }, null, 500, 100000))
        {
            if (args[0] == "browse") UI.Browse("Letters", new[] { "a", "b" });
            else UI.FullScreen(new Pane("Hello").Expand());
        }
        Console.WriteLine("got here");
        break;
    case "async":
        UI.FullScreen(new Pane("Servers").Expand(), keys => keys.On("d", "deploy", async () =>
        {
            await Task.Delay(100);
            Console.WriteLine("got " + new Dialog("Which one?").Button("One").Button("Two").Button("Three").Button("Four").Button("Five").Ask());
        }));
        break;
    case "behind": // every thread of the pool is busy, as on a computer with too much work
    case "slow": // the terminal does not say its background, and the program starts while the library still waits for the answer
        ThreadPool.GetMinThreads(out int threads, out _);
        for (int i = 0; i < threads && args[0] == "behind"; i++) ThreadPool.QueueUserWorkItem(_ => Thread.Sleep(1500));
        using (var work = UI.Status("Work"))
        {
            if (args[0] == "slow") Thread.Sleep(300);
            using var program = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sh", ["-c", "echo ready; read x; echo $x"]) { RedirectStandardOutput = true })!;
            program.StandardOutput.ReadLine();
            Thread.Sleep(2000);
            work.Text("type now");
            string? typed = program.StandardOutput.ReadLine();
            work.Ok("Work");
            Console.WriteLine("got " + typed);
        }
        break;
    case "reader":
        var line = Task.Run(Console.ReadLine);
        Thread.Sleep(500);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using (var work = UI.Status("Work"))
        {
            bool late = clock.Elapsed.TotalSeconds > 5;
            work.Text("type now");
            string? typed = line.Result;
            work.Ok("Work");
            Console.WriteLine((late ? "late " : "got ") + typed);
        }
        break;
    case "keys":
        var typing = Task.Run(Console.ReadLine);
        Thread.Sleep(500);
        UI.Progress(p => { p.On("s", "skip", () => Console.WriteLine("skipped")).Add("Copy"); Thread.Sleep(500); });
        UI.Ok("type now");
        UI.Progress(p => { p.On("s", "skip", () => Console.WriteLine("skipped")).Add("Copy"); typing.Wait(); });
        Console.WriteLine("got " + typing.Result);
        break;
    case "grid":
        Console.WriteLine("got " + new DataGrid<string>("Which", ["a", "b"]).On("Ctrl+D", "delete", (l, x) => { if (UI.Confirm("Really delete " + x + "?")) l.Remove(x); }).Ask());
        break;
    case "list":
        Console.WriteLine("got " + new Select<string>("Todo").Items("a", "b").On("Ctrl+N", "new", l => { string s = UI.Ask("Text"); Console.WriteLine("new " + s); }).Ask());
        break;
}

static async IAsyncEnumerable<string> Lines() { for (int i = 0; ; i++) { yield return "line " + i; await Task.Delay(50); } }
'''
# The shell is the leader of its session and has the terminal, as in a real window.
SHELL = [sys.executable, "-c", "import fcntl, os, termios; fcntl.ioctl(0, termios.TIOCSCTTY, 0); os.environ['PS1'] = 'shell> '; os.environ['BASH_SILENCE_DEPRECATION_WARNING'] = '1'; "
         "os.execvp('bash', ['bash', '--norc', '--noprofile', '-i'])"]
# A wait for a key in words reads only when the program is in front, so it needs a terminal of its own.
IN_FRONT = [sys.executable, "-c", "import fcntl, os, sys, termios; fcntl.ioctl(0, termios.TIOCSCTTY, 0); os.execvp(sys.argv[1], sys.argv[1:])"]
STOPPED = {  # name: what starts it, what shows that it is there, keys before, keys after "fg", what comes at the end
    "ctrl+z in a question": ("ask", "? Name", "ab", "c<Enter>", "got abc"),
    "ctrl+z in a list": ("select", "Bolton", "<Down>", "<Enter>", "got Leeds"),
    "ctrl+z in a table": ("pick", "three", "<Down>", "<Enter>", "got two"),
    "ctrl+z in a window": ("window", "Shop", "", "ax<Enter>q", "got x"),
    "ctrl+z in a question on a window": ("window", "Shop", "ax", "y<Enter>q", "got xy"),
    "ctrl+z while something moves": ("progress", "Copying", "", "", "got all"),
    "ctrl+z, keys from the terminal": ("| pick", "three", "<Down>", "<Enter>", "got two"),
}


def stopped(name, app):
    mode, there, before, after, end = STOPPED[name]
    r = rc.Run(SHELL, 14, 60, "shell>")
    count = lambda t: sum(t in l for l in r.lines())
    problems = []

    def expect(ok, why, seconds=12):
        rc.until(r, ok, seconds)
        if not ok():
            problems.append(why + "\n" + "\n".join("        |" + l for l in r.lines() if l.strip()))

    def state():
        rows = subprocess.run(["ps", "-axo", "ppid=,stat=,command="], capture_output=True, text=True).stdout.splitlines()
        return "".join(p[1][0] for p in (row.split(None, 2) for row in rows) if p[0] == str(r.process.pid) and "turn.dll" in p[2])

    command = " ".join([*app, mode]) if mode[0] != "|" else "sleep 0 | " + " ".join([*app, mode[2:]])
    os.write(r.master, (command + "\r").encode())
    expect(lambda: count(there) >= 1 and state() != "", "the program does not start", 25)
    window = r.screen.alt is not None
    if before:
        r.keys(before)
    os.write(r.master, b"\x1a")
    expect(lambda: state() == "T", "Ctrl+Z does not stop the program")
    expect(lambda: r.screen.alt is None and r.screen.visible and count("Stopped") + count("suspended") >= 1, "the shell is not back")
    r.keys("echo from-$((40+2))<Enter>")
    expect(lambda: count("from-42") == 1, "the shell does not get the keys")
    r.keys("fg<Enter>")
    expect(lambda: state() not in ("T", "") and (r.screen.alt is not None) == window and r.lines() and count(there) >= 1, "the picture is not back after fg")
    if window and any("from-42" in l or "Stopped" in l for l in r.lines()):
        problems.append("text of the shell stands in the window")
    if mode == "progress":  # the shell writes the command before the program goes on, and the new picture stands below it
        expect(lambda: there in "".join(l.ljust(60) for l in r.lines()).rpartition("shell> fg")[2].partition(command)[2], "the picture is drawn into the text of the shell")
    if after:
        r.keys(after)
    expect(lambda: count(end) == 1 and state() == "", f"'{end}' does not come at the end")
    expect(lambda: r.screen.visible and r.screen.alt is None, "the terminal is not given back")
    r.keys("echo again-$((40+2))<Enter>")
    expect(lambda: count("again-42") == 1, "the shell does not work after the program")
    if mode == "progress":
        expect(lambda: max(map(len, r.lines())) <= 60 and count("✓ Copying") == 1, "the last picture is broken")
    os.killpg(r.process.pid, signal.SIGKILL)
    r.close()
    return problems


def dumb(app):
    """Raw bytes, because a very simple terminal shows every code as text."""
    rc.Run.size(12, 40)
    master, slave = rc.sc.open_terminal()
    rc.fcntl.ioctl(slave, rc.termios.TIOCSWINSZ, rc.struct.pack("HHHH", 12, 40, 0, 0))
    p = subprocess.Popen([*app, "dumb"], stdin=slave, stdout=slave, stderr=slave, env={**rc.sc.ENV, "TERM": "dumb"}, start_new_session=True)
    data, end, pressed = b"", time.time() + 20, False
    while time.time() < end and p.poll() is None:
        if rc.select.select([master], [], [], 0.1)[0]:
            try:
                data += os.read(master, 65536)
            except OSError:
                break
        elif "Hello" in data.decode(errors="ignore") and not pressed:
            pressed = True
            os.write(master, b"q")
    while rc.select.select([master], [], [], 0.2)[0]:
        try:
            more = os.read(master, 65536)
        except OSError:
            break
        if not more:
            break
        data += more
    if p.poll() is None:
        p.kill()
    p.wait()
    os.close(slave)  # not before: see keep() in screen_check.py
    os.close(master)
    text = data.decode(errors="replace")
    checks = [(b"\x1b" not in data, "it writes codes"), (text.count("Hello") == 1, "the picture is not there once"), (text.index("line before") < text.find("Hello") < text.find("got here"), "the texts are not in their order")]
    return [f"{why}: {text!r}" for ok, why in checks if not ok]


SMALL_SHELL = """import fcntl, os, signal, sys, termios
fcntl.ioctl(0, termios.TIOCSCTTY, 0)
signal.signal(signal.SIGTTOU, signal.SIG_IGN)
job = os.fork()
if job == 0:
    os.setpgid(0, 0)
    os.tcsetpgrp(0, os.getpid())
    signal.signal(signal.SIGTTOU, signal.SIG_DFL)
    os.execvp(sys.argv[1], sys.argv[1:])
os.waitpid(job, os.WUNTRACED)
os.tcsetpgrp(0, os.getpid())
os.write(1, b"STOPPED")
os.tcsetpgrp(0, job)
os.killpg(job, signal.SIGCONT)
os.waitpid(job, 0)"""


def whole(app):
    """After "fg" .NET sets up the terminal again with a code of its own. It has to come before the window: in the middle of a color it breaks the picture."""
    master, slave = rc.sc.open_terminal()
    p = subprocess.Popen([sys.executable, "-c", SMALL_SHELL, *app, "window"], stdin=slave, stdout=slave, stderr=slave, env=rc.sc.ENV, start_new_session=True)
    os.close(slave)
    data, setup, end = b"", b"\x1b[?1h\x1b=", time.time() + 25

    def read(until):
        nonlocal data
        while not until() and time.time() < end:
            if rc.select.select([master], [], [], 0.1)[0]:
                try:
                    data += os.read(master, 65536)
                except OSError:
                    return

    read(lambda: "Items" in data.decode(errors="ignore"))
    time.sleep(0.3)
    os.write(master, b"\x1a")
    back = lambda: data.partition(b"STOPPED")[2]
    read(lambda: b"Items" in back() and setup in back())
    os.killpg(p.pid, signal.SIGKILL)
    os.close(master)  # first: macOS ends a program only when its output was read or nobody can read it any more
    p.wait()
    if b"Items" not in back() or setup not in back():
        return [f"the window does not come back: {back()[:200]!r}"]
    return [] if back().index(setup) < back().index(b"\x1b[?1049h") else [f".NET writes into the picture, after {back().index(setup)} bytes"]


def check(job):
    name, app = job
    if name == "a whole picture after fg":
        return name, whole(app)
    if name in STOPPED:
        return name, stopped(name, app)
    if name == "a simple terminal gets no codes":
        return name, dumb(app)
    mode, there = {"two questions": ("two", "? First"), "a wait for a key in words and a question": ("words", "Press a key"), "text behind a table": ("browse", "Letters"), "text behind a window": ("text", "Hello"), "a pager without an end": ("pager", "line 3"),
                   "a question after an await": ("async", "d deploy"), "a question of a key of a table": ("grid", "Ctrl+D delete"), "a question of a key of a window": ("window", "a add"),
                   "a program behind a spinner reads a line": ("behind", "type now"), "a program behind a spinner and a slow terminal": ("slow", "type now"), "a program behind a spinner reads a line after a stop": ("slow", "type now"), "a spinner while the program reads a line": ("reader", "type now"), "a progress with keys while the program reads a line": ("keys", "type now"), "esc in a question of a list": ("list", "? Todo")}[name]
    r = rc.Run([*(IN_FRONT if mode in ("words", "behind", "slow", "reader", "keys") else []), *(["env", "CONSOLETTE_ASK=1000"] if mode == "slow" else []), *app, mode], 12, 60, there, limit=1 if mode in ("behind", "slow", "reader", "keys") else 20)
    count = lambda t: sum(t in l for l in r.lines())
    problems = []

    def expect(ok, why, seconds=8):
        rc.until(r, ok, seconds)
        if not ok():
            problems.append(why + "\n" + "\n".join("        |" + l for l in r.lines() if l.strip()))

    if mode == "two":
        r.keys("ab")
        r.wait(quiet=0.4, limit=0.6)
        expect(lambda: count("? First") == 1 and count("Second") == 0, "not only the first question is there")
        r.keys("c<Enter>")
        expect(lambda: count("✓ First") == 1 and count("? Second") == 1, "the second question does not come")
        r.keys("def<Enter>")
        expect(lambda: count("got abc and def") == 1, "the answers are mixed")
    elif mode == "words":
        r.wait(quiet=0.5, limit=1)
        expect(lambda: count("First") == 0, "a question comes while the program waits for a key")
        r.keys("x")
        expect(lambda: count("First") >= 1, "the question does not come after the key")
        r.keys("abc<Enter>")
        expect(lambda: count("got abc") == 1, "the answer is not whole")
    elif mode == "keys":
        r.keys("sabc<Enter>")
        expect(lambda: count("got sabc") == 1 and count("skipped") == 0, "the line is not whole, or a key of it has pressed something")
    elif mode in ("behind", "slow", "reader"):
        if name.endswith("after a stop"):
            os.kill(r.process.pid, signal.SIGSTOP)
            time.sleep(1.5)
            os.kill(r.process.pid, signal.SIGCONT)
            r.wait(quiet=0.5, limit=1.5)
        r.keys("abc<Enter>")
        # .NET itself shows the line of Console.ReadLine, so there the picture is not whole.
        expect(lambda: count("got abc") == 1 and (mode == "reader" or count("✓ Work") == 1), "the line does not arrive")
    elif mode in ("browse", "text"):
        first = r.lines()
        r.wait(quiet=1, limit=1.5)
        if r.lines() != first:
            problems.append("the text of another thread is in the picture\n" + "\n".join("        |" + l for l in r.lines()))
        r.keys("q")
        expect(lambda: [l for l in r.lines() if l] == ["line before", "✓ tick", "tock", "got here"], "the text is lost or not in its order")
    elif mode == "pager":
        r.keys("q")
        expect(lambda: count("got here") == 1 and r.screen.alt is None, "it does not end after q")
    elif mode == "async":
        r.keys("d")
        expect(lambda: count("Which one?") == 1, "the question does not come")
        for _ in range(3):
            r.keys("\x1b[C")
        r.keys("<Enter>")
        expect(lambda: count("Which one?") == 0 and count("d deploy") == 1, "the question does not go")
        r.keys("d")
        expect(lambda: count("Which one?") == 1, "the question does not come again")
        r.keys("\x1b")
        expect(lambda: count("Which one?") == 0 and count("Servers") == 1, "Esc does not close only the question")
        r.keys("q")
        expect(lambda: count("got Four") == 1 and count("got Five") == 1, "keys of the question went to the window")  # Esc is the last button
    elif mode in ("grid", "window"):
        before = r.lines()
        r.keys("\x04" if mode == "grid" else "a")
        text = " ? Really delete a? [y/N]" if mode == "grid" else " ? Text"
        expect(lambda: r.lines()[:9] == before[:9] and r.lines()[10] == "─" * 60 and r.lines()[11] == text, "the question does not stand in the last rows of a whole picture")
        r.keys("\x1b")
        expect(lambda: r.lines() == before, "the picture is not whole after Esc")
        r.keys("<Enter>" if mode == "grid" else "q")
        expect(lambda: r.screen.alt is None and count("got a") == (mode == "grid"), "it does not go on after Esc")
    else:
        r.keys("\x0e")
        expect(lambda: count("? Text") == 1 and count("Todo") == 0, "the question does not come")
        r.keys("\x1b")
        expect(lambda: count("? Todo") == 1, "Esc does not go back to the list")
        r.keys("<Enter>")
        expect(lambda: count("got a") == 1, "the list does not go on")
    rc.until(r, lambda: r.process.poll() is not None, 8)
    if r.process.poll() != 0:
        problems.append(f"it ends with {r.process.poll()}")
    r.close()
    return name, problems


def safe(job):
    try:
        return check(job)
    except Exception as e:
        return job[0], [f"{type(e).__name__}: {e}"]


def main():
    signal.signal(signal.SIGINT, signal.default_int_handler)
    if not os.path.exists(rc.LIBRARY):
        sys.exit("turn_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-turn-"))
    with open(os.path.join(work, "turn.csproj"), "w") as f:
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
        sys.exit("turn_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "turn.dll")]
    names = ["two questions", "a wait for a key in words and a question", "text behind a table", "text behind a window", "a pager without an end", "a question after an await", "a question of a key of a table",
             "a question of a key of a window", "a program behind a spinner reads a line", "a program behind a spinner and a slow terminal", "a program behind a spinner reads a line after a stop", "a spinner while the program reads a line", "a progress with keys while the program reads a line", "esc in a question of a list", "a simple terminal gets no codes", "a whole picture after fg", *STOPPED]
    failed = 0
    with multiprocessing.get_context("fork").Pool(4) as pool:
        for name, problems in pool.imap(safe, [(n, app) for n in names]):
            print(("FAIL " if problems else "PASS ") + name)
            for p in problems:
                print("     ", p if SHOW else p.split("\n")[0])
            failed += bool(problems)
    shutil.rmtree(work)
    print(f"turn_check: {len(names)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
