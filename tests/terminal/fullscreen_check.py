#!/usr/bin/env python3
"""UI.FullScreen must always give the terminal back: after the normal end, an exception, Environment.Exit,
Ctrl+C, "kill" and Ctrl+Z. Meanwhile it fills the window and follows its size.

  python3 tests/terminal/fullscreen_check.py [--show] [name …]     build the solution first (Release)
"""
import multiprocessing, os, shutil, signal, subprocess, sys, tempfile, termios, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW, ONLY = "--show" in sys.argv, [name for name in sys.argv[1:] if not name.startswith("-")]
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc
import screen_check as sc

PROGRAM = r'''
using Consolette;
Console.WriteLine("line before");
var layout = Split.Rows("head", "main", "foot").Area("head", a => a.Size(1)).Area("foot", a => a.Size(1)).Area("main", a => a.Columns("menu", "body"));
int count = 0; string last = "-";
if (args[0] == "parts") return await Parts();
if (args[0] == "log") { await UI.Pager("Log", Lines()); Console.WriteLine("line after True"); return 0; }
if (args[0] == "view") return View();
if (args[0] == "program") return await Beside();
if (args[0] == "begins")
{
    var places = new Select<string>("Town").Items(["London", "Leeds", "Bath", "York", "Ely"]);
    var town = Split.Rows("list", "foot").Show("list", places).Area("foot", a => a.Size(1).Show("bottom line"));
    Console.WriteLine("line after " + UI.FullScreen(() => town, keys => keys.On("F2", "start", () => { System.Diagnostics.Process.Start("sleep", "0.2"); })) + " " + places.SelectedItem);
    return 0;
}
if (args[0] == "blocks")
{
    bool done = UI.FullScreen(screen =>
    {
        screen.Show(new Stack("before", "bottom line"));
        using var other = System.Diagnostics.Process.Start("sleep", "3");
        screen.Show(new Stack("another program runs", "bottom line"));
        other.WaitForExit();
        screen.Show(new Stack("it is over, " + screen.ReadKey().Key, "bottom line"));
        screen.ReadKey();
    });
    Console.WriteLine("line after " + done);
    return 0;
}
if (args[0] == "no-keys")
{
    Console.WriteLine("line after " + UI.FullScreen(screen => { screen.Show(Draw); screen.Wait(TimeSpan.FromSeconds(2)); }));
    return 0;
}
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
                case ConsoleKey.F: // the work takes all threads of the pool for a moment
                    using (var free = new ManualResetEvent(false))
                    using (var over = new CountdownEvent(200))
                    {
                        for (int i = 0; i < 200; i++) ThreadPool.UnsafeQueueUserWorkItem(_ => { free.WaitOne(); over.Signal(); }, null);
                        Thread.Sleep(900);
                        free.Set();
                        over.Wait();
                    }

                    break;
                case ConsoleKey.P:
                    Console.WriteLine("from the console"); Console.Error.WriteLine("from the error stream"); Console.Write("half a line");
                    UI.Ok("from the library"); UI.Log.Info("from the log");
                    if (key.Modifiers != 0) throw new InvalidOperationException("boom after the text");
                    break;
            }
        }
    });
try { Console.WriteLine("line after " + normal); }
catch (IOException) { return 7; } // the terminal is gone, but the library gave the program its way back
return 0;

// A window that waits, with a list, a text and keys of the program.
async Task<int> Parts()
{
    int loads = 0;
    string page = "first";
    var text = new Stack(Enumerable.Range(1, 80).Select(i => $"row {i}.")).Scroll();
    var pages = new Select<string>("Pages").Items(["first", "second", "third"]).OnMove(to => page = to);
    var parts = Split.Columns("list", "text").Area("list", a => a.Size(14).Show(pages)).Show("text", text);
    bool ok = await UI.FullScreen(async screen =>
    {
        screen.Show(() => new Stack($"loading at {UI.Output.Width}", "bottom line"));
        await Task.Delay(3500, screen.Stopped);
        screen.Run(() => parts, keys => keys.On("r", "reload " + loads, async () => { await Task.Delay(300); loads++; }).On("x", "bottom line", () => { }));
    });
    try { Console.WriteLine($"line after {ok}, {loads} loads, {page}"); }
    catch (IOException) { return 7; }
    return 0;
}

// The work waits for another program that could read from the terminal, so .NET gives it the terminal as it was.
async Task<int> Beside()
{
    bool ok = await UI.FullScreen(async screen =>
    {
        screen.Show(new Stack("before", "bottom line"));
        using var other = System.Diagnostics.Process.Start("sleep", "3");
        screen.Show(new Stack("another program runs", "bottom line"));
        await other.WaitForExitAsync(screen.Stopped);
        screen.Show(new Stack("it is over, " + (await screen.ReadKeyAsync()).Key, "bottom line"));
        await screen.ReadKeyAsync();
    });
    Console.WriteLine("line after " + ok);
    return 0;
}

// The log of the program in a window. Another thread writes, and the user can go up to the first line.
int View()
{
    var log = new LogView();
    for (int i = 1; i <= 200; i++) log.Log.Info($"entry {i}.");
    using var more = new Timer(_ => log.Log.Info($"entry {++count + 200}."), null, 50, 50);
    bool ok = UI.FullScreen(new Split("log", "foot").Show("log", log.Scroll()).Area("foot", a => a.Size(1).Show("bottom line")));
    Console.WriteLine("line after " + ok);
    return 0;
}

async IAsyncEnumerable<string> Lines([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken stop = default)
{
    yield return "bottom line";
    for (int i = 1; i <= 40; i++) yield return $"entry {i}.";
    for (int i = 41; ; i++) { await Task.Delay(50, stop); yield return $"entry {i}."; }
}
'''


# Without a shell nobody could bring a stopped program back, so the system does not stop it. This is the smallest shell: its job gets
# the terminal and the signals, one after the other in the order in which they came. Like every shell it brings the job back only after
# it has really stopped: the normal screen is there a moment earlier, and a SIGCONT in between would get lost.
JOB = [sys.executable, "-c", """
import fcntl, os, select, signal, subprocess, sys, termios, time
fcntl.ioctl(0, termios.TIOCSCTTY, 0)
heard, tell = os.pipe()
os.set_blocking(tell, False)
signal.set_wakeup_fd(tell)
for number in (signal.SIGTSTP, signal.SIGCONT, signal.SIGWINCH, signal.SIGINT, signal.SIGTERM):
    signal.signal(number, lambda *_: None)
signal.signal(signal.SIGTTOU, signal.SIG_IGN)
def in_front():
    os.tcsetpgrp(0, os.getpid())
    signal.signal(signal.SIGTTOU, signal.SIG_DFL)
job = subprocess.Popen(sys.argv[1:], process_group=0, preexec_fn=in_front)
stopped, signals, since = False, b"", 0
while True:
    pid, status = os.waitpid(job.pid, os.WNOHANG | os.WUNTRACED)
    if pid and not os.WIFSTOPPED(status):
        break
    stopped = stopped or pid != 0
    if signals and signals[0] == signal.SIGCONT and not stopped and time.time() - since < 5:
        time.sleep(0.005)
        continue
    if signals:
        try:
            os.killpg(job.pid, signals[0])
        except OSError:
            pass  # it has just ended
        stopped = stopped and signals[0] != signal.SIGCONT
        signals, since = signals[1:], time.time()
    elif select.select([heard], [], [], 0.02)[0]:
        signals, since = os.read(heard, 100), time.time()
code = os.waitstatus_to_exitcode(status)
sys.exit(128 - code if code < 0 else code)
"""]


def is_stopped(r):
    """True when the program that the small shell has started is stopped, as by Ctrl+Z."""
    said = subprocess.run(["ps", "-axo", "ppid=,state="], capture_output=True, text=True).stdout
    return any(line.split()[0] == str(r.process.pid) and line.split()[1].startswith("T") for line in said.splitlines())


def as_in_a_shell(r):
    """A shell has its own settings for the terminal, and the program that goes on finds these. They come from the side of the programs: when they
    come from the other one, macOS throws away what nobody has read yet."""
    settings = termios.tcgetattr(r.master)
    settings[3] |= termios.ICANON | termios.ECHO | termios.ISIG
    settings[6][termios.VINTR] = b"\x03"
    termios.tcsetattr(sc.KEPT[r.master][0], termios.TCSANOW, settings)


def check(job):
    name, app = job
    if name == "no keys":
        app = ["sh", "-c", 'exec "$@" < /dev/null', "sh", *app]
    if name in ("parts", "no keys") or "ctrl+z" in name or "typed" in name and "no shell" not in name:
        app = [*JOB, *app]
    # The message of an exception has long lines and must not scroll away.
    r = rc.Run([*app, next((m for m in ("view", "every", "still", "parts", "log", "begins", "blocks", "program") if m in name), "no-keys" if name == "no keys" else "keys")], *((30, 200) if "exception" in name else (14, 60)), "bottom line", limit=20)
    lines, count = r.lines, lambda t: sum(t in l for l in r.lines())
    if name.startswith("window closed"):
        if "question" in name:
            r.keys("a")
        os.close(r.master)
        try:
            # Only a program that goes on needs so long. "parts" loads for 3.5 seconds before it looks at the terminal again, on a busy computer much longer.
            code = r.process.wait(60)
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

    def types(keys, what):
        """What the user types while nobody looks for a key waits for the program and does not stand in the picture."""
        expect(lambda: not mode() & termios.ECHO, f"the terminal shows what is typed {what}", 1)
        echo = "^[" if "<" in keys else keys  # as a terminal shows it. Any other new text is the next picture of the program, which did not wait for us
        r.keys(keys)
        r.wait(quiet=0.2, limit=0.5)
        if count(echo):
            problems.append(f"what is typed {what} stands in the picture: {[l for l in lines() if echo in l]}")

    if "parts" in name:
        expect(lambda: count("loading at 60") == 1, "the first picture is not there")
    elif name not in ("log", "view") and "program" not in name:
        expect(filled, "the layout does not fill the window")
    expect(lambda: r.screen.alt is not None and not r.screen.visible, "not on the other screen, or the cursor is visible")
    marks = lambda: 2004 in r.screen.modes
    if not any(word in name for word in ("parts", "typed", "program")) and name != "no keys":  # there the work waits first
        expect(marks, "the terminal does not mark a pasted text")
    code = 0
    if name == "keys and sizes":
        r.keys("<Down>")
        expect(lambda: count("key 1 DownArrow") == 1, "the key is not shown")
        # Another program has ended in the wrong moment, and the terminal gives only whole lines. Nobody presses Enter here.
        as_in_a_shell(r)
        r.wait(quiet=0.2, limit=0.5)
        r.keys("<Down>")
        expect(lambda: count("key 2 DownArrow") == 1, "the window does not hear the arrows any more after another program")
        r.keys("\x1b[200~xe\rq\x1b[201~")
        expect(lambda: count("key 7 None") == 1 and r.process.poll() is None, "a pasted letter works as a key")
        for rows, cols in ((20, 90), (9, 33), (14, 60)):
            r.resize(rows, cols)
            expect(lambda: filled() and count(f"width {cols}") == 1, f"wrong picture in {cols}x{rows}")
        r.keys("q")
    elif name == "parts":
        r.resize(10, 50)
        expect(lambda: count("loading at 50") == 1, "while the work waits the picture does not follow the size", 2)
        r.resize(14, 60)
        names = lambda: "r reload" in lines()[-1] and lines()[-1].endswith("q close")
        expect(lambda: names() and count("row 1.") == 1, "the parts are not there after the work")
        expect(marks, "the terminal does not mark a pasted text")
        r.keys("\x1b[200~qrx\r\x1b\x1b[201~")
        expect(lambda: count('"qrx"') == 1, "the list does not look for the pasted text")
        r.keys("\x1b")
        expect(lambda: count("❯ first") == 1 and count("third") == 1, "Esc does not show all pages again")
        r.keys("<Down>")  # not earlier: a program that is late reads both at once, and Esc with an arrow is Alt and the arrow
        expect(lambda: count("❯ second") == 1 and count("row 1.") == 1, "the list does not get the arrows")
        r.keys("<Tab>")
        r.keys("<Down><Down><Down>")
        expect(lambda: count("row 4.") == 1 and count("row 3.") == 0 and count("❯ second") == 1, "the text does not scroll after Tab")
        r.resize(5, 24)
        expect(lambda: len(lines()) == 5 and "close" in lines()[-1], "wrong picture in a small window")
        r.resize(1, 8)
        r.wait(quiet=0.2, limit=1)
        r.resize(14, 60)
        expect(lambda: names() and count("❯ second") == 1, "the picture is not complete after a tiny window")
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and r.screen.visible, "the normal screen is not back while the program is stopped")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and names() and count("❯ second") == 1, "the picture is not back after fg")
        r.keys("r")
        r.wait(quiet=0.5, limit=1.5)
        r.keys("q")
    elif name.startswith("typed while parts load"):  # "no shell": as after "su -c", where the terminal does not say which program is in front
        types("<Down><Down>", "while the work loads")
        expect(lambda: count("❯ third") == 1 and count("row 1.") == 1 and not any("^[" in l for l in lines()), "the keys got lost, or they stand in the picture")
        r.keys("q")
    elif name == "typed while a program begins":
        # The window waits for keys. .NET gives the terminal to the other program until the next look for one.
        for town in ("Leeds", "Bath", "York"):
            os.write(r.master, b"\x1bOQ")
            end = time.time() + 5
            while not mode() & termios.ECHO and time.time() < end:
                pass
            r.keys("<Down>")
            expect(lambda: count("❯ " + town) == 1 and not any("^[" in l for l in lines()), f"the key for {town} stands in the picture or got lost")
        r.keys("q")
    elif name.startswith("typed while"):  # another program runs
        expect(lambda: count("another program runs") == 1, "the picture does not change while another program runs")
        types("<Down>", "while another program runs")
        expect(lambda: count("it is over, DownArrow") == 1, "the key got lost")
        r.keys("q")
    elif name == "no keys":
        types("ab", "although no key can be read")
    elif name == "parts, ctrl+c":
        r.process.send_signal(signal.SIGINT)
    elif name == "parts, ctrl+c in a list":
        expect(lambda: count("row 1.") == 1, "the parts are not there after the work")
        r.process.send_signal(signal.SIGINT)
    elif name == "log":
        newest = lambda: max([int(l.split("entry ")[1].split(".")[0]) for l in lines() if "entry " in l] or [0])
        expect(lambda: newest() > 45, "the text does not follow its end")
        r.keys("\x1b[A\x1b[A")
        expect(lambda: count("new lines") == 1, "no note about new lines")
        still = newest()
        r.wait(quiet=0.4, limit=0.6)
        if newest() != still:
            problems.append("the text moves although the user reads further up")
        r.keys("\x1b[F")
        expect(lambda: count("following") == 1 and newest() > still + 3, "End does not follow again")
        r.keys("q")
    elif name == "view":
        newest = lambda: max([int(l.split("entry ")[1].split(".")[0]) for l in lines() if "entry " in l] or [0])
        expect(lambda: newest() > 205 and sum("entry " in l for l in lines()) >= 11, "the log does not fill its area or does not follow its end")
        r.keys("\x1b[H")
        expect(lambda: count("entry 1.") == 1, "Home does not go to the first line")
        r.wait(quiet=0.4, limit=0.6)
        if count("entry 1.") != 1:
            problems.append("the log moves although the user reads its first lines")
        r.keys("\x1b[F")
        expect(lambda: newest() > 210, "End does not go to the newest line")
        still = newest()
        expect(lambda: newest() > still + 3, "End does not follow again")
        r.keys("q")
    elif name == "every":
        first = "\n".join(lines())
        expect(lambda: "\n".join(lines()) != first, "the picture does not change by itself")
        r.keys("q")
    elif name.startswith("printed"):
        r.keys("P" if "exception" in name else "p")
        if "exception" in name:
            code = -signal.SIGABRT
            expect(lambda: count("boom after the text") >= 1, "the message of the exception is not on the normal screen")
        else:
            expect(lambda: filled() and count("key 1 P") == 1 and not any("from the" in l for l in lines()), "the printed text destroys the picture")
            r.keys("q")
    elif name == "question":
        r.keys("a")
        expect(lambda: count("Your name?") == 1, "the question is not visible")
        r.keys("Ann<Enter>")
        expect(lambda: filled() and count("asked Ann") == 1 and count("Your name?") == 0, "the picture is not complete after the question")
        expect(marks, "after a question the terminal does not mark a pasted text any more")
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
    elif name in ("ctrl+z and back", "ctrl+z after a busy moment"):
        if "busy" in name:
            r.keys("f")
            expect(lambda: count("key 1 F") == 1, "the work does not end")
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and r.screen.visible, "the normal screen is not back while the program is stopped")
        expect(lambda: not marks(), "while the program is stopped the shell gets the marks of a pasted text")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and filled() and marks(), "the picture is not back after fg")
        r.keys("q")
    elif name == "ctrl+z while a program blocks":  # it stops the other program too
        for i in ("first", "second", "third"):
            expect(lambda: r.screen.alt is not None and count("another program runs") == 1, f"the picture is not there before the {i} Ctrl+Z")
            r.process.send_signal(signal.SIGTSTP)
            expect(lambda: r.screen.alt is None and r.screen.visible, f"the normal screen is not back after the {i} Ctrl+Z")
            r.process.send_signal(signal.SIGCONT)
        r.keys("<Down>")
        expect(lambda: count("it is over, DownArrow") == 1, "the key got lost")
        r.keys("q")

    # Read while it ends: macOS throws away what nobody has read when the last program closes the terminal.
    rc.until(r, lambda: r.process.poll() is not None, 12)
    if r.process.poll() is None:
        problems.append("the program did not end")
    r.wait(quiet=0.3, limit=1)
    if code is not None and r.process.returncode not in (code, 128 - code if code < 0 else code):
        problems.append(f"exit code {r.process.returncode} instead of {code}")
    ends = {"ctrl+c": "line after False", "keys and sizes": "line after True", "every": "line after True", "question": "line after True", "printed text": "line after True", "ctrl+z and back": "line after True", "ctrl+z after a busy moment": "line after True", "ctrl+z while a program blocks": "line after True",
            "parts": "line after True, 1 loads, second", "parts, ctrl+c": "line after False, 0 loads, first", "parts, ctrl+c in a list": "line after False, 0 loads, first", "log": "line after True", "view": "line after True", "typed while parts load": "line after True, 0 loads, third", "typed while a program begins": "line after True York",
            "typed while a program runs": "line after True", "typed while a program blocks": "line after True", "no keys": "line after True"}
    expect(lambda: r.screen.alt is None, "still on the other screen", 1)
    expect(lambda: r.screen.visible, "the cursor is not visible", 1)
    expect(lambda: not marks(), "the terminal still marks a pasted text", 1)
    expect(lambda: count("line before") == 1, "the normal screen was not given back", 1)
    expect(lambda: count("bottom line") == 0, "a part of the picture is left", 1)
    if name.startswith("printed"):
        for text in ("from the console", "from the error stream", "half a line", "from the library", "from the log"):
            expect(lambda: count(text) == 1, f"'{text}' is lost", 1)
        order = [i for i, l in enumerate(r.lines()) for t in ("line before", "from the console", "from the library", "from the log", "line after") if t in l]
        if order != sorted(order) or len(set(order)) < len(order):
            problems.append("the printed text is not in its order, or two texts share a line")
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
    names = ["keys and sizes", "every", "question", "printed text", "printed text, exception", "exception", "exception in a thread", "exit", "ctrl+c", "ctrl+c twice, busy", "kill", "ctrl+z and back", "ctrl+z after a busy moment", "ctrl+z while a program blocks", "parts", "parts, ctrl+c", "parts, ctrl+c in a list", "log", "view", "typed while parts load", "typed while parts load, no shell", "typed while a program begins", "typed while a program runs", "typed while a program blocks", "no keys",
             "window closed", "window closed, parts", "window closed, still", "window closed, every", "window closed, question"]
    names = ONLY or names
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
