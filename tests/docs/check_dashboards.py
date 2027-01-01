#!/usr/bin/env python3
"""The dashboards of the website, the way a reader takes them: every file of dashboards.html is compiled as it stands
there, runs in a terminal and shows real numbers.

usage: python3 tests/docs/check_dashboards.py <site dir>

A dashboard passes when
  1. it is one file that needs only the library, and it compiles without a warning, also for a native program;
  2. it fills a wide window and a narrow one, and follows when somebody makes the window wider or narrower;
  3. it refreshes by itself: what is new in the world stands on the screen without a key;
  4. its keys work, and the letters of a search are no commands;
  5. "q" ends it with the exit code 0 and gives the window back;
  6. without a terminal it writes its picture once and ends, and without its words it says what it needs.

The world is made here: a small git repository, a log that grows and a web server on 127.0.0.1. The system monitor shows
the computer that runs the check. check_code.py calls this file. Needs a finished Release build. All of them run at the
same time, so it takes about 20 seconds.
"""
import datetime, html, http.server, multiprocessing, os, re, shutil, socket, subprocess, sys, tempfile, threading, time

sys.dont_write_bytecode = True
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
sys.path.insert(0, os.path.join(ROOT, "tests", "terminal"))
import resize_check as rc  # noqa: E402

rc.KEYS.update({"<Esc>": b"\x1b", "<End>": b"\x1b[F"})
WIDE, NARROW = (34, 124), (24, 60)  # rows and columns
PATIENCE = 40  # seconds for something that comes by itself. It is there at once, but a busy computer is slow


def files(site):
    """The name and the text of every program on the page, as the button "Copy the code" copies it."""
    page = open(os.path.join(site, "dashboards.html"), encoding="utf-8").read()
    return {name: html.unescape(re.sub(r"<[^>]+>", "", body))
            for name, body in re.findall(r'<pre id="[^"]+" data-file="([^"]+)"[^>]*><code>(.*?)</code></pre>', page, re.S)}


def build(code, folder):
    """Compiles a file like "dotnet run": the first line names the package, and here that is the library of the build."""
    first, rest = code.split("\n", 1)
    if first != "#:package Consolette@*":
        return f"begins with '{first}' and not with the package"
    os.makedirs(folder)
    with open(os.path.join(folder, "Program.cs"), "w", encoding="utf-8") as f:
        f.write(rest)
    with open(os.path.join(folder, "program.csproj"), "w", encoding="utf-8") as f:
        # "dotnet run file.cs" looks at every program as if it were a native one, so its warnings are switched on here.
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><IsAotCompatible>true</IsAotCompatible></PropertyGroup><ItemGroup>
<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>""")
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), folder)
    done = subprocess.run(["dotnet", "build", folder, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    said = sorted(set(re.findall(r"Program\.cs\((\d+),\d+\): (?:error|warning) ([^\[]*)", done.stdout)), key=lambda line: int(line[0]))
    if said:
        return "does not compile without a warning, line " + said[0][0] + ": " + said[0][1].strip()
    return "" if done.returncode == 0 else "does not compile: " + done.stdout[-300:]


# ------------------------------------------------------------------ one program in a terminal


class Program(rc.Run):
    """A program that runs. A problem is kept with the screen on which it was seen."""

    def __init__(self, folder, words, size, cwd, need="live", before=()):
        self.problems, self.at = [], os.getcwd()
        os.chdir(cwd)
        super().__init__([*before, os.path.join(folder, "bin", "Release", "net10.0", "program"), *words], *size, need=need, limit=PATIENCE if need else 0.1)
        os.chdir(self.at)

    def sees(self, *texts, without=()):
        """Waits until all of these texts are on the screen, and none of the others."""
        def ok():
            shown = "\n".join(self.lines())
            return all(re.search(t, shown) for t in texts) and not any(re.search(t, shown) for t in without)
        rc.until(self, ok, PATIENCE)
        if not ok():
            self.problems.append(f"does not show {' and '.join(texts)}" + (f" without {' and '.join(without)}" if without else ""))
            raise Missing

    def fits(self, size):
        """Waits until the picture is as large as the window: the head is in the first row, the keys are in the last, and no frame is cut.
        Right after a new size the old picture is still there, and a slow computer needs its time for the other one."""
        def wrong():
            lines = self.lines()
            return [why for is_wrong, why in (
                ("live" not in lines[0], "the head is not in the first row"),
                ("q close" not in lines[-1], "the keys are not in the last row"),
                (any(line.count("╭") != line.count("╮") or line.count("╰") != line.count("╯") for line in lines), "a frame is cut"),
                (max([len(line) for line in lines if line[-1:] in "╮╯│"] or [0]) < size[1] - 2, "the picture is not as wide as the window"),
            ) if is_wrong]
        rc.until(self, lambda: not wrong(), PATIENCE)
        if why := wrong():
            self.problems += [f"{size[1]}x{size[0]}: {reason}" for reason in why]
            raise Missing

    def ends(self):
        os.write(self.master, b"q")
        rc.until(self, lambda: self.process.poll() is not None, PATIENCE)
        if self.process.poll() != 0:
            self.problems.append(f"q: the exit code is {self.process.poll()}")
        elif self.screen.alt is not None:
            self.problems.append("q: the window is not given back")


class Missing(Exception):
    pass


def used(folder, words, cwd, steps):
    """Runs a dashboard: both sizes, then its own steps, then the end."""
    run = Program(folder, words, WIDE, cwd)
    try:
        run.fits(WIDE)
        run.resize(*NARROW)
        run.fits(NARROW)
        run.resize(*WIDE)
        run.fits(WIDE)
        steps(run)
        run.ends()
    except Missing:
        pass
    if run.problems:
        run.problems[-1] += "\n" + "\n".join("    " + line for line in run.lines() if line)
    run.close()
    return run.problems


def written(folder, words, cwd, *texts, code=None, given="", without=()):
    """Runs a program without a terminal, with this text in its input. It must end by itself and write these texts, but not the ones of without."""
    try:
        done = subprocess.run([os.path.join(folder, "bin", "Release", "net10.0", "program"), *words], cwd=cwd, input=given.encode(),
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=PATIENCE)
    except subprocess.TimeoutExpired:
        return [f"{' '.join(words) or 'without words'}: does not end without a terminal"]
    shown = done.stdout.decode("utf-8", "replace")
    if "\x1b" in shown:
        return [f"{' '.join(words) or 'without words'}: writes signs for a terminal into a pipe"]
    if code is not None and done.returncode != code:
        return [f"{' '.join(words) or 'without words'}: ends with {done.returncode} and not with {code} without a terminal:\n{shown}"]
    return [f"{' '.join(words) or 'without words'}: does not write '{text}' without a terminal, but:\n{shown}" for text in texts if text not in shown] \
        + [f"{' '.join(words) or 'without words'}: writes '{text}' without a terminal:\n{shown}" for text in without if text in shown]


# ------------------------------------------------------------------ the four dashboards


def monitor(folder, world):
    name = socket.gethostname().split(".")[0]

    def steps(run):
        run.sees(r"\d+ cores", r"GB")
        clock = r"\d\d:\d\d:\d\d"
        first = re.search(clock, run.lines()[0]).group(0)
        run.sees(clock, without=[first])
        run.keys("/")
        run.keys("pyth")  # "p" would stop the picture, and this check is a process with this name
        run.sees(r"(?i)python", r"● live")
        run.keys("<Esc>")
        run.sees("q close")
        run.keys("p")
        run.sees(r"● paused")
        run.keys("p")
        run.sees(r"● live")

    return used(folder, [], world, steps) + written(folder, [], world, "cores", "Processes")


def commits(folder, world):
    repository = os.path.join(world, "shop")
    os.makedirs(os.path.join(repository, "src"))
    # Inside of a commit hook git gives its own repository, and the time of that commit, to everything that is started there.
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
    env.update(GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1", GIT_AUTHOR_EMAIL="ann@example.com", GIT_COMMITTER_EMAIL="ann@example.com", GIT_COMMITTER_NAME="Ann")

    def git(*words, author="Ann"):
        subprocess.run(["git", "-C", repository, *words], check=True, capture_output=True, env=dict(env, GIT_AUTHOR_NAME=author))

    def commit(file, lines, title, author):
        with open(os.path.join(repository, "src", file), "w", encoding="utf-8") as f:
            f.write("line\n" * lines)
        git("add", ".")
        git("commit", "-q", "-m", title, author=author)

    git("init", "-q", "-b", "trunk")
    commit("Cart.cs", 12, "feat: put things into a cart", "Ann")
    commit("Pay.cs", 7, "fix: pay only once", "Evan")

    def steps(run):
        run.sees("shop", "trunk", "pay only once", "put things into a cart", r"Pay\.cs")
        run.keys("<Down>")
        run.sees(r"Cart\.cs")
        commit("Search.cs", 31, "feat: search in the shop", "Marty")
        run.sees("search in the shop")
        run.keys("<Home>")
        run.sees(r"Search\.cs", "31", "Marty", r"1 \+ line")  # the diff stands beside the list
        run.keys("<Enter>")
        run.sees(r"Search\.cs \(new\)", "Esc back", without=["pay only once"])
        run.keys("<End>")
        run.sees(r"31 \+ line")
        run.keys("<Esc>")
        run.sees("Enter show the diff", "pay only once")
        run.keys("/")
        run.keys("cart")  # "c" would copy
        run.sees("put things into a cart", without=["pay only once"])
        run.keys("<Enter>")  # the commit that was found
        run.sees(r"Cart\.cs \(new\)", "Esc back")
        run.keys("<Esc>")
        run.sees("Enter show the diff", without=["pay only once"])
        run.keys("<Esc>")
        run.sees("pay only once", "q close")

    return used(folder, [repository], world, steps) + used(folder, [], os.path.join(repository, "src"), lambda run: run.sees("shop", "pay only once")) \
        + written(folder, [repository], world, "search in the shop") + written(folder, [], world, "There are no commits here.")


def traffic(folder, world):
    log = os.path.join(world, "access.log")

    def ask(page, answer, milliseconds, ago=0):
        at = (datetime.datetime.now() - datetime.timedelta(seconds=ago)).astimezone()
        with open(log, "a", encoding="utf-8") as f:
            f.write(f'10.0.0.{len(page)} - - [{at.strftime("%d/%b/%Y:%H:%M:%S %z")}] "GET {page} HTTP/1.1" {answer} 512 "-" "a browser" {milliseconds / 1000:.3f}\n')

    for ago in range(60, 0, -1):
        for page in ("/", "/cart", "/products")[: 1 + ago % 3]:
            ask(page, 200, 20 + ago, ago)

    def steps(run):
        run.sees(r"access\.log", "/cart", "/products")
        ask("/a-new-page", 200, 40)
        run.sees("/a-new-page")
        run.keys("p")
        run.sees("● paused")
        ask("/later", 500, 900)
        run.keys("p")
        run.sees("● live", "/later", "500")

    return used(folder, ["access.log"], world, steps) + written(folder, ["access.log"], world, "/later") \
        + written(folder, [], world, "Which log? For example: dotnet run traffic.cs access.log") + written(folder, ["nothing.log"], world, "Which log?")


class Shop(http.server.BaseHTTPRequestHandler):
    """A web server that has a bad moment when somebody says so."""
    is_ill = False

    def do_GET(self):
        self.send_response(503 if self.path == "/pay" and Shop.is_ill else 200)
        self.send_header("Content-Length", "2")
        self.end_headers()
        self.wfile.write(b"ok")

    do_HEAD = do_GET

    def log_message(self, *_):
        pass


def uptime(folder, world):
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Shop)
    server.daemon_threads = True
    threading.Thread(target=server.serve_forever, daemon=True).start()
    here = f"127.0.0.1:{server.server_port}"
    with socket.socket() as free:  # an address where nobody answers
        free.bind(("127.0.0.1", 0))
        nobody = f"127.0.0.1:{free.getsockname()[1]}"

    def steps(run):
        run.sees("2 services", re.escape(here), r"\d ms", re.escape(nobody) + " does not answer", "cannot be reached")

    def turns(run):
        run.sees("1 service ", re.escape(here), r"\d ms", "Everything answers")
        Shop.is_ill = True
        run.sees("does not answer", "answer 503")
        Shop.is_ill = False
        run.sees("Everything answers", "answers again")

    try:
        return used(folder, [here, nobody], world, steps) + used(folder, [f"http://{here}/pay"], world, turns) \
            + written(folder, [here], world, here) + written(folder, [], world, "Which addresses? For example: dotnet run uptime.cs example.com localhost:5000")
    finally:
        server.shutdown()


DASHBOARDS = {"monitor.cs": monitor, "commits.cs": commits, "traffic.cs": traffic, "uptime.cs": uptime}


def one(job):
    """Compiles one dashboard and uses it. Returns its problems."""
    name, code, folder = job
    problem = build(code, os.path.join(folder, "program"))
    if problem:
        return [f"{name}: {problem}"]
    world = os.path.join(folder, "world")
    os.makedirs(world)
    try:
        return [f"{name}: {why}" for why in DASHBOARDS[name](os.path.join(folder, "program"), world)]
    except Exception as e:  # the others go on, and this one is red with a reason
        return [f"{name}: {type(e).__name__}: {e}"]


def check(site):
    """Returns the number of dashboards on the page and what is wrong with them."""
    found = files(site)
    problems = [f"dashboards.html has no {name}" for name in DASHBOARDS if name not in found]
    problems += [f"{name}: nobody checks it, add it to check_dashboards.py" for name in found if name not in DASHBOARDS]
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-dashboards-"))
    with multiprocessing.Pool(len(DASHBOARDS)) as pool:
        for more in pool.map(one, [(name, code, os.path.join(work, name[:-3])) for name, code in found.items() if name in DASHBOARDS], chunksize=1):
            problems += more
    shutil.rmtree(work, ignore_errors=True)
    return len(found), problems


if __name__ == "__main__":
    if not os.path.exists(LIBRARY):
        sys.exit("check_dashboards: build the solution first (dotnet build Consolette.slnx -c Release)")
    number, bad = check(os.path.abspath(sys.argv[1]))
    for line in bad:
        print("[FAIL]", line)
    print(f"check_dashboards: {number} dashboards, {len(bad)} FAILED")
    sys.exit(1 if bad else 0)
