#!/usr/bin/env python3
"""Checks the questions (UI.Ask, UI.Select, UI.Confirm, Form) in a real pseudo-terminal, also when the input or the
output of the program is a pipe.

usage: python3 tests/terminal/input_check.py [--show]

  1. name=$(tool): the question is on the terminal, only the answer is in the pipe, also when stderr is a pipe too;
  2. names | tool with UI.Prompts.Input = Terminal: the pipe is data, the keys come from the terminal;
  3. answers | tool: one line for every question and no escape codes;
  4. Esc, Ctrl+C and an answer leave a clean terminal: one line, a visible cursor, the same settings as before;
  5. pasted text, accents, emoji, arrows, Home, End and Ctrl keys arrive correctly from both ways of reading keys;
  6. a list and a form use the height of the window; the time limit takes the default; TERM=dumb works with lines;
  7. a calendar, a slider, a switch, stars and colors work with keys, in a low window, without colors and from a pipe;
  8. a question that a program made itself, with a drawing of several rows, leaves one line too;
  9. an empty pipe asks on the terminal when somebody sits there, and never on a build server;
  10. pages of a form with the way back, a password that is shown, a careful yes, and the wait for a key.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import fcntl, multiprocessing, os, pty, re, select, shutil, signal, struct, subprocess, sys, tempfile, termios, threading, time

sys.argv = [sys.argv[0], "-"] + sys.argv[1:]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screen_check as sc
from screen_check import Screen, pump

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
SHOW = "--show" in sys.argv
NAME = os.path.basename(sys.argv[0]).removesuffix(".py")  # files_check.py uses this file too
PROGRAM = '''using Consolette;
if (args.Contains("tty")) UI.Prompts.Input = PromptInput.Terminal;
switch (args[0])
{
    case "ask": Console.WriteLine("got " + UI.Ask("Name")); break;
    case "all":
        Console.WriteLine($"got {UI.Ask("Name")} {UI.Ask<int>("Age")} {UI.Confirm("Sure?")} {UI.Select("Color", ["Red", "Green", "Blue"])}");
        break;
    case "data":
        string data = Console.In.ReadToEnd().Trim();
        Console.WriteLine($"got {data.Split('\\n').Length} lines and {UI.Ask("Name")}");
        break;
    case "try": Console.WriteLine(new TextBox("Name").TryAsk(out string? name) ? "got " + name : "nothing"); break;
    case "list": Console.WriteLine("got " + UI.Select("Number", Enumerable.Range(1, 100))); break;
    case "form":
        FormAnswers user = new Form("New user").Text("name", "Name").Number("age", "Age").Select("role", "Role", ["Developer", "Designer"]).Confirm("news", "News?").Ask();
        Console.WriteLine($"got {user.Text("name")} {user.Number("age")} {user["role"]} {user.Yes("news")}");
        break;
    case "day": Console.WriteLine("got " + Day().Ask().ToString("yyyy-MM-dd")); break;
    case "pick":
        Console.WriteLine($"got {Day().Ask():yyyy-MM-dd} {UI.PickTime("Start", new TimeOnly(9, 0)):HH:mm} {UI.Slide("Volume", 0, 100)} {UI.Toggle("Dark")} {UI.Rate("Stars")} {UI.PickColor("Color")}");
        break;
    case "switches":
        var on = new Toggles("Settings").Add("Dark mode", true).Add("Sounds").Add("Updates").Ask();
        Console.WriteLine("got " + string.Join(" ", on.Values));
        break;
    case "time": Console.WriteLine("got " + new TextBox("Name").Default("app").Timeout(TimeSpan.FromSeconds(1.5)).Ask()); break;
    case "slow":
        Console.WriteLine("got " + new TextBox("Name").ValidateAsync(async x => { await Task.Delay(500); return x == "ann" ? "This name is taken" : null; }).Ask());
        break;
    case "pages":
        FormAnswers shop = new Form("Shop").Page("Basics").Text("name", "Name").Confirm("docker", "Docker?")
            .Page("Docker").When(a => a.Yes("docker")).Text("image", "Image").Page("Place").Text("street", "Street").Ask();
        Console.WriteLine("got " + string.Join(" ", shop.Select(answer => answer.Value)));
        break;
    case "drop":
        Console.WriteLine("Ready");
        Thread.Sleep(1500);
        Console.WriteLine("got " + UI.Confirm("Delete all?", mustType: "yes"));
        break;
    case "secret": Console.WriteLine("got " + new PasswordBox("New password").Twice().Peek().Ask().Length); break;
    case "key": Console.WriteLine("got " + UI.WaitForKey()); break;
    case "count": Console.WriteLine("got " + UI.WaitForKey("Restarting", TimeSpan.FromSeconds(2))); break;
    case "own": Console.WriteLine("got " + new Dice().Ask()); break;
    case "catch":
        try { UI.Ask("Name"); } catch (OperationCanceledException) { Console.WriteLine("cleaned up"); }
        break;
}

static DatePicker Day() => new DatePicker("Day").Today(new(2027, 1, 11)).Disable(DayOfWeek.Sunday).Start(new(2027, 1, 15));

class Dice() : CustomPrompt<int>("Your number")
{
    int _at = 1;
    protected override bool Key(ConsoleKeyInfo key)
    {
        if (key.Key != ConsoleKey.RightArrow) return false;
        _at = _at % 6 + 1;
        return true;
    }
    protected override UiComponent Draw() => new Row(_at);
    protected override string? Check(out int number) => (number = _at) == 2 ? "Not 2, please" : null;
}

class Row(int at) : UiDrawing
{
    protected override void Draw(Pen pen)
    {
        for (int i = 1; i <= 6; i++) pen.Box(i * 5 - 5, 0, 6, 3).Text(i * 5 - 3, 1, $"{i}");
        pen.Box(at * 5 - 5, 0, 6, 3, Tone.Accent, PaneStyles.Heavy);
    }
}
'''


def slowness(start):
    """How many times slower the computer is now than a quiet one. The start of a program shows it: a busy computer answers a key late, too."""
    return min(10.0, max(1.0, start / 0.4))


class Tool:
    """A program with this terminal as its controlling one. Streams that are not the terminal are pipes."""

    def __init__(self, app, *args, stdin=None, stdout=True, stderr=True, rows=20, cols=60, need="Name", env=None, first=None):
        sc.ROWS, sc.COLS = rows, cols
        self.master, slave = sc.open_terminal()
        fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", rows, cols, 0, 0))
        self.folder = tempfile.mkdtemp(prefix="consolette-stty-")

        def attach():
            os.setsid()
            fcntl.ioctl(slave, termios.TIOCSCTTY, 0)

        # A shell starts the program, as for a user, and looks at the settings of the terminal before and after it.
        script = 'd=$1; shift; trap : INT; stty -g </dev/tty >$d/before; dotnet "$@"; code=$?; stty -g </dev/tty >$d/after; exit $code'
        self.process = subprocess.Popen(["sh", "-c", script, "sh", self.folder, app, *args], stdin=slave if stdin is None else subprocess.PIPE,
                                        stdout=slave if stdout else subprocess.PIPE, stderr=slave if stderr else subprocess.PIPE,
                                        env=dict(sc.ENV, **(env or {})), preexec_fn=attach)
        self.slave = slave  # stays open: the terminal does not go away while all streams of the program are pipes
        if stdin is not None:
            self.process.stdin.write(stdin.encode())
            self.process.stdin.close()
            self.process.stdin = None
        self.screen, self.raw, self.need, began = Screen(), b"", need, time.time()
        if first is not None:  # something to do in the moment when the text arrives, before the program goes on
            while need.encode() not in self.raw:
                self.raw += os.read(self.master, 65536)
            first(self)
            self.screen.feed(self.raw)
        self.wait(need=need, quiet=0, limit=20)
        self.slow = slowness(time.time() - began)
        self.wait(need=need, limit=10)

    def wait(self, need=None, quiet=0.25, limit=1.5):
        self.raw += pump(self.master, self.screen, quiet=quiet, limit=limit, need=need)

    def keys(self, *keys):
        for key in keys:
            self.send(key if isinstance(key, bytes) else key.encode())
            self.wait(quiet=0.15 * self.slow, limit=0.8 * self.slow)

    def send(self, data):
        """Writes and reads at the same time, like a terminal. Else a long paste and a long answer wait for each other."""
        def write():
            left = data
            while left:
                left = left[os.write(self.master, left):]

        writer = threading.Thread(target=write, daemon=True)
        writer.start()
        writer.join(0.02)
        until = time.time() + 20
        while writer.is_alive() and time.time() < until:
            self.wait(quiet=0.02, limit=0.1)
            writer.join(0.01)
        if writer.is_alive():
            raise TimeoutError(f"the program does not read its keys, {len(data)} bytes were sent")

    def lines(self):
        return [line for line in ("".join(row).rstrip() for row in self.screen.g) if line]

    def collect(self, seconds):
        """
        Waits for the end and returns what went into the pipes, or None when it takes longer. The terminal is read meanwhile: a program
        that writes into a full one waits for ever, and macOS does not even let it die then.
        """
        until = time.time() + seconds
        while time.time() < until:
            try:
                return self.process.communicate(timeout=0.02)
            except subprocess.TimeoutExpired:
                self.raw += pump(self.master, self.screen, quiet=0, limit=0.05)
        return None

    def end(self, limit=5):
        """Waits for the end. Returns what went into the pipes."""
        self.wait(quiet=0.4, limit=limit)
        streams = self.collect(3 * limit)  # a program that ends does not wait here
        if streams is None:
            try:
                os.killpg(self.process.pid, signal.SIGKILL)
                late = b"[does not end]"
            except (ProcessLookupError, PermissionError):  # it ended just now, macOS says "not permitted" then
                late = b""
            out, error = self.collect(10) or (b"", b"[not even after kill]")
            streams = out, (error or b"") + late
        out, error = streams
        self.wait(quiet=0.1, limit=0.5)
        os.close(self.slave)
        os.close(self.master)
        self.settings = [open(path).read() if os.path.exists(path) else "" for path in (os.path.join(self.folder, name) for name in ("before", "after"))]
        shutil.rmtree(self.folder, ignore_errors=True)
        self.out, self.error = (out or b"").decode(), (error or b"").decode()
        return self

    def problems(self, *checks):
        bad = [why for ok, why in checks if not ok]
        # macOS marks waiting input in lflag (PENDIN). That is not a setting.
        self.settings = [re.sub(r"lflag=(\w+)", lambda m: f"lflag={int(m.group(1), 16) & ~0x20000000:x}", one) for one in self.settings]
        if self.settings[0] != self.settings[1]:
            bad.append(f"the settings of the terminal are not the same as before: {self.settings}")
        if not self.screen.visible:
            bad.append("the cursor stays hidden")
        if "[does not end]" in self.error:
            bad.append("the program does not end")
        return bad, "\n".join("      |" + line for line in [*self.lines(), f"stdout: {self.out!r}", f"stderr: {self.error!r}", f"code: {self.process.returncode}"])


UP, DOWN, LEFT, RIGHT, HOME, END = b"\x1b[A", b"\x1b[B", b"\x1b[D", b"\x1b[C", b"\x1b[H", b"\x1b[F"
ENTER, ESC, TAB, BACK, CTRL_C = b"\r", b"\x1b", b"\t", b"\x7f", b"\x03"


def cases(app):
    def answer_in_a_pipe():
        t = Tool(app, "ask", stdout=False)
        t.keys("An", "n")
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((shown == ["? Name  Ann"], f"the question is not on the terminal: {shown}"), (t.out == "got Ann\n", "the pipe has more than the answer"),
                          (t.lines() == ["✓ Name  Ann"], "not exactly one line is left on the terminal"))

    def both_outputs_in_a_pipe():
        t = Tool(app, "ask", stdout=False, stderr=False)
        t.keys("Ann", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann"], "the question is not drawn on /dev/tty"), (t.out == "got Ann\n" and t.error == "", "something of the question is in a pipe"))

    def nothing_typed_is_shown_from_the_first_moment_on():
        shows = []
        t = Tool(app, "ask", first=lambda t: shows.append(termios.tcgetattr(t.master)[3] & termios.ECHO))
        t.keys("Ann", ENTER)
        t.end()
        return t.problems((shows == [0], "the question is there, and the terminal still shows what is typed"), (t.lines() == ["✓ Name  Ann", "got Ann"], "not only one line is left"))

    def data_from_a_pipe():
        t = Tool(app, "data", "tty", stdin="one\ntwo\nthree\n", need="Name")
        t.keys("Éric x", BACK, BACK, LEFT, LEFT, LEFT, LEFT, "2 ", END, "!", HOME, b"\x1b[1;5C", "-", b"\x05", "€🙂", b"\x1b[3~", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  2- Éric!€🙂", "got 3 lines and 2- Éric!€🙂"], "wrong keys from /dev/tty"),)

    def everything_in_pipes():
        t = Tool(app, "data", "tty", stdin="one\n", stdout=False, stderr=False)
        t.keys("Ann", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann"], "the question is not on the terminal"), (t.out == "got 1 lines and Ann\n", "wrong answer"))

    def answers_from_a_pipe():
        t = Tool(app, "all", stdin="Ann\n34\ny\ngreen\n", need="got")
        t.end()
        # .NET itself switches the arrow keys when it starts to use a terminal; nothing else is allowed beside colors.
        plain = re.sub(rb"\x1b\[[\d;]*m|\x1b\[\?1h|\x1b=", b"", t.raw)
        return t.problems((t.lines() == ["✓ Name  Ann", "✓ Age  34", "✓ Sure?  Yes", "✓ Color  Green", "got Ann 34 True Green"], "wrong lines"),
                          (b"\x1b" not in plain, "control codes other than colors"))

    def answers_from_a_pipe_into_a_pipe():
        t = Tool(app, "all", stdin="Ann\n34\ny\ngreen\n", stdout=False, stderr=False, need=None)
        t.end()
        return t.problems((t.out == "got Ann 34 True Green\n", "the pipe has more than the answer"), (t.error.splitlines()[:1] == ["✓ Name  Ann"], "the answered questions are not in stderr"),
                          ("\x1b" not in t.error, "control codes in a pipe"))

    def an_empty_pipe_asks_on_the_terminal():
        t = Tool(app, "ask", stdin="", env={"CI": ""})
        t.keys("Ann", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann", "got Ann"], "not only one line is left"))

    def half_a_form_in_the_pipe():
        t = Tool(app, "form", stdin="Ann\n", need="cancel", cols=80, env={"CI": ""})
        was = t.lines()
        t.keys(TAB, "34", ENTER, ENTER, ENTER, ENTER)
        t.end()
        return t.problems((any("Ann" in line for line in was), "the answer of the pipe is lost"), (t.lines()[-1] == "got Ann 34 Developer False", "wrong answers"))

    def no_answer_on_a_build_server():
        t = Tool(app, "ask", stdin="", need="needs an answer", rows=40, env={"CI": "true"})
        t.end(limit=10)
        return t.problems(("needs an answer, but there is no terminal" in "".join(t.lines()), "no clear error"), (t.process.returncode != 0, "the exit code is 0"))

    def pages_with_a_way_back():
        t = Tool(app, "pages", need="cancel", cols=80)
        t.keys("shop", ENTER, "y", ENTER)
        second = t.lines()
        t.keys(b"\x1b[Z")
        first = t.lines()
        t.keys(TAB, ENTER, "nginx", ENTER, "Quay", ENTER, ENTER)
        t.end()
        return t.problems((any("● Docker" in line for line in second), "no second page"), (any("shop" in line for line in first), "no way back"),
                          (t.lines() == ["✓ Shop  shop, Yes, nginx, Quay", "got shop True nginx Quay"], "not only one line is left"))

    def early_keys_do_not_delete():
        t = Tool(app, "drop", need="Ready")
        t.keys("yes", ENTER)
        t.wait(need="cancel", limit=10)
        still = any("Delete all?" in line for line in t.lines()) and not any("got" in line for line in t.lines())
        t.keys("yes", ENTER)
        t.end()
        return t.problems((still, "keys from before the question answered it"), (t.lines()[-1] == "got True", "the typed word does not work"))

    def a_password_is_shown_and_hidden():
        t = Tool(app, "secret", need="password")
        t.keys("abc")
        hidden = "abc" not in "".join(t.lines())
        t.keys(b"\x14")
        shown = "abc" in "".join(t.lines())
        t.keys(ENTER, "abc", ENTER)
        t.end()
        return t.problems((hidden, "the password can be seen"), (shown, "Ctrl+T does not show it"), (t.lines() == ["✓ New password  ••••••••", "got 3"], "not only one line is left"))

    def a_new_password_on_a_simple_terminal():
        t = Tool(app, "secret", need="password", env={"TERM": "dumb", "COLORTERM": ""})
        t.keys("abc\n", "abd\n", "abc\n", "abc\n")
        t.end()
        shown = "\n".join(t.lines())
        return t.problems((shown.count("•  again") == 2, "it does not ask for the second one"), ("not the same" in shown, "it does not compare them"),
                          ("got 3" in shown, "no answer"), ("abc" not in shown, "the password can be seen"))

    def wait_for_a_key_on_a_simple_terminal():
        t = Tool(app, "count", need="Restarting", env={"TERM": "dumb", "COLORTERM": ""})
        t.keys("x")
        t.end()
        return t.problems((t.lines() == ["Restarting (2 seconds)", "got True"], "not one simple line"))

    def wait_for_a_key():
        t = Tool(app, "key", need="Press any key")
        t.keys(ESC)
        t.end()
        return t.problems((t.lines() == ["got True"], "the text is still there"))

    def wait_until_the_time_is_over():
        t = Tool(app, "count", need="Restarting")
        bar = "━" in "".join(t.lines())
        t.end()
        return t.problems((bar, "no bar"), (t.lines() == ["got False"], "the text is still there"))

    def nobody_waits_in_a_pipe():
        t = Tool(app, "key", stdin="", need="got")
        t.end()
        return t.problems((t.lines() == ["got False"], "it waits or writes something"))

    def ctrl_c():
        t = Tool(app, "ask")
        t.keys("An", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "not only one line is left"))

    def ctrl_c_from_the_device():
        t = Tool(app, "data", "tty", stdin="one\n")
        t.keys("An", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "not only one line is left"))

    def interrupt_signal():
        t = Tool(app, "catch")
        os.killpg(t.process.pid, signal.SIGINT)
        t.end()
        return t.problems((t.lines() == ["✗ Name  cancelled", "cleaned up"], "the program could not clean up"), (t.process.returncode == 0, "wrong exit code"))

    def esc():
        t = Tool(app, "try")
        t.keys("An", ESC)
        t.end()
        return t.problems((t.lines() == ["✗ Name  cancelled", "nothing"], "Esc does not cancel"), (t.process.returncode == 0, "wrong exit code"))

    def esc_from_the_device():
        t = Tool(app, "data", "tty", stdin="one\n")
        t.keys("An", ESC)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Name  cancelled"], "Esc does not cancel"))

    def long_paste():
        t = Tool(app, "ask")
        text = "".join(f"word{i} " for i in range(120)).strip()
        t.keys(text)
        t.wait(quiet=0.5)
        shown = t.lines()
        t.keys(ENTER)
        t.end()
        whole = "".join(t.lines())
        return t.problems((len(shown) == 1 and shown[0].endswith("word119"), f"the end of the text is not visible in one row: {shown}"), (text.replace(" ", "") in whole.replace(" ", ""), "letters are lost"))

    def several_answers_at_once():
        t = Tool(app, "all")
        t.keys("Ann\r34\ry\x1b[B\r")
        t.end()
        return t.problems((t.lines() == ["✓ Name  Ann", "✓ Age  34", "✓ Sure?  Yes", "✓ Color  Green", "got Ann 34 True Green"], "keys typed ahead are lost or on the screen"),)

    def long_list():
        t = Tool(app, "list", rows=30, need="Number")
        high = len(t.lines())
        t.keys(END, UP, b"\x1b[5~", DOWN)
        rows = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((high >= 14, f"the list uses only {high} rows of a window with 30"), (any(r.startswith("❯ 90") for r in rows), f"the cursor is not visible: {rows}"),
                          (t.lines() == ["✓ Number  90", "got 90"], "old lines are left"))

    def list_in_a_low_window():
        t = Tool(app, "list", rows=7, need="Number")
        first = t.lines()
        t.keys(*[DOWN] * 12)
        rows = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((first and first[0].startswith("? Number"), f"the question is not visible: {first}"), (len(rows) <= 6 and any(r.startswith("❯ 13") for r in rows), f"wrong rows: {rows}"),
                          (t.lines() == ["✓ Number  13", "got 13"], "old lines are left"))

    def form():
        t = Tool(app, "form", need="Name")
        t.keys("Ann", TAB, "3", "4", ENTER, DOWN, ENTER, "y", TAB, ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ New user  Ann, 34, Designer, Yes", "got Ann 34 Designer True"], "wrong answers or old lines"),)

    def form_in_a_low_window():
        t = Tool(app, "form", rows=9, need="Name")
        rows = t.lines()
        t.keys("Ann", b"\x1b[Z", ENTER)
        back = t.lines()
        t.keys("5", ENTER, ENTER, ENTER, ENTER)
        t.end()
        return t.problems((any("▸ Name" in r for r in rows) and len(rows) <= 8, f"the first field is not visible: {rows}"), (any("▸ Age" in r for r in back), f"the wrong field is not visible: {back}"),
                          (t.lines() == ["✓ New user  Ann, 5, Developer, No", "got Ann 5 Developer False"], "wrong answers or old lines"))

    def time_limit():
        t = Tool(app, "time")
        shown = t.lines()
        t.wait(quiet=1.2, limit=4, need="got")
        t.end()
        return t.problems((shown and re.search(r"\(app\) [12] s", shown[0]), f"no countdown: {shown}"), (t.lines() == ["✓ Name  app", "got app"], "the default was not taken"))

    def slow_check():
        t = Tool(app, "slow")
        t.keys("ann", ENTER)
        t.wait(quiet=0.1, limit=3, need="taken")
        shown = t.lines()
        t.keys("2", ENTER)
        t.wait(quiet=0.1, limit=3, need="got")
        t.end()
        return t.problems((shown == ["? Name  ann", "✗ This name is taken"], f"no message: {shown}"), (b"checking" in t.raw, "the check is not shown"), (t.lines() == ["✓ Name  ann2", "got ann2"], "wrong end"))

    def calendar():
        t = Tool(app, "day", stdout=False, need="Day")
        shown = t.lines()
        t.keys(DOWN, b"\x1b[6~", b"\x1b[1;2C", RIGHT)  # a week, a month with PageDown, a month with Shift and a day
        t.keys(ENTER)
        t.end()
        return t.problems((any("▐15▌" in r for r in shown) and any("January 2027" in r for r in shown), f"no calendar: {shown}"),
                          (t.out == "got 2027-03-23\n", "wrong keys or more than the answer in the pipe"), (t.lines() == ["✓ Day  Tue, 23 Mar 2027"], "old lines are left"))

    def calendar_in_a_low_window():
        t = Tool(app, "day", rows=5, need="Day")
        first = t.lines()
        t.keys(DOWN, DOWN)
        rows = t.lines()
        t.keys(ENTER)
        t.end()
        return t.problems((len(first) <= 5 and any("▐15▌" in r for r in first), f"the chosen day is not visible: {first}"), (len(rows) <= 5 and any("▐29▌" in r for r in rows), f"the week does not follow: {rows}"),
                          (t.lines() == ["✓ Day  Fri, 29 Jan 2027", "got 2027-01-29"], "old lines are left"))

    def calendar_with_a_closed_day_and_ctrl_c():
        t = Tool(app, "day", need="Day")
        t.keys("2027-01-17", ENTER)
        rows = t.lines()
        t.keys(CTRL_C)
        t.end()
        return t.problems((any(r.startswith("✗") for r in rows), f"a closed day is taken: {rows}"), (t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Day  cancelled"], "not only one line is left"))

    def calendar_without_colors():
        t = Tool(app, "day", need="Day", env={"NO_COLOR": "1"})
        rows = t.lines()
        t.keys(ESC)
        t.end()
        return t.problems((any("17×" in r for r in rows) and any("▐15▌" in r for r in rows), f"closed days cannot be seen without colors: {rows}"), (re.search(rb"\x1b\[[\d;]*[34]8;", t.raw) is None, "colors with NO_COLOR"))

    def pickers_with_keys():
        t = Tool(app, "pick", need="Day")
        t.keys("+3", ENTER, UP, RIGHT, "3", "0", ENTER, b"\x1b[1;2C", RIGHT, ENTER, " ", ENTER, "4", ENTER, "teal", ENTER)
        t.end()
        rows = t.lines()
        return t.problems((len(rows) == 7 and rows[1:5] == ["✓ Start  10:30", "✓ Volume  11", "✓ Dark  on", "✓ Stars  ★ ★ ★ ★ ☆"] and rows[6].startswith("got 2027-01-18 10:30 11 True 4 #"), "wrong answers or old lines"),)

    def pickers_from_a_pipe():
        t = Tool(app, "pick", stdin="2027-02-01\n8:15\n40\non\n5\n#112233\n", stdout=False, stderr=False, need=None)
        t.end(limit=10)
        return t.problems((t.out == "got 2027-02-01 08:15 40 True 5 #112233\n", "wrong answers"), (t.error.splitlines()[:2] == ["✓ Day  Mon, 1 Feb 2027", "✓ Start  08:15"], "the answered questions are not in stderr"),
                          ("\x1b" not in t.error, "control codes in a pipe"))

    def switches():
        t = Tool(app, "switches", need="Settings")
        t.keys(" ", DOWN, " ", ENTER)
        t.end()
        return t.problems((t.lines() == ["✓ Settings  Sounds on", "got False True False"], "wrong switches or old lines"),)

    def own_question():
        t = Tool(app, "own", stdout=False, need="number")
        first = t.lines()
        t.keys("x", RIGHT, ENTER)
        refused = t.lines()
        t.keys(RIGHT, ENTER)
        t.end()
        return t.problems((any("┏━━━━┱" in r for r in first), f"no drawing: {first}"), (any("Not 2, please" in r for r in refused) and any("┲━━━━┱" in r for r in refused), f"a wrong answer is taken: {refused}"),
                          (t.out == "got 3\n", "the pipe has more than the answer"), (t.lines() == ["✓ Your number  3"], "old lines are left"))

    def simple_terminal():
        t = Tool(app, "ask", env={"TERM": "dumb", "COLORTERM": ""})
        t.keys("Ann\n")
        t.end()
        return t.problems((b"\x1b" not in t.raw, "control codes for a terminal that has none"), (any("Name" in r for r in t.lines()) and "got Ann" in t.lines()[-1], "it does not work"))

    return [value for value in locals().values() if callable(value)]


def build(folder):
    with open(os.path.join(folder, "asks.csproj"), "w") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>""")
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), folder)
    with open(os.path.join(folder, "Program.cs"), "w", encoding="utf-8") as f:
        f.write(PROGRAM)
    done = subprocess.run(["dotnet", "build", folder, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True)
    if done.returncode:
        sys.exit(f"{NAME}: the test program does not build\n" + done.stdout[-3000:])
    return os.path.join(folder, "bin", "Release", "net10.0", "asks.dll")


ALL = []


def run_case(number):
    case = ALL[number]
    bad, picture = case()
    if bad:  # a second look, for a slow computer
        bad, picture = case()
    return case.__name__.replace("_", " "), bad, picture


def main():
    # A shell starts background jobs (`&`, as in tools/check.sh) with SIGINT and SIGQUIT ignored, and the
    # programs under test inherit that, so Ctrl+C would do nothing. Set them back to normal.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    signal.signal(signal.SIGQUIT, signal.SIG_DFL)
    if not os.path.exists(LIBRARY):
        sys.exit(f"{NAME}: build the solution first (dotnet build Consolette.slnx -c Release)")
    folder = os.path.realpath(tempfile.mkdtemp(prefix="consolette-input-"))
    failed = 0
    try:
        app = build(folder)
        ALL.extend(cases(app))
        # The programs mostly wait for the terminal, so four of them run at the same time.
        with multiprocessing.get_context("fork").Pool(4) as pool:
            for name, bad, picture in pool.imap(run_case, range(len(ALL))):
                failed += bool(bad)
                print("[FAIL]" if bad else "[PASS]", name, *bad, sep="  ", flush=True)
                if bad or SHOW:
                    print(picture)
    finally:
        shutil.rmtree(folder, ignore_errors=True)
    print(f"{NAME}: {failed} FAILED" if failed else f"{NAME}: ALL GREEN")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
