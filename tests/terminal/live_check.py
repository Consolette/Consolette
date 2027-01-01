#!/usr/bin/env python3
"""Checks what moves (UI.Progress, UI.Status, UI.Live, UI.Run) and what happens around it in a real pseudo-terminal.

usage: python3 tests/terminal/live_check.py [--show]

  1. "kill", a closed window and a crash leave a visible cursor and the same settings as before: in a question, in a full
     screen, in a progress, and also after a question when the program goes on;
  2. keys that are pressed while something moves do not break the picture, and the next question gets them; the same when the input is a
     pipe and when another program that was started has the terminal, and the terminal shows typed keys again after every end;
  3. text of other threads goes above an open question, whole and in its order;
  4. text without a line end before a picture stays;
  5. a program that catches its own output with Console.SetOut gets it, and nothing is on the screen;
  6. a program in the background goes on while something moves;
  7. the keys of a progress work, and the next question gets the ones after it;
  8. another program shows its last lines, and all of them after an error; Ctrl+C ends it too;
  9. half a download goes away at Ctrl+C, and it goes on when the program does; Markdown that arrives in pieces is whole at the end,
     also when it scrolls;
  10. what a program prints in its handler for Ctrl+C is there, also when it ends or goes on, and also when the handler needs some time before;
  11. text without a line end is there after a moment, and it stands in its order; a bar that is full becomes a line;
  12. Ctrl+C takes back the finished steps of a list and ends the program with 130, the second one ends it at once; a program that
     handles the key itself goes on, and without Undo nothing changes;
  13. icons of the user with different widths move, and the text beside them stays in its column until the end.
  14. the time beside some work becomes one line, a countdown leaves nothing at its end, Ctrl+C ends the program in it with 130, and a clock
     in a full screen moves by itself;
  15. a program that was stopped by force goes on below the text of the shell, and after a "go on" that nobody needs, as zsh sends it,
     everything is there only once;
  16. Ctrl+Z stops a progress at once and leaves a visible cursor, and "fg" brings it back, also when the work of the program has taken all
     threads and no signal can come;
  17. after Ctrl+C the terminal shows again what is typed, also when something is drawn until the last moment, and a program that goes on hides it again;
  18. Ctrl+C ends another program at once, but the work that waited for it is not done and no next step begins: the program ends with 130, also
     when its own handler needs some time, and it goes on only when that one says so. The handler can clean up with other programs too.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import os, re, select, signal, sys, tempfile, termios, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import CTRL_C, DOWN, ENTER, Tool
import resize_check as rc
import fullscreen_check as fc
import screen_check as sc
from fullscreen_check import as_in_a_shell, is_stopped

ic.PROGRAM = '''using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Consolette;
if (args.Contains("tty")) UI.Prompts.Input = PromptInput.Terminal;
string id = $"pid {Environment.ProcessId}.";
if (args.Contains("busy")) for (int i = 0; i < 100_000; i++) _ = Task.Run(() => Thread.Sleep(100)); // nothing else comes to its turn there
switch (args[0])
{
    case "ask": Console.Error.WriteLine(id); Console.WriteLine("got " + UI.Ask("Name")); break;
    case "select": Console.WriteLine(id); Console.WriteLine("got " + UI.Select("Color", ["Red", "Green"])); break;
    case "after": Console.WriteLine(id); UI.Ask("Name"); Console.WriteLine("goes on"); Thread.Sleep(20000); break;
    case "bar": Console.WriteLine(id); UI.Progress("Work", 100, task => Slowly(task, 200)); break;
    case "bars": UI.Progress("Work", 40, task => Slowly(task, 25)); break;
    case "status": UI.Status("Working", () => Thread.Sleep(1200)); break;
    case "icons":
        string[] icons = ["🌍", "+", "->"];
        UI.Status("Status", status => { status.Spinner(icons).Signs("🎉"); WaitFor("Status"); });
        UI.Progress(p => { ProgressTask task = p.Spinner(icons).Signs("🎉").Add("Progress", 30); WaitFor("Progress"); Slowly(task, 10); });
        new TaskList().Spinner(icons).Signs("🎉").Add("Tasks", () => WaitFor("Tasks")).Run();
        break;
    case "child":
        int code = 0;
        UI.Status("Working", () => code = Child("read a; read b; sleep 0.3; test $a$b = abcd && exit 7"));
        Console.WriteLine("code " + code);
        break;
    case "child-long": UI.Status("Working", () => Child("sleep 20")); break;
    case "paused":
        using (LiveStatus work = UI.Status("Working"))
        {
            Thread.Sleep(300);
            using (work.Pause()) Console.WriteLine("code " + Child("stty -a < /dev/tty | grep -q -- ' -echo '"));
            Thread.Sleep(300);
        }
        break;
    case "inside": UI.Status("Working", () => { Thread.Sleep(300); UI.Ask("Name"); Thread.Sleep(300); }); break;
    case "next": UI.Progress("Work", 30, task => Slowly(task, 25)); Console.WriteLine("got " + UI.Ask("Name")); break;
    case "crash": UI.Progress("Work", 100, task => { task.Advance(50); Thread.Sleep(400); new Thread(() => throw new InvalidOperationException("boom")).Start(); Thread.Sleep(5000); }); break;
    case "screen": UI.FullScreen(screen => { screen.Show(id); screen.ReadKey(); }); break;
    case "threads":
        var writer = new Thread(() =>
        {
            for (int i = 1; i <= 6; i++)
            {
                Thread.Sleep(150);
                if (i % 2 == 1) Console.WriteLine($"line {i}");
                else UI.Ok($"line {i}");
            }
        });
        writer.Start();
        string name = UI.Ask("Name");
        writer.Join();
        Console.WriteLine("got " + name);
        break;
    case "rest-bar": Console.Write("Hello "); UI.Progress("Work", 10, task => Slowly(task, 10)); break;
    case "rest-status": Console.Write("Hello "); UI.Status("Work", () => Thread.Sleep(200)); break;
    case "rest-ask": Console.Write("Hello "); Thread.Sleep(700); Console.WriteLine("got " + UI.Ask("Name")); break; // so slow is a busy computer
    case "rest-table": Console.Write("Hello "); new Table("A", "B").Row(1, 2).Print(); break;
    case "rest-say": Console.Write("Hello "); UI.Say($"<b>you</>"); break;
    case "caught":
        TextWriter console = Console.Out;
        var mine = new StringWriter();
        Console.SetOut(mine);
        UI.Ok("hidden");
        UI.Progress("Work", 3, task => task.Advance(3));
        Console.SetOut(console);
        UI.Ok($"caught {mine.ToString().Contains("hidden") && mine.ToString().Contains("Work")} {mine.ToString().Contains((char)27)}");
        break;
    case "background": _ = setpgid(0, 0); UI.Progress("Work", 20, task => Slowly(task, 25)); break;
    case "keys":
        using (var stop = new CancellationTokenSource())
        {
            UI.Progress(p =>
            {
                ProgressTask task = p.Add("Work", 1000);
                p.On("p", "pause", () => task.Pause()).On("s", "stop", stop.Cancel);
                while (!stop.IsCancellationRequested) { Thread.Sleep(25); if (task.State == WorkState.Running) task.Advance(); }
            });
        }
        Console.WriteLine("got " + UI.Ask("Name"));
        break;
    case "run": Console.WriteLine("code " + UI.Run("Listing", "sh", "-c", "for i in 1 2 3 4 5 6 7; do echo line $i; sleep 0.15; done; sleep 1; exit 3").Code); break;
    case "run-long": UI.Run("Waiting", "sh", "-c", "echo begun $$.; sleep 30"); break;
    case "handler":
        Console.CancelKeyPress += (_, e) =>
        {
            Console.WriteLine("The files are safe");
            UI.Warn("12 of 100 were copied");
            Console.Error.WriteLine("to the error stream");
            Console.Write("bye");
            if (args[1] == "exit") Environment.Exit(5);
            e.Cancel = args[1] == "goes-on";
        };
        UI.Progress("Work", 40, task => Slowly(task, 50));
        break;
    case "late":
        Console.CancelKeyPress += (_, e) => { Thread.Sleep(700); e.Cancel = args[2] == "goes-on"; };
        await Late(args[1]);
        Console.WriteLine("goes on");
        break;
    case "late-busy":
        Console.CancelKeyPress += (_, _) =>
        {
            Thread.Sleep(600); // the picture moves again by now
            for (int i = 0; i < 2; i++) new Thread(() => { while (true) Console.WriteLine("more"); }) { IsBackground = true }.Start();
            Thread.Sleep(20);
        };
        UI.Status("Working", Other);
        break;
    case "late-quiet":
        Console.CancelKeyPress += (_, e) => e.Cancel = true;
        UI.Status("Working", () =>
        {
            using var child = System.Diagnostics.Process.Start("sh", ["-c", "trap '' INT; while [ ! -e $0 ]; do sleep 0.05; done", args[1]]);
            Console.WriteLine("begun");
            child.WaitForExit();
        });
        Console.WriteLine("goes on");
        break;
    case "late-clean":
        Console.CancelKeyPress += (_, _) =>
        {
            var time = System.Diagnostics.Stopwatch.StartNew();
            UI.Run("Cleaning", "sh", "-c", "exit 0");
            Console.WriteLine($"cleaned in {time.ElapsedMilliseconds} ms");
        };
        UI.Status("Working", Other);
        Console.WriteLine("goes on");
        break;
    case "late-words":
        Console.CancelKeyPress += (_, _) =>
        {
            Thread.Sleep(700); // the picture moves again by now
            Console.WriteLine("The files are safe");
            UI.Warn("12 of 100 were copied");
            Console.Write("bye");
        };
        await Late(args[1]);
        break;
    case "rest":
        UI.Status("Working", () =>
        {
            Console.Write("Reading ... ");
            Thread.Sleep(1000);
            UI.Say("ok");
            Console.Write("Writing ... ");
            Console.Error.WriteLine("failed");
            for (int i = 0; i < 130; i++) { Console.Write("."); Thread.Sleep(2); }
            Console.WriteLine();
            Console.Write("the last one");
        });
        break;
    case "rest-pause":
        using (LiveStatus work = UI.Status("Working"))
        {
            Thread.Sleep(200);
            Console.Write("Your name: ");
            using (work.Pause()) Console.WriteLine("Hello " + Console.ReadLine());
            Thread.Sleep(300);
            work.Ok("Done");
        }
        break;
    case "time": UI.Time("Build", time => { Thread.Sleep(700); time.Lap("Restore"); Thread.Sleep(1500); }); break;
    case "countdown": Console.WriteLine("before"); UI.Countdown("Break", TimeSpan.FromMilliseconds(int.Parse(args[1])), TimeCounterStyles.Ring); Console.WriteLine("after"); break;
    case "clock": UI.FullScreen(screen => { screen.Show(new TimeCounter("Clock").Style(TimeCounterStyles.Bar)); screen.ReadKey(); }); break;
    case "clock-await":
        await UI.FullScreen(async screen =>
        {
            screen.Show(new TimeCounter("Clock").Style(TimeCounterStyles.Bar));
            await Task.Delay(5000); // the work does not look at the keys
        });
        break;
    case "full":
        foreach (string what in new[] { "Copying", "Packing" })
        {
            ProgressTask task = UI.Progress(what, 3);
            Slowly(task, 60);
            Console.WriteLine(what + " is done");
        }
        Thread.Sleep(200);
        break;
    case "download":
        var pressed = new TaskCompletionSource();
        if (args.Length > 2) Console.CancelKeyPress += (_, e) => { e.Cancel = true; UI.Say("This file first"); pressed.SetResult(); };
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        _ = Task.Run(async () =>
        {
            using TcpClient client = await server.AcceptTcpClientAsync();
            NetworkStream stream = client.GetStream();
            int size = args.Length > 2 ? 300_000 : 1_000_000;
            await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\\r\\nContent-Length: {size}\\r\\n\\r\\n"));
            for (int sent = 0; sent < size; sent += 10_000)
            {
                if (args.Length > 2 && sent == size / 2) await pressed.Task.WaitAsync(TimeSpan.FromSeconds(30)); // on a busy computer the key comes late
                await stream.WriteAsync(new byte[10_000]);
                await Task.Delay(50);
            }
        });
        await UI.Download($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/tool.zip", args[1]);
        break;
    case "markdown": await UI.Markdown(Answer()); Console.WriteLine("the end"); break;
    case "undo": Deploy().Run(); Console.WriteLine("goes on"); break;
    case "undo-app": return UI.App("tool", "A tool").Do(() => { Deploy().Run(); Console.WriteLine("goes on"); }).Run([]);
    case "undo-token":
        return await UI.App("tool", "A tool").Do(async stop =>
        {
            try { await Deploy().RunAsync(stop); }
            finally { Console.WriteLine($"the program cleans up {stop.IsCancellationRequested}"); }
        }).RunAsync([]);
    case "undo-goes-on": Console.CancelKeyPress += (_, e) => e.Cancel = true; Deploy().Run(); Console.WriteLine("goes on"); break;
    case "undo-two":
        TaskList inner = new TaskList().Add("Pack", Step(100)).Undo(Back("pack")).Add("Send", step => Task.Delay(Timeout.Infinite, step.Token));
        TaskList outer = new TaskList().Add("Copy", Step(100)).Undo(Back("copy")).Add("Deploy", () => { inner.Run(); });
        await Task.WhenAll(outer.RunAsync(), Deploy("other").RunAsync());
        break;
}

return 0;

// The second step does not look at its token, as most work. It ends when the check has seen enough of it: on a busy computer the key comes late.
TaskList Deploy(string name = "first")
{
    TaskList list = new TaskList().Add("Copy", Step(100));
    if (args[^1] != "without") list.Undo(Back(name));
    return list.Add("Publish", args[^1] == "long" ? Step(60_000) : Until(args[1] + ".seen")).Add("Announce", Step(0));
}

static Action Step(int time) => () => Thread.Sleep(time);

static Action Until(string file) => () => { for (int i = 0; i < 1500 && !File.Exists(file); i++) Thread.Sleep(20); };

Action Back(string name) => () => File.AppendAllText(args[1], name + " ");

static int Child(string line)
{
    using var child = System.Diagnostics.Process.Start("sh", ["-c", line]);
    child.WaitForExit();
    return child.ExitCode;
}

// Everything that runs some work and says at its end how it went.
static async Task Late(string what)
{
    switch (what)
    {
        case "status": UI.Status("Working", Other); break;
        case "status_with_await": await UI.Status("Working", () => Task.Run(Other)); break;
        case "status_without_another_program": UI.Status("Working", () => { Console.WriteLine("begun"); Thread.Sleep(60_000); }); break;
        case "time": UI.Time("Working", Other); break;
        case "progress": UI.Progress("Working", 1, _ => Other()); break;
        case "live_picture": UI.Live(new Table("Working"), Other); break;
        case "loop": foreach (string item in UI.Track("Working", new[] { "first", "second" })) { Console.WriteLine(item); Other(); } break;
        case "work_on_many_items": await UI.Together("Working", new[] { "first", "second" }, (_, _) => Task.Run(Other), most: 1); break;
        case "list_of_steps": new TaskList().Add("Working", Other).Add("Next", () => Console.WriteLine("the next step")).Run(); break;
        case "run": UI.Run("Working", "sh", "-c", "echo begun; sleep 60"); break;
    }
}

static void Other()
{
    using var child = System.Diagnostics.Process.Start("sleep", "60");
    Console.WriteLine("begun"); // it is there now and gets the key too
    child.WaitForExit();
}

[DllImport("libc")] static extern int setpgid(int process, int group);

static async IAsyncEnumerable<string> Answer()
{
    for (int i = 1; i <= 30; i++)
    {
        foreach (string word in $"Part **number {i}** of `30`\\n\\n".Split(' ')) { await Task.Delay(8); yield return word + (word.EndsWith((char)10) ? "" : " "); }
    }
}

// The check has seen enough of this.
void WaitFor(string name)
{
    while (!File.Exists(Path.Combine(args[1], name))) Thread.Sleep(20);
}

static void Slowly(ProgressTask task, int pause)
{
    while (task.State == WorkState.Running)
    {
        Thread.Sleep(pause);
        task.Advance();
    }
}
'''


class LiveTool(Tool):
    """A program whose number is on the screen, so that a signal goes to it and not to the shell around it."""

    def wait(self, need=None, quiet=0.25, limit=1.5):
        """What moves is never quiet, so this does not wait for the end of the movement as the other checks do."""
        until = time.time() + limit
        while need is not None and need not in "\n".join(self.lines()) and time.time() < until and self.process.poll() is None:
            super().wait(quiet=0, limit=0.05)
        super().wait(quiet=quiet, limit=limit if need is None else 0.3)

    def kill(self, what):
        shown = re.search(r"pid (\d+)\.", "\n".join(self.lines()) + self.raw.decode("utf-8", "ignore"))
        os.kill(int(shown.group(1)), what)


def cases(app):
    def killed(mode, what, need, keys=(), args=(), code=None, **more):
        t = LiveTool(app, mode, *args, need=need, **more)
        t.keys(*keys)
        t.kill(what)
        t.end()
        return t, [(t.process.returncode == (code or 128 + what), f"the exit code is {t.process.returncode}")]

    def kill_in_a_question():
        t, checks = killed("ask", signal.SIGTERM, "? Name", ["abc"])
        return t.problems(*checks)

    def closed_window_in_a_list():
        t, checks = killed("select", signal.SIGHUP, "Green")
        return t.problems(*checks)

    def quit_signal_in_a_question():
        t, checks = killed("ask", signal.SIGQUIT, "? Name", ["abc"], code=130)  # the same as Ctrl+C
        return t.problems(*checks)

    def kill_in_a_question_whose_answer_goes_into_a_pipe():
        t, checks = killed("ask", signal.SIGTERM, "? Name", ["abc"], stdout=False)
        return t.problems(*checks)

    def kill_in_a_question_on_the_device():
        t, checks = killed("ask", signal.SIGTERM, "? Name", ["abc"], args=["tty"], stdout=False, stdin="")
        return t.problems(*checks)

    def kill_after_a_question():
        t, checks = killed("after", signal.SIGTERM, "? Name", ["abc", ENTER])
        return t.problems(*checks, ("goes on" in t.lines(), "the program did not go on"))

    def kill_in_a_progress():
        t, checks = killed("bar", signal.SIGTERM, "Work")
        return t.problems(*checks)

    def closed_window_in_a_full_screen():
        t, checks = killed("screen", signal.SIGHUP, "pid")
        return t.problems(*checks, (not any("pid" in line for line in t.lines()), "the screen of the program stays"))

    def crash_in_a_progress():
        t = LiveTool(app, "crash", need="Work", rows=30, cols=100)
        t.end()
        return t.problems((t.process.returncode == 134, f"the exit code is {t.process.returncode}"), ("boom" in "".join(t.lines()), "the error is not shown"))

    def enter_while_a_bar_moves():
        t = LiveTool(app, "bars", need="Work")
        t.send(ENTER + b"x" + ENTER + ENTER)
        t.end()
        lines = t.lines()
        return t.problems((len(lines) == 1 and re.fullmatch(r"✓ Work  ━+  100%  [\d.]+ s", lines[0]), f"not one whole line: {lines}"),)

    def enter_while_a_spinner_moves():
        t = LiveTool(app, "status", need="Working")
        t.send(b"abc" + ENTER + ENTER + ENTER)
        t.end()
        lines = t.lines()
        return t.problems((len(lines) == 1 and re.fullmatch(r"✓ Working  [\d.]+ s", lines[0]), f"not one whole line: {lines}"),)

    def icons_of_different_widths_do_not_move_the_text():
        want = {("🌍", 3), ("+", 3), ("->", 3)}
        seen = {word: set() for word in ("Status", "Progress", "Tasks")}  # all signs in front of the word, and its columns
        until = time.time() + 60
        with tempfile.TemporaryDirectory(prefix="consolette-icons-") as folder:
            t = LiveTool(app, "icons", folder, need="Status")
            while t.process.poll() is None and time.time() < until:
                for row in t.screen.g:
                    for word in seen:
                        at = next((x for x in range(len(row)) if "".join(row[x : x + len(word)]) == word), None)
                        if at is not None:
                            seen[word].add(("".join(row[:at]).strip(), at))
                        if seen[word] >= want:
                            open(os.path.join(folder, word), "w").close()  # it goes on. On a busy computer a picture can come late
                pump_a_little(t)
            t.end()
        return t.problems((all(want <= signs <= want | {("🎉", 3)} for signs in seen.values()), f"not all icons, or the text moved: {seen}"),
                          (all(line.startswith("🎉 ") for line in t.lines()) and len(t.lines()) == 3, f"not its own signs at the end: {t.lines()}"))

    def pump_a_little(t):
        t.raw += ic.pump(t.master, t.screen, quiet=0, limit=0.02)

    def lines_for_another_program_that_has_the_terminal():
        t = LiveTool(app, "child", need="Working")
        t.keys("ab" + "\r", "cd" + "\r")
        t.end()
        lines = t.lines()
        return t.problems((len(lines) == 2 and re.fullmatch(r"✓ Working  [\d.]+ s", lines[0]), f"not one whole line: {lines}"), (lines[-1] == "code 7", "the other program has not its lines"))

    def ctrl_c_while_another_program_runs():
        t = LiveTool(app, "child-long", need="Working")
        t.keys(ENTER)
        shown = t.lines()
        t.keys(CTRL_C)
        t.end()
        return t.problems((len(shown) == 1, f"the key is in the picture: {shown}"), (t.process.returncode == 130, f"the exit code is {t.process.returncode}"))

    def enter_while_the_input_is_a_pipe():
        t = LiveTool(app, "bars", need="Work", stdin="")
        t.send(ENTER + b"x" + ENTER + ENTER)
        t.end()
        lines = t.lines()
        return t.problems((len(lines) == 1 and re.fullmatch(r"✓ Work  ━+  100%  [\d.]+ s", lines[0]), f"not one whole line: {lines}"),)

    def kill_while_the_input_is_a_pipe():
        t, checks = killed("bar", signal.SIGTERM, "Work", ["x"], stdin="")
        return t.problems(*checks)

    def ctrl_c_while_the_input_is_a_pipe():
        t = LiveTool(app, "bar", need="Work", stdin="")
        t.keys("x", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"),)

    def crash_while_the_input_is_a_pipe():
        t = LiveTool(app, "crash", need="Work", rows=30, cols=100, stdin="")
        t.end()
        return t.problems((t.process.returncode == 134, f"the exit code is {t.process.returncode}"),)

    def a_pause_gives_the_echo_back():
        t = LiveTool(app, "paused", need="code", stdin="")
        t.end()
        return t.problems((t.lines() == ["code 1"], f"another program would not see what is typed: {t.lines()}"),)

    def a_question_inside_while_the_input_is_a_pipe():
        t = LiveTool(app, "inside", "tty", need="? Name", stdin="")
        t.keys("Ann", ENTER)
        t.end()
        lines = t.lines()
        return t.problems((len(lines) == 2 and lines[0] == "✓ Name  Ann" and lines[1].startswith("✓ Working"), f"not two whole lines: {lines}"),)

    def keys_typed_ahead_belong_to_the_next_question():
        t = LiveTool(app, "next", need="Work")
        t.keys("Ann")
        t.wait(need="? Name  Ann", limit=5)
        t.keys(ENTER)
        t.end()
        return t.problems((t.lines()[1:] == ["✓ Name  Ann", "got Ann"], "the keys are lost"),)

    def text_while_a_question_is_open():
        t = LiveTool(app, "threads", need="line 3")
        t.keys("An")
        t.wait(need="line 6", limit=5)
        shown = t.lines()
        t.keys("n", ENTER)
        t.end()
        text = ["line 1", "✓ line 2", "line 3", "✓ line 4", "line 5", "✓ line 6"]
        return t.problems((shown == text + ["? Name  An"], f"the question is not below the text: {shown}"), (t.lines() == text + ["✓ Name  Ann", "got Ann"], "lines are lost"))

    def text_without_a_line_end():
        bad, pictures = [], []
        for mode, keys, first, second in (("bar", (), "Hello", "✓ Work"), ("status", (), "Hello", "✓ Work"), ("ask", ("Ann", ENTER), "Hello", "✓ Name  Ann"),
                                          ("table", (), "Hello", "A  B"), ("say", (), "Hello you", None)):
            t = LiveTool(app, "rest-" + mode, need="? Name" if keys else "Hello")  # a key that comes before the question stands beside "Hello"
            t.keys(*keys)
            t.end()
            lines = t.lines()
            ok = lines[0] == first and (second is None or lines[1].startswith(second))
            problems, picture = t.problems((ok, f"{mode}: {lines[:3]}"))
            bad += problems
            pictures.append(picture)
        return bad, "\n".join(pictures)

    def output_that_the_program_catches():
        t = LiveTool(app, "caught", need="caught")
        t.end()
        return t.problems((t.lines() == ["✓ caught yes no"], "it is on the screen, or the program did not get it"),)

    def ctrl_c_while_a_bar_moves():
        t = LiveTool(app, "bar", need="Work")
        t.keys("x", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"),)

    def a_program_in_the_background():
        t = LiveTool(app, "background", need="Work")
        t.end()
        return t.problems((t.process.returncode == 0 and t.lines()[-1].startswith("✓ Work"), f"it was stopped: {t.lines()}"),)

    def keys_of_a_progress():
        t = LiveTool(app, "keys", need="s stop")
        t.keys("xp")
        t.wait(need="paused", limit=5)
        paused = "\n".join(t.lines())
        t.keys("s")
        t.wait(need="? Name", limit=5)
        t.keys("Ann", ENTER)
        t.end()
        lines = t.lines()
        return t.problems(("paused" in paused, "the first key does nothing"), (lines[1:] == ["✓ Name  Ann", "got Ann"], f"the question has not its keys: {lines}"))

    def another_program_that_fails():
        t = LiveTool(app, "run", need="line 7")
        moving = t.lines()
        t.end()
        lines = t.lines()
        return t.problems((moving[1:] == [f"  line {i}" for i in range(3, 8)], f"not its last lines: {moving}"),
                          (re.fullmatch(r"✗ Listing  code 3  [\d.]+ s", lines[0]) and lines[1:] == [f"  line {i}" for i in range(1, 8)] + ["code 3"], "not its whole output"))

    def ctrl_c_ends_the_other_program_too():
        t = LiveTool(app, "run-long", need="begun")
        other = int(re.search(r"begun (\d+)\.", "\n".join(t.lines())).group(1))
        t.keys(CTRL_C)
        t.end()
        try:
            os.kill(other, 0)
            runs = True
        except ProcessLookupError:
            runs = False
        return t.problems((not runs, "the other program still runs"),)

    def ctrl_c_in_a_download():
        with tempfile.TemporaryDirectory(prefix="consolette-download-") as folder:
            t = LiveTool(app, "download", os.path.join(folder, "tool.zip"), need="%")
            t.wait(limit=0.5)
            before = os.listdir(folder)
            t.keys(CTRL_C)
            t.end()
            after = os.listdir(folder)
        return t.problems((before == ["tool.zip.part"], f"no file while it runs: {before}"), (after == [], f"half a file stays: {after}"))

    def a_download_goes_on_when_the_program_does():
        with tempfile.TemporaryDirectory(prefix="consolette-download-") as folder:
            t = LiveTool(app, "download", os.path.join(folder, "tool.zip"), "goes-on", need="%")
            t.wait(limit=0.3)
            t.keys(CTRL_C)
            t.end()
            after = {name: os.path.getsize(os.path.join(folder, name)) for name in os.listdir(folder)}
        lines = t.lines()
        return t.problems((after == {"tool.zip": 300_000}, f"not the whole file: {after}"),
                          (len(lines) == 2 and lines[0] == "This file first" and lines[1].startswith("✓ tool.zip"), f"the end is not said: {lines}"))

    SAID = ["The files are safe", "! 12 of 100 were copied", "to the error stream", "bye"]

    def handler(what, code):
        t = LiveTool(app, "handler", what, need="Work")
        t.wait(limit=0.3)
        t.keys(CTRL_C)
        t.end()
        lines = t.lines()
        return t.problems((t.process.returncode == code, f"the exit code is {t.process.returncode}"), (lines[:4] == SAID, f"the text of the handler is lost: {lines}"),
                          (len(lines) == 5 and "Work" in lines[4], f"not one bar below the text: {lines}"))

    def text_of_the_handler_for_ctrl_c():
        return handler("ends", 130)

    def text_of_a_handler_that_ends_the_program():
        return handler("exit", 5)

    def text_of_a_handler_that_goes_on():
        return handler("goes-on", 0)

    def undo(mode, *more, stops=False, twice=False, code=130, undone="first ", need="Publish", **streams):
        """A list with a step that is done and one that runs, when Ctrl+C is pressed."""
        with tempfile.TemporaryDirectory(prefix="consolette-undo-") as folder:
            path = os.path.join(folder, "undone.txt")
            t = LiveTool(app, mode, path, *more, need=need, **streams)
            t.wait(limit=0.3)
            begun, until = b"", time.time() + 20
            while need is None and "▸ Publish".encode() not in begun and time.time() < until:  # the pipe says it, not the terminal
                if select.select([t.process.stdout], [], [], 0.1)[0]:
                    begun += os.read(t.process.stdout.fileno(), 4096)
            t.keys(CTRL_C)
            if not twice:
                t.wait(need="stopping", limit=20 if stops else 1.5)  # only a list that is taken back says it, and not in a pipe
            asked = t.lines()
            if twice:
                t.keys(CTRL_C)
            open(path + ".seen", "w").close()
            began = time.time()
            t.end()
            t.out = begun.decode() + t.out
            took = time.time() - began
            got = open(path).read() if os.path.exists(path) else ""
        return t, asked, [(t.process.returncode == code, f"the exit code is {t.process.returncode}"), (sorted(got.split()) == sorted(undone.split()), f"taken back: {got!r}"),
                          ("nhandled" not in t.raw.decode("utf-8", "ignore") + t.error, "it ends with an error of .NET"), (not twice or took < 20, f"the second key needs {took:.0f} s")]

    def undone_list(mode, *more):
        t, asked, checks = undo(mode, *more, stops=True)
        lines = [re.sub(" {2,}", "  ", line) for line in t.lines()]
        return t.problems(*checks, (any(re.search("Publish.*stopping", line) for line in asked), f"nobody sees that the key arrived: {asked}"),
                          (lines[0] == "– Copy  taken back" and re.fullmatch(r"✓ Publish  [\d.]+ m?s", lines[1]) and lines[2] == "– Announce", f"not the end of the list: {lines}"),
                          ("goes on" not in lines, "the program goes on"), (mode != "undo-token" or lines[-1] == "the program cleans up True", f"the program did not end by itself: {lines}"))

    def ctrl_c_takes_back_a_list():
        return undone_list("undo")

    def ctrl_c_takes_back_a_list_of_a_command():
        return undone_list("undo-app")

    def ctrl_c_takes_back_a_list_with_the_token_of_the_command():
        return undone_list("undo-token")

    def ctrl_c_takes_back_a_list_whose_output_goes_into_a_pipe():
        t, _, checks = undo("undo", need=None, stdout=False)
        said = [re.sub(r"[\d.]+ m?s$", "0 s", line) for line in t.out.splitlines()]
        want = ["▸ Copy", "✓ Copy in 0 s", "▸ Publish", "✓ Publish in 0 s", "– Announce: did not run", "– Copy: taken back in 0 s"]
        return t.problems(*checks, (said == want, f"not its lines: {t.out!r}"))

    def ctrl_c_twice_ends_a_list_at_once():
        t, _, checks = undo("undo", "long", twice=True, undone="")
        return t.problems(*checks)

    def ctrl_c_takes_back_lists_in_lists_and_beside_each_other():
        t, _, checks = undo("undo-two", undone="pack copy other", need="Send")
        return t.problems(*checks)

    def ctrl_c_in_a_list_without_undo_ends_it_at_once():
        t, _, checks = undo("undo", "without", undone="")
        return t.problems(*checks, ("Announce" in t.lines()[-1] and not any("stopp" in line for line in t.lines()), f"something changed: {t.lines()}"))

    def ctrl_c_in_a_list_is_for_the_program_that_handles_it():
        t, _, checks = undo("undo-goes-on", code=0, undone="")
        return t.problems(*checks, (t.lines()[-1] == "goes on", f"it did not go on: {t.lines()}"))

    def text_without_an_end_while_something_moves():
        t = LiveTool(app, "rest", need="Reading ...")
        first = t.lines()
        t.end()
        lines = t.lines()
        return t.problems((len(first) == 2 and first[0] == "Reading ..." and first[1].endswith("Working"), f"it is not above the picture after a moment: {first}"),
                          (lines[:6] == ["Reading ... ok", "Writing ... failed", "." * 60, "." * 60, "." * 10, "the last one"] and lines[6].startswith("✓ Working"), f"not in its order: {lines}"))

    def a_line_that_the_program_reads_itself():
        t = LiveTool(app, "rest-pause", need="Your name:")
        t.wait(limit=0.3)
        t.keys("Ann", ENTER)
        t.end()
        lines = t.lines()
        return t.problems((lines[:2] == ["Your name: Ann", "Hello Ann"] and lines[2].startswith("✓ Done"), f"the answer is not behind the question: {lines}"),)

    def a_full_bar_becomes_a_line():
        t = LiveTool(app, "full", need="Packing is done")
        t.end()
        lines = [re.sub("  .*", "", line) for line in t.lines()]
        return t.problems((lines == ["✓ Copying", "Copying is done", "✓ Packing", "Packing is done"], f"not in its order: {lines}"),)

    def markdown_in_pieces():
        t = LiveTool(app, "markdown", need="the end")
        t.end()
        parts = [f"Part number {i} of 30" for i in range(1, 31)]
        return t.problems((t.lines() == parts[-9:] + ["the end"], f"not the end of the text: {t.lines()}"),)

    def the_time_beside_some_work():
        t = LiveTool(app, "time", need="Restore")
        moving = t.lines()
        t.end()
        lines = t.lines()
        return t.problems((len(moving) == 2 and re.fullmatch(r"\S Build +[\d.]+ s", moving[0]), f"the time does not run beside the text: {moving}"),
                          (len(lines) == 2 and re.fullmatch(r"✓ Build  [\d.]+ s", lines[0]) and re.fullmatch(r"  Restore  [\d.]+ s", lines[1]), f"not its line and its part: {lines}"))

    def a_countdown_leaves_nothing():
        t = LiveTool(app, "countdown", "2600", need="Break")
        moving = t.lines()
        t.end()
        return t.problems((len(moving) == 9 and "Break" in moving[-1], f"no ring: {moving}"), (t.lines() == ["before", "after"], f"something stays: {t.lines()}"),
                          (t.process.returncode == 0, f"the exit code is {t.process.returncode}"))

    def ctrl_c_in_a_countdown():
        t = LiveTool(app, "countdown", "60000", need="0:5")
        t.keys(CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"), ("after" not in t.lines(), "the program goes on"))

    def wait_for_the_next_picture(t):
        """
        A program that is stopped between its last look and the writing still writes this one picture after the stop, and nobody can change
        that. Right behind a picture it has time until the next one.
        """
        while select.select([t.master], [], [], 0)[0]:
            t.wait(quiet=0, limit=0.02)
        select.select([t.master], [], [], 2)

    def stop_by_force(mode, need, *args):
        """Somebody stops the program, the shell writes its text, and "fg" lets the program go on."""
        t = LiveTool(app, mode, *args, need=need)
        if mode == "bar":
            wait_for_the_next_picture(t)
        t.kill(signal.SIGSTOP)
        t.wait(quiet=0.2, limit=0.5)
        old = t.lines()
        os.write(t.slave, b"\r\nsuspended\r\n$ fg\r\n")
        t.wait(quiet=1, limit=1)  # nobody types faster
        t.kill(signal.SIGCONT)
        until = time.time() + 10
        while t.lines() == old + ["suspended", "$ fg"] and time.time() < until:
            t.wait(quiet=0.05, limit=0.1)
        t.wait(quiet=0.3, limit=0.5)
        return t, old + ["suspended", "$ fg"]

    def a_picture_after_a_stop_by_force(*args):
        t, before = stop_by_force("bar", "Work", *args)
        shown = t.lines()
        t.keys(CTRL_C)
        t.end()
        return t.problems((shown[:-1] == before and "Work" in shown[-1], f"not below the text of the shell: {shown}"),)

    def a_picture_after_a_stop_by_force_while_all_threads_work():
        return a_picture_after_a_stop_by_force("busy")

    def a_question_after_a_stop_by_force(*args):
        t, before = stop_by_force("ask", "? Name", *args)
        t.keys("Ann", ENTER)
        t.end()
        return t.problems((t.lines() == before + ["✓ Name  Ann", "got Ann"], f"not below the text of the shell: {t.lines()}"),)

    def a_question_after_a_stop_by_force_while_all_threads_work():
        return a_question_after_a_stop_by_force("busy")

    def ctrl_z_in_a_progress(*args):
        r = rc.Run([*fc.JOB, "dotnet", app, "bar", *args], 20, 60, need="Work", limit=0.1)  # it is never quiet
        lines = lambda: [line for line in r.lines() if line]
        checks = []

        def expect(ok, why):
            rc.until(r, ok, 8)
            checks.append((ok(), why))
            return ok()

        if args:
            expect(lambda: r.screen.visible, "nobody sees that no signal can come")
        for i in (1, 2):
            wait_for_the_next_picture(r)
            os.write(r.master, b"\x1a")
            if not expect(lambda: is_stopped(r), f"Ctrl+Z does not stop it, {i}"):
                r.close()
                return [why for ok, why in checks if not ok], "\n".join("      |" + line for line in lines())
            r.wait(quiet=0.1, limit=0.5)  # what it has drawn until now
            expect(lambda: r.screen.visible, f"the shell has no cursor, {i}")
            before = [*lines(), "suspended", "$ fg"]
            as_in_a_shell(r)
            os.write(sc.KEPT[r.master][0], b"\r\nsuspended\r\n$ fg\r\n")
            r.wait(quiet=1, limit=1)
            r.process.send_signal(signal.SIGCONT)
            expect(lambda: len(lines()) > len(before), f"the picture is not back, {i}")
            r.wait(quiet=0.5, limit=0.5)
            shown = lines()
            checks.append((shown[:-1] == before and "Work" in shown[-1], f"not below the text of the shell: {shown}"))
        os.write(r.master, CTRL_C)
        rc.until(r, lambda: r.process.poll() is not None, 8)
        checks += [(r.process.poll() == 130, f"the exit code is {r.process.poll()}"), (r.screen.visible, "the cursor stays hidden")]
        r.close()
        return [why for ok, why in checks if not ok], "\n".join("      |" + line for line in lines())

    def ctrl_z_in_a_progress_while_all_threads_work():
        return ctrl_z_in_a_progress("busy")

    def a_picture_and_a_go_on_that_nobody_needs():
        t = LiveTool(app, "bar", need="Work")
        for _ in range(3):
            t.kill(signal.SIGCONT)
            t.wait(quiet=0.1, limit=0.2)
        t.kill(signal.SIGSTOP)  # nothing runs for a while, as on a very busy computer. Then Ctrl+C comes, and zsh says "go on"
        time.sleep(0.8)
        t.kill(signal.SIGINT)
        t.kill(signal.SIGCONT)
        t.end()
        return t.problems((len(t.lines()) == 2 and "Work" in t.lines()[1], f"not one picture: {t.lines()}"), (t.process.returncode == 130, f"the exit code is {t.process.returncode}"))

    def a_question_and_a_go_on_that_nobody_needs():
        t = LiveTool(app, "select", need="Green")
        before = t.lines()
        for _ in range(3):
            t.kill(signal.SIGCONT)
            t.wait(quiet=0.1, limit=0.2)
        shown = t.lines()
        t.keys(DOWN, ENTER)
        t.end()
        return t.problems((shown == before, f"the question is there again: {shown}"), (t.lines()[1:] == ["✓ Color  Green", "got Green"], f"not one answer: {t.lines()}"))

    def moves_by_itself(mode):
        t = LiveTool(app, mode, need="0:0")
        first = shown = t.lines()
        until = time.time() + 4
        while shown == first and time.time() < until:
            t.wait(limit=0.2)
            shown = t.lines()
        written = t.raw.count(b"Clock")
        t.keys("q")
        t.end()
        return t.problems((len(shown) == 1 and shown != first and re.fullmatch(r"Clock  [━─]+ +0:0\d", shown[0]), f"the clock stands still: {first} {shown}"), (written <= 2, f"all of it is written again, {written} times"),
                          (t.process.returncode == 0, f"the exit code is {t.process.returncode}"))

    def a_clock_moves_while_a_full_screen_waits_for_a_key():
        return moves_by_itself("clock")

    def a_clock_moves_while_the_work_of_a_full_screen_waits():
        return moves_by_itself("clock-await")

    def late(what, goes_on=False):
        """The key ends the other program at once, and the handler of this one has said what happens only after some time."""
        def run():
            t = LiveTool(app, "late", what, "goes-on" if goes_on else "ends", need="begun")
            t.keys(CTRL_C)
            t.end()
            lines, code = t.lines(), t.process.returncode
            if goes_on:
                return t.problems((code == 0, f"the exit code is {code}"), (lines[-1] == "goes on", f"it did not go on: {lines}"))
            return t.problems((code == 130, f"the exit code is {code}"), (sum("begun" in line for line in lines) == 1 and not any(re.search("✓|goes on|next step", line) for line in lines), f"it looks like a success, or the next work has begun: {lines}"))
        run.__name__ = f"ctrl_c_{'goes_on' if goes_on else 'ends'}_after_a_slow_handler_in_a_{what}"
        return run

    def a_handler_for_ctrl_c_cleans_up_with_another_program():
        t = LiveTool(app, "late-clean", need="begun")
        t.keys(CTRL_C)
        t.end()
        text = "\n".join(t.lines())
        took = re.search(r"cleaned in (\d+) ms", text)
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"), ("✓ Cleaning" in text and took, "it did not clean up"), ("✓ Working" not in text and "goes on" not in text, "the work looks like a success"),
                          (not took or int(took.group(1)) < 1900 * t.slow, "the handler waits for itself"))

    def ctrl_c_gives_the_echo_back_while_the_picture_moves():
        """Something writes until the last moment, so the picture is drawn when .NET has already given the terminal back."""
        for _ in range(6):  # before the repair every second one was without echo
            t = LiveTool(app, "late-busy", need="begun")
            t.keys(CTRL_C)
            t.end()
            result = t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"),)
            if result[0]:
                break
        return result

    def keys_stay_quiet_when_the_program_goes_on_after_ctrl_c():
        with tempfile.TemporaryDirectory(prefix="consolette-quiet-") as folder:
            path = os.path.join(folder, "end")
            t = LiveTool(app, "late-quiet", path, need="begun")
            def shows(wanted, limit=10):
                until = time.time() + limit
                while bool(termios.tcgetattr(t.slave)[3] & termios.ECHO) != wanted and time.time() < until:
                    t.wait(quiet=0, limit=0.02)
                return bool(termios.tcgetattr(t.slave)[3] & termios.ECHO)
            before = shows(False)
            t.keys(CTRL_C)
            after = shows(False)
            open(path, "w").close()
            t.end()
        return t.problems((not before, "the keys are shown in the picture"), (not after, "the keys are shown after Ctrl+C"),
                          (t.process.returncode == 0 and t.lines()[-1] == "goes on", f"it did not go on: {t.process.returncode} {t.lines()}"))

    def late_words(what):
        """The handler needs so long that the picture moves again. The program ends right after its last words, and no next picture comes."""
        def run():
            t = LiveTool(app, "late-words", what, need="begun")
            t.keys(CTRL_C)
            t.end()
            text = "\n".join(t.lines())
            said = [text.count(word) for word in ("The files are safe", "12 of 100 were copied", "bye")]
            return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"), (said == [1, 1, 1], f"its words are there {said} times"))
        run.__name__ = f"the_last_words_of_a_slow_handler_in_a_{what}"
        return run

    helpers = {moves_by_itself, wait_for_the_next_picture, stop_by_force, killed, handler, undo, undone_list, pump_a_little, late, late_words}
    works = ["status", "status_with_await", "status_without_another_program", "time", "progress", "live_picture", "loop", "work_on_many_items", "list_of_steps", "run"]
    return [value for value in locals().values() if callable(value) and value not in helpers] + [late(what) for what in works] + [late(what, goes_on=True) for what in ("status", "list_of_steps")] + [late_words(what) for what in ("status", "progress", "live_picture", "list_of_steps")]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
