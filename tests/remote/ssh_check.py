#!/usr/bin/env python3
"""A program through SSH, with the settings from docs/GUIDE.md and with the real programs ssh and sshd.

usage: python3 tests/remote/ssh_check.py [word of a name ...] [--show]     build the solution first (Release)

The server runs on 127.0.0.1 as this user. Its keys are made for it in a temporary folder and go with it: Ann may come in, Evan is a
stranger. From the settings only the name of the user, the path of the program and the seconds of ClientAliveInterval are other ones here, and
the server has an editor that must never run.
Without sshd nothing is tried, on a build server that is a mistake.
"""
import json, multiprocessing, os, pwd, re, select, shutil, signal, socket, subprocess, sys, tempfile, threading, time

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
ONLY = [word for word in sys.argv[1:] if not word.startswith("-")]
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "."]  # the checks below read a folder when they are loaded
sys.path.insert(0, os.path.join(HERE, "..", "docs"))
import check_programs as cp  # noqa: E402
from check_programs import cd, rc  # noqa: E402

GUIDE = os.path.join(cd.ROOT, "docs", "GUIDE.md")
SSHD = shutil.which("sshd", path=os.pathsep.join(["/usr/sbin", "/usr/local/sbin", "/sbin", os.environ.get("PATH", "")]))
ME = pwd.getpwuid(os.getuid()).pw_name
PROGRAM = '''#:package Consolette@*
using Consolette;

// Every run leaves a file with its number and its words, so the check knows who runs.
File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, $"run-{Environment.ProcessId}"), args);

return UI.App("shop", "Looks after a small shop")
    .Json()
    .Do(Window)
    .Command("window", "The same, with words", c => c.Arguments<string>("words", "Some words").Do(_ => Window()))
    .Command("list", "Shows all items", c => c.Do(() => UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]])))
    .Command("ask", "Asks for a name", c => c.Do(() => UI.Ok($"Hello {UI.Ask("Your name?")}")))
    .Command("words", "Writes its words", c => c.Arguments<string>("words", "Some words").Do(words =>
    {
        foreach (string word in words) Console.WriteLine($"[{word}]");
        return words.Length;
    }))
    .Command("work", "Works without an end", c => c.Arguments<string>("words", "Some words").Do(_ =>
    {
        while (true)
        {
            Console.WriteLine("works");
            Thread.Sleep(200);
        }
    }))
    .Run(args);

static void Window()
{
    Item[] items = [new("Apple", 3), new("Pear", 12), new("Plum", 40)];
    UI.FullScreen(new DataGrid<Item>("Items", items).OnClick(item => UI.Toast($"{item.Name} was clicked")), keys => keys
        .Mouse()
        .On("c", "copy", () => UI.Copy("7F3A-22-KLM"))
        .On("n", "name", () => UI.Toast($"Hello {UI.Ask("Your name?")}"))
        .On("t", "text", () => UI.Toast($"{new TextArea("Notes").Ask().Length} letters")));
}

record Item(string Name, int Stock);
'''


def settings(program, editor):
    """The lines of the guide, for this user and the program of the check."""
    with open(GUIDE, encoding="utf-8") as guide:
        block = re.search(r"^```sshconfig\n(Match User shop\n.*?)^```", guide.read(), re.M | re.S)
    if not block:
        sys.exit("ssh check: docs/GUIDE.md has no settings that begin with 'Match User shop'")
    lines = block.group(1)
    for old, new in (("Match User shop", f"Match User {ME}"), ("/usr/local/bin/shop", program), ("ClientAliveInterval 30", "ClientAliveInterval 1"),
                     ("SetEnv ", f"SetEnv EDITOR={editor} VISUAL={editor} ")):
        if lines.count(old) != 1:
            sys.exit(f"ssh check: the settings in docs/GUIDE.md do not say '{old}' exactly once")
        lines = lines.replace(old, new)
    return lines


class Server:
    """Starts sshd for every connection, as inetd does. So nothing of it is left when the check ends, also when somebody ends it by force."""

    def __init__(self, folder, program):
        self.folder, self.started = folder, []
        with open(self.path("editor"), "w", encoding="utf-8") as file:
            file.write('#!/bin/sh\ntouch "$0-ran"\n')
        os.chmod(self.path("editor"), 0o755)
        for name in ("host", "ann", "evan"):
            subprocess.run(["ssh-keygen", "-q", "-t", "ed25519", "-N", "", "-C", name, "-f", self.path(name)], check=True)
        with open(self.path("sshd_config"), "w", encoding="utf-8") as file:
            file.write(f"HostKey {self.path('host')}\nAuthorizedKeysFile {self.path('ann.pub')}\nPidFile none\nStrictModes no\nUsePAM no\n\n{settings(program, self.path('editor'))}")
        tried = subprocess.run([SSHD, "-t", "-f", self.path("sshd_config")], stdin=subprocess.DEVNULL, capture_output=True, text=True)
        if tried.returncode:
            sys.exit("ssh check: sshd does not take the settings of docs/GUIDE.md\n" + tried.stdout + tried.stderr)
        self.door = socket.create_server(("127.0.0.1", 0), backlog=100)
        self.port = self.door.getsockname()[1]
        with open(self.path("host.pub"), encoding="utf-8") as key, open(self.path("known"), "w", encoding="utf-8") as known:
            known.write(f"[127.0.0.1]:{self.port} {key.read()}")
        threading.Thread(target=self.opens, daemon=True).start()

    def opens(self):
        with open(self.path("log"), "a", encoding="utf-8") as log:
            while True:
                try:
                    visitor, _ = self.door.accept()
                except OSError:
                    return  # the door is closed
                with visitor:
                    self.started.append(subprocess.Popen([SSHD, "-i", "-e", "-f", self.path("sshd_config")], stdin=visitor, stdout=visitor, stderr=log))

    def path(self, name):
        return os.path.join(self.folder, name)

    def log(self):
        with open(self.path("log"), encoding="utf-8", errors="replace") as file:
            return file.read()[-2000:]

    def close(self):
        self.door.close()
        for one in self.started:
            one.terminate()
            one.wait(20)


class Visit:
    """What a case needs to come in: the way to the server, and a look at the programs that it has started."""

    def __init__(self, folder, port, program, world):
        self.folder, self.port, self.program, self.world, self.problems = folder, port, program, world, []

    def ssh(self, *words, who="ann", options=()):
        return ["ssh", "-F", "none", "-p", str(self.port), "-i", os.path.join(self.folder, who), "-o", "IdentitiesOnly=yes", "-o", "IdentityAgent=none", "-o", "BatchMode=yes",
                "-o", f"UserKnownHostsFile={self.folder}/known", "-o", "LogLevel=ERROR", *options, "127.0.0.1", *words]

    def check(self, good, why):
        if not good:
            self.problems.append(why)

    def says(self, *words, code=0, **more):
        """Runs a command without a terminal, gives what came back."""
        done = subprocess.run(self.ssh(*words, **more), stdin=subprocess.DEVNULL, capture_output=True, text=True, cwd=self.world, timeout=cd.PATIENCE)
        self.check(done.returncode == code, f"{' '.join(words)}: the exit code is {done.returncode} and not {code}: {(done.stdout + done.stderr)[:100]}")
        self.check("\x1b" not in done.stdout, f"{' '.join(words)}: writes signs for a terminal into a pipe")
        return done.stdout, done.stderr

    def runs(self, *words):
        """The numbers of all programs that were started with these words."""
        folder = os.path.dirname(self.program)
        for name in os.listdir(folder):
            if name.startswith("run-"):
                with open(os.path.join(folder, name), encoding="utf-8") as file:
                    if file.read().split() == list(words):
                        yield int(name[4:])

    def ended(self, *words):
        """Waits until none of these programs runs any more."""
        end = time.monotonic() + cd.PATIENCE
        while any(alive(number) for number in self.runs(*words)):
            if time.monotonic() > end:
                self.problems.append(f"the program {' '.join(words)} still runs")
                return
            time.sleep(.05)


def alive(number):
    try:
        os.kill(number, 0)
        return True
    except ProcessLookupError:
        return False


class Person(cp.Person):
    """Somebody in front of a terminal who types "ssh" and these words."""

    def __init__(self, visit, *words, size=(16, 72), options=("-t",), **more):
        self.case, self.problems, self.raw = visit, [], b""
        rc.Run.__init__(self, [*cp.IN_FRONT, *visit.ssh(*words, options=options, **more)], *size, need=None, limit=.1)
        feed = self.screen.feed

        def heard(data):
            self.raw += data
            feed(data)

        self.screen.feed = heard

    def click(self, text):
        self.sees(text)
        row = next(i for i, line in enumerate(self.lines()) if text in line)
        place = f"{self.lines()[row].index(text) + 1};{row + 1}"
        self.send(f"\x1b[<0;{place}M\x1b[<0;{place}m".encode())


# ------------------------------------------------------------------ the cases


def opens_a_window_with_keys_and_mouse(visit):
    with Person(visit) as ann:
        ann.sees("Apple +3", "Plum +40", "q close")
        ann.click("Pear")
        ann.sees("Pear was clicked")
        ann.keys("<Down>")
        ann.looks(lambda lines: re.search(rb"[34]8;2;\d+;\d+;\d+", ann.raw), "has only 256 colors")
        ann.keys("c")
        ann.copies("7F3A-22-KLM")
        ann.keys("q")
        ann.ends(0)


def follows_the_size_of_the_window(visit):
    with Person(visit) as ann:
        ann.sees("Apple", "q close")
        for rows, columns in ((9, 40), (22, 100), (16, 72)):
            ann.resize(rows, columns)
            ann.looks(lambda lines: "q close" in lines[-1] and len(lines[-1]) > columns - 3 and "Items" in lines[0], f"does not fill a window of {columns}x{rows}")
        ann.keys("q")
        ann.ends(0)


def asks_in_the_window_and_without_it(visit):
    with Person(visit) as ann:
        ann.sees("Apple")
        ann.keys("n")
        ann.sees(r"Your name\?")
        ann.keys("Ann Šarić<Enter>")
        ann.sees("Hello Ann Šarić")
        ann.keys("q")
        ann.ends(0)
    with Person(visit, "ask") as ann:
        ann.sees(r"Your name\?")
        ann.keys("Ann<Enter>")
        ann.ends(0)
        ann.sees(r"✓ Hello Ann")
    with Person(visit, "ask") as ann:
        ann.sees(r"Your name\?")
        ann.keys("<CtrlC>")
        ann.ends(130)


def opens_no_editor(visit):
    """In an editor somebody could start a shell. This server has one for everybody, as many have in /etc/environment."""
    with Person(visit) as ann:
        ann.sees("Apple")
        ann.keys("t")
        ann.sees("Notes", without=["editor"])
        ann.send(b"\x0f")  # Ctrl+O
        ann.keys("abc")
        ann.sees("abc")
    visit.check(not os.path.exists(os.path.join(visit.folder, "editor-ran")), "Ctrl+O has opened the editor of the server")


def writes_data_and_an_exit_code(visit):
    data, errors = visit.says("list", "--json")
    visit.check(json.loads(data) == [{"item": "Apple", "inStock": 3}, {"item": "Pear", "inStock": 12}] and not errors, f"list --json: {data}{errors}")
    text, _ = visit.says("list")
    visit.check("Apple" in text and "12" in text, f"list: {text}")
    text, _ = visit.says()
    visit.check("Plum" in text, f"without a word and without a terminal: {text}")
    _, errors = visit.says("nothing", code=2)
    visit.check("nothing" in errors, f"an unknown command: {errors}")
    _, errors = visit.says("ask", code=2)
    visit.check("Your name?" in errors, f"a question without a terminal: {errors}")


def takes_words_only_as_words(visit):
    bad = os.path.join(visit.world, "bad")  # what stands in the words would make this file
    for words in (["*"], ["/*"], ["a;b", ";", "touch", bad], ["$(touch", f"{bad})"], ["`touch", f"{bad}`"], ["|", "cat"], ["&&", "id"], [">", bad], ["$HOME", "~", "{a,b}", "\\n", "'", '"'], ["čaj", "茶"]):
        text, _ = visit.says("words", *words, code=len(words))
        visit.check(text == "".join(f"[{word}]\n" for word in words), f"{' '.join(words)} comes as {text[:100]!r}")
    text, _ = visit.says("words", "'Ann Lee'", code=2)
    visit.check(text == "['Ann]\n[Lee']\n", f"quotes come as {text[:100]!r}")
    visit.check(not os.path.exists(bad), "a word was run as a command")


def lets_no_stranger_in(visit):
    _, errors = visit.says("words", "stranger", who="evan", code=255)
    visit.check("Permission denied (publickey)" in errors, f"a stranger hears: {errors}")
    visit.check(not list(visit.runs("words", "stranger")), "the program was started for a stranger")


def gives_no_files_and_no_network(visit):
    with open(os.path.join(visit.world, "file"), "w", encoding="utf-8") as file:
        file.write("text")
    way = visit.ssh()
    options = [word for word in way[1:-1] if word not in ("-p", str(visit.port))]
    for old in ((), ("-O",)):  # the new way and the old one
        done = subprocess.run(["scp", *old, "-P", str(visit.port), *options, "file", f"127.0.0.1:{visit.world}/copy"], cwd=visit.world, stdin=subprocess.DEVNULL, capture_output=True, text=True,
                              timeout=cd.PATIENCE)
        visit.check(done.returncode != 0 and not os.path.exists(os.path.join(visit.world, "copy")), f"scp {' '.join(old)} copies a file: {done.stdout}{done.stderr}")
    with socket.create_server(("127.0.0.1", 0)) as inside:
        visit.says(options=("-W", f"127.0.0.1:{inside.getsockname()[1]}"), code=255)
        visit.check(not select.select([inside], [], [], 0)[0], "somebody comes into the network of the server")


def ends_with_its_visitor(visit):
    """
    Somebody closes the window, or loses the connection: from then on nothing comes from there. Until 2026 a server did not notice the second one while
    the program was writing, so there it has a still window.
    """
    for command, shows, name, does in (("work", "works", "closed", signal.SIGKILL), ("window", "Apple", "closed", signal.SIGKILL), ("window", "Apple", "lost", signal.SIGSTOP)):
        with Person(visit, command, name) as ann:
            ann.sees(shows)
            visit.check(any(alive(number) for number in visit.runs(command, name)), f"{command} {name}: nobody knows its number")
            ann.process.send_signal(does)
            visit.ended(command, name)
            ann.process.kill()


def has_many_visitors(visit):
    people = [f"person{i}" for i in range(12)]
    sessions = []
    try:
        for name in people:
            sessions.append((name, subprocess.Popen(visit.ssh("words", name, *["x"] * 40), stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)))
        for name, session in sessions:
            text = session.communicate(timeout=cd.PATIENCE)[0]
            visit.check(text.startswith(f"[{name}]\n") and session.returncode == 41 and not any(other in text for other in people if other != name and not name.startswith(other)), f"{name} sees {text[:200]}")
    finally:
        for _, session in sessions:
            session.kill()


CASES = [opens_a_window_with_keys_and_mouse, follows_the_size_of_the_window, asks_in_the_window_and_without_it, opens_no_editor, writes_data_and_an_exit_code, takes_words_only_as_words,
         lets_no_stranger_in, gives_no_files_and_no_network, ends_with_its_visitor, has_many_visitors]


def tried(job):
    number, folder, port, program = job
    signal.signal(signal.SIGINT, signal.default_int_handler)
    does, world = CASES[number], os.path.join(folder, f"world{number}")
    os.makedirs(world)
    visit, began = Visit(folder, port, program, world), time.time()
    try:
        does(visit)
    except Exception as e:  # the others go on, and this one is red with a reason
        visit.problems.append(f"{type(e).__name__}: {e}")
    title = does.__name__.replace("_", " ")
    return [f"{title}: {why}" for why in visit.problems], f"{title}: {time.time() - began:.1f} s"


def main():
    if not os.path.exists(cd.LIBRARY):
        sys.exit("ssh check: build the solution first (dotnet build Consolette.slnx -c Release)")
    if not SSHD or not shutil.which("ssh"):
        print("ssh check: there is no sshd here, so nothing was tried")
        sys.exit(1 if os.environ.get("GITHUB_ACTIONS") else 0)
    folder = os.path.realpath(tempfile.mkdtemp(prefix="consolette-ssh-"))
    problems, server = [], None
    numbers = [i for i, case in enumerate(CASES) if not ONLY or any(word in case.__name__ for word in ONLY)]
    try:
        problem = cd.build(PROGRAM, os.path.join(folder, "shop"))
        if problem:
            sys.exit("ssh check: the program for the test " + problem)
        program = os.path.join(folder, "shop", "bin", "Release", "net10.0", "program")
        server = Server(folder, program)
        with multiprocessing.Pool(max(1, len(numbers)), maxtasksperchild=1) as pool:  # they mostly wait
            for more, line in pool.map(tried, [(i, folder, server.port, program) for i in numbers], chunksize=1):
                problems += more
                if SHOW:
                    print(" ", line)
    finally:
        if server:
            server.close()
            if problems:
                print("the server says:\n" + server.log())
        shutil.rmtree(folder, ignore_errors=True)
    for line in problems:
        print("[FAIL]", line)
    print(f"ssh check: {len(numbers)} cases, {len(problems)} FAILED")
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
