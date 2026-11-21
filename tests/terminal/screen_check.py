"""Real screen test: starts the showcase at several window sizes, presses keys and
compares the resulting SCREEN (not the raw bytes).

usage: python3 tests/terminal/screen_check.py <path to Consolette.Showcase.dll> [--show]

Rules that must hold for every layout of the menu:
  1. it never crashes, at any window size;
  2. Down changes the screen, and the title stays on its row;
  3. Down, Down, Down, Up, Up, Up gives exactly the first screen again.
"""
import fcntl, os, pty, re, select, struct, subprocess, sys, termios, time

DLL = os.path.abspath(sys.argv[1])
SHOW = "--show" in sys.argv
ENV = dict(os.environ, TERM="xterm-256color", COLORTERM="truecolor", DOTNET_NOLOGO="1")
COLS, ROWS = 100, 30


class Screen:
    def __init__(self):
        self.g = [[" "] * COLS for _ in range(ROWS)]
        self.x = self.y = 0
        self.saved = (0, 0)
        self.alt = None
        self.visible = True
        self.pending = b""

    def lf(self):
        if self.y == ROWS - 1:
            self.g.pop(0)
            self.g.append([" "] * COLS)
        else:
            self.y += 1

    def feed(self, data):
        data = self.pending + data
        m = re.search(rb"(\x1b(\[[?>=\d;]*)?|[\xc0-\xff][\x80-\xbf]{0,2})$", data)
        cut = m.start() if m and not (m.group(0)[0] >= 0xC0 and len(m.group(0)) == (2 if m.group(0)[0] < 0xE0 else 3 if m.group(0)[0] < 0xF0 else 4)) else len(data)
        self.pending, text = data[cut:], data[:cut].decode("utf-8", "ignore")
        i = 0
        while i < len(text):
            c = text[i]
            if c == "\x1b":
                m = re.compile(r"\x1b\[([?>=]?)([\d;]*)([ -/]*)([@-~])").match(text, i)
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
                if self.x >= COLS:
                    self.x = 0
                    self.lf()
                self.g[self.y][self.x] = c
                self.x += 1
            i += 1

    def csi(self, private, args, final):
        n = [int(a) if a else 0 for a in args.split(";")]
        one = max(1, n[0])
        if private == "?":
            if 1049 in n and final == "h":
                self.alt = (self.g, self.x, self.y)
                self.g = [[" "] * COLS for _ in range(ROWS)]
            elif 1049 in n and final == "l" and self.alt:
                self.g, self.x, self.y = self.alt
                self.alt = None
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


def pump(master, screen, quiet=0.4, limit=8.0, need=None):
    """Reads until the output is quiet; with need, first waits for that text."""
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
        elif time.time() - last > quiet and (need is None or need in "\n".join(text(screen))):
            break
    return raw


def text(screen):
    return ["".join(r).rstrip() for r in screen.g]


def check(rows, cols):
    global ROWS, COLS
    ROWS, COLS = rows, cols
    master, slave = pty.openpty()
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
        send(b"\x1b[B"); raw += pump(master, screen)
        down = text(screen)
        if SHOW: print("\n".join(down))
        if down == first: problems.append("Down changed nothing")
        if down[title] != first[title]: problems.append("the title row changed after Down")
        for key in (b"\x1b[B", b"\x1b[B", b"\x1b[A", b"\x1b[A", b"\x1b[A"):
            send(key); raw += pump(master, screen)
        for i, (a, b) in enumerate(zip(first, text(screen))):
            if a != b:
                problems.append(f"row {i + 1} differs after 3 x Down, 3 x Up: {a!r} -> {b!r}")
                break
        if b"Unhandled exception" in raw: problems.append("crash after a key")
    if p.poll() is None:
        try: os.write(master, b"q")
        except OSError: pass
        try: p.wait(5)
        except subprocess.TimeoutExpired: problems.append("q did not quit"); p.kill()
    os.close(master)
    print(f"{'FAIL' if problems else 'PASS'} {rows} rows x {cols} columns", *problems, sep="  ")
    return not problems


results = [check(r, c) for r, c in ((24, 80), (30, 100), (40, 120), (50, 160), (60, 200))]
sys.exit(0 if all(results) else 1)
