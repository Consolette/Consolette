#!/usr/bin/env python3
"""A program tells its terminal whether it works, waits for an answer or is done (OSC 7501), so a person with many tabs sees it without looking
into each of them. It can give the window a title too, and the old one comes back however it ends. And who has waited long gets a message on the
desktop. This check is the terminal. It reads everything as strictly as the protocol says, and compares what it has heard.

  python3 tests/terminal/state_check.py [--show] [name …]     build the solution first (Release)
"""
import base64, fcntl, multiprocessing, os, re, select, shutil, signal, struct, subprocess, sys, tempfile, termios, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fullscreen_check as fc
from fullscreen_check import JOB, is_stopped, rc
from screen_check import ENV, open_terminal
SHOW, ONLY = fc.SHOW, fc.ONLY

PROGRAM = r'''
using Consolette;
// The check says when it goes on. So every picture is seen, on a busy computer too.
int step = 0;
void Wait() { string go = Environment.GetEnvironmentVariable("GO") + ++step; while (!File.Exists(go)) Thread.Sleep(10); }
void Copy(int end = 6) => UI.Progress("Copy", 10, task => { task.Advance(4); Wait(); task.Advance(end); });
if (args.Contains("off")) UI.TabProgress = false;
if (args.Contains("calls")) UI.NotifyAfter = TimeSpan.FromSeconds(0.1);
if (Environment.GetEnvironmentVariable("CHECK_CALLS") is { } seconds) UI.NotifyAfter = TimeSpan.Parse($"0:0:{seconds}");
if (args.Contains("colors")) UI.CatchErrors();
if (args.Contains("theme")) UI.Theme = UiThemes.Aurora; // the terminal is asked for nothing else then
switch (args[0])
{
    case "copy": Copy(); return args.Length > 1 && int.TryParse(args[1], out int code) ? code : 0;
    case "exit": UI.Progress("Copy", 10, task => { task.Advance(4); Wait(); Environment.Exit(3); }); break;
    case "crash": Copy(); throw new InvalidOperationException("it broke");
    case "full": Copy(); UI.Error("The disk is full"); return 3;
    case "fails": UI.Status("Load", status => { Wait(); status.Error("No answer"); }); break;
    case "print": UI.Ok("Saved"); UI.Table(["Name", "Town"], [["Ann", "Leeds"]]); break;
    case "stop":
        // Ctrl+C is a wish that the program hears, and it cleans up before it ends.
        using (var end = new CancellationTokenSource())
        {
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; end.Cancel(); };
            UI.Status("Load", _ => end.Token.WaitHandle.WaitOne());
            UI.Status("Clean up", _ => Wait());
        }
        return 130;
    case "slow":
        // Nobody knows whether the program goes on until its own handler is ready.
        Console.CancelKeyPress += (_, e) => { Thread.Sleep(1200); e.Cancel = args.Contains("on"); };
        UI.Status("Load", _ => Wait());
        break;
    case "ask":
        Copy();
        string name = UI.Ask("Name?");
        string secret = UI.AskPassword("Token");
        bool sure = new Confirm("Delete all?").Style(ConfirmStyles.Danger).Ask();
        Console.WriteLine($"{name} {secret.Length} {sure}");
        break;
    case "shell":
        return UI.App("shop", "A small shop").Shell().Command("copy", "Copies all", c => c.Option("code", "The exit code", 0).Do(end => { Copy(); return end; })).Run([]);
    case "title":
        if (args.Contains("on")) Console.CancelKeyPress += (_, e) => e.Cancel = true;
        UI.WindowTitle = "Shop 40%";
        if (args.Contains("moves")) UI.Status("Load", _ => Wait());
        else Wait();
        if (args.Contains("breaks")) throw new InvalidOperationException("it broke");
        if (args.Contains("ends")) Environment.Exit(3);
        Thread.Sleep(200); // a title stays for a moment
        UI.WindowTitle = "Shop 100%";
        break;
    case "pause":
        UI.Status("Load", _ =>
        {
            Wait();
            using (UI.Pause()) { Console.WriteLine("another program"); Wait(); }
            Wait();
        });
        break;
}
return 0;
'''


# ------------------------------------------------------------------ the terminal

class Broken(Exception):
    """A message that no terminal would take."""


def heard(raw):
    """What the terminal has heard, for example "working 40% Copy" or "blocked question Name?". A message that breaks a rule of the protocol is an error."""
    said = []
    for body in re.findall(rb"\x1b\]7501;(.*?)(?:\x07|\x1b\\)", raw, re.S):
        if body == b"?":
            continue
        if len(body) > 4096 - 9:
            raise Broken(f"a message with {len(body)} bytes")
        keys = {}
        for part in body.decode("ascii").split(":"):
            m = re.fullmatch(r"([a-z]+)=([A-Za-z0-9_.,+/=-]*)", part)
            if not m or m[1] in keys or m[1] not in ("state", "id", "kind", "progress", "app", "title", "msg"):
                raise Broken(f"{part!r} is no part of a message")
            keys[m[1]] = m[2]
        state = keys.pop("state", None)
        if state not in ("idle", "working", "blocked", "done", "error", "clear"):
            raise Broken(f"the state {state!r}")
        words = [state]
        if state == "clear":
            if keys:
                raise Broken("clear says nothing else")
        elif not re.fullmatch(r"[A-Za-z0-9_.+-]{1,32}", keys.pop("app", "")):
            raise Broken("no name of the program, or one that no terminal takes")
        if "kind" in keys:
            if state != "blocked" or keys["kind"] not in ("question", "permission", "auth"):
                raise Broken(f"the kind {keys['kind']!r} of {state}")
            words.append(keys["kind"])
        if "progress" in keys:
            if state not in ("working", "blocked") or not re.fullmatch(r"\d{1,3}", keys["progress"]) or int(keys["progress"]) > 100:
                raise Broken(f"the progress {keys['progress']!r} of {state}")
            words.append(keys["progress"] + "%")
        if "msg" in keys:
            text = base64.b64decode(keys["msg"], validate=True)
            if len(text) > 2048 or any(sign < 32 or sign == 127 for sign in text):
                raise Broken("a text that is too long, or with signs that nobody sees")
            words.append(text.decode("utf-8"))
        said.append(" ".join(words))
    return said


def titles(raw):
    """What happens to the title of the window: "keep" and "back" are the old one, and an empty one is for a terminal that cannot keep it."""
    return ["keep" if keep else "back" if back else title.decode() for keep, back, title in re.findall(rb"(\x1b\[22;0t)|(\x1b\[23;0t)|\x1b\]0;(.*?)\x07", raw)]


def calls(raw):
    """The messages on the desktop. How long the work has taken is another number every time."""
    return [re.sub(r"[\d.:]+ (ms|s|min)$", "…", one.decode()) for one in re.findall(rb"\x1b\]777;notify;(.*?)\x1b\\", raw)]


def names(raw):
    """The names that the program has given to itself."""
    return set(re.findall(rb"\x1b\]7501;[^\x07\x1b]*:app=([^:\x07\x1b]*)", raw))


WANTS, KNOWS_NOTHING, SILENT = b"\x1b]7501;?\x1b\\\x1b[?62;22c", b"\x1b[?62;22c", b""
ASKED = b"\x1b]7501;?"


class Terminal:
    """Starts a program in a new terminal, answers its questions and keeps everything that it sends."""
    last = None

    def __init__(self, command, answer=WANTS, env=None):
        Terminal.last = self
        self.answer, self.raw, self.seen, self.steps, self.focus = answer, b"", 0, 0, b""
        self.home = tempfile.mkdtemp(prefix="consolette-state-home-")  # the lines that are typed into a shell are kept there, and not at the user
        self.go = os.path.join(self.home, "go")
        self.master, slave = open_terminal()
        fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", 24, 80, 0, 0))
        clean = {k: v for k, v in ENV.items() if not re.match(r"SSH_|TERM_PROGRAM|LC_TERMINAL|COLORFGBG|NO_COLOR|FORCE_COLOR|CLICOLOR|KITTY_|WT_|VTE_|TMUX|STY$|CONSOLETTE_|ACCESSIBLE|TERMINAL_EMULATOR|MSBUILD", k)}
        # A busy computer can need long for an answer, so the time limit is only the normal one where it is tested.
        clean.update({"CONSOLETTE_ASK": "8000", "XDG_DATA_HOME": self.home, "GO": self.go, **(env or {})})
        self.process = subprocess.Popen([*JOB, *command], stdin=slave, stdout=slave, stderr=slave, env=clean, start_new_session=True)
        os.close(slave)

    def read(self, seconds=0.02):
        """Reads what has come. False when the terminal is gone."""
        if not select.select([self.master], [], [], seconds)[0]:
            return True
        try:
            data = os.read(self.master, 65536)
        except OSError:
            data = b""  # Linux says so that nobody has the terminal any more
        if not data:
            return False
        self.raw += data
        while (at := self.raw.find(b"\x1b[c", self.seen)) >= 0:
            question, self.seen = self.raw[self.seen:at], at + 3
            text = self.answer if ASKED in question else self.answer and KNOWS_NOTHING
            if b"\x1b[?1004h" in question:
                text = self.focus + text
            if text:
                os.write(self.master, text)
        return True

    def until(self, ok, seconds=20):
        """Reads until something is true, or until the program has ended."""
        end = time.time() + seconds
        while time.time() < end and not ok():
            if not self.read() or (self.process.poll() is not None and not select.select([self.master], [], [], 0)[0]):
                break
        return ok()

    def hears(self, state, seconds=20):
        """Waits until this is the last word."""
        if not self.until(lambda: heard(self.raw)[-1:] == [state], seconds):
            raise Broken(f"{state!r} does not come")

    def shows(self, text, times=1):
        if not self.until(lambda: self.raw.count(text.encode()) >= times):
            raise Broken(f"{text!r} is not on the screen")

    def step(self):
        """The program goes on."""
        self.steps += 1
        open(f"{self.go}{self.steps}", "w").close()

    def keys(self, text):
        os.write(self.master, text.encode())

    def end(self):
        """Waits until the program has ended, and gives everything back. Its exit code, or None when it does not end."""
        self.until(lambda: self.process.poll() is not None)
        while select.select([self.master], [], [], 0.1)[0] and self.read():
            pass
        try:
            return self.process.wait(10)  # it has closed the terminal a moment before
        except subprocess.TimeoutExpired:
            return None
        finally:
            self.close()

    def close(self):
        if self.process.poll() is None:
            for started in (self.process.pid, *children(self.process.pid)):
                try:
                    os.kill(started, signal.SIGKILL)
                except OSError:
                    pass
            self.process.wait()
        os.close(self.master)
        shutil.rmtree(self.home, ignore_errors=True)


def children(pid):
    """What a program has started, and what that has started. The job of a shell is in a group of its own."""
    said = [line.split() for line in subprocess.run(["ps", "-axo", "pid=,ppid="], capture_output=True, text=True).stdout.splitlines()]
    mine = [int(one) for one, parent in said if parent == str(pid)]
    return mine + [below for one in mine for below in children(one)]


def in_script(app):
    """A program that is one of several in a script."""
    return ["sh", "-c", '"$@"; echo "the script goes on"', "sh", *app]


# ------------------------------------------------------------------ the cases

COPY = ["working 40% Copy", "working 100% Copy", "clear"]


def copy(t):
    t.hears("working 40% Copy")
    t.step()


def without_zero(said):
    """The first picture can come before the first step of the work."""
    return [one for one in said if not one.startswith("working 0%")]


def fits(said, expected):
    """Between two pictures the work can go on, so a percent that nobody waited for may be missing, each one by itself."""
    said = list(said)
    for one in expected:
        if said[:1] == [one]:
            del said[0]
        elif one != "working 100% Copy":
            return False
    return not said


def case_typed(app, folder):
    t = Terminal([*app, "copy"])
    copy(t)
    return t, 0, [*COPY, "done Copy"]


def case_code(app, folder):
    t = Terminal([*app, "copy", "3"])
    copy(t)
    return t, 3, [*COPY, "error Copy"]


def case_script(app, folder):
    t = Terminal(in_script([*app, "copy"]))
    copy(t)
    t.shows("the script goes on")
    return t, 0, COPY


def case_pipeline(app, folder):
    """Only the errors go to the terminal, and there is nothing to say."""
    t = Terminal(["sh", "-c", '"$@" | cat', "sh", *app, "copy"])
    t.shows("Copy")
    t.step()
    return t, 0, []


def case_dotnet_run(app, folder):
    """Nothing comes after it, although "dotnet" has started the program."""
    t = Terminal(["dotnet", "run", "--project", folder, "-c", "Release", "--no-build", "--", "copy"])
    copy(t)
    return t, 0, [*COPY, "done Copy"]


def case_exit(app, folder):
    t = Terminal([*app, "exit"])
    copy(t)
    return t, 3, ["working 40% Copy", "error Copy"]


def case_crash(app, folder):
    t = Terminal([*app, "crash"])
    copy(t)
    return t, None, [*COPY, "error it broke"]


def case_reason(app, folder):
    """What the program says about its error is more than the name of its last work."""
    t = Terminal([*app, "full"])
    copy(t)
    return t, 3, [*COPY, "error The disk is full"]


def case_crash_in_colors(app, folder):
    """The library shows the error. That is another way to the end."""
    t = Terminal([*app, "crash", "colors"])
    copy(t)
    return t, 1, [*COPY, "error it broke"]


def case_fails(app, folder):
    """The program has caught the error, and its exit code says nothing about it."""
    t = Terminal([*app, "fails"])
    t.hears("working Load")
    t.step()
    return t, 0, ["working Load", "clear", "error No answer"]


def case_print(app, folder):
    """Who only prints has nothing to say."""
    t = Terminal([*app, "print"])
    t.shows("Leeds")
    return t, 0, []


def case_ctrl_c(app, folder):
    t = Terminal([*app, "copy"])
    t.hears("working 40% Copy")
    t.keys("\x03")
    return t, 130, ["working 40% Copy", "idle"]


def case_kill(app, folder):
    t = Terminal([*app, "copy"])
    t.hears("working 40% Copy")
    os.kill(t.process.pid, signal.SIGTERM)  # the small shell hands it on
    return t, 143, ["working 40% Copy", "idle"]


def case_ctrl_c_goes_on(app, folder):
    t = Terminal([*app, "stop"])
    t.hears("working Load")
    t.keys("\x03")
    t.hears("working Clean up")
    t.step()
    return t, 130, ["working Load", "idle", "working Clean up", "clear", "idle"]


def case_ctrl_c_slow(app, folder):
    t = Terminal([*app, "slow"])
    t.hears("working Load")
    t.keys("\x03")
    return t, 130, ["working Load", "idle"]


def case_ctrl_c_slow_goes_on(app, folder):
    t = Terminal([*app, "slow", "on"])
    t.hears("working Load")
    t.keys("\x03")
    t.hears("idle")
    t.hears("working Load")
    t.step()
    return t, 0, ["working Load", "idle", "working Load", "clear", "done Load"]


def case_ctrl_z(app, folder):
    t = Terminal([*app, "copy"])
    t.hears("working 40% Copy")
    t.keys("\x1a")
    t.hears("clear")
    if not t.until(lambda: is_stopped(t)):
        raise Broken("Ctrl+Z does not stop it")
    os.kill(t.process.pid, signal.SIGCONT)  # as "fg" does
    t.hears("working 40% Copy")
    t.step()
    return t, 0, ["working 40% Copy", "clear", *COPY, "done Copy"]


def case_questions(app, folder):
    t = Terminal([*app, "ask"])
    copy(t)
    t.hears("blocked question Name?")
    t.keys("Ann\r")
    t.hears("blocked auth Token")
    t.keys("secret\r")
    t.hears("blocked permission Delete all?")
    t.keys("y")
    t.until(lambda: b"Ann 6 True" in t.raw or heard(t.raw)[-1] == "blocked permission Delete all?" and not t.keys("\r"), 5)
    t.shows("Ann 6 True")
    return t, 0, [*COPY, "blocked question Name?", "clear", "blocked auth Token", "clear", "blocked permission Delete all?", "clear"]


def case_shell(app, folder):
    """The own shell of a program: between two commands it rests, and says how the last one went."""
    t = Terminal([*app, "shell"])
    t.hears("idle")
    t.keys("copy\r")
    copy(t)
    t.hears("done Copy")
    t.keys("copy --code 3\r")
    t.until(lambda: heard(t.raw).count("working 40% Copy") == 2)
    t.step()
    t.hears("error Copy")
    t.keys("\x04")
    if names(t.raw) != {b"shop"}:
        raise Broken(f"the name is {names(t.raw)}")
    return t, 0, ["idle", "clear", *COPY, "done Copy", "clear", *COPY, "error Copy", "clear"]


def case_pause(app, folder):
    """Another program has the tab for itself."""
    t = Terminal([*app, "pause"])
    t.hears("working Load")
    t.step()
    t.shows("another program")
    t.hears("clear")
    t.step()
    t.hears("working Load")
    t.step()
    return t, 0, ["working Load", "clear", "working Load", "clear", "done Load"]


def case_own_theme(app, folder):
    """The theme needs no question then, so this one is asked by itself."""
    t = Terminal([*app, "copy", "theme"])
    copy(t)
    return t, 0, [*COPY, "done Copy"]


def silent(command, answer=WANTS, env=None, asks=None):
    """A terminal that must not hear anything. asks: whether it may be asked."""
    t = Terminal(command, answer, env)
    t.shows("Copy")
    t.step()
    t.until(lambda: t.process.poll() is not None)
    if asks is not None and (ASKED in t.raw) != asks:
        raise Broken("it is asked" if not asks else "it is not asked")
    return t, 0, []


# ------------------------------------------------------------------ the title of the window

BACK = ["", "back"]
TITLE = ["keep", "Shop 40%", "Shop 100%", *BACK]


def titled(command, env=None):
    t = Terminal(command, KNOWS_NOTHING, env)
    if not t.until(lambda: titles(t.raw)[-1:] == ["Shop 40%"]):
        raise Broken("the title does not come")
    return t


def case_title(app, folder):
    t = titled([*app, "title"])
    t.step()
    return t, 0, TITLE, titles


def case_title_in_a_script(app, folder):
    """The next program must not have the title of this one."""
    t = titled(in_script([*app, "title"]))
    t.step()
    t.shows("the script goes on")
    if t.raw.rfind(b"\x1b[23;0t") > t.raw.rfind(b"the script goes on"):
        raise Broken("the old title comes back too late")
    return t, 0, TITLE, titles


def case_title_exit(app, folder):
    t = titled([*app, "title", "ends"])
    t.step()
    return t, 3, ["keep", "Shop 40%", *BACK], titles


def case_title_crash(app, folder):
    t = titled([*app, "title", "breaks"])
    t.step()
    return t, None, ["keep", "Shop 40%", *BACK], titles


def case_title_ctrl_c(app, folder):
    t = titled([*app, "title"])
    t.keys("\x03")
    return t, 130, ["keep", "Shop 40%", *BACK], titles


def case_title_kill(app, folder):
    t = titled([*app, "title"])
    os.kill(t.process.pid, signal.SIGTERM)
    return t, 143, ["keep", "Shop 40%", *BACK], titles


def case_title_ctrl_c_goes_on(app, folder):
    """Nobody knows whether a program ends after Ctrl+C. This one goes on, and its title comes again."""
    t = titled([*app, "title", "on"])
    t.keys("\x03")
    if not t.until(lambda: titles(t.raw).count("Shop 40%") == 2):
        raise Broken("the title does not come again")
    t.step()
    return t, 0, ["keep", "Shop 40%", *BACK, *TITLE], titles


def case_title_ctrl_z(app, folder):
    """While something moves, the shell gets its title for the time in which it has the window."""
    t = titled([*app, "title", "moves"])
    t.shows("Load")
    t.keys("\x1a")
    if not t.until(lambda: is_stopped(t)):
        raise Broken("Ctrl+Z does not stop it")
    t.until(lambda: titles(t.raw)[-1:] == ["back"], 5)
    os.kill(t.process.pid, signal.SIGCONT)
    if not t.until(lambda: titles(t.raw).count("Shop 40%") == 2):
        raise Broken("the title does not come again")
    t.step()
    return t, 0, ["keep", "Shop 40%", *BACK, *TITLE], titles


def case_title_ctrl_z_alone(app, folder):
    """Nobody else needs to know it, so the system stops the program as every other one."""
    t = titled([*app, "title"])
    t.keys("\x1a")
    if not t.until(lambda: is_stopped(t)):
        raise Broken("Ctrl+Z does not stop it")
    os.kill(t.process.pid, signal.SIGCONT)
    t.step()
    return t, 0, TITLE, titles


def case_title_pipe(app, folder):
    """The result goes into a pipe, and the person still sits at the window."""
    t = titled(["sh", "-c", '"$@" | cat', "sh", *app, "title"])
    t.step()
    return t, 0, TITLE, titles


def no_title(command, env=None):
    t = Terminal(command, KNOWS_NOTHING, env)
    t.step()
    return t, 0, [], titles


# ------------------------------------------------------------------ messages on the desktop

SOON = {"TERM_PROGRAM": "ghostty", "CHECK_CALLS": "0.1"}  # the program calls after 0.1 seconds, so the person has gone away long ago
AT_ONCE = {**SOON, "CHECK_CALLS": "0.001"}  # nothing is so fast, so also the last key is long ago
COPIED = ["statecheck;✓ Copy · …"]


def called(command, env=SOON, focus=b"", wait=0.15):
    """The work has taken longer than the person wants to wait."""
    t = Terminal(command, KNOWS_NOTHING, env)
    t.focus = focus
    t.shows("Copy")
    time.sleep(wait)
    t.step()
    return t


def case_call_question(app, env=SOON, key="\x03", more=()):
    """Who cancels a question is there, so nobody is called because of that."""
    t = called([*app, "ask", *more], env)
    if not t.until(lambda: calls(t.raw)):
        raise Broken("nobody is called")
    t.keys(key)
    return t, 130, ["statecheck;Name?"], calls


def case_call_ctrl_c(app, folder):
    """Who presses Ctrl+C is there."""
    t = Terminal([*app, "copy"], KNOWS_NOTHING, SOON)
    t.shows("Copy")
    time.sleep(0.15)
    t.keys("\x03")
    return t, 130, [], calls


def case_call(app, env, expected, focus=b"", code=0, wait=0.15):
    return called(app, env, focus, wait), code, expected, calls


WEZTERM = {**SOON, "TERM_PROGRAM": "WezTerm"}

CASES = {
    "call at the end": lambda app, _: case_call([*app, "copy"], SOON, COPIED),
    "call with an error": lambda app, _: case_call([*app, "full"], SOON, ["statecheck;✗ The disk is full · …"], code=3),
    "call after a crash": lambda app, _: case_call([*app, "crash"], SOON, ["statecheck;✗ it broke · …"], code=None),
    "call at a question": lambda app, _: case_call_question(app),
    "call at a question in plain words": lambda app, _: case_call_question(app, {**SOON, "CONSOLETTE_PLAIN": "1"}),
    "no call after ctrl+c at a question": lambda app, _: case_call_question(app, AT_ONCE),
    "no call after esc at a question": lambda app, _: case_call_question(app, AT_ONCE, key="\x1b"),
    "no call after ctrl+c at a question with CatchErrors": lambda app, _: case_call_question(app, AT_ONCE, more=["colors"]),
    "call from the program": lambda app, _: case_call([*app, "copy", "calls"], {"TERM_PROGRAM": "ghostty"}, COPIED),
    "call because the person wants it": lambda app, _: case_call([*app, "copy"], {"TERM_PROGRAM": "ghostty", "CONSOLETTE_NOTIFY": "1"}, COPIED, wait=1.1),
    "call without the tab": lambda app, _: case_call([*app, "copy", "off"], SOON, COPIED),
    "call in plain words": lambda app, _: case_call([*app, "copy"], {**SOON, "CONSOLETTE_PLAIN": "1"}, ["statecheck;done: …"]),
    "call and the person looks": lambda app, _: case_call([*app, "copy"], WEZTERM, [], focus=b"\x1b[I"),
    "call and the person looks away": lambda app, _: case_call([*app, "copy"], WEZTERM, COPIED, focus=b"\x1b[O"),
    "call and nobody knows it": lambda app, _: case_call([*app, "copy"], WEZTERM, COPIED),
    "no call after a short time": lambda app, _: case_call([*app, "copy"], {**SOON, "CONSOLETTE_NOTIFY": "600"}, []),
    "no call when nobody wants it": lambda app, _: case_call([*app, "copy"], {"TERM_PROGRAM": "ghostty"}, []),
    "no call when the person says so": lambda app, _: case_call([*app, "copy", "calls"], {**SOON, "CONSOLETTE_NOTIFY": "0"}, []),
    "no call in a script": lambda app, _: case_call(in_script([*app, "copy"]), SOON, []),
    "no call for an AI agent": lambda app, _: case_call([*app, "copy"], {**SOON, "AI_AGENT": "robot"}, []),
    "no call after ctrl+c": case_call_ctrl_c,
    "title": case_title,
    "title in a script": case_title_in_a_script,
    "title and exit": case_title_exit,
    "title and crash": case_title_crash,
    "title and ctrl+c": case_title_ctrl_c,
    "title and kill": case_title_kill,
    "title and ctrl+c goes on": case_title_ctrl_c_goes_on,
    "title and ctrl+z": case_title_ctrl_z,
    "title and ctrl+z alone": case_title_ctrl_z_alone,
    "title and a pipe": case_title_pipe,
    "title and no terminal": lambda app, _: no_title(["sh", "-c", '"$@" 2>&1 | cat', "sh", *app, "title"]),
    "title in a terminal that shows the code": lambda app, _: no_title([*app, "title"], {"TERM": "linux"}),
    "title for an AI agent": lambda app, _: no_title([*app, "title"], {"AI_AGENT": "robot"}),
    "typed": case_typed,
    "exit code": case_code,
    "in a script": case_script,
    "into a pipe": case_pipeline,
    "dotnet run": case_dotnet_run,
    "exit in the middle": case_exit,
    "crash": case_crash,
    "crash with CatchErrors": case_crash_in_colors,
    "the reason of an error": case_reason,
    "an error that is caught": case_fails,
    "only prints": case_print,
    "ctrl+c": case_ctrl_c,
    "ctrl+c goes on": case_ctrl_c_goes_on,
    "ctrl+c and a slow handler": case_ctrl_c_slow,
    "ctrl+c and a slow handler goes on": case_ctrl_c_slow_goes_on,
    "kill": case_kill,
    "ctrl+z": case_ctrl_z,
    "questions": case_questions,
    "own shell": case_shell,
    "pause": case_pause,
    "own theme": case_own_theme,
    "a terminal that does not know it": lambda app, _: silent([*app, "copy"], KNOWS_NOTHING, asks=True),
    "a terminal that never answers": lambda app, _: silent([*app, "copy"], SILENT, {"CONSOLETTE_ASK": "100"}, asks=True),
    "a known terminal that knows it no more": lambda app, _: silent([*app, "copy"], KNOWS_NOTHING, {"TERM_PROGRAM": "iTerm.app"}, asks=True),
    "switched off by the program": lambda app, _: silent([*app, "copy", "off"], asks=False),
    "in tmux": lambda app, _: silent([*app, "copy"], KNOWS_NOTHING, {"TMUX": "/tmp/nobody,1,0", "TERM_PROGRAM": "iTerm.app"}),
    "plain": lambda app, _: silent([*app, "copy"], env={"CONSOLETTE_PLAIN": "1"}, asks=False),
    "an AI agent": lambda app, _: silent([*app, "copy"], env={"AI_AGENT": "robot"}, asks=False),
    "a build server": lambda app, _: silent([*app, "copy"], env={"CI": "true"}, asks=False),
}


def case_known(app, folder, env):
    """Nobody asks here, for example because it is the other end of SSH. The name of the terminal says it."""
    t = Terminal([*app, "copy"], SILENT, {"CONSOLETTE_ASK": "0", **env})
    copy(t)
    if ASKED in t.raw:
        raise Broken("it is asked")
    return t, 0, [*COPY, "done Copy"]


CASES["a known terminal"] = lambda app, folder: case_known(app, folder, {"TERM_PROGRAM": "iTerm.app"})
CASES["a known terminal at the other end of SSH"] = lambda app, folder: case_known(app, folder, {"LC_TERMINAL": "iTerm2", "SSH_TTY": "/dev/x", "CONSOLETTE_ASK": ""})


def job(item):
    name, app, folder = item
    try:
        t, code, expected, *reader = CASES[name](app, folder)
        ended = t.end()
        said = reader[0](t.raw) if reader else without_zero(heard(t.raw))
        problems = [] if fits(said, expected) else [f"it has said {said}", f"expected is {expected}"]
        if ended is None:
            problems.append("it does not end")
        elif code is not None and ended != code:
            problems.append(f"it ends with {ended} and not with {code}")
        return name, problems, t.raw
    except (Broken, OSError, ValueError) as e:
        t = Terminal.last
        if os.path.exists(t.home):
            t.close()
        try:
            said = f"it has said {heard(t.raw)}"
        except (Broken, ValueError) as broken:
            said = f"a message is broken: {broken}"
        return name, [f"{e}; {said}"], t.raw


def main():
    signal.signal(signal.SIGINT, signal.default_int_handler)  # a shell starts background jobs with SIGINT ignored, and the programs would inherit it
    if not os.path.exists(rc.LIBRARY):
        sys.exit("state_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-state-"))
    with open(os.path.join(work, "statecheck.csproj"), "w") as f:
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
        sys.exit("state_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "statecheck.dll")]
    chosen = ONLY or list(CASES)
    failed = 0
    with multiprocessing.get_context("fork").Pool(min(8, 2 * os.cpu_count())) as pool:
        for name, problems, raw in pool.imap(job, [(name, app, work) for name in chosen]):
            print(("FAIL " if problems else "PASS ") + name)
            failed += bool(problems)
            for problem in problems:
                print("     ", problem)
            if problems and SHOW:
                print("      |" + raw.decode("utf-8", "replace").replace("\x1b", "<ESC>").replace("\r", "").replace("\n", "\n      |"))
    shutil.rmtree(work)
    print(f"state_check: {len(chosen)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
