#!/usr/bin/env python3
"""The programs to copy in samples/Programs, the way a reader takes them: every file is compiled as it stands there, and a person uses it
in a terminal.

usage: python3 tests/docs/check_programs.py [name ...]     all of them, or for example only: chat logs

A program passes when
  1. it is one file with fewer than 100 lines that needs only the library, and its comment says how it is started;
  2. it compiles without a warning, also for a native program;
  3. it does what its comment says, with the keys of a person, also when something goes wrong;
  4. it ends with 0 when all is well, with 1 when it is not and with 130 after Ctrl+C;
  5. without a terminal it waits for nobody.

The world is made here: a model that answers, a small git repository with a page on 127.0.0.1, a log that grows and a file with settings.
check_code.py calls this file. Needs a finished Release build. All cases run at the same time, so it takes about 30 seconds.
"""
import base64, contextlib, http.server, json, multiprocessing, os, re, shutil, signal, socket, stat, subprocess, sys, tempfile, threading, time

sys.dont_write_bytecode = True
ONLY = [word for word in sys.argv[1:] if not word.startswith("-")]
SHOW = "--show" in sys.argv
sys.argv = [sys.argv[0], "."]  # the checks below read a folder when they are loaded
import check_dashboards as cd  # noqa: E402
from check_dashboards import rc  # noqa: E402

FOLDER = os.path.join(cd.ROOT, "samples", "Programs")
MOST_LINES, MOST_COLUMNS = 99, 120
rc.KEYS.update({"<Up>": b"\x1b[A", "<Right>": b"\x1b[C", "<Left>": b"\x1b[D", "<CtrlC>": b"\x03", "<Space>": b" "})

# The terminal belongs to the program, so Ctrl+C reaches it. A job in the background starts with Ctrl+C switched off.
IN_FRONT = [sys.executable, "-c", "import fcntl, os, signal, sys, termios; fcntl.ioctl(0, termios.TIOCSCTTY, 0); "
            "signal.signal(signal.SIGINT, signal.SIG_DFL); os.execvp(sys.argv[1], sys.argv[1:])"]


class Person(cd.Program):
    """A person in front of a program. What is wrong comes into the list of the case, with the screen on which it was seen."""

    def __init__(self, case, *words, size=(30, 100), pipe=""):
        self.case, self.raw = case, b""
        before = [*IN_FRONT, "sh", "-c", f'({pipe}) | "$@"', "sh"] if pipe else IN_FRONT
        super().__init__(case.program, words, size, case.world, need=None, before=before)
        feed = self.screen.feed

        def heard(data):
            self.raw += data
            feed(data)

        self.screen.feed = heard

    def looks(self, ok, why):
        """Waits until this is true for the rows of the screen."""
        rc.until(self, lambda: ok(self.lines()), cd.PATIENCE)
        if not ok(self.lines()):
            self.problems.append(why)
            raise cd.Missing

    def ends(self, code):
        """Waits until the program has ended, with this exit code and with the old screen of the terminal."""
        rc.until(self, lambda: self.process.poll() is not None, cd.PATIENCE)
        if self.process.poll() != code:
            self.problems.append(f"the exit code is {self.process.poll()} and not {code}" if self.process.poll() is not None else "it does not end")
            raise cd.Missing
        if self.screen.alt is not None:
            self.problems.append("the window is not given back")

    def copies(self, text):
        """Waits until exactly this text has gone to the clipboard of the terminal."""
        code = b"\x1b]52;c;" + base64.b64encode(text.encode()) + b"\x1b\\"
        rc.until(self, lambda: code in self.raw, cd.PATIENCE)
        if code not in self.raw:
            self.problems.append(f"does not copy {text!r}")
            raise cd.Missing

    def __enter__(self):
        return self

    def __exit__(self, kind, error, trace):
        if self.problems:
            self.problems[-1] += "\n" + "\n".join("    " + line for line in self.lines() if line)
        self.case.problems += self.problems
        self.close()
        return kind is cd.Missing


class Case:
    """One case of one program, in a folder of its own."""

    def __init__(self, program, world):
        self.program, self.world, self.problems = program, world, []

    def person(self, *words, **more):
        return Person(self, *words, **more)

    def check(self, good, why):
        if not good:
            self.problems.append(why)

    def env(self, **values):
        """Sets variables for everything that this case starts, None takes one away."""
        for name, value in values.items():
            for where in (os.environ, rc.sc.ENV):
                where.pop(name, None)
                if value is not None:
                    where[name] = value

    def writes(self, words, *texts, code, given="", without=()):
        """Runs the program without a terminal."""
        self.problems += cd.written(self.program, words, self.world, *texts, code=code, given=given, without=without)

    def path(self, name):
        return os.path.join(self.world, name)

    def file(self, name):
        """The text of a file, or None."""
        if not os.path.exists(self.path(name)):
            return None
        with open(self.path(name), encoding="utf-8") as file:
            return file.read()

    def write(self, name, text, mode="w"):
        os.makedirs(os.path.dirname(self.path(name)), exist_ok=True)
        with open(self.path(name), mode, encoding="utf-8") as file:
            file.write(text)


@contextlib.contextmanager
def served(kind):
    """A server on this computer, gives its address."""
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), kind)
    server.daemon_threads = True
    threading.Thread(target=server.serve_forever, daemon=True).start()
    try:
        yield f"127.0.0.1:{server.server_port}"
    finally:
        server.shutdown()


# ------------------------------------------------------------------ chat.cs


class Model(http.server.BaseHTTPRequestHandler):
    """A model that knows "chat completions". It says how many messages it has got. Its name says what goes wrong with the first question."""
    protocol_version = "HTTP/1.1"
    asked, goes_on = 0, threading.Event()

    def do_POST(self):
        question = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        name, talk = question["model"], question["messages"]
        Model.asked += 1
        first = Model.asked == 1
        if self.path != "/v1/chat/completions":
            return self.refuse(404, "no such page")
        if name == "locked" and self.headers["Authorization"] != "Bearer secret":
            return self.refuse(401, "this key is wrong")
        if name == "busy" and first:
            return self.refuse(503, "the model is loading")
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.send_header("Transfer-Encoding", "chunked")
        self.end_headers()
        if name == "thinks" and first:
            time.sleep(cd.PATIENCE * 2)  # it is a thread that ends with the check
        self.say({"choices": [{"index": 0, "delta": {"role": "assistant", "content": ""}}]})
        for word in f"**{len(talk)} messages**, the last one is {talk[-1]['content']} čaj 茶".split(" "):
            self.say({"choices": [{"index": 0, "delta": {"content": word + " "}}]})
            if name == "breaks" and first and "messages" in word:
                self.wfile.flush()
                self.connection.shutdown(socket.SHUT_RDWR)
                return None
            if name == "slow" and "messages" in word:
                Model.goes_on.wait(cd.PATIENCE * 2)
        self.say({"choices": [], "usage": {"total_tokens": 9}})
        self.send(b"data: [DONE]\n\n")
        self.send(b"")
        return None

    def say(self, data):
        self.send(b"data: " + json.dumps(data).encode() + b"\n\n")

    def send(self, data):
        self.wfile.write(b"%x\r\n" % len(data) + data + b"\r\n")
        self.wfile.flush()

    def refuse(self, code, why):
        text = json.dumps({"error": {"message": why}}).encode()
        self.send_response(code)
        self.send_header("Content-Length", str(len(text)))
        self.end_headers()
        self.wfile.write(text)

    def log_message(self, *_):
        pass


def chat_shows_an_example(case):
    with case.person() as ann:
        ann.sees("You", "Esc")
        ann.keys("/copy<Enter>")  # an empty text would only throw away what is in the clipboard
        ann.sees(r"\(nothing was copied\)")
        ann.keys("hello<Enter>")
        ann.sees("This is an example", r"London +│ +412", r"▌ new BarChart\(\)", "that one answers")
        ann.keys("again<Enter>")
        ann.sees(r"(?s)again.*This is an example")
        ann.keys("<CtrlC>")  # stops the answer and not the program
        ann.sees(r"\(stopped\)")
        ann.keys("<Esc>")
        ann.ends(0)


def chat_asks_a_model(case):
    with served(Model) as here, case.person(f"http://{here}/v1/", "good") as ann:
        ann.sees("You")
        ann.keys("<Enter>")
        ann.sees("Please type something")
        ann.keys("hello<Enter>")
        ann.sees("1 messages, the last one is hello čaj 茶")
        ann.keys("and now?<Enter>")
        ann.sees("3 messages, the last one is and now", without=["✗"])
        ann.keys("/copy<Enter>")
        ann.copies("**3 messages**, the last one is and now? čaj 茶 ")
        ann.sees(r"\(copied\)")
        ann.keys("/new<Enter>")
        ann.sees(r"\(the model has forgotten everything\)")
        ann.keys("first<Enter>")
        ann.sees("1 messages, the last one is first")
        ann.keys("<Up>")  # what was sent before
        ann.sees(r"(?s)1 messages, the last one is first.*You.*first")
        ann.keys("<Esc>")
        ann.keys("<Esc>")


def chat_shows_a_word_when_it_comes(case):
    with served(Model) as here, case.person(f"http://{here}/v1", "slow") as ann:
        ann.sees("You")
        ann.keys("hello<Enter>")
        ann.sees("1 messages", without=["the last one is hello"])
        Model.goes_on.set()
        ann.sees("1 messages, the last one is hello čaj 茶")


def chat_goes_on_after_an_error(case):
    for name, says, then in (("busy", "the model is loading", "1 messages"), ("breaks", r"(?s)1 messages.*✗", "3 messages")):
        Model.asked = 0
        with served(Model) as here, case.person(f"http://{here}/v1", name) as ann:
            ann.sees("You")
            ann.keys("hello<Enter>")
            ann.sees(says)
            ann.keys("again<Enter>")
            ann.sees(then + ", the last one is again")
    with case.person("http://127.0.0.1:1/v1", "nobody") as ann:
        ann.sees("You")
        ann.keys("hello<Enter>")
        ann.sees("✗", r"127\.0\.0\.1:1")
        ann.sees(r"(?s)✗.*You")


def chat_has_a_key(case):
    for key, says in (("wrong", "this key is wrong"), ("secret", "1 messages")):
        case.env(CHAT_KEY=key)
        with served(Model) as here, case.person(f"http://{here}/v1", "locked") as ann:
            ann.sees("You")
            ann.keys("hello<Enter>")
            ann.sees(says)


def chat_can_be_stopped(case):
    Model.asked = 0
    with served(Model) as here, case.person(f"http://{here}/v1", "thinks") as ann:
        ann.sees("You")
        ann.keys("hello<Enter>")
        ann.looks(lambda lines: Model.asked > 0, "the question never came to the model")
        ann.keys("<CtrlC>")  # while the program waits for the first word
        ann.sees(r"\(stopped\)")
        ann.keys("again<Enter>")
        ann.sees("1 messages, the last one is again")  # the question before it has no answer
        ann.keys("<CtrlC>")
        ann.ends(130)


def chat_works_in_a_pipe(case):
    case.writes([], "✓ You  hello", "This is an example", "that one\nanswers", code=1, given="hello\n")
    case.writes([], '"You" needs an answer', code=1)


# ------------------------------------------------------------------ dashboard.cs


def clock(rows):
    return re.search(r"\d\d:\d\d:\d\d|$", rows[0]).group()


def pauses(ann):
    """From now on the numbers and the order of the servers stay as they are."""
    ann.keys("p")
    ann.sees("paused")
    before = clock(ann.lines())
    ann.looks(lambda rows: clock(rows) not in ("", before), "the clock stands")


def dashboard_fills_every_window(case):
    with case.person() as ann:
        for rows, columns in ((30, 100), (24, 60), (14, 40), (34, 124)):
            ann.resize(rows, columns)
            ann.looks(lambda lines: lines[0].startswith("Shop ") and len(lines[1]) == columns and lines[-1].endswith("q close")
                      and any("Servers" in line for line in lines), f"does not fill {columns}x{rows}")
        ann.keys("q")
        ann.ends(0)


def dashboard_moves_by_itself(case):
    def numbers(rows):
        return [row for row in rows[1:] if re.search(r"\d", row)]

    with case.person() as ann:
        ann.sees("Servers", "api-1", "Orders")
        first = numbers(ann.lines())
        ann.looks(lambda rows: numbers(rows) != first, "the numbers do not move")
        ann.keys("p")
        ann.sees("paused")
        for _ in range(2):  # the first picture can still be half old
            still, time_of_it = numbers(ann.lines()), clock(ann.lines())
            ann.looks(lambda rows: clock(rows) not in ("", time_of_it), "the clock stands")
        case.check(numbers(ann.lines()) == still, "the numbers move in a pause")
        ann.keys("p")
        ann.looks(lambda rows: "paused" not in rows[0] and numbers(rows) != still, "the numbers do not move after a pause")


def dashboard_asks_before_a_restart(case):
    question = r"Restart ([\w-]+)\?"
    with case.person() as ann:
        ann.sees("Enter restart")
        ann.keys("<Down><Enter>")
        ann.sees(question, r"It has \d+ orders now", "Cancel")
        ann.keys("<Right><Enter>")
        ann.sees("q close", without=[question])
        before = clock(ann.lines())
        ann.looks(lambda rows: clock(rows) not in ("", before), "the clock stands")
        case.check(not any("starts again" in row for row in ann.lines()), "Cancel starts it too")
        ann.keys("<Enter>")
        ann.sees(question)
        name = re.search(question, "\n".join(ann.lines())).group(1)
        ann.keys("<Enter>")
        ann.sees(f"{name} starts again", without=[question])


def dashboard_keeps_its_cursor_on_a_server(case):
    def marked(rows):
        """The row with the cursor and the name in it."""
        return next(((y, found.group(1)) for y, row in enumerate(rows) if (found := re.search(r"❯ ([\w-]+)", row))), (0, ""))

    with case.person() as ann:
        ann.sees("Servers", "❯ ")
        pauses(ann)
        first = marked(ann.lines())[1]
        ann.keys("<Down><Down>")
        ann.looks(lambda rows: marked(rows)[1] not in ("", first), "the cursor stands")
        place, name = marked(ann.lines())
        ann.keys("p")
        now = lambda: next((y for y, row in enumerate(ann.lines()) if re.search(rf"[❯ ] {name} +[A-Z]", row)), place)  # the chart has names too
        rc.until(ann, lambda: now() != place, cd.PATIENCE * 3)  # another server has more to do now, or less
        case.check(marked(ann.lines()) == (now(), name) and now() != place, f"the cursor does not go with {name} from row {place} to {now()}")


def dashboard_copies_a_name(case):
    with case.person() as ann:
        ann.sees("Servers", "❯ ")
        pauses(ann)
        ann.keys("c")
        ann.copies(re.search(r"❯ ([\w-]+)", "\n".join(ann.lines())).group(1))
        row, column = next((y, line.index(f"  {name} ") + 2) for y, line in enumerate(ann.lines()) for name in ("mail", "shop") if f"  {name} " in line)
        ann.send(b"\x1b[<0;%d;%dM\x1b[<0;%d;%dm" % ((column + 1, row + 1) * 2))
        ann.looks(lambda rows: rows[row][column - 2:column] == "❯ ", "a click does not take a row")
        ann.keys("c")
        ann.copies(re.search(r"❯ ([\w-]+)", "\n".join(ann.lines())).group(1))


def dashboard_writes_once_into_a_pipe(case):
    case.writes([], "Shop", "Orders", "api-1", "mail", code=0)


# ------------------------------------------------------------------ setup.cs


def setup_writes_the_settings(case):
    name = 'Ann\'s "čaj" 茶'
    with case.person() as ann:
        ann.sees("Set up the shop", "● Shop", "Name")
        ann.keys("<Enter><Enter>")
        ann.sees("Please type something", "● Shop")  # a shop needs a name
        ann.keys(f"{name}<Enter><Down><Enter>")
        ann.sees("● Server", r"▸ Port +8080")
        ann.keys("4100<Enter><Space><Enter>")
        ann.sees("● Database", "a file", without=["Its address"])
        ann.keys("<Down><Enter>")
        ann.sees(r"▸ Its address +localhost:5432", "Password")
        ann.keys("<Enter><Enter>")
        ann.sees("Please type the password", without=["the old one"])  # there is none
        ann.keys("sesame<Enter>")
        ann.sees("Enter save")
        ann.keys("<Enter>")
        ann.sees(rf"settings\.json is ready\. {name} runs on port 4100")
        ann.ends(0)
        case.check(b"sesame" not in ann.raw, "shows the password")
    settings = json.loads(case.file("settings.json"))
    case.check(settings == {"name": name, "city": "Leeds", "port": 4100, "https": False, "database": "a server", "host": "localhost:5432",
                            "password": "sesame"}, f"writes {settings}")
    case.check(stat.S_IMODE(os.stat(case.path("settings.json")).st_mode) == 0o600, "others can read the password")


def setup_keeps_what_is_there(case):
    old = {"name": "Tea", "city": "Durham", "port": 4100, "https": False, "database": "a server", "host": "db:5432", "password": "sesame",
           "mine": [1, {"two": None}]}
    case.write("settings.json", json.dumps(old))
    with case.person() as ann:
        ann.sees("Tea", "Durham")
        ann.keys("<Enter>" * 6)
        ann.sees(r"▸ Password +Enter keeps the old one")
        ann.keys("<Enter>" * 2)
        ann.sees("Tea runs on port 4100", without=[r"\(empty\)"])
        ann.ends(0)
    case.check(json.loads(case.file("settings.json")) == old, f"changes the settings to {case.file('settings.json')}")


def setup_changes_nothing_after_esc(case):
    with case.person() as ann:
        ann.sees("Name")
        ann.keys("Tea<Enter><Enter>")
        ann.sees("● Server")
        ann.keys("80<Enter><Enter>")
        ann.sees("from 1024 to 65535", "● Server")
        ann.keys("<Esc>")
        ann.sees("Nothing was changed")
        ann.ends(0)
    case.check(case.file("settings.json") is None, "writes a file after Esc")


def setup_works_in_a_pipe(case):
    case.writes([], '"Name" needs an answer', code=1)
    case.writes([], "settings.json is ready. Tea runs on port 4100", code=0, given="Tea\nLeeds\n4100\nno\na file\n")
    settings = json.loads(case.file("settings.json"))
    case.check((settings["city"], settings["https"], settings["database"]) == ("Leeds", False, "a file"), f"writes {settings}")
    case.write("settings.json", "{")  # somebody has changed it by hand
    case.writes([], "✗ settings.json cannot be read", code=1)
    case.check(case.file("settings.json") == "{", "writes over a file that it cannot read")


# ------------------------------------------------------------------ deploy.cs

DOTNET = """#!/bin/sh
# Stands for dotnet: "test" and "publish <project> --output <folder>" are done at once. A file says what goes wrong.
case "$1" in
test) if [ -e red ]; then echo "Failed The_cart_is_empty"; exit 1; fi; echo "Passed 12 tests" ;;
publish) [ -d "$2" ] || exit 9; if [ -e slow ]; then echo $$ > building; exec sleep 100; fi; mkdir -p "$4"; cp new "$4/version" ;;
esac
"""


class Page(http.server.BaseHTTPRequestHandler):
    """The page of the shop, which can be ill."""
    code, asked = 200, 0

    def do_GET(self):
        Page.asked += 1
        self.send_response(Page.code)
        self.send_header("Content-Length", "0")
        self.end_headers()

    def log_message(self, *_):
        pass


def shop(case, old, new):
    """A git repository with a project, the version that is online and the one that will be built."""
    case.env(**{name: None for name in os.environ if name.startswith("GIT_")})  # a commit hook gives its own repository to every program
    case.env(GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1", GIT_AUTHOR_NAME="Ann", GIT_AUTHOR_EMAIL="ann@example.com",
             GIT_COMMITTER_NAME="Ann", GIT_COMMITTER_EMAIL="ann@example.com", PATH=case.path("bin") + os.pathsep + os.environ["PATH"])
    case.write("bin/dotnet", DOTNET)
    os.chmod(case.path("bin/dotnet"), 0o755)
    case.write(".gitignore", "/*\n!/src\n")
    case.write("src/Shop/Shop.cs", "// the shop\n")
    for words in (["init", "-q"], ["add", "."], ["commit", "-q", "-m", "feat: open the shop"]):
        subprocess.run(["git", *words], cwd=case.world, check=True, capture_output=True)
    if old:
        case.write("online/staging/version", old)
    case.write("new", new)


def online(case):
    """The version that is online and the one before it."""
    return case.file("online/staging/version"), case.file("online/staging.before/version")


def deploy_puts_a_version_online(case):
    shop(case, None, "1")
    with served(Page) as here:
        for version, before in (("1", None), ("2", "1"), ("3", "2")):
            case.write("new", version)
            with case.person(f"http://{here}") as ann:
                ann.sees("Where to")
                ann.keys("<Enter>")
                ann.sees("Everything is committed", "Tests", "Build", "Switch over", "The page answers", "staging has the new version", without=["not all of it"])
                ann.ends(0)
            case.check(online(case) == (version, before), f"after version {version} there is {online(case)}")
        case.write("src/Shop/Cart.cs", "// not committed\n")
        case.writes([f"http://{here}"], "not all of it", "staging has the new version", code=0, given="staging\n")
    case.check(online(case) == ("3", "3"), f"after a pipe there is {online(case)}")


def deploy_takes_back_what_does_not_answer(case):
    shop(case, "old", "new")
    Page.code = 503
    with served(Page) as here, case.person(f"http://{here}") as ann:
        ann.sees("Where to")
        ann.keys("<Enter>")
        ann.sees("next try")
        case.check(online(case) == ("new", "old"), f"asks the page of {online(case)}")
        ann.ends(1)
        ann.sees("✗ +The page answers", without=["has the new version"])
    case.check(Page.asked == 5, f"asks {Page.asked} times")
    case.check(online(case) == ("old", None), f"after a failure there is {online(case)}")


def deploy_stops_at_a_red_test(case):
    shop(case, "old", "new")
    case.write("red", "")
    with case.person() as ann:
        ann.sees("Where to")
        ann.keys("<Enter>")
        ann.sees("Failed The_cart_is_empty")
        ann.ends(1)
        ann.sees("✗ +Tests", without=["✓ +Build", "has the new version"])
    case.check(online(case) == ("old", None) and not os.path.exists(case.path("online/staging.next")), "builds or switches after a red test")


def deploy_can_be_stopped(case):
    shop(case, "old", "new")
    case.write("slow", "")
    with case.person() as ann:
        ann.sees("Where to")
        ann.keys("<Enter>")
        ann.looks(lambda _: (case.file("building") or "").endswith("\n"), "does not build")
        ann.keys("<CtrlC>")
        ann.ends(130)
    build = int(case.file("building"))
    with contextlib.suppress(ProcessLookupError):
        os.kill(build, signal.SIGKILL)
        case.check(False, "the build goes on after Ctrl+C")
    case.check(online(case) == ("old", None), f"after Ctrl+C in the build there is {online(case)}")
    os.remove(case.path("slow"))
    Page.code = 503
    with served(Page) as here, case.person(f"http://{here}") as ann:
        ann.sees("Where to")
        ann.keys("<Enter>")
        ann.sees("next try")  # now the new version is online
        ann.keys("<CtrlC>")
        ann.ends(130)
    case.check(online(case) == ("old", None), f"after Ctrl+C at the page there is {online(case)}")


def deploy_can_be_tried(case):
    shop(case, None, "new")
    case.write("online/production/version", "old")
    with case.person("--practice") as ann:
        ann.sees("Where to")
        ann.keys("<Down><Enter>")
        ann.sees("Everybody will see it", "production")
        ann.keys("production<Enter>")
        ann.sees("That was practice, nothing has changed", without=["has the new version"])
        ann.ends(0)
    there = lambda: (case.file("online/production/version"), os.listdir(case.path("online")))
    case.check(there() == ("old", ["production"]), f"changes something with --practice: {there()}")
    with case.person() as ann:
        ann.sees("Where to")
        ann.keys("<Down><Enter>")
        ann.sees("Everybody will see it")
        ann.keys("<Esc>")
        ann.ends(130)
    case.check(there() == ("old", ["production"]), f"goes on without the word: {there()}")
    case.writes(["--practise"], '"deploy" has no option --practise', "--practice", code=2)  # and not the name of a page
    case.writes(["--practice"], '"Where to?" needs an answer', code=2, without=["Perhaps"])  # the address of the page is no answer to it
    case.check(there() == ("old", ["production"]), f"does something after a wrong word: {there()}")


# ------------------------------------------------------------------ logs.cs


def entry(number, level="INF"):
    return f"2026-12-31 14:05:{number % 60:02} [{level}] Entry {number}\n"


def logs_reads_every_format(case):
    formats = {
        "serilog": ("2026-12-31 14:05:22 [INF] The shop is open\n2026-12-31 14:05:23 [WRN] The bank is slow\n",
                    [r"2026-12-31 14:05:22 +INF +The shop is open", r"2026-12-31 14:05:23 +WRN +The bank is slow"]),
        "short": ("[14:05:22 ERR] Order 7 failed\nBankException: no answer\n[14:05:24 DBG] Again\n",
                  [r"14:05:22 +ERR +Order 7 failed", r"14:05:24 +DBG +Again"]),
        "web": ("2026-12-31T14:05:22.123Z error: the card was refused\r\n2026-12-31T14:05:23.004+01:00 info: paid\r\n",
                [r"2026-12-31T14:05:22\.123Z +error +the card was refused", r"2026-12-31T14:05:23\.004\+01:00 +info +paid"]),
        "own": ("2026-12-31 16:27:56.538  error  Order 7 failed\n    at Pay.cs:12\n2026-12-31 16:27:57.001  info   Order 8 čaj 茶\n",
                [r"2026-12-31 16:27:56\.538 +error +Order 7 failed", r"2026-12-31 16:27:57\.001 +info +Order 8 čaj 茶"]),
        "plain": ("The shop is open\n  and has 12 orders\nwarning: the bank is slow\n", [r"The shop is open", r"warning +the bank is slow"]),
    }
    for name, (text, rows) in formats.items():
        case.write(name + ".log", text)
        with case.person(name + ".log") as ann:
            ann.sees(name + r"\.log", *rows)
            ann.keys("<Esc>")
            ann.ends(0)
        case.writes([name + ".log"], name + ".log", code=0)


def logs_shows_all_lines(case):
    for name, end in (("app.log", "\n"), ("windows.log", "\r\n")):
        text = entry(1) + "2026-12-31 14:05:02 [ERR] Order 7 failed\nBankException: no answer\n    at Pay.cs:12\n"
        case.write(name, text.replace("\n", end))
        with case.person(name) as ann:
            ann.sees("Entry 1", "Order 7 failed BankException")  # the row shows what has room
            ann.keys("<Enter>")
            ann.sees(r"(?m)Order 7 failed *│?$", r"(?m)\bBankException: no answer *│?$", r"at Pay\.cs:12")
            ann.keys("<Esc>")
            ann.sees("Entry 1", without=[r"(?m)\bBankException: no answer *│?$"])
            case.write(name, "    at Shop.cs:7" + end, "a")  # a line that belongs to the last entry
            time.sleep(1)
            ann.keys("<Enter>")
            ann.sees(r"at Pay\.cs:12", r"at Shop\.cs:7", "2 of 2")  # and not a third entry


def logs_follows_the_end(case):
    case.write("app.log", "".join(entry(i) for i in range(1, 51)))
    with case.person("app.log") as ann:
        ann.sees(r"Entry 50\b", "following")
        case.write("app.log", entry(51), "a")
        ann.sees(r"Entry 51\b", "following")
        ann.keys("<Up><Up>")
        case.write("app.log", entry(52), "a")
        ann.sees("1 new row", without=[r"Entry 52\b"])
        ann.keys("<End>")
        ann.sees(r"Entry 52\b", "following")
        ann.keys("Entry 7")
        ann.sees(r"Entry 7\b", without=[r"Entry 8\b", r"Entry 52\b"])
        ann.keys("<Esc>")
        ann.sees(r"Entry 52\b")
        case.write("app.log", "2027-01-01 00:00:01 [INF] A new year\n")  # somebody has begun the file anew
        ann.sees("A new year", without=[r"Entry \d"])
        ann.keys("<Esc>")
        ann.ends(0)


def logs_reads_a_pipe(case):
    case.write("app.log", entry(1) + entry(2, "ERR"))
    with case.person(pipe='cat app.log; sleep 2; echo "2026-12-31 14:06:00 [WRN] Late"') as ann:
        ann.sees("Entry 1", "Late")
        ann.keys("Entry")  # the keys come from the terminal
        ann.sees(r"Entry 2\b", without=["Late"])
        ann.keys("<Esc>")
        ann.sees("Late")
        ann.keys("<Esc>")
        ann.ends(0)
    case.writes([], "Entry 1", "Entry 2", code=0, given=entry(1) + entry(2))


def logs_says_what_is_missing(case):
    with case.person() as ann:
        ann.sees(r"Which log\? For example: dotnet run logs\.cs app\.log")
        ann.ends(1)
    with case.person("nothing.log") as ann:
        ann.sees(r"There is no file nothing\.log")
        ann.ends(1)
    case.write("empty.log", "")
    with case.person("empty.log") as ann:
        ann.sees("Nothing yet")
        case.write("empty.log", entry(1), "a")
        ann.sees("Entry 1")


# ------------------------------------------------------------------ all of them

CASES = {
    "chat.cs": [chat_shows_an_example, chat_asks_a_model, chat_shows_a_word_when_it_comes, chat_goes_on_after_an_error, chat_has_a_key, chat_can_be_stopped, chat_works_in_a_pipe],
    "dashboard.cs": [dashboard_fills_every_window, dashboard_moves_by_itself, dashboard_asks_before_a_restart, dashboard_keeps_its_cursor_on_a_server, dashboard_copies_a_name,
                     dashboard_writes_once_into_a_pipe],
    "deploy.cs": [deploy_puts_a_version_online, deploy_takes_back_what_does_not_answer, deploy_stops_at_a_red_test, deploy_can_be_stopped, deploy_can_be_tried],
    "logs.cs": [logs_reads_every_format, logs_shows_all_lines, logs_follows_the_end, logs_reads_a_pipe, logs_says_what_is_missing],
    "setup.cs": [setup_writes_the_settings, setup_keeps_what_is_there, setup_changes_nothing_after_esc, setup_works_in_a_pipe],
}


def rules(name, text):
    """What is wrong with the file itself, or with its line in the README of the folder."""
    lines = text.splitlines()
    comment = [line for line in lines if line.startswith("//")]
    wide = [number for number, line in enumerate(lines, 1) if len(line) > MOST_COLUMNS]
    if len(lines) > MOST_LINES:
        yield f"has {len(lines)} lines"
    if wide:
        yield f"line {wide[0]} is wider than {MOST_COLUMNS}"
    if not any(line.startswith(f"//   dotnet run {name}") for line in comment):
        yield f"does not say how to start it: //   dotnet run {name}"
    if lines[1:2] != [""] or not lines[2].startswith("//"):
        yield "does not begin with the package, an empty line and a comment"
    with open(os.path.join(FOLDER, "README.md"), encoding="utf-8") as readme:
        start = re.search(rf"^\| \[{re.escape(name)}\]\({re.escape(name)}\) \| .+ \| `(.+)` \|$", readme.read(), re.M)
    if not start or not any(line.startswith("//   " + start.group(1)) for line in comment):
        yield "has no line in README.md that starts it as its comment says"


def gets_this_library():
    """In its folder a program runs with the library of the repository, and a copy anywhere else with the package. A look at the project is enough."""
    done = subprocess.run(["dotnet", "build", os.path.join(FOLDER, "chat.cs"), "-getItem:PackageReference", "-getItem:ProjectReference"],
                          capture_output=True, text=True, timeout=100)
    with contextlib.suppress(ValueError, KeyError):
        items = json.loads(done.stdout)["Items"]
        projects = [os.path.realpath(project["Identity"]) for project in items["ProjectReference"]]
        if not items["PackageReference"] and projects == [os.path.realpath(os.path.join(cd.ROOT, "src", "Consolette", "Consolette.csproj"))]:
            return []
    return [f"in samples/Programs a program does not run with the library of the repository: {(done.stdout + done.stderr).strip()[:500]}"]


def compiled(job):
    name, folder = job
    with open(os.path.join(FOLDER, name), encoding="utf-8") as file:
        text = file.read()
    problem = cd.build(text, folder)
    return [f"{name}: {why}" for why in [*rules(name, text), *([problem] if problem else [])]], not problem


def tried(job):
    name, number, program, world = job
    signal.signal(signal.SIGINT, signal.default_int_handler)
    case, does = Case(program, world), CASES[name][number]
    os.makedirs(world)
    case.env(XDG_DATA_HOME=case.path(".data"), CHAT_KEY=None)
    began = time.time()
    try:
        does(case)
    except Exception as e:  # the others go on, and this one is red with a reason
        case.problems.append(f"{type(e).__name__}: {e}")
    title = f"{name}, {does.__name__[len(name) - 2:].replace('_', ' ')}"
    return [f"{title}: {why}" for why in case.problems], f"{title}: {time.time() - began:.1f} s"


def main():
    if not os.path.exists(cd.LIBRARY):
        sys.exit("check_programs: build the solution first (dotnet build Consolette.slnx -c Release)")
    found = sorted(name for name in os.listdir(FOLDER) if name.endswith(".cs"))
    problems = [f"there is no {name}" for name in CASES if name not in found] + [f"{name}: nobody checks it, add it to check_programs.py" for name in found if name not in CASES]
    names = [name for name in found if name in CASES and (not ONLY or name[:-3] in ONLY or name in ONLY)]
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-programs-"))
    with multiprocessing.Pool(max(1, len(names))) as pool:
        ready = pool.map(compiled, [(name, os.path.join(work, name[:-3], "program")) for name in names], chunksize=1)
    problems += [why for whys, _ in ready for why in whys] + gets_this_library()
    jobs = [(name, i, os.path.join(work, name[:-3], "program"), os.path.join(work, name[:-3], str(i))) for name, (_, good) in zip(names, ready) if good for i in range(len(CASES[name]))]
    with multiprocessing.Pool(max(1, len(jobs)), maxtasksperchild=1) as pool:  # one process for each case, they mostly wait
        for more, line in pool.map(tried, jobs, chunksize=1):
            problems += more
            if SHOW:
                print(" ", line)
    shutil.rmtree(work, ignore_errors=True)
    for line in problems:
        print("[FAIL]", line)
    print(f"check_programs: {len(names)} programs, {len(jobs)} cases, {len(problems)} FAILED")
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
