#!/usr/bin/env python3
"""Checks the command "cui" in real shells: Tab completion, the functions, pipes and exit codes.

    python3 tests/shell/shell_check.py <folder with cui> [--need zsh,bash,fish,pwsh]

Every shell runs with an empty home folder, so nothing of the user is read or changed. A shell that
is not installed is skipped, unless --need names it: then it is a failure (GitHub installs all four).
The shells are checked at the same time. Exit code 0 = all checks passed.
"""
import argparse, concurrent.futures, glob, hashlib, os, pty, re, select, shutil, signal, subprocess, sys, tempfile, time
import fcntl, struct, termios

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "terminal"))
import screen_check

screen_check.ROWS, screen_check.COLS = 30, 100

parser = argparse.ArgumentParser()
parser.add_argument("folder")
parser.add_argument("--need", default="")
parser.add_argument("--only", default="", help="only these parts while you work on one, such as show,zsh")
options = parser.parse_args()
CUI = os.path.realpath(os.path.join(options.folder, "cui"))
if not os.path.exists(CUI):
    sys.exit(f"{CUI} does not exist, build src/Consolette.Cli first")
NEED = [s for s in options.need.split(",") if s]
# The folder of the .NET that this check runs with, or nothing.
DOTNET = next((place for place in (os.environ.get("DOTNET_ROOT", ""), os.path.dirname(os.path.realpath(shutil.which("dotnet") or "/")))
               if os.path.isdir(f"{place}/shared/Microsoft.NETCore.App")), "")

results = []


def check(name, ok, detail=""):
    results.append((name, bool(ok), detail))


# On a busy Mac its own old bash writes this about once in 2,000 pipes, also between two programs of the system. The program is in the right group all the same.
SAID_BY_BASH = re.compile(r"^bash: child setpgid \((\d+) to \1\): Operation not permitted\n?", re.M)


def plain(text):
    text = re.sub(r"\x1b\][^\x07\x1b]*(\x07|\x1b\\)", "", text)
    text = re.sub(r"\x1b[P_^][^\x1b]*\x1b\\", "", text)
    text = re.sub(r"\x1b\[[0-9;?<>=]*[ -/]*[@-~]", "", text)
    return SAID_BY_BASH.sub("", re.sub(r"\x1b[()][A-Z0-9]|\x1b[=>78cM]", "", text).replace("\r", ""))


class Shell:
    """An interactive shell in a pseudo terminal with 100 columns."""

    def __init__(self, words, home, first=""):
        env = {"HOME": home, "ZDOTDIR": home, "PATH": home + "/bin:" + os.environ["PATH"], "TERM": "xterm-256color",
               "LANG": "en_US.UTF-8", "LC_ALL": "en_US.UTF-8", "TMPDIR": home, "BASH_SILENCE_DEPRECATION_WARNING": "1",
               "INPUTRC": "/dev/null", "HISTFILE": home + "/history"}
        if "DOTNET_ROOT" in os.environ:
            env["DOTNET_ROOT"] = os.environ["DOTNET_ROOT"]
        master, slave = pty.openpty()
        fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", 30, 100, 0, 0))

        def own_terminal():
            os.setsid()
            fcntl.ioctl(0, termios.TIOCSCTTY, 0)

        self.process = subprocess.Popen(words, stdin=slave, stdout=slave, stderr=slave, env=env, cwd=home, preexec_fn=own_terminal)
        os.close(slave)
        self.master = master
        self.text = ""
        self.screen = screen_check.Screen()
        self.marks = 0
        self.prompt = ""  # a pattern: a shell that does not edit its line shows what is typed too early before its own "> "
        if first:
            self.run(first, limit=20)

    def read(self, until, limit=10.0):
        """Reads until the pattern is there. Returns what came since the last call."""
        end = time.time() + limit
        new = ""
        while time.time() < end:
            if re.search(until, plain(new)):
                break
            if select.select([self.master], [], [], 0.05)[0]:
                try:
                    data = os.read(self.master, 65536)
                except OSError:
                    break
                if not data:
                    break
                self.screen.feed(data)
                self.answer(data)
                new += data.decode("utf-8", "replace")
        self.text += new
        return plain(new)

    def pause(self, seconds):
        """Reads for this time, whatever comes."""
        return self.read("(?!)", seconds)

    def answer(self, data):
        """A program can ask the terminal something. All but two go on without an answer."""

    def shown(self):
        """The screen as a person sees it. A moving picture writes only what changed, so its output alone says little."""
        return SAID_BY_BASH.sub("", "\n".join(screen_check.text(self.screen)))

    def send(self, text):
        os.write(self.master, text.encode())

    def run(self, line, limit=10.0, keys=()):
        """Runs a line and returns its output. keys: (pattern to wait for, keys to press)."""
        self.marks += 1
        # The mark is written in two parts, so the line that was typed does not match.
        self.send(f"{line}; echo \"MARK\"\"{self.marks}:$?.\"\r")
        got = ""
        # A question can have the same words as the line that asks it, so the first one is looked for behind the line. A shell can break a long line anywhere.
        behind = r"\s*".join(map(re.escape, f'"MARK""{self.marks}:$?."')) + r"[\s\S]*?"
        for pattern, press in keys:
            got += self.read(f"{behind}(?:{pattern})", limit)
            behind = ""
            self.wait_for_keys()
            self.send(press)
        got += self.read(rf"MARK{self.marks}:-?\w+\.{self.prompt}", limit)
        code = re.search(rf"MARK{self.marks}:(-?\w+)\.", got)
        return got, code.group(1) if code else "none"

    def wait_for_keys(self):
        """On a slow computer a question can be on the screen before it reads keys. As long as the terminal itself shows what is typed, nobody reads them."""
        end = time.time() + 2
        while time.time() < end and termios.tcgetattr(self.master)[3] & termios.ECHO:
            time.sleep(0.01)
        time.sleep(0.05)

    def ready(self, prompt=">", limit=20.0):
        """Waits until the shell itself reads a line: its prompt is the last row, and the terminal shows no keys. PowerShell loses an Enter that comes before that."""
        end = time.time() + limit
        while time.time() < end and (not re.fullmatch(prompt, self.shown().rstrip().split("\n")[-1]) or termios.tcgetattr(self.master)[3] & termios.ECHO):
            self.pause(0.05)

    def clear(self):
        """Empties the screen and waits for the prompt."""
        self.ready()
        before, end = len(self.text), time.time() + 10
        self.send("clear\r")
        while "\x1b[2J" not in self.text[before:] and time.time() < end:
            self.pause(0.05)
        self.ready()

    def tab(self, typed, expect, limit=6.0):
        """Types a text and Tab, gives back what is on the line, and empties the line."""
        self.send(typed + "\t")
        got = self.read(expect, limit)
        self.send("\x15")
        self.pause(0.1)
        return got

    def close(self):
        try:
            os.close(self.master)
        except OSError:
            pass
        self.process.terminate()
        try:
            self.process.wait(3)
        except subprocess.TimeoutExpired:
            self.process.kill()


class Terminal(Shell):
    """A terminal that answers. fish and PowerShell ask where the cursor is and what the terminal can do, and they wait for it."""

    asked = b""

    def answer(self, data):
        self.asked, end = self.asked + data, 0
        for question in re.finditer(rb"\x1b\[(6n|0?c)", self.asked):
            end = question.end()
            self.send(f"\x1b[{self.screen.y + 1};{self.screen.x + 1}R" if question.group(1) == b"6n" else "\x1b[?62;22c")
        self.asked = self.asked[end:][-4:]  # half a question


def new_home(name):
    home = os.path.realpath(tempfile.mkdtemp(prefix=f"cui-{name}-"))
    os.makedirs(home + "/bin")
    if DOTNET and name in ("pwsh", "objects"):
        # A PowerShell that brings its own .NET tells all programs below it to take that one, and cui from "dotnet build" needs the one of the project.
        with open(home + "/bin/cui", "w") as file:
            file.write(f'#!/bin/sh\nDOTNET_ROOT="{DOTNET}" exec "{CUI}" "$@"\n')
        os.chmod(home + "/bin/cui", 0o755)
    else:
        os.symlink(CUI, home + "/bin/cui")
    os.makedirs(home + "/projects/alpha")
    os.makedirs(home + "/projects/beta")
    os.makedirs(home + "/my pictures")
    return home


def plain_shell(home):
    """sh with the prompt "> ". It does not edit its line, so nothing is typed before the prompt is there: else it would stand in the output."""
    shell = Shell(["sh"], home)
    shell.run("PS1='> '")
    shell.prompt = r"\s+> $"
    return shell


def posix(name, words, init):
    home = new_home(name)
    shell = Shell(words, home, init)
    try:
        got = shell.tab("cui tab", r"cui table")
        check(f"{name}: Tab finishes the command", "cui table" in got, got[-200:])
        got = shell.tab("cui table --tit", r"--title")
        check(f"{name}: Tab finishes an option", "--title" in got, got[-200:])
        got = shell.tab("cui table --style=RoundedZ", r"RoundedZebra")
        check(f"{name}: Tab finishes a value", "RoundedZebra" in got, got[-200:])
        got = shell.tab("~/bin/cui tab", r"cui table")
        check(f"{name}: Tab works for a program that was started with ~", "cui table" in got, got[-200:])
        for typed, line in (('cui folder "my pi', 'my pictures/'), ("cui folder my\\ pi", "my\\ pictures/"), ("cui folder ~/my\\ pi", "~/my\\ pictures/")):
            got = shell.tab(typed, re.escape(line))
            check(f"{name}: Tab finishes {typed}", line in got, got[-200:])
        common(name, shell)
        old_commands(name, shell)
        shell.send("ui_run Long sleep 30\r")
        shell.read("Long", 10)
        time.sleep(0.4)
        shell.send("\x03")
        got, code = shell.run("echo it ended")
        check(f"{name}: Ctrl+C ends ui_run and leaves no file behind", "it ended" in got and not glob.glob(home + "/cui.*"), got[-300:] + str(glob.glob(home + "/cui.*")))
        got, code = shell.run("ui_run Alone")
        check(f"{name}: ui_run says what is missing", code == "2" and "make all" in got, got[-300:])
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


def old_commands(name, shell):
    """A command with several lines comes back whole and can run again."""
    if name == "zsh":
        for line in ("for i in 1 2", "do echo n$i", "done"):
            shell.send(line + "\r")
            time.sleep(0.2)
        shell.read("n2", 5)
        shell.send("ui_history 'for i in'\r")
        shell.read(r"↵ do echo", 8)
        shell.send("\r")
        shell.read(r"do echo n\$i\ndone", 5)  # it stands on the command line
        got, code = shell.run("")
        check("zsh: an old command with several lines runs again", "n1\nn2\n" in got, got[-400:])
    else:
        shell.send("echo \"first\r")
        time.sleep(0.2)
        shell.send("second\"\r")
        shell.read("second\n", 5)
        got, code = shell.run("ui_history 'echo \"first'", keys=[("↵ second", "\r"), ("Run", "\x04")])
        check("bash: an old command with several lines runs again", re.search(r"first\nsecond\n[^\n]*MARK", got), got[-400:])


def common(name, shell):
    """What zsh, bash and fish have in common."""
    got, code = shell.run("printf 'name,load\\napi,41\\n' | cui table --color never")
    check(f"{name}: a table from a pipe", "api" in got and "────" in got and code == "0", got[-300:])
    got, code = shell.run("cui tabel")
    check(f"{name}: a wrong command has code 2 and a hint", code == "2" and "cui table?" in got, got[-300:])

    got, code = shell.run("ui_run 'Good work' true")
    check(f"{name}: ui_run shows success", code == "0" and "✓ Good work" in shell.shown(), shell.shown()[-600:])
    got, code = shell.run("ui_run 'Bad work' sh -c 'echo the reason; exit 3'")
    check(f"{name}: ui_run keeps the code and shows the output of a failure", code == "3" and re.search(r"✗ Bad work .*\nthe reason\n", shell.shown()), shell.shown()[-600:])
    define = "function hello; echo from a function; return 4; end" if name == "fish" else "hello() { echo from a function; return 4; }"
    shell.run(define)
    got, code = shell.run("ui_run 'My function' hello")
    check(f"{name}: ui_run runs functions of the shell", code == "4" and "from a function" in got, got[-300:])

    down, enter, escape = "\x1b[B", "\r", "\x1b"
    got, code = shell.run("ui_menu Server Start 'echo it started' Stop 'echo it stopped'", keys=[("Stop", down + enter)])
    check(f"{name}: ui_menu runs what was chosen", "it stopped" in got and "it started" not in got.split("MARK")[0].split("Stop")[-1], got[-300:])
    got, code = shell.run("ui_menu Server Start 'echo it started'", keys=[("Start", escape)])
    check(f"{name}: Esc runs nothing and has code 130", code == "130" and "it started" not in got.split("cancelled", 1)[-1], got[-300:])
    got, code = shell.run("ui_cd projects; pwd", keys=[("beta", "bet" + enter)])
    check(f"{name}: ui_cd goes to the folder", re.search(r"/projects/beta\n", got), got[-300:])

    take = "set answer (cui ask Name)" if name == "fish" else "answer=$(cui ask Name)"
    got, code = shell.run(take + "; echo \"got <$answer>\"", keys=[("Name", "Ann É" + enter)])
    check(f"{name}: an answer goes into a variable, the question is on the screen", "got <Ann É>" in got, got[-300:])
    got, code = shell.run("cui confirm 'Go on?'", keys=[(r"Go on\?", "n")])
    check(f"{name}: no has code 1", code == "1", got[-300:])
    got, code = shell.run("cui confirm 'Go on?'", keys=[(r"Go on\?", "y")])
    check(f"{name}: yes has code 0", code == "0", got[-300:])
    got, code = shell.run("printf 'one\\ntwo\\n' | cui select --title Pick | sed 's/^/chosen: /'", keys=[("two", down + enter)])
    check(f"{name}: choose from a pipe into a pipe", "chosen: two" in got, got[-300:])
    got, code = shell.run("stty -a | grep -c ' -echo '")
    check(f"{name}: the terminal is as before", "\n0\n" in got, got[-300:])


def script(words, text, home, limit=60):
    env = dict(os.environ, HOME=home, XDG_CONFIG_HOME=home, XDG_DATA_HOME=home, PATH=home + "/bin:" + os.environ["PATH"], TERM="xterm-256color")
    r = subprocess.run(words + [text], capture_output=True, text=True, timeout=limit, env=env, cwd=home, stdin=subprocess.DEVNULL)
    return r.stdout + r.stderr


# What a function of a script can do, and the code that ui_run has to give back.
RUNS = """
text=mine log=mine
fails() { echo "no compiler"; exit 3; }
early() { false; echo "went on"; }
own() { trap 'echo bye' EXIT; exit 5; }
other() { exec sh -c 'exit 6'; }
killed() { sh -c 'kill -9 $$'; }
names() { [ "$text $log" = "mine mine" ]; }
gives() { want=$1; shift; "$@"; got=$?; [ "$got" = "$want" ] && echo "right: $*" || echo "WRONG: $* gave $got and not $want"; }
gives 0 ui_run A true
gives 1 ui_run A false
gives 3 ui_run A fails
gives 0 ui_run A early
gives 5 ui_run A own
gives 6 ui_run A other
gives 137 ui_run A killed
gives 130 ui_run A sh -c 'exit 130'
gives 127 ui_run A no-such-program
gives 0 ui_run A names
(set -C; gives 0 ui_run A true)
(set -u; gives 0 ui_run A true)
(set -o pipefail; gives 0 ui_run A true; gives 3 ui_run A fails)
(set -e; ui_run A true; ui_run A false; echo WRONG); echo "stopped: $?"
(set -e; ui_run A early; echo WRONG); echo "stopped: $?"
(set -euo pipefail; ui_run A fails; echo WRONG); echo "stopped: $?"
(set -e; ui_run A false || echo "handled: $?"; false; echo WRONG); echo "stopped: $?"
"""

RUNS_BASH = """
(set -Eeuo pipefail; trap 'echo trapped' ERR; ui_run A fails; echo WRONG); echo "stopped: $?"
(set -E; trap 'echo trapped' ERR; gives 3 ui_run A fails; trap 'exit 9' ERR; ui_run A early; echo WRONG); echo "stopped: $?"
"""


def runs(name):
    """ui_run in a script: a failure is never a green check, whatever the script has set."""
    home = new_home(name)
    try:
        env = {"HOME": home, "PATH": home + "/bin:" + os.environ["PATH"], "TMPDIR": home, "LC_ALL": "en_US.UTF-8", **({"DOTNET_ROOT": os.environ["DOTNET_ROOT"]} if "DOTNET_ROOT" in os.environ else {})}
        text = f'eval "$(cui init {name})"\n' + RUNS + (RUNS_BASH if name == "bash" else "")
        r = subprocess.run([name, *(["-f"] if name == "zsh" else []), "-c", text], capture_output=True, text=True, timeout=90, env=env, cwd=home, stdin=subprocess.DEVNULL)
        stops = re.findall(r"stopped: (\d+)", r.stdout)
        check(f"{name}: ui_run gives the code of its command in every case", "WRONG" not in r.stdout and r.stdout.count("right:") == (15 if name == "bash" else 14) and "handled: 1" in r.stdout, r.stdout + r.stderr[-1500:])
        check(f"{name}: a script with set -e stops after a failure", stops == ["1", "1", "3", "1"] + (["3", "9"] if name == "bash" else []), str(stops))
        greens = len(re.findall("✓ A", r.stderr))
        check(f"{name}: only what worked is green", greens == 7, f"{greens} {r.stderr[-3000:]}")
        check(f"{name}: ui_run leaves no file behind", not glob.glob(home + "/cui.*"), str(glob.glob(home + "/cui.*")))
    finally:
        shutil.rmtree(home, ignore_errors=True)


def stops(name):
    """Ctrl+C ends the whole script and not only the command behind the spinner, whatever the command does with it."""
    home = new_home(name)
    words = [name, *(["-f"] if name == "zsh" else ["--norc", "--noprofile"]), "-c"]
    try:
        for what, line in (("a program", "ui_run Deploy sleep 20"), ("a function", "deploy() { sleep 20; }; ui_run Deploy deploy"), ("a handled failure", "ui_run Deploy sleep 20 || true"),
                           ("a command that tidies up", "deploy() { trap 'sleep 0.3; echo tidy > tidy; exit 1' INT; sleep 20; }; ui_run Deploy deploy"),
                           ("cui spin", "cui spin Deploy -- sleep 20")):
            shell = Shell([*words, f'eval "$(cui init {name})"; for i in 1 2; do {line}; done; echo it went on'], home)
            try:
                shell.read("Deploy", 20)
                shell.send("\x03")
                until = time.time() + 10
                while shell.process.poll() is None and time.time() < until:
                    shell.read("no such text", 0.1)  # a program cannot end while its last text waits in the terminal
                code = shell.process.poll()
                check(f"{name}: Ctrl+C ends a script with {what}", code == -signal.SIGINT and "it went on" not in shell.shown(), f"{code} {shell.shown()}")
                check(f"{name}: the spinner says that {what} was cancelled", re.fullmatch(r"✗ Deploy  cancelled  [\d.]+ m?s", shell.shown().strip()), shell.shown())
            finally:
                shell.close()
        shell = Shell([*words, "cui countdown 60s Deploy; echo it went on"], home)
        try:
            shell.read("Deploy", 20)
            shell.send("\x03")
            until = time.time() + 10
            while shell.process.poll() is None and time.time() < until:
                shell.read("no such text", 0.1)
            code = shell.process.poll()
            check(f"{name}: Ctrl+C in a countdown ends the script and leaves nothing", code == -signal.SIGINT and shell.shown().strip() == "", f"{code} {shell.shown()}")
        finally:
            shell.close()
        check(f"{name}: a function can tidy up after Ctrl+C, and no file stays behind", os.path.exists(home + "/tidy") and not glob.glob(home + "/cui.*"), str(os.listdir(home)))
    finally:
        shutil.rmtree(home, ignore_errors=True)


# A program with commands of its own, like the ones for containers. "ask" is no loop with "sleep" in sh: a shell forgets Ctrl+C when it comes
# at the moment in which the "sleep" ends.
SERVERS = """#!/bin/sh
case "$1 $2" in
  "ps "*|"group ps") printf 'NAME   STATE     PORT\\nweb    running   8080\\nmail   stopped     25\\n'; [ "$2" = --bad ] && { echo 'the reason' >&2; exit 3; }; exit 0 ;;
  "log "*) echo 'the first line'; read x </dev/tty; echo "then $x"; exit 0 ;;
  "slow "*) echo 'the first line'; sleep 1; echo 'the last line'; exit 0 ;;
  "ask "*) exec python3 -c 'import signal, sys, time
signal.signal(signal.SIGINT, lambda *_: (print("2 sent, 2 came back", flush=True), sys.exit()))
print("asking web", flush=True)
time.sleep(60)' ;;
esac
[ -t 1 ] && printf 'terminal:' || printf 'pipe:'
for word; do printf ' <%s>' "$word"; done
echo; exit 4
"""

TABLE = "NAME  STATE    PORT\n───────────────────\nweb   running  8080\nmail  stopped    25\n"


SHOWN = "listed,servers ps,servers log,servers slow,servers ask,servers group ps,no-such-program"


def servers(name):
    home = new_home(name)
    for program in ("servers", "listed"):
        with open(f"{home}/bin/{program}", "w") as file:
            file.write(SERVERS)
        os.chmod(f"{home}/bin/{program}", 0o755)
    return home


def outputs(name, shell):
    """init --show: the output of a command becomes a table on the terminal, and only there."""
    def shows(what, line, wanted, wanted_code="0", keys=()):
        shell.run("clear")
        got, code = shell.run(line, keys=keys)
        check(f"{name}: {what}", wanted in shell.shown() and code == wanted_code, f"{code}\n{shell.shown()}")

    shows("the output of a command from --show is a table", "servers ps", "\n" + TABLE)
    shows("a command of two words too", "servers group ps", "\n" + TABLE)
    if name == "fish":
        shows("a program with all its commands too", "listed ps", "\n" + TABLE)  # an alias is a function there, and the later one counts
    else:
        shows("a program with an alias of the same name too", "listed", "\n" + TABLE)
    shows("a mistake keeps its text and its code", "servers ps --bad", "the reason\n", "3")
    shows("other commands of the program have the terminal and their words", "servers up 'a  b' '' -- '*'", "terminal: <up> <a  b> <> <--> <*>\n", "4")
    shows("a word that only begins like the command is another one", "servers psx", "terminal: <psx>\n", "4")
    shows("in a pipe nothing changes", "servers ps | cat", "NAME   STATE     PORT\nweb    running   8080\n")
    shows("in a variable nothing changes", "set x (servers ps); printf '%s\\n' $x" if name == "fish" else 'x=$(servers ps); echo "$x"', "NAME   STATE     PORT\nweb    running   8080\n")
    shows("in a file nothing changes", "servers ps > one; command servers ps > two; cmp one two && echo the same", "\nthe same\n")
    shows("a program that is not there gets no function", "type no-such-program || echo nothing", "\nnothing\n")
    shows("a line is shown as soon as it comes", "servers log", "the first line\nblue\nthen blue\n", keys=[("the first line", "blue\r")])


def key(name, shell, what, typed, wanted):
    """Types a line and a key, and waits until the screen shows what is wanted."""
    shell.clear()
    for part in typed:
        shell.send(part)
        shell.pause(0.3)
    end = time.time() + 8
    while wanted not in shell.shown() and time.time() < end:
        shell.pause(0.05)
    check(f"{name}: {what}", wanted in shell.shown(), shell.shown())


def tables(name, words):
    """init --show and --keys in zsh and bash, with everything that a person does with a program that runs."""
    home = servers(name)
    # The alias stands before the line of cui, as it does in many start files.
    shell = Shell(words, home, "PS1='> '; alias listed='listed ps'")
    shell.run(f"eval \"$(cui init {name} --keys --show '{SHOWN}')\"")
    try:
        outputs(name, shell)
        shell.run("clear")
        shell.send("servers ask\r")
        shell.read("asking web\n", 10)
        shell.send("\x03")
        shell.read("came back", 5)
        got, code = shell.run("echo it goes on")
        check(f"{name}: after Ctrl+C the last words of a program are shown", re.search(r"asking web\n[^\n]*2 sent, 2 came back\n", shell.shown()) and "it goes on" in got, shell.shown())
        # zsh does not give the keyboard back to a function with a pipe, whatever is in it. So the program here reads nothing.
        shell.run("clear")
        shell.send("servers slow\r")
        shell.read("the first line\n", 10)
        shell.send("\x1a")
        shell.read("(?i)(stopped|suspended)", 5)
        got, code = shell.run("fg")
        check(f"{name}: after Ctrl+Z it goes on with fg", "the last line\n" in shell.shown() and code == "0", f"{code}\n{shell.shown()}")

        key(name, shell, "Alt+T runs the line and shows its output", ["command servers ps\x1bt"], "> command servers ps | cui show\n" + TABLE)
        key(name, shell, "Esc and then T is the same key", ["command servers ps", "\x1b", "t"], "> command servers ps | cui show\n" + TABLE)
        if name == "zsh" or subprocess.run([name, "-c", "[ ${BASH_VERSINFO[0]} -ge 4 ]"]).returncode == 0:
            key(name, shell, "Alt+T does not add the words again", ["command servers ps | cui show\x1bt"], "> command servers ps | cui show\n" + TABLE)
            key(name, shell, "Alt+T on an empty line is only Enter", ["  \x1bt"], ">\n>")
            key(name, shell, "Alt+T is only Enter where no word can follow", ["echo one;\x1bt"], "> echo one;\none\n>")
        if name == "zsh":
            key(name, shell, "Alt+T waits for the end of a text in quotes", ["echo 'one\x1bt", "two'\x1bt"], "> echo 'one\nquote> two' | cui show\none\ntwo\n>")
        shell.run("bindkey -v" if name == "zsh" else "set -o vi")
        shell.run(f"eval \"$(cui init {name} --keys)\"")
        key(name, shell, "Alt+T works in the vi mode", ["command servers ps\x1bt"], "> command servers ps | cui show\n" + TABLE)
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


def show():
    """cui show in sh: a table for a person, and every byte as it was for everything else."""
    home = new_home("show")
    with open(f"{home}/bytes", "wb") as file:
        file.write(os.urandom(300_000))
    with open(f"{home}/people.csv", "w") as file:
        file.write("name,town\nAnn,London\n")
    with open(f"{home}/bin/stubborn", "w") as file:
        file.write("#!/bin/sh\ntrap '' INT\nwhile echo still here; do sleep 0.1; done\n")
    os.chmod(f"{home}/bin/stubborn", 0o755)
    shell = plain_shell(home)
    try:
        def shows(what, line, wanted, wanted_code="0", keys=()):
            shell.run("clear")
            got, code = shell.run(line, keys=keys)
            check(f"show: {what}", wanted in shell.shown() and code == wanted_code, f"{code}\n{shell.shown()}")

        shows("columns become a table", "printf 'NAME   SIZE\\nweb      12\\n' | cui show", "\nNAME  SIZE\n──────────\nweb     12\n")
        shows("a file too", "cui show people.csv", "\nname  town\n────────────\nAnn   London\n")
        shows("other text stays", "printf 'one   two\\nthree\\n\\n  four' | cui show; echo", "\none   two\nthree\n\n  four\n")
        shows("text with colors keeps them", "printf '\\033[1mNAME\\033[0m   SIZE\\nweb      12\\n' | cui show | cat; printf '\\033[1mNAME\\033[0m   SIZE\\nweb      12\\n' | cui show", "NAME   SIZE\nweb      12\nNAME   SIZE\nweb      12\n")
        check("show: the colors are really there", "\x1b[1mNAME\x1b[0m   SIZE" in shell.text, shell.text[-300:])
        shows("nothing is nothing", "printf '' | cui show; echo end", "\nend\n")
        shows("without a pipe it says what is missing", "cui show", "Nothing to show", "2")
        shows("a file that is not there is a mistake", "cui show nothing.csv", "There is no file \"nothing.csv\"", "2")
        shows("every byte goes through a pipe", "cui show < bytes | cmp - bytes && echo the same", "\nthe same\n")
        shows("a file goes through a pipe too", "cui show people.csv | cmp - people.csv && echo the same", "\nthe same\n")
        shows("with --width it is drawn in a pipe too", "cui show people.csv --width 40 | cat", "\nAnn   London\n")
        # The first line says that this is no table, so nobody waits for the second one.
        shows("a text comes line by line", "{ echo 'asking web'; read x </dev/tty; echo $x; } | cui show", "\nasking web\nred\nred\n", keys=[("asking web\n", "red\r")])
        shows("what could be a table is shown after a while", "{ printf 'NAME   SIZE\\nweb      12\\n'; read x </dev/tty; echo $x; } | cui show", "\nNAME   SIZE\nweb      12\nred\nred\n", keys=[("12\n", "red\r")])
        shell.send("stubborn | cui show\r")
        shell.read("still here\n", 5)
        shell.send("\x03")
        shell.pause(0.3)
        after = shell.pause(0.3)
        shell.send("\x03")
        got, code = shell.run("echo it ended")
        check("show: the first Ctrl+C is for the program, the second one ends both", "still here" in after and "it ended\n" in got, f"{after}\n{got}")
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)
    got = ends("yes | cui show | head -2")
    check("show: it ends when nobody reads its lines", got == ("y\ny\n", 0), str(got))
    got = ends("(yes; echo $? >&2) 2>/dev/null | cui show | head -1; seq 1 300000 | cui show | tail -1")
    check("show: long texts go through", got == ("y\n300000\n", 0), str(got))


def zsh():
    runs("zsh")
    stops("zsh")
    posix("zsh", ["zsh", "-f", "-i"], 'PS1="> "; autoload -Uz compinit; compinit -D -u; eval "$(cui init zsh)"')
    tables("zsh", ["zsh", "-f", "-i"])


def bash():
    runs("bash")
    stops("bash")
    posix("bash", ["bash", "--norc", "--noprofile", "-i"], 'PS1="> "; eval "$(cui init bash)"')
    tables("bash", ["bash", "--norc", "--noprofile", "-i"])


def fish():
    home = new_home("fish")
    try:
        source = "cui init fish | source; "
        got = script(["fish", "--no-config", "-c"], source + 'complete -C "cui tab"', home)
        check("fish: Tab finishes the command", got.startswith("table"), got[-300:])
        got = script(["fish", "--no-config", "-c"], source + 'complete -C "cui table --tit"', home)
        check("fish: Tab finishes an option", "--title" in got, got[-300:])
        got = script(["fish", "--no-config", "-c"], source + 'complete -C "cui table --style RoundedZ"', home)
        check("fish: Tab finishes a value", "RoundedZebra" in got, got[-300:])
        shell = plain_shell(home)
        try:
            # fish itself asks the terminal many things; one script for each question is simpler.
            common("fish", FishLines(shell))
        finally:
            shell.close()
    finally:
        shutil.rmtree(home, ignore_errors=True)
    fish_tables()


def fish_tables():
    """init --show and --keys in fish."""
    home = servers("fish")
    shell = plain_shell(home)
    try:
        outputs("fish", FishLines(shell, f" --show '{SHOWN}'"))
    finally:
        shell.close()
    shell = Terminal(["fish", "--no-config", "-i"], home)
    try:
        shell.send(f"function fish_prompt; printf '> '; end; cui init fish --keys --show '{SHOWN}' | source; echo rea''dy\r")
        shell.read("ready\n", 20)
        key("fish", shell, "Alt+T runs the line and shows its output", ["command servers ps\x1bt"], "> command servers ps | cui show\n" + TABLE)
        key("fish", shell, "Alt+T does not add the words again", ["command servers ps | cui show\x1bt"], "> command servers ps | cui show\n" + TABLE)
        key("fish", shell, "Alt+T is only Enter where no word can follow", ["echo one;\x1bt"], "> echo one;\none\n>")
        key("fish", shell, "Alt+T waits for the end of a text in quotes", ["echo 'one\x1bt", "two'\x1bt"], "> echo 'one\n  two' | cui show\none\ntwo\n>")
        shell.send("set -g fish_escape_delay_ms 4000\r")  # fish waits only 30 ms for the letter, docs/SHELLS.md says how it waits longer
        shell.pause(0.3)
        key("fish", shell, "Esc and then T is the same key", ["command servers ps", "\x1b", "t"], "> command servers ps | cui show\n" + TABLE)
        shell.ready()
        shell.send("clear; servers ask\r")
        shell.read("asking web\n", 10)
        shell.send("\x03")
        shell.read("came back", 5)
        check("fish: after Ctrl+C the last words of a program are shown", "2 sent, 2 came back\n" in shell.shown(), shell.shown())
        shell.ready()
        shell.send("set -g fish_escape_delay_ms 30; fish_vi_key_bindings; function fish_mode_prompt; end; cui init fish --keys | source; echo v''i\r")
        shell.read("vi\n> $", 10)
        key("fish", shell, "Alt+T works in the vi mode", ["command servers ps\x1bt"], "> command servers ps | cui show\n" + TABLE)
        key("fish", shell, "Alt+T works in the vi mode after Esc, and the next line is typed again", ["command servers ps", "\x1b", "\x1bt"], "> command servers ps | cui show\n" + TABLE)
        key("fish", shell, "Alt+T on an empty line is only Enter", ["  \x1bt"], ">\n>")
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


class FishLines:
    """Runs every line with "fish -c" and keeps functions for the next lines."""

    def __init__(self, shell, more=""):
        self.shell = shell
        self.before = f"cui init fish{more} | source; "

    def shown(self):
        return self.shell.shown()

    def run(self, line, keys=()):
        if line.startswith("function "):
            self.before += line + "; "
            return "", "0"
        quoted = (self.before + line + "; exit $status").replace("'", "'\\''")
        return self.shell.run(f"fish --no-config -c '{quoted}'", keys=keys)


def pwsh():
    home = new_home("pwsh")
    words = ["pwsh", "-NoProfile", "-NonInteractive", "-Command"]
    load = "$ErrorActionPreference = 'Stop'; cui init powershell | Out-String | Invoke-Expression; "
    try:
        def matches(line):
            return script(words, load + f"([System.Management.Automation.CommandCompletion]::CompleteInput('{line}', {len(line)}, $null)).CompletionMatches.CompletionText", home)

        got = matches("cui tab")
        check("pwsh: Tab finishes the command", "table" in got.split(), got[-300:])
        got = matches("cui table --tit")
        check("pwsh: Tab finishes an option", "--title" in got.split(), got[-300:])
        got = matches("cui table --style RoundedZ")
        check("pwsh: Tab finishes a value", "RoundedZebra" in got.split(), got[-300:])
        got = script(words, load + "[pscustomobject]@{Name='api';Load=41.5}, [pscustomobject]@{Name='dbé';Load=77} | Show-UITable -Style Rounded", home)
        check("pwsh: objects become a table", re.search(r"│ dbé  │ +77(\.0)? │", got) and "Load" in got, got[-300:])
        got = script(words, load + "[pscustomobject]@{Name='api';Load=41.5} | Show-UIChart Name Load", home)
        check("pwsh: objects become a chart", "api █" in got, got[-300:])
        got = script(words, load + "'one','two' | Show-UIPane -Title Hi; Write-UI 'Deploy <bold>done</>'", home)
        check("pwsh: frames and text", "╭─ Hi" in got and "│ two" in got and "Deploy done" in got, got[-300:])
        got = script(words, load + "$x = Invoke-UI 'Load' { 40 + 2 }; \"value $x\"", home)
        check("pwsh: a script block behind a spinner gives its output", "value 42" in got and "✓ Load" in got, got[-300:])
        got = script(words, load + "Invoke-UI 'Load' { sh -c 'exit 3' }; \"code $LASTEXITCODE\"", home)
        check("pwsh: a program that fails behind a spinner is red", "code 3" in got and "✗ Load" in got, got[-300:])

        shell = plain_shell(home)
        try:
            line = load.replace("$", "\\$") + "\\$i = [pscustomobject]@{Name='one';N=1}, [pscustomobject]@{Name='two';N=2} | Select-UI Name; \\\"n=\\$(\\$i.N * 10)\\\""
            got, _ = shell.run(f'pwsh -NoProfile -Command "{line}"', limit=30, keys=[("two", "\x1b[B\r")])
            check("pwsh: Select-UI gives the same object back", "n=20" in got, got[-300:])
            line = load.replace("$", "\\$") + "\\$n = Read-UI Name; \\\"got <\\$n>\\\"; Confirm-UI Sure"
            got, _ = shell.run(f'pwsh -NoProfile -Command "{line}"', limit=30, keys=[("Name", "Ann É\r"), ("Sure", "y")])
            check("pwsh: Read-UI and Confirm-UI", "got <Ann É>" in got and "True" in got, got[-300:])
            line = load.replace("$", "\\$") + "\\$PSNativeCommandUseErrorActionPreference = \\$true; \\\"it is \\$(Confirm-UI Sure)\\\""
            got, _ = shell.run(f'pwsh -NoProfile -Command "{line}"', limit=30, keys=[("Sure", "n")])
            check("pwsh: a no is an answer and no error, also in a script that stops at errors", "it is False" in got, got[-300:])
        finally:
            shell.close()
    finally:
        shutil.rmtree(home, ignore_errors=True)
    pwsh_tables(words, load)


def pwsh_tables(words, load):
    """Show-UI, and init --show and --keys in PowerShell, where Enter and Alt+T write the rest of the line."""
    home = servers("pwsh")
    with open(f"{home}/a.txt", "w") as file:
        file.write("hello")
    try:
        got = script(words, load + "[pscustomobject]@{Name='api';Load=41.5}, [pscustomobject]@{Name='dbé';Load=77} | Show-UI", home)
        check("pwsh: Show-UI makes a table of objects", re.search(r"dbé +77", got) and "Load" in got, got[-300:])
        got = script(words, load + "'one   two', '', 'three é' | Show-UI", home)
        check("pwsh: Show-UI leaves a text as it is", got == "one   two\n\nthree é\n", repr(got[-300:]))
        # The list, and what comes behind the line. Without a list it is the key Alt+T, which works for every command.
        both, names = "'sh -c', 'Get-Item'", {" | cui show": "cui show", " | Show-UI": "Show-UI", "": "nothing"}
        cases = (("sh -c ''echo a''", both, " | cui show"), ("Get-Item a.txt", both, " | Show-UI"), ("get-item -Path a.txt", both, " | Show-UI"),
                 ("Get-ItemProperty a.txt", both, ""), ("sh a.txt", both, ""), ("Get-Item a.txt; ls", both, ""), ("Get-Item a.txt | Out-Null", both, ""),
                 ("Get-Item a.txt > b.txt", both, ""), ("$x = Get-Item a.txt", both, ""), ("if (1) { Get-Item a.txt }", both, ""), ("Get-Item a.txt &", both, ""),
                 ("Get-Item (", both, ""), ("", both, ""), ("", "$null", ""), ("1 + 2", "$null", ""), ("cui show a.csv", "$null", ""), ("Get-Item a.txt | Show-UI", "$null", ""),
                 ("Get-Item a.txt | Sort-Object Name", "$null", " | Show-UI"), ("Get-Item a.txt | sh -c cat", "$null", " | cui show"))
        got = script(words, load + "".join(f"$more = Get-CuiShow '{line}' {commands}; \"<$more>\"; " for line, commands, _ in cases), home).splitlines()
        for (line, commands, more), found in zip(cases, got + ["nothing at all"] * (len(cases) - len(got))):
            check(f"pwsh: {names[more]} comes behind \"{line}\"{'' if commands == both else ' for Alt+T'}", found == f"<{more}>", found[-300:])
        shell = Terminal(["pwsh", "-NoProfile", "-NoLogo"], home)
        try:
            shell.ready(".*>", 40)  # the name of the folder can need more than one row
            shell.send("function prompt { '> ' }; function pods { servers ps }; cui init powershell --keys --show 'servers ps,servers up,Get-Item,pods' | Out-String | Invoke-Expression; 'rea' + 'dy'\r")
            shell.read("ready\n", 40)
            key("pwsh", shell, "Enter shows the output of a command from --show", ["servers ps\r"], "> servers ps | cui show\n" + TABLE)
            key("pwsh", shell, "Enter shows the text of a function too", ["pods\r"], "> pods | Show-UI\n" + TABLE)
            key("pwsh", shell, "Alt+T shows the output of every command", ["servers group ps\x1bt"], "> servers group ps | cui show\n" + TABLE)
            key("pwsh", shell, "Esc and then T is the same key", ["servers group ps", "\x1b", "t"], "> servers group ps | cui show\n" + TABLE)
            key("pwsh", shell, "Alt+T is only Enter where no word can follow", ["Write-Output one;\x1bt"], "> Write-Output one;\none\n>")
            key("pwsh", shell, "Alt+T waits for the end of a text in quotes", ["Write-Output 'one\x1bt", "two'\x1bt"], "> Write-Output 'one\n>> two' | Show-UI\none\ntwo\n>")
            shell.clear()
            shell.send("Get-ChildItem | Select-UI | ForEach-Object { 'chosen: ' + $_.GetType().Name + ' ' + $_.Name }\r")
            shell.read("❯", 10)
            shell.wait_for_keys()
            files = shell.shown()
            check("pwsh: Select-UI shows the names of files first, one below the other", re.search(r"\n❯ bin +[drwx-]+ .*\n(  .*\n)*  a\.txt +[drwx-]+ ", files), files)
            shell.send("a.txt\r")
            shell.read("chosen: [^\n]*\n", 8)
            check("pwsh: Select-UI gives the file itself", "\nchosen: FileInfo a.txt\n" in shell.shown(), shell.shown())
            shell.ready()
            shell.send("servers up -- a,b\r")
            shell.read("<a,b>\n", 8)
            check("pwsh: a program gets its words as they are", "pipe: <up> <--> <a,b>\n" in shell.shown(), shell.shown())
            shell.ready()
            shell.send("Get-Item a.txt\r")
            shell.read("─\n[^\n]*a.txt", 8)
            check("pwsh: Enter shows objects as a table", re.search(r"> Get-Item a.txt \| Show-UI\n[^\n]*Name[^\n]*\n─+\n[^\n]*a.txt", shell.shown()), shell.shown())
            shell.ready()
            shell.send("Set-PSReadLineOption -EditMode Vi; cui init powershell --keys --show 'servers ps' | Out-String | Invoke-Expression; 'v' + 'i'\r")
            shell.read(r"vi\n> $", 10)
            key("pwsh", shell, "Enter shows the output in the vi mode", ["servers ps\r"], "> servers ps | cui show\n" + TABLE)
            key("pwsh", shell, "Enter shows the output in the vi mode after Esc, and the next line is typed again", ["servers ps", "\x1b", "\r"], "> servers ps | cui show\n" + TABLE)
            key("pwsh", shell, "Alt+T works in the vi mode", ["servers group ps\x1bt"], "> servers group ps | cui show\n" + TABLE)
        finally:
            shell.close()
    finally:
        shutil.rmtree(home, ignore_errors=True)


def objects():
    """What the functions for PowerShell make of files, processes, hash tables and other objects. The checks are in objects.ps1, so they run on Windows too."""
    home = new_home("objects")
    try:
        got = script(["pwsh", "-NoProfile", "-NonInteractive", "-File"], os.path.join(os.path.dirname(os.path.abspath(__file__)), "objects.ps1"), home, limit=120)
        parts = re.split(r"^  \[(PASS|FAIL)\] ", got, flags=re.M)
        for state, text in zip(parts[1::2], parts[2::2]):
            name, _, detail = text.partition("\n")
            check(f"pwsh: {name}", state == "PASS", detail)
        check("pwsh: the checks of objects.ps1 came to their end", re.search(r"^objects: \d+ failed$", got, re.M), got[-600:])
    finally:
        shutil.rmtree(home, ignore_errors=True)


def ends(line, limit=20):
    """Runs a line in sh without a terminal. Returns its output and code, or None when it did not end by itself."""
    env = dict(os.environ, PATH=os.path.dirname(CUI) + ":" + os.environ["PATH"])
    process = subprocess.Popen(["sh", "-c", line], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, env=env, start_new_session=True)
    try:
        out, _ = process.communicate(timeout=limit)
        return out, process.returncode
    except subprocess.TimeoutExpired:
        return None
    finally:
        try:  # what still runs in the pipe would run for ever
            os.killpg(process.pid, signal.SIGKILL)
        except (ProcessLookupError, PermissionError):  # it ended just now, macOS says "not permitted" then
            pass
        process.wait()


def pipes():
    """What passes lines on ends when nobody reads them any more, as every command of a pipe does."""
    # "wait" sees the end of cui itself: the pipe of the check stays open as long as something runs.
    got = ends("yes | cui progress Work | head -2")
    check("pipe: progress ends when nobody reads its lines", got == ("y\ny\n", 0), str(got))
    got = ends("cui spin Work -- yes | head -2")
    check("pipe: spin ends when nobody reads the output", got == ("y\ny\n", 0), str(got))
    got = ends("printf 'a\\nb' | cui progress Work --total 2")
    check("pipe: progress passes the text on as it is", got == ("a\nb", 0), str(got))
    began = time.time()
    got = ends("seq 1 999999 | cui progress Work --total 999999 | tail -1")
    check("pipe: progress is fast with many lines", got == ("999999\n", 0) and time.time() - began < 6, f"{got} {time.time() - began:.1f} s")
    got = ends("true | cui spin Work --wait")
    check("pipe: spin --wait without a code is a failure", got == ("", 1), str(got))
    got = ends("seq 1 20000 | cui progress Work | tail -1")
    check("pipe: progress passes every line on", got == ("20000\n", 0), str(got))
    # Every question of a script is another program, and each one takes only its own line.
    got = ends("printf 'Ann\\nyes\\nLeeds\\nthe rest\\n' | { cui ask Name; cui confirm Sure && cui ask City; cat; }")
    check("pipe: every question takes one line of the answers", got == ("Ann\nLeeds\nthe rest\n", 0), str(got))
    got = ends("printf 'name,load\\napi,41\\nworker,12,\\n' | cui table 2>&1 >/dev/null")
    check("pipe: a line of a CSV that does not fit is said on the error stream", got == ("! Line 3 has 3 values, the head has 2\n", 0), str(got))
    got = ends("cui table Name,Load api,41 worker 2>&1 >/dev/null")
    check("pipe: rows that a script gives as words can be short", got == ("", 0), str(got))
    began = time.time()
    got = ends("cui countdown 700ms Work 2>&1 && echo it goes on")
    check("pipe: a countdown is one line, and it waits", got == ("▸ Work  0.7 s\nit goes on\n", 0) and time.time() - began >= 0.7, str(got))
    # A pipe can be set so that it does not wait for its reader. Nothing may be lost then.
    got = ends("{ python3 -c 'import os; os.set_blocking(1, False)'; seq 1 50000 | cui progress Work; } | { sleep 1; tail -1; }")
    check("pipe: progress waits for a slow reader", got == ("50000\n", 0), str(got))
    got = ends("f=$(mktemp); { echo one; seq 1 3 | cui progress Work; cui spin Work -- echo two; echo three; } > $f; cat $f; rm $f")
    check("pipe: lines go into a file in their order", got == ("one\n1\n2\n3\ntwo\nthree\n", 0), str(got))


def asks():
    """The questions of a script in sh: they are on the screen, and only the answer goes into the variable or the pipe."""
    down, enter, escape = "\x1b[B", "\r", "\x1b"
    home = new_home("asks")
    for name in ("one.md", "two.md"):
        open(f"{home}/projects/{name}", "w").close()
    shell = plain_shell(home)
    try:
        rows = "printf 'name,cpu\\napi,41\\ndb,77\\n'"

        def answers(name, line, wanted, keys):
            got, code = shell.run(line, keys=keys)
            check(f"sh: {name}", wanted in got.split("MARK")[-2 if got.count("MARK") > 1 else 0] and code == "0", f"{code} {got[-400:]}")

        answers("a row of a table goes on with tabs", f"{rows} | cui pick | cut -f2 | sed 's/^/cpu is /'", "cpu is 77", [("api", down + enter)])
        answers("columns make a text and a value", f"x=$({rows} | cui select --columns name --take cpu); echo \"got <$x>\"", "got <77>", [("db", down + enter)])
        answers("a day in a variable", "x=$(cui date Day --default 2026-12-24); echo \"got <$x>\"", "got <2026-12-25>", [("Day", "\x1b[C" + enter)])
        answers("a file in a variable", "x=$(cui file projects); echo \"got <$x>\"", "projects/two.md>", [("two", "two" + enter)])
        answers("a long text begins with the pipe", "echo first | cui write Text | sed 's/^/got /'", "got first line", [("first", " line\x04")])
        answers("the answers of a form are safe for eval", "x=$(cui form New name docker=on) && eval \"$x\"; echo \"got <$name> $docker\"", "got <it's; $(ls) `ls`> true",
                [("Name", "it's; $(ls) `ls`" + enter), ("Docker", enter), ("Submit", enter)])
        got, code = shell.run("cui confirm 'Deploy now?' && echo yes", keys=[("Deploy now", "y")])
        check("sh: the line of a yes stays", "\n✓ Deploy now?  Yes\nyes\n" in shell.shown(), shell.shown())
        got, code = shell.run("x=$(cui form New name) || echo \"stopped with $?, got <$x>\"", keys=[("Name", "Ann" + escape)])
        check("sh: Esc in a form gives nothing", "stopped with 130, got <>" in got, got[-300:])
        answers("--plain takes the answer from the keyboard and the items from the pipe", "x=$(printf 'one\\ntwo\\n' | cui select --plain); echo \"got <$x>\"", "got <two>", [("2. two", "2" + enter)])
        answers("an example is a line to copy", "x=$(cui examples); echo \"got <$x>\"", "got <cui rule Tests>", [("search", "rule" + enter)])
        got, code = shell.run("stty -a | grep -c ' -echo '")
        check("sh: the terminal is as before", "\n0\n" in got, got[-300:])
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


def shows():
    """What moves or stays on the screen. "read" in the pipe waits for a key, so the text before it has to come at once."""
    end, up = "\x1b[F", "\x1b[A"
    home = new_home("shows")
    shell = plain_shell(home)
    try:
        shell.run("stty -echo")  # the terminal itself does not write the keys for "read"
        got, code = shell.run("{ echo one; read x < /dev/tty; echo $x; } | cui highlight", keys=[("one", "two\r")])
        check("sh: highlight shows a line as soon as it comes", code == "0" and "one\ntwo\n" in got, got[-300:])
        got, code = shell.run("{ printf '# Title\\n\\nSome **bo'; read x < /dev/tty; printf 'ld** text'; } | cui markdown", keys=[("Some", "\r")])
        check("sh: markdown shows what is there", code == "0" and "Some bold text" in shell.shown(), shell.shown())
        shell.run("stty echo")
        got, code = shell.run("seq 1 90 | sed 's/^/line /' | cui pager --search 'line 50'", keys=[("line 50", "q")])
        check("sh: pager reads the pipe and the keys", code == "0" and "line 50" in got, got[-300:])
        # The file grows while somebody looks at it.
        shell.run("seq 1 90 > app.log")
        got, code = shell.run("(sleep 1; echo news >> app.log) & cui pager app.log --follow", keys=[("90", ""), ("news", up), ("End follows again", end), ("follows", "q")])
        check("sh: pager follows a file, waits, and goes on", code == "0", got[-600:])
        got, code = shell.run("(seq 1 90; sleep 1; echo news; sleep 1) | cui pager --follow", keys=[("90", ""), ("news", "q")])
        check("sh: pager follows a pipe while nobody presses a key", code == "0" and "news" in got, got[-600:])
        got, code = shell.run("(trap : INT; seq 1 90 | cui pager --follow; echo it ended)", keys=[("90", "\x03")])
        check("sh: Ctrl+C ends a pager that follows", "it ended" in got, got[-600:])
        got, code = shell.run("cui spin Build --lines -- sh -c 'echo line one; echo line two; exit 3'")
        check("sh: spin shows the lines, and all of them once after a failure", code == "3" and shell.shown().count("line one") == 1 + shell.shown().count("echo line one"), shell.shown())
        shell.run("clear")
        # The command waits until all of them were seen. Nobody knows how many a busy computer draws in a second.
        icons = ["🌍", "Up(?!load)", r"\+"]
        got, code = shell.run("cui spin Upload --icons 🌍,Up,+ --interval 100 -- sh -c 'read x'", limit=30, keys=[(r"read x'.*\n", ""), *((icon, "") for icon in icons), ("", "\r")])
        check("sh: spin shows your own icons, one after the other", code == "0" and all(re.search(icon, got.split("read x'", 1)[-1]) for icon in icons)
              and re.search(r"\n✓  Upload  [\d.]+ s\n", shell.shown()), got + shell.shown())
        shell.run("clear")
        got, code = shell.run("cui spin Order -- sh -c 'for i in 1 2 3 4 5 6; do echo out $i; echo err $i >&2; done; exit 3'")
        check("sh: both streams of a command stay in their order", "".join(f"out {i}\nerr {i}\n" for i in range(1, 7)) in shell.shown(), shell.shown())
        for what, ready, line in (("spin", "Work  begun", "cui spin Work -- sh -c 'echo begun; read x; test $x = abc'"),
                                 ("progress", "1 of 2", "{ echo 1; read x < /dev/tty; echo 2; } | cui progress Work --total 2")):
            shell.run("clear")
            got, code = shell.run(line, keys=[(ready, "abc\r")])
            check(f"sh: Enter does not break the picture of {what}, and the command gets the line", code == "0" and len(re.findall("Work", shell.shown().split(line)[-1])) == 1
                  and re.search(r"\n✓ Work .*\nMARK", shell.shown()), shell.shown())
        got, code = shell.run("stty -a | grep -c ' -echo '")
        check("sh: after a spinner the terminal shows typed keys again", "\n0\n" in got, got[-300:])
        got, code = shell.run("printf 'c\\nb\\na\\n' | cui together Work -- sh -c 'echo \"$1 is ready\"' sh | cat")
        check("sh: together gives the output in the order of the items", code == "0" and "c is ready\nb is ready\na is ready\n" in got, got[-400:])
        got, code = shell.run("printf 'c\\nb\\n' | cui together Work -- sh -c '[ $1 = c ] || { echo no luck >&2; exit 4; }' sh")
        check("sh: together says what failed", code == "1" and re.search(r"✗ +b +no luck", shell.shown()), shell.shown())
        got, code = shell.run("echo x | cui terminal width | cat")
        check("sh: the width is right when only the error stream is a terminal", "\n100\n" in got, got[-300:])
        got, code = shell.run("COLUMNS=200 cui terminal width | cat; COLUMNS=200 cui terminal width")
        check("sh: COLUMNS says how wide a pipe is, and a window has its own width", "\n200\n100\n" in got, got[-300:])
        got, code = shell.run("echo from the pipe | cui spin Work --plain -- cat | cat")
        check("sh: the command behind a spinner reads the pipe, also with --plain", "\nfrom the pipe\n" in got, got[-300:])
        shell.run("clear")
        got, code = shell.run("cui countdown 1.2s Work --style Boxes && echo it goes on")
        check("sh: a countdown waits, leaves nothing and goes on", code == "0" and "╭────╮" in got and "sec" in got and "╭" not in shell.shown() and "\nit goes on\n" in shell.shown(), shell.shown())
        shell.run("cui copy hello")
        check("sh: copy speaks to the terminal", "\x1b]52;c;aGVsbG8=" in shell.text, shell.text[-300:])
        # In ( ), because the old bash of macOS sometimes writes "child setpgid: Operation not permitted" between two programs of a loop.
        got, code = shell.run("(for word in start ok end; do cui guide $word \"This is $word\"; done)")
        check("sh: the lines of a guide fit together", "╭ This is start\n│ ✓ This is ok\n│\n╰ This is end" in shell.shown(), shell.shown())
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


def page():
    """The complete scripts of docs/SHELLS.md, with the keys of a user."""
    down, enter = "\x1b[B", "\r"
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs", "SHELLS.md"), encoding="utf-8") as file:
        scripts = {text.split("\n")[1][2:]: text for text in re.findall(r"```sh\n(#!/bin/sh\n.*?)```", file.read(), re.S)}
    check("page: has three scripts", sorted(scripts) == ["branch", "deploy", "project"], str(sorted(scripts)))
    home = new_home("page")
    scripts["test.sh"] = "#!/bin/sh\necho tested\n"
    scripts["upload.sh"] = "#!/bin/sh\necho \"to $1\"; touch uploaded\n"
    for name, text in scripts.items():
        with open(f"{home}/{name}", "w") as file:
            file.write(text)
        os.chmod(f"{home}/{name}", 0o755)
    shell = plain_shell(home)
    try:
        got, code = shell.run("./deploy", keys=[("Where to", down + enter), ("Change the real page", "production" + enter)])
        check("page: deploy", code == "0" and "╰ Deployed to production" in shell.shown() and os.path.exists(f"{home}/uploaded"), shell.shown())
        got, code = shell.run("./deploy", keys=[("Where to", "\x1b")])
        check("page: deploy can be cancelled", code == "1" and "Nothing has changed" in got, got[-300:])
        shell.run("git init --quiet . && git -c user.name=a -c user.email=a@example.com commit --quiet --allow-empty -m one && git branch --quiet login")
        got, code = shell.run("./branch", keys=[("login", "login" + enter)])
        check("page: branch goes to a branch", code == "0" and "You are on login" in got, got[-300:])
        got, code = shell.run("./branch && git branch --show-current", keys=[("login", "idea" + enter)])
        check("page: branch makes a new one", code == "0" and "\nidea\n" in got, got[-300:])
        got, code = shell.run("./project", keys=[("Name", "My shop" + enter), ("Kind", down + enter), ("Port", enter), ("Git", enter), ("Submit", enter)])
        made = open(f"{home}/My shop/README.md").read() if os.path.exists(f"{home}/My shop/README.md") else ""
        check("page: project", code == "0" and made == "# My shop\n\nA api on port 8080.\n" and os.path.exists(f"{home}/My shop/.git"), f"{made} {shell.shown()}")
    finally:
        shell.close()
        shutil.rmtree(home, ignore_errors=True)


def lives(file):
    """True while the program runs that has written its number into this file."""
    try:
        with open(file, encoding="utf-8") as text:
            os.kill(int(text.read()), 0)
        return True
    except (OSError, ValueError):  # it is over, or it has never come so far
        return False


def spins():
    """Ctrl+C while a command still begins. Here that takes some seconds: cui looks for the command in a folder that is a link to itself."""
    def pressed(found):
        """The screen after Ctrl+C, how long it took, and whether the command goes on. found: the folder is a real one a moment later, so the command begins."""
        os.symlink("./" * 500 + "l", home + "/l")
        # The shell stays at the end, or the system would end a command that goes on alone.
        shell = Shell(["sh", "-c", f"trap : INT; PATH={'l:' * 50000}$PATH; $HOME/bin/cui spin Deploy -- work; echo it ended; sleep 4"], home)
        try:
            shell.read(" {100}", 20)  # cui begins with a line of its own, and then it looks for the command
            shell.read("no such text", 0.5)
            shell.send("\x03")
            began = time.time()
            shell.read("no such text", 0.05)
            if found:
                os.symlink("bin", home + "/real")
                os.replace(home + "/real", home + "/l")
            while "it ended" not in shell.shown() and time.time() - began < 20:
                shell.read("no such text", 0.05)
            took = time.time() - began
            shell.read("no such text", 0.3)
            while lives(home + "/number") and time.time() - began < took + 1.5:
                shell.read("no such text", 0.05)
            return shell.shown().strip(), took, lives(home + "/number")
        finally:
            shell.close()
            os.remove(home + "/l")

    home = new_home("spin")
    try:
        with open(home + "/bin/work", "w", encoding="utf-8") as file:
            file.write("#!/bin/sh\necho $$ > number\nexec /bin/sleep 20\n")
        os.chmod(home + "/bin/work", 0o755)
        shown, _, alone = pressed(found=True)
        check("spin: Ctrl+C while a command begins ends the command too", "it ended" in shown and not alone, shown)
        check("spin: and the last line says that it was cancelled", re.fullmatch(r"(\^C\s*)?✗ Deploy  cancelled  [\d.]+ m?s\s+it ended", shown), shown)
        shown, took, alone = pressed(found=False)
        check("spin: Ctrl+C ends cui although the start of the command hangs", "it ended" in shown and ("cancelled" not in shown or took < 3.5) and not alone, f"{took:.1f} s {shown}")
    finally:
        shutil.rmtree(home, ignore_errors=True)


def install():
    """The script that installs cui, with a small program instead of the real one."""
    home = os.path.realpath(tempfile.mkdtemp(prefix="cui-install-"))
    try:
        source = os.path.join(home, "from")
        os.makedirs(source)
        with open(f"{source}/cui", "w") as file:
            file.write('#!/bin/sh\n[ "$1" = --version ] && echo 1.2.3 || echo "ok: $2"\n')
        os.chmod(f"{source}/cui", 0o755)
        system = "osx" if sys.platform == "darwin" else "linux"
        sums = ""
        for name in (f"cui-{system}-arm64.tar.gz", f"cui-{system}-x64.tar.gz"):
            subprocess.run(["tar", "-czf", f"{source}/{name}", "-C", source, "cui"], check=True)
            with open(f"{source}/{name}", "rb") as file:
                sums += f"{hashlib.sha256(file.read()).hexdigest()}  {name}\n"
        with open(f"{source}/checksums.txt", "w") as file:
            file.write(sums)
        script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "tools", "install.sh")

        def run(sh, **more):
            env = {"PATH": os.environ["PATH"], "HOME": home, "CUI_FROM": "file://" + source, **more}
            r = subprocess.run([sh, script], capture_output=True, text=True, timeout=60, env=env, stdin=subprocess.DEVNULL)
            return r.returncode, r.stdout + r.stderr

        for sh in filter(shutil.which, ("sh", "dash", "bash")):
            # In a container there is no SHELL: "RUN curl … | sh" must not stop there.
            code, got = run(sh)
            check(f"install with {sh}: works without SHELL", code == 0 and f"ok: cui 1.2.3 is in {home}/.local/bin" in got, f"{code} {got}")
            for shell, file in (("/bin/zsh", ".zshrc"), ("/usr/bin/fish", "config.fish"), ("/bin/bash", ".bashrc")):
                code, got = run(sh, SHELL=shell, CUI_DIR=f"{home}/own folder")
                check(f"install with {sh}: says what to do in {shell}", code == 0 and file in got and os.path.exists(f"{home}/own folder/cui"), f"{code} {got}")
        os.makedirs(f"{home}/alpine")
        for name, line in (("ldd", 'echo "musl libc (x86_64)" >&2; exit 1'), ("uname", '[ "$1" = -m ] && echo x86_64 || echo Linux')):
            with open(f"{home}/alpine/{name}", "w") as file:
                file.write(f"#!/bin/sh\n{line}\n")
            os.chmod(f"{home}/alpine/{name}", 0o755)
        code, got = run("sh", CUI_DIR=f"{home}/musl", PATH=f"{home}/alpine:{os.environ['PATH']}")
        check("install: a Linux without a program for it gets nothing and is told so", code == 1 and "musl" in got and not os.path.exists(f"{home}/musl"), f"{code} {got}")
        with open(f"{source}/checksums.txt", "w") as file:
            file.write(re.sub("[0-9a-f]{64}", "0" * 64, sums))
        code, got = run("sh", CUI_DIR=f"{home}/other")
        check("install: a wrong checksum installs nothing", code == 1 and "damaged" in got and not os.path.exists(f"{home}/other/cui"), f"{code} {got}")
    finally:
        shutil.rmtree(home, ignore_errors=True)


def guarded(name, work):
    try:
        work()
    except Exception as error:  # a crash of the check is a failure, never a silent end
        check(f"{name}: the check itself", False, repr(error))


# The hook starts this in the background, and there the shell switches Ctrl+C off for everything below it.
signal.signal(signal.SIGINT, signal.default_int_handler)
todo = [("pipe", pipes), ("spin", spins), ("install", install), ("asks", asks), ("shows", shows), ("show", show), ("page", page)]
for name, work in [("zsh", zsh), ("bash", bash), ("fish", fish), ("pwsh", pwsh)]:
    if shutil.which(name):
        todo.append((name, work))
    elif name in NEED:
        check(f"{name} is installed", False)
    else:
        print(f"  [skip] {name} is not installed")
if shutil.which("pwsh"):
    todo.append(("objects", objects))
only = options.only.split(",") if options.only else [name for name, _ in todo]
with concurrent.futures.ThreadPoolExecutor() as pool:
    list(pool.map(lambda job: guarded(*job), [job for job in todo if job[0] in only]))

for name, ok, detail in results:
    print(f"  [{'PASS' if ok else 'FAIL'}] {name}")
    if not ok:  # row by row, because tools/check.sh cuts long ones
        print("\n".join("        " + repr(row) for row in str(detail).rstrip().split("\n")))
failed = sum(not ok for _, ok, _ in results)
print(f"== shells: {len(results) - failed} passed, {failed} failed ==")
sys.exit(1 if failed or not results else 0)
