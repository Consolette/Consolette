"""Real screen test: starts the showcase at several window sizes, presses keys and
compares the resulting SCREEN (not the raw bytes).

usage: python3 tests/terminal/screen_check.py <path to Consolette.Showcase.dll> [--show]

Rules that must hold for every layout of the menu:
  1. it never crashes, at any window size;
  2. the dashboard beside the first entry goes on without a key;
  3. Down changes the screen, and the title stays on its row;
  4. Down, Down, Down, Up, Up, Up gives exactly the same screen again, where the pictures beside the list stand still.

Rules for every page in the menu:
  5. Enter opens the page and the application stays open until the user leaves it;
  6. the last line shows the keys, with Esc;
  7. keys named in that line work: with arrows in it, Right changes the page;
  8. Esc goes back to the menu with the same entry selected, and a page can be opened again;
  9. on the page "input" the user can really type;
  10. q in the menu ends the program and gives the old screen back without extra lines, also when the computer is busy.
"""
import fcntl, multiprocessing, os, pty, re, select, signal, struct, subprocess, sys, termios, threading, time, unicodedata
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import person

DLL = os.path.abspath(sys.argv[1])
SHOW = "--show" in sys.argv
ENV = dict(os.environ, TERM="xterm-256color", COLORTERM="truecolor", DOTNET_NOLOGO="1")
COLS, ROWS = 100, 30
LATE = 60  # seconds for the picture after a key. It is there at once, but on a full computer every one of nine arrows has taken more than two


class Screen:
    def __init__(self):
        self.g = [[" "] * COLS for _ in range(ROWS)]
        self.x = self.y = 0
        self.saved = (0, 0)
        self.alt = None
        self.visible = True
        self.modes = set()  # what is switched on now, for example 2004: the terminal puts marks around a pasted text
        self.kept = {}  # how a mode was when a program has asked the terminal to remember it
        self.pending = b""

    def lf(self):
        if self.y == ROWS - 1:
            self.g.pop(0)
            self.g.append([" "] * COLS)
        else:
            self.y += 1

    def put(self, c):
        """Writes a character. Wide ones, such as emoji, use two cells: the character and an empty text."""
        before = self.x - 1
        while before > 0 and self.g[self.y][before] == "": before -= 1
        if before >= 0 and (unicodedata.combining(c) or c in "\u200d\ufe0e\ufe0f" or self.g[self.y][before].endswith("\u200d")):
            self.g[self.y][before] += c  # belongs to the character before
            if c == "\ufe0f" and self.x == before + 1 and self.x < COLS:
                self.g[self.y][self.x] = ""
                self.x += 1
            return
        size = 2 if unicodedata.east_asian_width(c) in "WF" else 1
        if self.x + size > COLS:
            self.x = 0
            self.lf()
        row = self.g[self.y]
        for x in range(self.x, self.x + size):  # half a wide character does not stay
            if row[x] == "" and x == self.x: row[x - 1] = " "
            if x + 1 < COLS and row[x + 1] == "" and x == self.x + size - 1: row[x + 1] = " "
        row[self.x : self.x + size] = [c] + [""] * (size - 1)
        self.x += size

    def feed(self, data):
        data = self.pending + data
        m = re.search(rb"(\x1b(\[[?>=<\d;]*|\][^\x07\x1b]*\x1b?)?|[\xc0-\xff][\x80-\xbf]{0,2})$", data)
        cut = m.start() if m and not (m.group(0)[0] >= 0xC0 and len(m.group(0)) == (2 if m.group(0)[0] < 0xE0 else 3 if m.group(0)[0] < 0xF0 else 4)) else len(data)
        self.pending, text = data[cut:], data[:cut].decode("utf-8", "ignore")
        i = 0
        while i < len(text):
            c = text[i]
            if c == "\x1b":
                m = re.compile(r"\x1b\[([?>=<]?)([\d;]*)([ -/]*)([@-~])").match(text, i)
                if m:
                    self.csi(m.group(1), m.group(2), m.group(4))
                    i = m.end()
                    continue
                m = re.compile(r"\x1b\][^\x07\x1b]*(\x07|\x1b\\)").match(text, i)
                if m:
                    i = m.end()
                    continue
                if text[i + 1 : i + 2] == "7":
                    self.saved = (self.x, self.y)
                elif text[i + 1 : i + 2] == "8":
                    self.x, self.y = self.saved
                i += 3 if text[i + 1 : i + 2] in "()" else 2
                continue
            if c == "\r":
                self.x = 0
            elif c == "\n":
                self.lf()
            elif c == "\b":
                self.x = max(0, self.x - 1)
            elif c == "\t":
                self.x = min(COLS - 1, (self.x // 8 + 1) * 8)
            elif c >= " ":
                self.put(c)
            i += 1

    def csi(self, private, args, final):
        n = [int(a) if a else 0 for a in args.split(";")]
        one = max(1, n[0])
        if private == "?":
            if final in "hl": (self.modes.update if final == "h" else self.modes.difference_update)(n)
            if final == "s": self.kept.update((mode, mode in self.modes) for mode in n)
            if final == "r": self.modes = {mode for mode in self.modes | set(n) if self.kept.get(mode, mode in self.modes) or mode not in n}
            if 1049 in n and final == "h":
                self.alt = (self.g, self.x, self.y)
                self.g = [[" "] * COLS for _ in range(ROWS)]
            elif 1049 in n and final == "l" and self.alt:
                rows, x, y = self.alt  # the window can have another size meanwhile
                cut = max(0, y + 1 - ROWS)
                self.g = [(row + [" "] * COLS)[:COLS] for row in (rows + [[]] * ROWS)[cut:cut + ROWS]]
                self.x, self.y, self.alt = min(x, COLS - 1), y - cut, None
            elif 25 in n:
                self.visible = final == "h"
            return
        if private:
            return
        if final == "A": self.y = max(0, self.y - one)
        elif final == "B": self.y = min(ROWS - 1, self.y + one)
        elif final == "C": self.x = min(COLS - 1, self.x + one)
        elif final == "D": self.x = max(0, self.x - one)
        elif final == "G": self.x = one - 1
        elif final == "d": self.y = min(ROWS, one) - 1
        elif final in "Hf":
            self.y = min(ROWS, one) - 1
            self.x = min(COLS, max(1, n[1] if len(n) > 1 else 1)) - 1
        elif final == "s": self.saved = (self.x, self.y)
        elif final == "u": self.x, self.y = self.saved
        elif final == "K":
            a, b = {0: (self.x, COLS), 1: (0, self.x + 1), 2: (0, COLS)}[n[0]]
            for k in range(a, min(b, COLS)): self.g[self.y][k] = " "
        elif final == "J":
            if n[0] == 0:
                for k in range(self.x, COLS): self.g[self.y][k] = " "
                rng = range(self.y + 1, ROWS)
            else:
                rng = range(ROWS)
            for r in rng: self.g[r] = [" "] * COLS
        elif final == "S":
            for _ in range(one): self.g.pop(0); self.g.append([" "] * COLS)
        elif final == "T":
            for _ in range(one): self.g.pop(); self.g.insert(0, [" "] * COLS)

    def show(self):
        rows = ["".join(r).rstrip() for r in self.g]
        last = max([i for i, r in enumerate(rows) if r] + [self.y])
        for i, r in enumerate(rows[: last + 1]):
            print(f"  {i + 1:2}|{r}")
        print(f"  cursor: row {self.y + 1}, column {self.x + 1}, visible={self.visible}")


def send(master, data, read, limit=20):
    """Writes keys and reads at the same time, like a terminal. Else a long piece and the pictures that it makes wait for each other for ever."""
    def write():
        left = data
        while left:
            left = left[os.write(master, left):]

    writer = threading.Thread(target=write, daemon=True)
    writer.start()
    writer.join(0.02)
    until = time.time() + limit
    while writer.is_alive() and time.time() < until:
        read()
        writer.join(0.01)
    if writer.is_alive():
        raise TimeoutError(f"the program does not read its keys, {len(data)} bytes were sent")


def open_terminal():
    """A new terminal. With many at the same moment macOS refuses one now and then although it has enough of them."""
    for attempt in range(20):
        try:
            return os.openpty()
        except OSError:
            time.sleep(0.05 * (attempt + 1))
    return os.openpty()


KEPT = {}  # our own end of a terminal, and the program in it


def keep(master, slave, process):
    """Our own end stays open while the program runs. When a program that ends was the last one with the terminal, macOS now and then
    throws away what it has just written: 30 times of 4,000 with "echo hello", and never with this."""
    if master in KEPT:
        os.close(KEPT[master][0])  # of an earlier terminal with the same number
    KEPT[master] = slave, process


def let_go(master):
    """Closes our end when the program has ended and everything is read. From then on reading says that nothing more comes."""
    if master in KEPT and KEPT[master][1].poll() is not None and not select.select([master], [], [], 0)[0]:
        os.close(KEPT.pop(master)[0])


def pump(master, screen, quiet=0.4, limit=8.0, need=None, until=None):
    """Reads until the output is quiet; with need, first waits for that text, with until for what this function wants.
    A busy computer is quiet before it answers, so wait for the answer and not for a time."""
    raw, end, last = b"", time.time() + limit, time.time()
    while time.time() < end:
        if select.select([master], [], [], 0.05)[0]:
            try:
                chunk = os.read(master, 65536)
            except OSError:
                break
            if not chunk:
                break
            raw += chunk
            screen.feed(chunk)
            last = time.time()
            continue
        let_go(master)
        if time.time() - last > quiet and (need is None or need in "\n".join(text(screen))) and (until is None or until()):
            break
    return raw


def answers(master, seconds):
    """Waits for the first sign of a program after a key or a new size, but not longer than this. As long as a busy computer has not answered,
    it is quiet, and the old picture is still there."""
    return bool(select.select([master], [], [], seconds)[0])


def text(screen):
    return ["".join(r).rstrip() for r in screen.g]


def ends(process, master, screen, limit):
    """Reads until the program has ended, and says whether it has. As long as nobody reads its last output, no program can end."""
    end = time.time() + limit
    pump(master, screen, quiet=0, limit=limit, until=lambda: process.poll() is not None)
    try:
        process.wait(max(0.01, end - time.time()))  # it can close the terminal a moment before
    except subprocess.TimeoutExpired:
        return False
    pump(master, screen, quiet=0, limit=2)
    return True


def check(rows, cols):
    global ROWS, COLS
    ROWS, COLS = rows, cols
    master, slave = open_terminal()
    fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", rows, cols, 0, 0))
    # Raw mode: no echo, no canonical buffering, so arrow-key bytes reach the
    # program without the kernel echoing "^[[B" back onto the screen.
    mode = termios.tcgetattr(slave)
    mode[3] = mode[3] & ~(termios.ECHO | termios.ICANON)
    mode[6][termios.VMIN] = 0
    mode[6][termios.VTIME] = 0
    termios.tcsetattr(slave, termios.TCSANOW, mode)
    p = subprocess.Popen(["dotnet", DLL], stdin=slave, stdout=slave, stderr=slave, env=ENV, start_new_session=True)
    os.close(slave)
    screen, problems = Screen(), []
    raw = pump(master, screen, need="Consolette")
    first = text(screen)
    title = next((i for i, r in enumerate(first) if "Consolette" in r), None)
    if b"Unhandled exception" in raw or title is None:
        problems.append("crash or no title at start")
    else:
        def send(b):
            try:
                os.write(master, b)
            except OSError:
                pass

        def entry():
            return next((row for row in (r.split("\u2502")[0] for r in text(screen)) if "\u25b6" in row), "")

        raw += pump(master, screen, until=lambda: text(screen) != first)
        if text(screen) == first: problems.append("the dashboard beside the list stands still")
        # Ten entries further down nothing moves by itself, so there every difference comes from the keys.
        dashboard = entry()
        send(b"\x1b[6~"); raw += pump(master, screen, until=lambda: entry() != dashboard)
        if entry() == dashboard: problems.append("PgDn does not go on in the list")
        first = text(screen)
        send(b"\x1b[B"); raw += pump(master, screen, until=lambda: text(screen) != first)
        down = text(screen)
        if SHOW: print("\n".join(down))
        if down == first: problems.append("Down changed nothing")
        if down[title] != first[title]: problems.append("the title row changed after Down")
        for key in (b"\x1b[B", b"\x1b[B", b"\x1b[A", b"\x1b[A", b"\x1b[A"):
            before = text(screen)
            send(key); raw += pump(master, screen, until=lambda: text(screen) != before)
        for i, (a, b) in enumerate(zip(first, text(screen))):
            if a != b:
                problems.append(f"row {i + 1} differs after 3 x Down, 3 x Up: {a!r} -> {b!r}")
                break
        if b"Unhandled exception" in raw: problems.append("crash after a key")
    if p.poll() is None:
        try: os.write(master, b"q")
        except OSError: pass
        if not ends(p, master, screen, 15): problems.append("q did not quit"); p.kill()
    os.close(master)
    print(f"{'FAIL' if problems else 'PASS'} {rows} rows x {cols} columns", *problems, sep="  ")
    return not problems


def start(rows, cols, before=""):
    global ROWS, COLS
    ROWS, COLS = rows, cols
    master, slave = open_terminal()
    fcntl.ioctl(slave, termios.TIOCSWINSZ, struct.pack("HHHH", rows, cols, 0, 0))
    screen = Screen()
    screen.feed(before.encode())
    p = subprocess.Popen(["dotnet", DLL], stdin=slave, stdout=slave, stderr=slave, env=ENV, start_new_session=True)
    keep(master, slave, p)
    return p, master, screen


def check_page(job):
    """Opens one page of the menu, uses it, goes back, opens it again and quits. busy: the computer finds no time for the program after q."""
    index, (name, title), *busy = job
    p, master, screen = start(30, 100, "shell line 1\r\nshell line 2\r\n")
    shell = text(screen)
    problems = []

    def press(keys, quiet=0.3, until=None, pause=0.03):
        """Presses keys and reads the answer. until: what must come of it; a busy computer gets time for it."""
        for key in keys:
            try: os.write(master, key)
            except OSError: return
            time.sleep(pause)
        pump(master, screen, quiet=quiet, limit=2.5)
        end = time.time() + LATE
        while until and p.poll() is None and not until() and time.time() < end:
            pump(master, screen, quiet=0.1, limit=0.3)

    def in_menu(): return "Consolette Showcase" in "\n".join(text(screen)[:4])

    def last_line(): return next((r for r in reversed(text(screen)) if r.strip()), "")

    def on_page(): return not in_menu() and "Esc" in last_line()

    def ended(limit=0.3): return ends(p, master, screen, limit)

    def last_words():
        pump(master, screen, quiet=0.2, limit=1)
        return f"code {p.returncode}: " + " / ".join(r.strip() for r in text(screen) if r.strip())[-600:]

    def selected():
        # Only the list: beside it is a picture of the page, and some of them move or have arrows of their own.
        return next((menu for menu in (r.split("\u2502")[0] for r in text(screen)) if "\u25b6" in menu), None)

    def on_entry():
        # A long title is cut in the menu and ends with "…".
        shown = (selected() or "").split("\u25b6")[-1].strip()
        return shown == title or (len(shown) > 8 and shown.endswith("\u2026") and title.startswith(shown[:-1].rstrip()))

    try:
        pump(master, screen, need="Consolette Showcase")
        press([b"\x1b[6~"] * (index // 10) + [b"\x1b[B"] * (index % 10), pause=0.01)  # PgDn goes ten entries down
        # On a busy computer the last arrow key may be drawn later than the others.
        end = time.time() + LATE
        while not on_entry() and time.time() < end:
            pump(master, screen, quiet=0.1, limit=0.3)
        menu = selected()
        if not on_entry(): problems.append(f"the entry {title!r} is not selected in the menu, but {menu!r}")
        press([b"\r"], until=on_page)
        if ended():
            problems.append(f"the program ended after Enter, {last_words()}")
            return name, problems
        page = text(screen)
        if in_menu(): problems.append("Enter did not open the page")
        hint = last_line()
        if "Esc" not in hint: problems.append(f"no key hints in the last line: {hint.strip()[:50]!r}")
        if "\u2190" in hint or "\u2192" in hint:
            press([b"\x1b[C"], until=lambda: text(screen) != page)
            if text(screen) == page: problems.append("Right changed nothing")
        if name == "input":
            press([b"h", b"e", b"l", b"l", b"o"], until=lambda: "hello" in "\n".join(text(screen)))
            if "hello" not in "\n".join(text(screen)): problems.append("typed text is not visible")
        for attempt in ("first", "second"):
            press([b"\x1b"], quiet=0.5, until=lambda: in_menu() and selected() == menu)
            if ended():
                problems.append(f"the program ended after Esc ({attempt} time), {last_words()}")
                return name, problems
            if not in_menu():
                problems.append(f"Esc did not go back to the menu ({attempt} time)")
                return name, problems
            if selected() != menu: problems.append(f"another entry is selected after going back: {selected()!r}")
            if attempt == "first": press([b"\r"], until=on_page)
        if busy:
            os.killpg(p.pid, signal.SIGSTOP)
            threading.Timer(1.5, os.killpg, [p.pid, signal.SIGCONT]).start()
        press([b"q"])
        if not ended(15): problems.append("q did not quit")
        after = text(screen)
        if after[:2] != shell[:2]: problems.append("the text above the program was changed")
        if screen.y > 3: problems.append(f"{screen.y - 2} empty lines were added to the shell")
        return name, problems
    finally:
        if p.poll() is None: p.kill()
        os.close(master)


def size_job(size):
    passed = check(*size)
    sys.stdout.flush()  # a pool worker is stopped without flushing
    return passed


if __name__ == "__main__":
    listing = subprocess.run(["dotnet", DLL, "--list"], capture_output=True, text=True, env=ENV).stdout
    pages = [tuple(line.split(None, 1)) for line in listing.splitlines() if line.strip()]  # name and title
    ok = bool(pages)
    # Several at a time, each in its own process with its own terminal. They mostly wait.
    with multiprocessing.get_context("fork").Pool(min(12, 2 * os.cpu_count())) as pool:
        sizes = pool.map_async(size_job, [(24, 80), (30, 100), (40, 120), (50, 160), (60, 200)], 1)
        jobs = list(enumerate((n, t.strip()) for n, t in pages))
        jobs.insert(1, (*jobs[0], "busy"))  # the first page moves, so there the program still writes a lot
        for (*_, last), (name, problems) in zip(jobs, pool.imap(check_page, jobs, 1)):
            print(f"{'FAIL' if problems else 'PASS'} page {name}{' on a busy computer' if last == 'busy' else ''}", *problems, sep="  ")
            ok = ok and not problems
        ok = all(sizes.get()) and ok
    sys.exit(0 if ok else 1)
