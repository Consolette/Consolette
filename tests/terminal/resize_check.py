#!/usr/bin/env python3
"""Checks that nobody has to think about sizes: prompts, live output and showcase pages must
fit the window by themselves and follow it when the user makes it wider or narrower.

usage: python3 tests/terminal/resize_check.py <path to Consolette.Showcase.dll> [--show]

Needs a finished Release build. The screen model wraps long lines when the window gets
narrower, like Terminal and iTerm do, so output that counts its old lines wrong is found.
Main rule for the showcase: after a resize the screen must be the same as when the program
had been started in a window of that size.
"""
import multiprocessing, os, select, shutil, signal, subprocess, sys, tempfile, threading, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screen_check as sc
from screen_check import Screen, fcntl, pty, pump, struct, termios, re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
SHOWCASE = os.path.abspath(sys.argv[1])
SHOW = "--show" in sys.argv
KEYS = {"<Down>": b"\x1b[B", "<Home>": b"\x1b[H", "<Tab>": b"\t", "<Enter>": b"\r"}
LONG = "this-is-a-very-long-project-name-that-does-not-fit-into-the-window-END"
# The pages without an animation: only a still picture can be compared with a fresh start.
STATIC = ["text", "table", "charts", "input", "sales", "layout", "tree", "status", "pane", "tabbar", "theme", "colors",
          "howto-table", "howto-prompt", "howto-chart", "howto-theme", "howto-layout"]
SIZES = ((30, 140), (20, 50), (12, 36), (30, 100))
ANSWER = 10  # seconds for the first sign of a program after a new size. It is there at once, but a busy computer is slow
END = 30  # seconds for the end of a program that moves for five or six. Each of its steps takes longer on a busy computer
LATE = {f"a page that opens late in {cols}x{rows}": (rows, cols) for rows, cols in SIZES}
LATE_KEY, LATE_SIZE = "a page that answers a key late", "a page that follows the window late"
NEVER = "a page that never opens is an error"
PROGRAM = '''using Consolette;
Console.WriteLine("line before");
if (args[0] == "ask") { string? a = UI.Ask("Project name?"); Console.WriteLine("got " + a?.Length); }
if (args[0] == "select") { string s = UI.Select("Which server?", new[] { "api-1 in London with a rather long description", "worker-1", "cache-1" }, x => x); Console.WriteLine("got " + s); }
if (args[0] == "day") { DateOnly d = new DatePicker("Which day?").Today(new(2027, 1, 11)).Start(new(2027, 1, 15)).Ask(); Console.WriteLine("got " + d.Day); }
if (args[0] == "slide") { int v = new Slider("How loud?").Default(60).Style(SliderStyles.Scale).Ask(); Console.WriteLine("got " + v); }
if (args[0] == "progress") { UI.Progress("Downloading", 100, t => { for (int i = 0; i < 100; i++) { t.Advance(); Thread.Sleep(60); } }); Console.WriteLine("end"); }
if (args[0] == "live") { UI.Live(live => { for (int i = 0; i <= 60; i++) { live.Show(new Pane().Title("Job").Add(string.Join(" ", Enumerable.Repeat("word", 25)) + " " + i)); Thread.Sleep(80); } }); Console.WriteLine("end"); }
if (args[0] == "tasks") { UI.Progress(p => { var one = p.Add("First", 60); var two = p.Add("Second"); var three = p.Add("Third", 200); for (int i = 0; i < 60; i++) { one.Advance(); three.Advance(); if (i == 30) UI.Say("said in between"); Thread.Sleep(80); } }); Console.WriteLine("end"); }
if (args[0] == "status") { UI.Status("Loading the tables of a very large database that has a long name", () => Thread.Sleep(4800)); Console.WriteLine("end"); }
if (args[0] == "steps") { new TaskList().Add("First", s => { s.Text("a rather long text that does not fit into a window that is narrow"); Thread.Sleep(2400); }).Add("Second", () => Thread.Sleep(2400)).Run(); Console.WriteLine("end"); }
'''
MOVING = {  # name: argument, text that shows that it runs, texts that must be there exactly once at the end
    "tasks: wider, then narrower": ("tasks", "First", ["line before", "said in between", "First", "Second", "Third"]),
    "status: wider, then narrower": ("status", "Loading", ["line before", "Loading"]),
    "steps: wider, then narrower": ("steps", "First", ["line before", "First", "Second"]),
}


class Run:
    def __init__(self, command, rows, cols, need=None, limit=6):
        self.size(rows, cols)
        self.master, slave = sc.open_terminal()
        fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", rows, cols, 0, 0))
        self.process = subprocess.Popen(command, stdin=slave, stdout=slave, stderr=slave, env=sc.ENV, start_new_session=True)
        sc.keep(self.master, slave, self.process)
        self.screen, self.slow, began = Screen(), 1.0, time.time()
        if need is not None:
            pump(self.master, self.screen, quiet=0, limit=20, need=need)
            self.slow = min(10.0, max(1.0, (time.time() - began) / 0.4))  # a busy computer answers a key late, too
        self.wait(limit=limit, need=need)

    @staticmethod
    def size(rows, cols):
        sc.ROWS, sc.COLS = rows, cols

    def wait(self, quiet=0.3, limit=1.2, need=None):
        pump(self.master, self.screen, quiet=quiet, limit=limit, need=need)
        while select.select([self.master], [], [], 0.01)[0]:  # never judge a half drawn frame
            try:
                rest = os.read(self.master, 65536)
            except OSError:
                break
            if not rest:
                break
            self.screen.feed(rest)

    def send(self, data):
        sc.send(self.master, data, lambda: self.wait(quiet=0.02, limit=0.1))

    def keys(self, text):
        for part in re.findall(r"<\w+>|[^<]+", text):
            self.send(KEYS.get(part, part.encode()))
            sc.answers(self.master, 0.8 * self.slow)
            self.wait(quiet=0.2 * self.slow, limit=0.8 * self.slow)

    def resize(self, rows, cols, answer=ANSWER):
        s, old_cols = self.screen, sc.COLS
        lines, y, x = [], s.y, s.x
        for i, row in enumerate(s.g):
            used = len("".join(row).rstrip())
            parts = [row[k:k + cols] for k in range(0, max(1, used), cols)] if s.alt is None and cols < old_cols else [row[:cols]]
            if i == s.y:
                y, x = len(lines) + min(s.x // cols, len(parts) - 1), min(s.x % cols if len(parts) > 1 else s.x, cols - 1)
            lines += [p + [" "] * (cols - len(p)) for p in parts]
        while len(lines) > rows and not "".join(lines[-1]).strip() and y < len(lines) - 1:
            lines.pop()
        cut = max(0, len(lines) - rows)
        s.g = lines[cut:] + [[" "] * cols for _ in range(rows - (len(lines) - cut))]
        s.y, s.x = max(0, min(rows - 1, y - cut)), x
        self.size(rows, cols)
        fcntl.ioctl(self.master, termios.TIOCSWINSZ, struct.pack("HHHH", rows, cols, 0, 0))
        try:  # a real terminal tells the program about the new size, this pty does not
            os.killpg(self.process.pid, signal.SIGWINCH)
        except (ProcessLookupError, PermissionError):
            pass
        sc.answers(self.master, answer)
        self.wait(quiet=0.3 * self.slow, limit=1.2 * self.slow)

    def lines(self):
        return ["".join(r).rstrip() for r in self.screen.g]

    def close(self):
        if self.process.poll() is None:
            self.process.kill()
        while self.process.poll() is None:  # macOS lets a program end only when somebody has read what it wrote
            self.wait(quiet=0, limit=0.05)
        os.close(self.master)


class Late(Run):
    """The same on a computer that is so busy that nothing happens for three seconds after Enter and after a new size."""
    def stands_still(self):
        os.killpg(self.process.pid, signal.SIGSTOP)
        threading.Timer(3, os.killpg, [self.process.pid, signal.SIGCONT]).start()

    def keys(self, text):
        if text == "<Enter>":
            self.stands_still()
        super().keys(text)

    def resize(self, rows, cols):
        self.stands_still()
        super().resize(rows, cols)


def verdict(run, *checks):
    """checks: (function that returns True when fine, explanation). A slow computer gets a second look."""
    if not all(ok() for ok, _ in checks):
        run.wait(quiet=1, limit=2)
    bad = [why for ok, why in checks if not ok()]
    lines = run.lines()
    picture = "\n".join("      |" + l for l in lines if l.strip())
    return bad, picture


def until(run, ok, seconds):
    """For output that is drawn all the time and so is never quiet: looks at the screen until it is
    as expected. A fixed time is too short when the computer is busy."""
    end = time.time() + seconds
    while not ok() and time.time() < end:
        began = time.time()
        run.wait(quiet=0.1, limit=0.1)
        # A program that ends closes its terminal first. From then on nothing waits for output any more.
        time.sleep(max(0.0, 0.02 - (time.time() - began)))


def prompts(job):
    name, app = job
    count = lambda run, t: sum(t in l for l in run.lines())
    if name == "ask: long text in a 40 column window":
        r = Run([*app, "ask"], 12, 40, "Project name?")
        r.keys(LONG)
        first = verdict(r, (lambda: count(r, "END") == 1, "the end of the text, where the user types, is not visible"))
        r.keys("<Home>")
        second = verdict(r, (lambda: count(r, "this-is-a-very") == 1, "after Home the start of the text is not visible"))
        result = first if first[0] else second
    elif name == "ask: window gets wider, no key pressed":
        r = Run([*app, "ask"], 12, 50, "Project name?")
        r.keys(LONG)
        r.resize(12, 100)
        result = verdict(r, (lambda: count(r, LONG) == 1, "the text does not use the new width until the next key"), (lambda: count(r, "Project name?") == 1, "the question is not there exactly once"))
    elif name == "ask: window gets narrower":
        r = Run([*app, "ask"], 12, 80, "Project name?")
        r.keys(LONG)
        r.resize(12, 50)
        r.keys("X")
        result = verdict(r, (lambda: count(r, "ENDX") == 1, "the end of the text is not visible"), (lambda: count(r, "Project name?") == 1, "the question is not there exactly once"),
                         (lambda: count(r, "line before") == 1, "earlier output was damaged"))
    elif name == "select: 30 column window":
        r = Run([*app, "select"], 12, 30, "cache-1")
        r.keys("<Down>")
        result = verdict(r, (lambda: count(r, "Which server?") == 1, "the question is not there exactly once"),
                         (lambda: count(r, "worker-1") == 1 and count(r, "api-1") == 1 and count(r, "cache-1") == 1, "an option is missing, double or mixed with old text"),
                         (lambda: len([l for l in r.lines() if l.strip()]) <= 6, "old lines are left on the screen"))
    elif name == "day: smaller, then big again":
        r = Run([*app, "day"], 20, 80, "Which day?")
        r.resize(8, 28)
        small = verdict(r, (lambda: count(r, "▐15▌") == 1, "the chosen day is not visible exactly once in the small window"), (lambda: max(map(len, r.lines())) <= 28, "wider than the window"))
        r.resize(20, 100)
        big = verdict(r, (lambda: count(r, "January 2027") == 1 and count(r, "▐15▌") == 1 and count(r, "Which day?") == 1, "the calendar is not there exactly once in the big window"),
                      (lambda: any("25  26  27  28  29  30  31" in l for l in r.lines()), "the last week does not come back"))
        r.keys("<Down>")
        r.keys("<Enter>")
        until(r, lambda: count(r, "got") == 1, 3)
        done = verdict(r, (lambda: count(r, "✓ Which day?  Fri, 22 Jan 2027") == 1 and count(r, "got 22") == 1 and count(r, "January") == 0, "old lines are left after the answer"))
        result = next((x for x in (small, big, done) if x[0]), done)
    elif name == "slide: the line grows with the window":
        r = Run([*app, "slide"], 12, 26, "How loud?")
        narrow = next((len(l) for l in r.lines() if "●" in l), 0)
        r.resize(12, 90)
        result = verdict(r, (lambda: 0 < narrow <= 26, "the line is not in the narrow window"), (lambda: count(r, "●") == 1 and any("●" in l and len(l) > narrow + 8 for l in r.lines()), "the line does not grow"),
                         (lambda: count(r, "How loud?") == 1 and count(r, "100") == 1, "old lines are left on the screen"))
    elif name in MOVING:
        arg, begins, once = MOVING[name]
        r = Run([*app, arg], 14, 80, limit=0.1)
        until(r, lambda: count(r, begins) == 1, 15)
        r.resize(14, 120)
        until(r, lambda: arg != "tasks" or max(map(len, r.lines())) > 100, 2)
        wide = max(map(len, r.lines()))
        r.resize(14, 45)
        until(r, lambda: count(r, "end") == 1, END)
        result = verdict(r, (lambda: arg != "tasks" or wide > 100, "the bars do not grow with the window"),
                         *[(lambda t=t: count(r, t) == 1, f"'{t}' is not there exactly once") for t in once],
                         (lambda: r.screen.visible, "the cursor is not visible"))
    elif name.startswith("live"):
        r = Run([*app, "live"], 14, 80, limit=0.1)
        until(r, lambda: count(r, "Job") == 1, 15)
        r.resize(14, 120)
        until(r, lambda: any(l.startswith("╭") and len(l) > 100 for l in r.lines()), 2)
        wide = max(map(len, r.lines()))
        r.resize(14, 45)
        until(r, lambda: count(r, "end") == 1, END)
        result = verdict(r, (lambda: wide > 100, "the pane does not grow with the window"), (lambda: count(r, "╭─ Job") == 1 and count(r, "╰") == 1, "old lines are left on the screen"),
                         (lambda: count(r, "line before") == 1, "earlier output was damaged"), (lambda: max(map(len, r.lines())) <= 45, "wider than the window"))
    else:
        r = Run([*app, "progress"], 10, 80, limit=0.1)
        until(r, lambda: count(r, "Downloading") == 1, 15)
        r.resize(10, 120)
        until(r, lambda: max(map(len, r.lines())) > 90, 2)
        wide = max(map(len, r.lines()))
        r.resize(10, 45)
        bars = lambda: [l for l in r.lines() if "Downloading" in l or "░" in l or "█" in l]
        narrow = verdict(r, (lambda: wide > 90, "the bar does not grow with the window"), (lambda: len(bars()) == 1, "more than one line of the bar is on the screen"))
        until(r, lambda: count(r, "end") == 1, END)
        result = narrow if narrow[0] else verdict(r, (lambda: count(r, "100/100") == 1 or count(r, "100%") == 1, "the finished bar is not there exactly once"))
    r.close()
    return name, *result


def open_page(page, rows, cols, run=Run, limit=15):
    """Opens a page and waits until it is there: its last line begins with "Esc back". Any other Esc says nothing, because the menu
    shows one too while somebody searches, and beside its list there can be a picture of the whole page."""
    r = run(["dotnet", SHOWCASE], rows, cols, "Consolette")
    r.keys(page)
    r.keys("<Enter>")
    opened = lambda: r.lines()[-1].strip().startswith("Esc back")
    until(r, opened, limit)
    if not opened():  # else two menus would be compared, and they are the same
        r.close()
        raise RuntimeError(f"the page {page!r} did not open")
    r.wait(quiet=0.4, limit=4)
    return r


def pages(page):
    if page == "menu in 30x8":
        r = Run(["dotnet", SHOWCASE], 8, 30, "Consolette")
        result = verdict(r, (lambda: any("▶" in l for l in r.lines()), "no menu entry is visible"))
        r.close()
        return page, *result
    if page == "input: every field can be reached in 50x20":
        r = open_page("input", 20, 50)
        hidden = []
        for i in range(14):
            focused = lambda: any("▸" in l for l in r.lines())
            until(r, focused, 4)
            if not focused():
                hidden.append(i + 1)
            r.keys("<Tab>")
        result = verdict(r, (lambda: not hidden, f"the focused field is not on the screen, field number {hidden}"))
        r.close()
        return page, *result
    if page in LATE:
        r = open_page("table", *LATE[page], Late)
        lines = r.lines()
        r.close()
        return page, [] if lines[0].strip().startswith("Table  1 of") else ["the check goes on before the page is there"], "\n".join("      |" + l for l in lines if l.strip())
    if page in (LATE_KEY, LATE_SIZE):
        size = SIZES[1]
        if page == LATE_KEY:
            r = Late(["dotnet", SHOWCASE], *size, "Consolette")
            r.slow = 10  # the start tells it on such a computer
            r.keys("table")
            r.keys("<Enter>")
        else:
            r = open_page("table", *SIZES[0], Late)
            r.resize(*size)
        after = r.lines()
        r.close()
        fresh = open_page("table", *size)
        same = fresh.lines()
        fresh.close()
        return page, [] if after == same else ["the check goes on with the old picture"], "\n".join("      |" + l for l in after if l.strip())
    if page == NEVER:
        try:
            open_page("no page has this name", 30, 100, limit=1).close()
        except RuntimeError:
            return page, [], ""
        return page, ["the check goes on with the menu"], ""
    r = open_page(page, 30, 100)
    problems, picture, footers = [], "", {}
    for rows, cols in SIZES:
        r.resize(rows, cols)
        fresh = open_page(page, rows, cols)
        if r.lines() != fresh.lines():  # a second look, for a slow computer
            r.wait(quiet=1, limit=2)
            fresh.wait(quiet=1, limit=2)
        after, same = r.lines(), fresh.lines()
        fresh.close()
        footers[cols] = after[-1]
        if after != same:
            problems.append(f"{cols}x{rows}: differs from a fresh start at this size")
        elif not footers[140].startswith(after[-1]):
            problems.append(f"{cols}x{rows}: page text runs into the bottom line: {after[-1].strip()!r}")
        if problems and not picture:
            picture = "\n".join("      |" + l for l in after if l.strip())
    r.close()
    return f"page {page}", problems, picture


def job(item):
    kind, value = item
    try:
        # A frame that is on its way to the terminal in the moment of the resize can leave an old line
        # behind, about 1 in 12 times on a busy computer. A fault in the code fails every time.
        for attempt in range(3 if kind == "prompt" and (value[0] in MOVING or value[0].startswith(("progress", "live"))) else 1):
            result = (prompts if kind == "prompt" else pages)(value)
            if not result[1]:
                break
        return result
    except Exception as e:  # a crash of the program under test must be a failure, not a stop
        return str(value[0] if kind == "prompt" else value), [f"{type(e).__name__}: {e}"], ""


def main():
    if not os.path.exists(LIBRARY):
        sys.exit("resize_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-resize-"))
    with open(os.path.join(work, "resize.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                f'<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w") as f:
        f.write(PROGRAM)
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), work)
    r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if r.returncode:
        print(r.stdout[-2000:])
        sys.exit("resize_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "resize.dll")]
    names = ["ask: long text in a 40 column window", "ask: window gets wider, no key pressed", "ask: window gets narrower",
             "select: 30 column window", "day: smaller, then big again", "slide: the line grows with the window", "progress: wider, then narrower", "live: wider, then narrower", *MOVING]
    jobs = [("prompt", (n, app)) for n in names] + [("page", p) for p in ["menu in 30x8", "input: every field can be reached in 50x20", *LATE, LATE_KEY, LATE_SIZE, NEVER, *STATIC]]
    failed = 0
    with multiprocessing.get_context("fork").Pool(min(12, 2 * os.cpu_count())) as pool:
        for name, problems, picture in pool.imap(job, jobs):
            print(("FAIL " if problems else "PASS ") + name)
            for p in problems:
                print("     ", p)
            if problems and SHOW:
                print(picture)
            failed += bool(problems)
    shutil.rmtree(work)
    print(f"resize_check: {len(jobs)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
