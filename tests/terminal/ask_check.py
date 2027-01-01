#!/usr/bin/env python3
"""Checks what happens between the library and a terminal that can answer: light or dark, pictures with real pixels,
the clipboard, messages and the plain mode.

  python3 tests/terminal/ask_check.py [--show]     build the solution first (Release)

The terminal here is played by this script. It answers like a real one, late, or not at all, and it keeps every byte
that the program sends, so a question in a pipe or a password on the screen is found.
"""
import base64, multiprocessing, os, re, select, shutil, signal, subprocess, sys, tempfile, termios, time, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll"]
import resize_check as rc
from screen_check import fcntl, open_terminal, struct
import screen_check as sc

PROGRAM = r'''
using Consolette;
Canvas C() => new Canvas(16, 8).Rect(0, 0, 16, 8).Disc(8, 4, 2, Tone.Error);
Picture Photo() => Picture.From(400, 300, (x, y) => UiColor.Rgb((byte)(x / 2), (byte)(y / 2), 90));
var clock = System.Diagnostics.Stopwatch.StartNew();
char pressedLater = ' ';
switch (args[0])
{
    case "theme": string name = UI.Theme.Name; Console.WriteLine($"theme {name} after {clock.ElapsedMilliseconds} ms"); break;
    case "error": Console.Error.WriteLine($"theme {UI.Theme.Name}"); UI.Ok("said"); break;
    case "thread":
        Task<char> waits = WaitForKey();
        Console.WriteLine("theme " + UI.Theme.Name);
        Console.WriteLine($"key [{waits.Result}]");
        break;
    case "thread-later": // it begins to wait before the terminal has answered
        Task<char> later = Task.Run(() => { WaitForQuestion(); return Console.ReadKey(true).KeyChar; });
        Console.WriteLine("theme " + UI.Theme.Name);
        Console.WriteLine($"key [{later.Result}]");
        break;
    case "threads": // one asks for the pictures and one for the background
        UI.Theme = UiThemes.Paper;
        Task drawn = Task.Run(() => C().Print());
        WaitForQuestion();
        string background = $"background {UI.Terminal.Background}";
        drawn.Wait();
        Console.WriteLine(background);
        break;
    case "own": UI.Theme = UiThemes.Paper; UI.Ok("said"); C().Style(PixelStyles.Braille).Print(); break;
    case "readline": Console.WriteLine("theme " + UI.Theme.Name); Console.WriteLine($"line [{Console.ReadLine()}]"); break;
    case "ask": Console.WriteLine("theme " + UI.Theme.Name); Console.WriteLine($"name [{UI.Ask("Name?")}]"); break;
    case "window":
        _ = UI.Theme;
        var pressed = new List<string>();
        UI.FullScreen(s =>
        {
            while (pressed.LastOrDefault() != "q")
            {
                s.Show("Press q");
                ConsoleKeyInfo key = s.ReadKey();
                pressed.Add(key.KeyChar < ' ' ? $"{key.Key}" : $"{key.KeyChar}");
            }
        });
        Console.WriteLine($"pressed [{string.Join(" ", pressed)}]");
        break;
    case "wait": Console.WriteLine("theme " + UI.Theme.Name); Thread.Sleep(1200); Console.WriteLine($"name [{UI.Ask("Name?")}]"); break;
    case "canvas": Console.WriteLine("before"); C().Print(); Console.WriteLine("after"); break;
    case "photo": Console.WriteLine("before"); Photo().Print(); Console.WriteLine("after"); break;
    case "photos": Photo().Print(); Console.WriteLine("then"); UI.Live(l => l.Show(Photo())); Console.WriteLine("then"); UI.FullScreen(s => s.Show(Photo())); Console.WriteLine("after"); break;
    case "panes": new Columns(C().InPane("One"), C().InPane("Two")).Print(); Console.WriteLine("after"); break;
    case "fullscreen": UI.FullScreen(s => s.Show(C())); Console.WriteLine("after"); break;
    case "fullscreen-key": UI.FullScreen(s => { s.Show(C()); s.ReadKey(); }); Console.WriteLine("after"); break;
    case "fullscreen-line": UI.FullScreen(s => { s.Show(C()); s.ReadKey(); }); Line(); break;
    case "fullscreen-later":
        UI.FullScreen(s =>
        {
            bool shows = false;
            s.Show(() => shows ? C() : new Pane("Wait"));
            _ = Task.Run(async () => { await Task.Delay(100); shows = true; s.Refresh(); });
            s.ReadKey();
        });
        Line();
        break;
    case "fullscreen-rows": // only the picture is new, and the rows below it stay
        UI.FullScreen(s =>
        {
            bool shows = false;
            s.Show(() => new Stack([shows ? C() : new Stack("Wait", "", "", ""), .. Enumerable.Range(1, 20).Select(i => (StyledLine)$"row {i}")]));
            _ = Task.Run(async () => { await Task.Delay(100); shows = true; s.Refresh(); });
            s.ReadKey();
        });
        Line();
        break;
    case "fullscreen-console": char pressedHere = ' '; UI.FullScreen(s => { s.Show(C()); pressedHere = Console.ReadKey(true).KeyChar; }); Console.WriteLine($"after [{pressedHere}]"); break;
    case "fullscreen-thread": // a thread that has got its key waits no longer, and then the window may ask: so this one keeps the reader until the window is closed
        bool isPressed = false;
        using (ManualResetEventSlim closed = new())
        {
            Task<char> key9 = WaitForKey(() => { Volatile.Write(ref isPressed, true); closed.Wait(); });
            UI.FullScreen(s => { while (!Volatile.Read(ref isPressed)) { s.Show(C()); s.Wait(TimeSpan.FromMilliseconds(20)); } });
            closed.Set();
            Console.WriteLine($"after [{key9.Result}]");
        }
        break;
    case "fullscreen-thread-later": // it begins to wait before the terminal has answered
        UI.Theme = UiThemes.Paper;
        UI.FullScreen(s =>
        {
            Task<char> key = Task.Run(() => { WaitForQuestion(); return Console.ReadKey(true).KeyChar; });
            while (!key.IsCompleted) { s.Show(C()); s.Wait(TimeSpan.FromMilliseconds(20)); }
            pressedLater = key.Result;
        });
        Console.WriteLine($"after [{pressedLater}]");
        break;
    case "fullscreen-busy": UI.FullScreen(s => { for (int i = 0; i < 20; i++) { s.Show(C()); Thread.Sleep(50); } }); Console.WriteLine($"after [{Console.ReadLine()}]"); break;
    case "live": UI.Live(l => l.Show(C())); Console.WriteLine("after"); break;
    case "copy": Console.WriteLine($"copied {UI.Copy("Hello")} told {UI.Notify("Backup", "Done")}"); break;
    case "work":
        UI.Status("Reading", s => { Thread.Sleep(150); s.Text("Writing"); Thread.Sleep(150); });
        UI.Progress("Copy", 100, t => { for (int i = 0; i < 10; i++) { t.Advance(10); Thread.Sleep(20); } });
        UI.Live(l => { for (int i = 1; i < 4; i++) { l.Show(new Pane($"step {i}").Title("Job")); Thread.Sleep(50); } });
        UI.Table(["Name", "Count"], [["Apples", 3]]);
        break;
    case "agent":
        Console.WriteLine($"agent {UI.Terminal.Agent}, plain {UI.Plain}");
        UI.Ok("Saved");
        Console.WriteLine($"in a test {UI.Test(() => UI.Ok("Saved")).Text}, in a text {UI.Capture(() => UI.Ok("Saved"))}");
        UI.Guide("Setup", _ => Console.WriteLine($"in a guide {UI.Plain}"));
        break;
    case "language":
        UI.Words.Add("es", new() { ["Yes"] = "Sí", ["yes"] = "sí", ["move"] = "mover", ["cancel"] = "cancelar", ["Please type something"] = "Escribe algo" });
        UI.Language = "auto";
        bool all = UI.Confirm("Todo?");
        string city = UI.Select("Ciudad", ["London", "Durham"]);
        string more = new TextBox("Nombre").Required().Ask();
        Console.WriteLine($"{UI.Language} {all} {city} {more} {new TextBox<DateOnly>("Fecha").Ask():yyyy-MM-dd}");
        break;
    case "questions":
        Console.WriteLine("secret " + UI.AskPassword().Length);
        Console.WriteLine("city " + UI.Select("City", ["London", "Durham", "Leeds"]));
        Console.WriteLine("sure " + UI.Confirm("Go on?"));
        break;
    case "towns":
        var towns = new Select<string>("Town").Items(["London", "Durham", "Leeds"]);
        string state = "3 towns";
        UI.FullScreen(() => new Stack(towns, state), keys => keys.On("d", "delete", () =>
        {
            if (UI.Confirm("Delete it?")) state = "2 towns";
        }));
        Console.WriteLine("over");
        break;
    case "tested": // somebody starts the tests of a program in a terminal
        UiCommand shop = UI.App("shop", "Test")
            .Command("add", "Asks for a value", c => c.Argument<string>("name", "Name?").Ask().Do(name => UI.Ok(name)))
            .Command("clear", "Asks a question", c => c.Do(() => UI.Confirm("Clear it?") ? 0 : 1))
            .Command("note", "Asks for a text", c => c.Do(() => UI.Ok(UI.AskText("Note?"))))
            .Command("key", "Always wants the keyboard", c => c.Do(() =>
            {
                UI.Prompts.Input = PromptInput.Terminal;
                UI.Ask("Key?");
            }));
        foreach (string line in new[] { "add", "clear", "note", "key" }) Console.WriteLine($"{line} {shop.Test(line).ExitCode}");
        UI.Prompts.Input = PromptInput.Lines;
        Console.SetIn(new StringReader("y"));
        Console.WriteLine($"lines {shop.Test("clear").ExitCode}");
        Console.WriteLine(UI.Test(() => shop.Run(["clear"]), keys => keys.Type("y")));
        break;
}

// A busy computer starts a thread late. .NET locks its reader as long as somebody waits for a key.
Task<char> WaitForKey(Action? then = null)
{
    Task<char> key = Task.Run(() =>
    {
        lock (Console.In)
        {
            char pressed = Console.ReadKey(true).KeyChar;
            then?.Invoke();
            return pressed;
        }
    });
    for (int i = 0; i < 2000 && Monitor.TryEnter(Console.In); i++)
    {
        Monitor.Exit(Console.In);
        Thread.Sleep(5);
    }

    return key;
}

// Until the terminal has got a question. It answers in a moment.
void WaitForQuestion()
{
    while (!File.Exists(Environment.GetEnvironmentVariable("ASKED"))) Thread.Sleep(5);
}

void Line()
{
    Console.Write("after ");
    Console.WriteLine($"[{Console.ReadLine()}]");
}
'''


def answer(background=None, kitty=False, sixel=False, forgets=False):
    """What a terminal says when it is asked. Every one answers the last question. forgets: it loses a picture together with one of its places."""
    def say(question):
        text = b""
        if b"\x1b]11;?" in question and background: text += b"\x1b]11;rgb:" + background + b"\x1b\\"
        if b"a=q" in question and kitty: text += b"\x1b_Gi=31;OK\x1b\\"
        if forgets and (trial := re.search(rb"\x1b_G(i=\d+,p=1),a=p", question)): text += b"\x1b_G" + trial[1] + b";ENOENT:image not found\x1b\\"
        if b"\x1b[16t" in question and (kitty or sixel): text += b"\x1b[6;20;10t"
        return text + (b"\x1b[?62;4;22c" if sixel else b"\x1b[?62;22c")
    return say


LIGHT, DARK, SILENT = answer(b"ffff/ffff/ffff"), answer(b"1e1e/1e1e/2e2e"), lambda question: b""
LATE = b"\x1b]11;rgb:1e1e/dede/2e2e\x1b\\\x1b[?62;22c"
KITTY, SIXEL = answer(b"1e1e/1e1e/2e2e", kitty=True), answer(b"1e1e/1e1e/2e2e", sixel=True)
BOTH, FORGETS = answer(b"1e1e/1e1e/2e2e", kitty=True, sixel=True, forgets=True), answer(b"1e1e/1e1e/2e2e", kitty=True, forgets=True)


def EARLY(question):
    """Somebody presses a key in the moment in which the terminal is asked for pictures."""
    return (b"x" if b"a=q" in question else b"") + KITTY(question)


# The terminal belongs to the program, as after a start from a shell: so Ctrl+C and the background work. This one stands
# between them, because the terminal is gone when its first program ends, and the settings of it are looked at afterwards.
STARTER = """
import fcntl, os, signal, subprocess, sys, termios, time
fcntl.ioctl(0, termios.TIOCSCTTY, 0)
def settings():  # without PENDIN, a sign of the system that there is something to read
    all = termios.tcgetattr(0)
    all[3] &= ~(0x20000000 if sys.platform == "darwin" else 0o40000)
    return all
before = settings()
signal.signal(signal.SIGINT, signal.SIG_IGN)
code = subprocess.Popen(sys.argv[2:], preexec_fn=lambda: signal.signal(signal.SIGINT, signal.SIG_DFL)).wait()
same = int(settings() == before)
raw = termios.tcgetattr(0)
raw[3] &= ~(termios.ICANON | termios.ECHO)
raw[6][termios.VMIN], raw[6][termios.VTIME] = 0, 1
termios.tcsetattr(0, termios.TCSANOW, raw)
os.write(int(sys.argv[1]), f"{code} {same} {len(os.read(0, 1000))}".encode())  # the rest is what the next program would get
time.sleep(60)
"""


class Asked:
    """Runs a program in a terminal that answers. typed: texts for the program, each after the text that it waits for.
    press: a key for the program that asks for one, as soon as it has written so many bytes. On a busy computer it draws less often, so that needs a
    longer limit.
    pixels: the width and the height of the window, else a character has 10 and 20."""
    def __init__(self, command, say, env=None, before=b"", typed=(), delay=0.0, size=(24, 80), limit=25, press=None, pixels=None):
        sc.ROWS, sc.COLS = size
        master, slave = open_terminal()
        fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", *size, *(pixels or (size[1] * 10, size[0] * 20))))
        clean = {k: v for k, v in sc.ENV.items() if not re.match(r"SSH_|TERM_PROGRAM|COLORFGBG|NO_COLOR|FORCE_COLOR|CLICOLOR|KITTY_|WT_|VTE_|TMUX|STY$|CONSOLETTE_|ACCESSIBLE|TERMINAL_EMULATOR", k)}
        folder = tempfile.mkdtemp(prefix="consolette-asked-")
        asked = os.path.join(folder, "asked")  # is there as soon as the terminal has got a question
        # A busy computer can need long for an answer, so the time limit is only the normal one where it is tested.
        clean.update({"CONSOLETTE_ASK": "8000", "ASKED": asked, **(env or {})})
        if before: os.write(master, before)
        result, tell = os.pipe()
        process = subprocess.Popen([sys.executable, "-c", STARTER, str(tell), *command], stdin=slave, stdout=slave, stderr=slave, env=clean, start_new_session=True, pass_fds=[tell])
        os.close(slave)
        os.close(tell)
        self.raw, seen, late, typed, end = b"", 0, [], list(typed), time.time() + limit
        self.shows = []  # the texts that were there while the terminal still showed every key by itself
        gone = None
        while time.time() < end and (gone is None or time.time() - gone < 0.2):
            if gone is None and select.select([result], [], [], 0)[0]: gone = time.time()
            for part in [p for p in late if p[0] <= time.time()]:
                late.remove(part)
                os.write(master, part[1])
            if select.select([master], [], [], 0.01)[0]:
                try:
                    self.raw += os.read(master, 65536)
                except OSError:
                    break
            at = self.raw.find(b"\x1b[c", seen)
            if at >= 0:
                text, seen = say(self.raw[seen:at + 3]), at + 3
                open(asked, "w").close()
                pieces = text if isinstance(text, list) else [text] if text else []
                late += [(time.time() + delay + 0.25 * i, piece) for i, piece in enumerate(pieces)]
            if press and KEY.encode() in self.raw and len(self.raw) > press[0]:
                late.append((time.time(), press[1]))
                press = None
            if typed and (typed[0][0].encode() in self.raw or typed[0][0] in self.text):
                if termios.tcgetattr(master)[3] & termios.ECHO: self.shows.append(typed[0][0])
                late.append((time.time() + 0.1, typed.pop(0)[1]))
        said = os.read(result, 100).split() if gone else []
        self.ended, self.code, self.same, self.rest = len(said) == 3, int(said[0]) if said else None, said[1:2] == [b"1"], int(said[2]) if len(said) == 3 else None
        for end in (signal.SIGTERM, signal.SIGKILL):  # this session holds only what was started here
            try:
                os.killpg(process.pid, end)
            except (ProcessLookupError, PermissionError):
                break
            if end == signal.SIGTERM: time.sleep(0.05)
        os.close(master)  # before the wait: macOS does not let a program end while nobody has read its last output
        process.wait()
        os.close(result)
        shutil.rmtree(folder)

    @property
    def text(self):
        """What a person reads, without the codes."""
        return re.sub(r"\x1b(\[[0-9;?>=]*[a-zA-Z]|\][^\x07\x1b]*(\x07|\x1b\\)|[_P][^\x1b]*\x1b\\|[=>78])", "", self.raw.decode("utf-8", "replace")).replace("\r", "")

    def window(self):
        """The last picture of a full window, in a terminal that shows the codes of kitty as text."""
        screen = sc.Screen()
        screen.feed(self.raw.split(b"\x1b[?1049l")[0])
        return sc.text(screen)

    def pictures(self):
        """Where every picture with real pixels stands: row, column, width and height in pixels, and the text around it."""
        screen, found = sc.Screen(), []
        for part in re.split(rb"(\x1b_G[^\x1b]*\x1b\\|\x1bP[^\x1b]*\x1b\\)", self.raw):
            size = re.match(rb'\x1bP0;1q"1;1;(\d+);(\d+)', part) or re.match(rb"\x1b_Ga=T,.*?s=(\d+),v=(\d+)", part)
            if size: found.append((screen.y, screen.x, int(size[1]), int(size[2])))
            elif not part.startswith((b"\x1b_G", b"\x1bP")): screen.feed(part)
        return found, [line for line in sc.text(screen)]


FEW = {"TERM": "xterm-256color", "COLORTERM": ""}
EDITOR = {"pixels": (674, 420), "env": {"TERM_PROGRAM": "vscode"}}
TMUX = {"TMUX": "/tmp/tmux-0/default,1,0", "TERM": "tmux-256color"}


def with_tmux(folder, features):
    """A small program with the name tmux that says what the terminal around it can do. Without features there is none."""
    if features is not None:
        with open(os.path.join(folder, "tmux"), "w") as f:
            f.write("#!/bin/sh\n" + ("sleep 20\n" if features == "SLEEP" else f"""[ "$*" = 'display-message -p #{{client_termfeatures}}' ] && echo '{features}'\n"""))
        os.chmod(f.name, 0o755)
    return folder + os.pathsep + os.pathsep.join(p for p in os.environ["PATH"].split(os.pathsep) if not os.path.exists(os.path.join(p, "tmux")))


def dots(raw):
    """How often the color changes from one character to the next one. The stripes of the nearest colors change only at their ends."""
    colors = re.findall(rb"38;5;(\d+)", raw)
    return sum(a != b for a, b in zip(colors, colors[1:]))


CUI = "dotnet " + os.path.join(rc.ROOT, "src", "Consolette.Cli", "bin", "Release", "net10.0", "cui.dll")
BOAT = os.path.join(rc.ROOT, "samples", "Consolette.Showcase", "Catalog", "boat.gif")
KEY = "Press any key"
ASKS = b"\x1b]11;?"
BLOCKS = re.compile("[█▀▄]")
KEPT = re.compile(rb"\x1b_Ga=t,f=32.*\x1b_Ga=p,i=(\d+),.*\x1b_Ga=d,d=I,i=\1,q=2\x1b\\.*\x1b\[\?1049l", re.S)  # sent, shown and taken away before the window goes


def theme(run):
    found = re.search(r"theme (\w+)", run.text)
    return found and found[1]


def is_plain(run, unseen=rb"\x1b\[\?1[hl]"):
    """No picture that is drawn again, no other screen, no lines and no signs."""
    return not re.search(rb"\x1b\[\??[0-9;]*[ABCDHJKfhl]", re.sub(unseen, b"", run.raw)) and not re.search("[\u2500-\u259f\u2800-\u28ff✓✗]", run.text)


WINDOW = rb"\x1b\[\?((1|2004)[hl]|25h)"  # how the arrows and a paste come, and at the end the cursor is there for certain
TOWNS = """
Town
> London
Durham
Leeds
3 towns
up/down: move, /: to filter
d: delete, ?: all keys, q: close
> Durham
Delete it? (Yes or No)
> yes
Delete it? Yes
2 towns
over
""".strip()
TESTED = "add 2\nclear 2\nnote 2\nkey 2\nlines 0\n"

# name, argument, the terminal, more, test, explanation
CASES = [
    ("A light terminal", "theme", LIGHT, {}, lambda r: theme(r) == "Daybreak" and r.same, "the light theme, and the terminal is set as before"),
    ("A dark terminal", "theme", DARK, {}, lambda r: theme(r) == "Aurora" and r.same, "the dark theme"),
    ("A terminal that knows no colors", "theme", answer(), {}, lambda r: theme(r) == "Aurora", "it answers only the last question, that means dark"),
    ("A terminal that does not say it, but a variable does", "theme", answer(), {"env": {"COLORFGBG": "0;15"}}, lambda r: theme(r) == "Daybreak", "COLORFGBG is the second source"),
    ("A terminal without any answer", "theme", SILENT, {"env": {"CONSOLETTE_ASK": ""}}, lambda r: theme(r) == "Aurora" and 95 <= int(re.search(r"after (\d+) ms", r.text)[1]) < 2000 and r.same,
     "the program goes on after 100 ms"),
    ("An answer that comes too late", "theme", LIGHT, {"env": {"CONSOLETTE_ASK": "50"}, "delay": 0.4}, lambda r: theme(r) == "Aurora" and r.ended, "it goes on without it"),
    ("A late answer is not the answer of the user", "wait", LIGHT, {"env": {"CONSOLETTE_ASK": "50"}, "delay": 0.5, "typed": [("Name?", b"Ann\r")]}, lambda r: "name [Ann]" in r.text, "the bytes of the terminal must not be in the name"),
    ("An answer in two pieces, and the time is over between them", "ask", lambda q: [LIGHT(q)[:14], LIGHT(q)[14:]], {"env": {"CONSOLETTE_ASK": "100"}, "typed": [("Name?", b"Ann\r")]},
     lambda r: theme(r) == "Daybreak" and "name [Ann]" in r.text, "what has begun is read to its end"),
    ("A late answer while somebody types", "ask", SILENT, {"env": {"CONSOLETTE_ASK": "50"}, "typed": [("Name?", b"An" + LATE[:7]), ("Name?", LATE[7:] + b"n\r")]}, lambda r: "name [Ann]" in r.text, "it is not in the name, also when it comes in two pieces"),
    ("A late answer in a window", "window", SILENT, {"env": {"CONSOLETTE_ASK": "50"}, "typed": [("Press q", LATE), ("Press q", b"q")]}, lambda r: "pressed [q]" in r.text and r.same, "its letters are no keys of the program"),
    ("A late answer in a window, in pieces", "window", SILENT, {"env": {"CONSOLETTE_ASK": "50"}, "typed": [("Press q", b"a" + LATE[:1]), ("Press q", LATE[1:4]), ("Press q", LATE[4:25]), ("Press q", LATE[25:] + b"q")]}, lambda r: "pressed [a q]" in r.text, "only the two keys that somebody pressed"),
    ("Keys that were typed before the start", "readline", LIGHT, {"before": b"hello\n"}, lambda r: ASKS not in r.raw and "line [hello]" in r.text, "nothing is asked, so nothing gets lost"),
    ("Keys that were typed while the terminal answers", "ask", lambda q: b"An" + LIGHT(q) + b"n\r" if b"11;?" in q else LIGHT(q), {}, lambda r: theme(r) == "Daybreak" and "name [Ann]" in r.text, "they are the start of the answer"),
    ("Ctrl+C while the terminal is asked", "theme", lambda q: b"\x03", {}, lambda r: r.ended and r.code in (-2, 130) and "theme" not in r.text and r.same, "the program ends as always"),
    ("A thread that waits for a key", "thread", LIGHT, {"typed": [("theme", b"x")]}, lambda r: ASKS not in r.raw and theme(r) == "Aurora" and "key [x]" in r.text and r.same, "it would get the answer, so nobody asks"),
    ("A thread that begins to wait while the terminal is asked", "thread-later", LIGHT, {"delay": 0.6, "typed": [("theme", b"x")]}, lambda r: theme(r) == "Daybreak" and "key [x]" in r.text and r.same, "it gets the key and not the answer"),
    ("Two threads that ask at the same time", "threads", KITTY, {"delay": 0.3}, lambda r: "background #1e1e2e" in r.text and r.pictures()[0] and r.same, "each one gets its answer"),
    ("Through SSH", "theme", LIGHT, {"env": {"CONSOLETTE_ASK": "", "SSH_TTY": "/dev/x"}}, lambda r: ASKS not in r.raw and theme(r) == "Aurora", "the answer could come too late, so nobody asks"),
    ("Switched off", "theme", LIGHT, {"env": {"CONSOLETTE_ASK": "0"}}, lambda r: ASKS not in r.raw and theme(r) == "Aurora", "CONSOLETTE_ASK=0"),
    ("The user says it", "theme", DARK, {"env": {"CONSOLETTE_BACKGROUND": "light"}}, lambda r: ASKS not in r.raw and theme(r) == "Daybreak", "CONSOLETTE_BACKGROUND=light"),
    ("A theme that was chosen", "own", DARK, {}, lambda r: b"\x1b[c" not in r.raw and "said" in r.text, "then nothing is asked"),
    ("Into a pipe", "sh:{app} error | cat", LIGHT, {}, lambda r: ASKS not in r.raw and b"\x1b[c" not in r.raw and b"[0;" not in r.raw and "said" in r.text, "no code may be in the pipe or in the terminal"),
    ("In the background", "bash:set -m; {app} theme & wait; echo end", LIGHT, {}, lambda r: ASKS not in r.raw and theme(r) == "Aurora" and "end" in r.text, "a question would stop the program"),
    ("A drawing in kitty", "canvas", KITTY, {}, lambda r: r.pictures()[0] == [(1, 0, 160, 80)] and r.pictures()[1][:6] == ["before", "", "", "", "", "after"], "it stands below 'before', with empty rows behind it"),
    ("A drawing with sixels", "canvas", SIXEL, {}, lambda r: r.pictures()[0] == [(1, 0, 160, 78)] and r.pictures()[1][:6] == ["before", "", "", "", "", "after"], "the same place"),
    ("A drawing in an editor", "canvas", SIXEL, EDITOR, lambda r: r.pictures()[0] == [(1, 0, 134, 66)], "its characters have 8.425 and 17.5 pixels, so 16 of them have 134"),
    ("A window with a border around its text", "canvas", SIXEL, {"pixels": (834, 510)}, lambda r: r.pictures()[0] == [(1, 0, 160, 84)], "the border does not make the characters larger"),
    ("At the end of a small window", "canvas", KITTY, {"size": (5, 40)}, lambda r: r.pictures()[0] == [(0, 0, 160, 80)] and r.pictures()[1][3] == "after", "the picture moves up with the text"),
    ("A window that is too small", "canvas", KITTY, {"size": (4, 40)}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text), "blocks, because it would leave the window"),
    ("A photo that is higher than the window", "photo", KITTY, {}, lambda r: r.pictures()[0] == [(0, 0, 620, 460)] and r.pictures()[1][-2:] == ["after", ""] and not BLOCKS.search(r.text), "23 rows with real pixels, and all of it is seen"),
    ("The same with sixels", "photo", SIXEL, {}, lambda r: r.pictures()[0] == [(0, 0, 620, 456)] and r.pictures()[1][-2:] == ["after", ""] and not BLOCKS.search(r.text), "23 rows with real pixels"),
    ("Photos with 256 colors", "photos", DARK, {"env": FEW}, lambda r: not re.search(rb"[34]8;2;", r.raw) and all(dots(part) > 500 for part in r.raw.split(b"then")), "dots of the colors that it has: printed, in a live picture and in the full window"),
    ("A GIF moves until a key", f"sh:exec {CUI} picture {BOAT}", DARK, {"press": (100_000, b"x"), "limit": 90}, lambda r: r.code == 0 and r.same and len(r.raw) > 100_000 and BLOCKS.search(r.text), "many pictures, and it ends with the key"),
    ("A GIF in a low window", f"sh:exec {CUI} picture {BOAT}", DARK, {"size": (8, 60), "press": (10_000, b"x")}, lambda r: r.code == 0 and "more rows" not in r.text and KEY in r.text, "all of it and the line for the key"),
    ("A GIF into a pipe", f"sh:{CUI} picture {BOAT} | cat", DARK, {}, lambda r: r.code == 0 and KEY not in r.text and 15 < len(r.text.strip().splitlines()) < 30, "one picture, and nobody waits"),
    ("A GIF where nothing may move", f"sh:exec {CUI} picture {BOAT}", DARK, {"env": {"TERM": "dumb"}}, lambda r: r.code == 0 and KEY not in r.text and len(r.text.strip().splitlines()) < 30, "one picture, and nobody waits"),
    ("A GIF for a screen reader", f"sh:exec {CUI} picture {BOAT}", DARK, {"env": {"CONSOLETTE_PLAIN": "1"}}, lambda r: r.code == 0 and KEY not in r.text, "nobody waits"),
    ("tmux in a terminal with sixels", "canvas", SIXEL, {"env": TMUX, "tmux": "bpaste,sixel,title"}, lambda r: r.pictures()[0] == [(1, 0, 160, 78)], "tmux passes them on"),
    ("tmux in a terminal without sixels", "canvas", SIXEL, {"env": TMUX, "tmux": "bpaste,title"}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text) and r.same, "blocks: tmux says that it knows them, but it would show only a frame"),
    ("tmux that is not there", "canvas", SIXEL, {"env": TMUX}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text) and r.same, "blocks"),
    ("tmux that does not answer", "canvas", SIXEL, {"env": {**TMUX, "CONSOLETTE_ASK": "400"}, "tmux": "SLEEP"}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text) and r.ended, "nobody waits for it"),
    ("Drawings in panes", "panes", SIXEL, {}, lambda r: r.pictures()[0] == [(1, 2, 160, 78), (1, 24, 160, 78)] and all(l[0] == "│" and l[-1] == "│" and len(l) == 42 for l in r.pictures()[1][1:5]), "inside of the frames"),
    ("A terminal without pictures", "canvas", DARK, {}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text), "blocks"),
    ("Pictures switched off", "canvas", KITTY, {"env": {"CONSOLETTE_PICTURES": "blocks"}}, lambda r: b"a=q" not in r.raw and BLOCKS.search(r.text), "CONSOLETTE_PICTURES=blocks"),
    ("A drawing in a window", "fullscreen-key", KITTY, {"typed": [("\x1b_Ga=p", b"x")]}, lambda r: KEPT.search(r.raw) and r.raw.count(b"\x1b_Ga=t") == 1 and "after" in r.text and r.same and r.rest == 0, "the terminal keeps its pixels, and at the end they are taken away"),
    ("A drawing in a window with sixels", "fullscreen-key", SIXEL, {"typed": [("\x1bP0;1q", b"x")]}, lambda r: b'"1;1;160;80' in r.raw and "after" in r.text and r.same and r.rest == 0, "all of it: another row is below it"),
    ("A drawing in a window of an editor", "fullscreen-key", SIXEL, {**EDITOR, "typed": [("\x1bP0;1q", b"x")]}, lambda r: b'"1;1;134;70' in r.raw and "after" in r.text and r.same and r.rest == 0, "no pixel reaches into the next character"),
    ("A window in a terminal that forgets pictures", "fullscreen-key", BOTH, {"typed": [("\x1bP0;1q", b"x")]}, lambda r: b"\x1b_Ga=" not in r.raw and b'"1;1;160;80' in r.raw and "after" in r.text and r.same and r.rest == 0, "sixels: with the codes of kitty it could not move a picture"),
    ("The same without sixels", "fullscreen-later", FORGETS, {"typed": [("█", b"x"), ("after", b"Ann\r")]}, lambda r: b"\x1b_Ga=" not in r.raw and BLOCKS.search(r.text) and "[Ann]" in r.text and r.same and r.rest == 0, "blocks, and its answer is no key"),
    ("A drawing in a terminal that forgets pictures", "canvas", BOTH, {}, lambda r: r.pictures()[0] == [(1, 0, 160, 80)] and b"p=1" not in r.raw, "what is printed stays where it is, so nobody asks"),
    ("A window that ends at once", "fullscreen", KITTY, {}, lambda r: KEPT.search(r.raw) and "after" in r.text and r.same and r.rest == 0, "nothing is left for the next program"),
    ("A window in a terminal that never answers", "fullscreen", SILENT, {"env": {"CONSOLETTE_ASK": ""}}, lambda r: BLOCKS.search(r.text) and "after" in r.text and r.same, "blocks"),
    ("A window in a terminal that shows the question as text", "fullscreen-rows", DARK, {"typed": [("█", b"x"), ("after", b"Ann\r")]}, lambda r: b"a=q" in r.raw and BLOCKS.search(r.window()[0]) and r.window()[4:] == [f"row {i}" for i in range(1, 21)], "everything is drawn again at once"),
    ("A window that never looks for a key", "fullscreen-busy", KITTY, {"env": {"CONSOLETTE_ASK": "100"}, "typed": [("\x1b_Ga=p", b"Ann\r")]}, lambda r: KEPT.search(r.raw) and "after [Ann]" in r.text and r.rest == 0, "it finds the answer all the same, and what was typed goes to the program"),
    ("A key right before the answer in a window", "fullscreen-line", EARLY, {"typed": [("after", b"Ann\r")]}, lambda r: "[Ann]" in r.text and r.same and r.rest == 0, "the window gets the key, and nobody the answer"),
    ("A picture that comes while a window waits for a key", "fullscreen-later", KITTY, {"typed": [("\x1b_Ga=p", b"x"), ("after", b"Ann\r")]}, lambda r: KEPT.search(r.raw) and "[Ann]" in r.text and r.same and r.rest == 0, "the answer comes between the keys and is none"),
    ("The same with a key right before the answer", "fullscreen-later", EARLY, {"typed": [("after", b"Ann\r")]}, lambda r: "[Ann]" in r.text and r.same and r.rest == 0, ".NET reads both at once, and the answer must not be in the next line"),
    ("A program that reads the keys of its window from .NET", "fullscreen-console", KITTY, {"typed": [("\x1b_Ga=p", b"x")]}, lambda r: KEPT.search(r.raw) and "after [x]" in r.text and r.same and r.rest == 0, "it never sees the answer"),
    ("A thread that waits for a key of .NET all the time", "fullscreen-thread", KITTY, {"typed": [("█", b"x")]}, lambda r: ASKS not in r.raw and b"a=q" not in r.raw and "after [x]" in r.text and r.same and r.rest == 0, "it would get the answer, so nobody asks"),
    ("A thread that begins to wait while a window asks", "fullscreen-thread-later", KITTY, {"delay": 0.6, "typed": [("\x1b_Ga=p", b"x")]}, lambda r: KEPT.search(r.raw) and "after [x]" in r.text and r.same and r.rest == 0, "it gets the key and not the answer"),
    ("A window that is stopped with Ctrl+C", "fullscreen-key", KITTY, {"typed": [("\x1b_Ga=p", b"\x03")]}, lambda r: KEPT.search(r.raw) and "after" in r.text and r.same and r.rest == 0, "no pixels are left"),
    ("A live picture", "live", KITTY, {}, lambda r: not r.pictures()[0] and BLOCKS.search(r.text) and "after" in r.text, "blocks"),
    ("A known terminal", "copy", DARK, {"env": {"TERM": "xterm-kitty"}}, lambda r: re.search(rb"\x1b\]52;c;SGVsbG8=\x1b\\\x1b\]99;i=([^:;]+):o=unfocused:d=0;Backup\x1b\\\x1b\]99;i=\1:o=unfocused:p=body;Done\x1b\\", r.raw) and "copied True told True" in r.text, "clipboard and message"),
    ("An unknown terminal", "copy", DARK, {}, lambda r: b"\x1b]52;c;" in r.raw and b"777" not in r.raw and "copied True told False" in r.text, "no message, it could be shown as text"),
    ("Clipboard and message into a pipe", "sh:{app} copy | cat; {app} copy > /dev/null", DARK, {"env": {"TERM": "xterm-kitty"}}, lambda r: "copied False told False" not in r.text or b"\x1b]52" not in r.raw, "nothing into a pipe"),
    ("A test of a command in a terminal", "tested", DARK, {}, lambda r: r.text.startswith(TESTED) and "✓ Clear it?  Yes" in r.text and r.same, "nobody is asked there, but the test can answer with its own lines and keys"),
    ("The same with an empty input", "sh:{app} tested < /dev/null", DARK, {}, lambda r: r.text.startswith(TESTED), "the terminal is no part of the test"),
    ("The same in plain mode", "tested", DARK, {"env": {"CONSOLETTE_PLAIN": "1"}}, lambda r: r.text.startswith(TESTED), "no line is read either"),
    ("The language of the user", "language", DARK, {"env": {"LC_ALL": "es_ES.UTF-8"}, "typed": [("Todo?", b"s"), ("cancelar", b"\x1b[B\r"), ("Nombre", b"\r"), ("Escribe algo", b"Ann\r"), ("Fecha", b"28.12.2026\r")]},
     lambda r: "Todo? Sí" in re.sub(r"\s+", " ", r.text) and "↑↓ mover" in r.text and "es-es True Durham Ann 2026-12-28" in r.text, "LC_ALL chooses the language, and the answers are typed in it"),
    ("The language of the messages", "language", DARK, {"env": {"LC_ALL": "", "LC_MESSAGES": "es_MX", "LANG": "fr_FR"}, "typed": [("Todo?", b"\x03")]}, lambda r: r.ended and r.code in (-2, 130) and r.same, "LC_MESSAGES comes before LANG, and Ctrl+C ends it as always"),
    ("Plain: work", "work", LIGHT, {"env": {"CONSOLETTE_PLAIN": "1"}}, lambda r: is_plain(r) and ASKS not in r.raw and all(w in r.text for w in ("running: Writing", "done: Reading", "done: Copy", "Job\nstep 3", "\nApples      3\n")) and "step 1" not in r.text, "one line for every change, and blanks between two columns"),
    ("Plain: questions", "questions", LIGHT, {"env": {"CONSOLETTE_PLAIN": "1"}, "typed": [("Password", b"geheim\r"), ("Leeds", b"Bolton\r"), ("error:", b"2\r"), ("Go on?", b"yes\r")]},
     lambda r: is_plain(r) and all(w in r.text for w in ("secret 6", "city Durham", "sure True", "1. London\n2. Durham\n3. Leeds")) and "geheim" not in r.text and "Password" not in r.shows, "line by line, and the password is never seen, also when it is typed at once"),
    ("Plain: a window", "towns", LIGHT, {"env": {"CONSOLETTE_PLAIN": "1"}, "typed": [("q: close", b"\x1b[B"), ("> Durham", b"d"), ("Yes or No", b"yes\r"), ("2 towns", b"q")]},
     lambda r: is_plain(r, WINDOW) and r.same and r.text.strip() == TOWNS, "where the user is, and after a key only what is new"),
    ("An AI agent: a window", "towns", LIGHT, {"env": {"AI_AGENT": "robot"}, "typed": [("q: close", b"\x1b[B"), ("> Durham", b"d"), ("Yes or No", b"yes\r"), ("2 towns", b"q")]},
     lambda r: is_plain(r, WINDOW) and r.text.strip() == TOWNS, "the same as for a screen reader"),
    ("An AI agent: work", "work", LIGHT, {"env": {"AI_AGENT": "robot"}}, lambda r: is_plain(r) and all(w in r.text for w in ("running: Writing", "done: Reading", "done: Copy", "\nApples      3\n")), "one line for every change, as in plain mode"),
    ("An AI agent: questions", "questions", LIGHT, {"env": {"AI_AGENT": "robot"}, "typed": [("Password", b"geheim\r"), ("Leeds", b"2\r"), ("Go on?", b"yes\r")]},
     lambda r: is_plain(r) and all(w in r.text for w in ("secret 6", "city Durham", "sure True")), "it can answer with lines of text"),
    ("An AI agent: only the console", "agent", LIGHT, {"env": {"CLAUDECODE": "1"}}, lambda r: "agent claude-code, plain True" in r.text and "done: Saved" in r.text and r.text.count("✓ Saved") == 2 and "in a guide True" in r.text, "a test of the program shows the same to everybody"),
    ("An AI agent in a pipe", "sh:{app} agent | cat", LIGHT, {"env": {"AI_AGENT": "robot"}}, lambda r: "agent robot, plain False" in r.text and "done: Saved" not in r.text, "nothing is different there"),
    ("An AI agent in tmux", "agent", LIGHT, {"env": {"AI_AGENT": "robot", "TMUX": "/tmp/nobody,1,0", "CONSOLETTE_ASK": "0"}}, lambda r: "plain False" in r.text, "it reads the finished picture there"),
    ("An AI agent that wants drawings", "agent", LIGHT, {"env": {"AI_AGENT": "robot", "CONSOLETTE_PLAIN": "0"}}, lambda r: "agent robot, plain False" in r.text, "CONSOLETTE_PLAIN=0"),
    ("Plain: Ctrl+C at a question", "questions", LIGHT, {"env": {"CONSOLETTE_PLAIN": "1"}, "typed": [("Password", b"\x03")]}, lambda r: r.ended and "secret" not in r.text and r.same, "the program ends"),
]


def job(item):
    index, app = item
    name, arg, say, more, ok, why = CASES[index]
    try:
        folder = None
        if "TMUX" in more.get("env", {}):
            folder, more = tempfile.mkdtemp(prefix="consolette-tmux-"), dict(more)
            more["env"] = {**more["env"], "PATH": with_tmux(folder, more.pop("tmux", None))}
        shell = re.match(r"(sh|bash):(.*)", arg)
        command = [shell[1], "-c", shell[2].replace("{app}", " ".join(app))] if shell else [*app, arg]
        run = Asked(command, say, **more)
        if folder: shutil.rmtree(folder)
        good = run.ended and ok(run)
        return name, None if good else why if run.ended else "it does not end", run.raw.decode("utf-8", "replace").replace("\r", "").split("\n")
    except Exception as e:
        return name, f"{type(e).__name__}: {e}", []


def main():
    signal.signal(signal.SIGINT, signal.default_int_handler)  # a job in the background starts with Ctrl+C switched off
    if not os.path.exists(rc.LIBRARY):
        sys.exit("ask_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-ask-"))
    with open(os.path.join(work, "askcheck.csproj"), "w") as f:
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
        sys.exit("ask_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "askcheck.dll")]
    failed = 0
    with multiprocessing.get_context("fork").Pool(min(8, 2 * os.cpu_count())) as pool:
        for name, why, lines in pool.imap(job, [(i, app) for i in range(len(CASES))]):
            print(("FAIL " if why else "PASS ") + name)
            if not why: continue
            failed += 1
            print("     ", why)
            for line in lines if SHOW else lines[:12]:
                print("      |" + line.replace("\x1b", "<ESC>")[:160])
    shutil.rmtree(work)
    print(f"ask_check: {len(CASES)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
