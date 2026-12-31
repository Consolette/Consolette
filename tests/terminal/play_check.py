#!/usr/bin/env python3
"""Checks the page of a component in the showcase app and its right side, where it is tried out, in a real pseudo-terminal.

usage: python3 tests/terminal/play_check.py [--show]

  1. a question gets the keys of the user, shows its answer and gives the keys back with Ctrl+E and with Esc twice, also when
     both come in one go;
  2. letters are text where a text is typed, and commands where not;
  3. c puts exactly the code of the picture into the clipboard, or says that the terminal cannot do that;
  4. what moves goes on without a key, stands still at its end and starts again with Enter;
  5. in a narrower or wider window the knobs go below the picture or beside it, and nothing of the old picture is left;
  6. q, Esc and Ctrl+C leave a clean terminal, also while the component has the keys; while a text is marked Ctrl+C copies it;
  7. the film of a dialog stays long enough at every picture to read it.
Needs a finished Release build. Works on macOS and Linux. Runs in under a minute.
"""
import base64, os, re, signal, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic  # it puts "-" before the arguments, so the next line can be imported too
import resize_check as rc
from input_check import CTRL_C, DOWN, ENTER, ESC, RIGHT, UP

SHOWCASE = os.path.join(ic.ROOT, "samples", "Consolette.Showcase", "bin", "Release", "net10.0", "Consolette.Showcase.dll")
CTRL_E, CTRL_V, SHIFT_LEFT = b"\x05", b"\x16", b"\x1b[1;2D"


class App(ic.Tool):
    """The showcase app with the page of a component, already on its right side when it is tried out."""
    size = staticmethod(rc.Run.size)
    resize = rc.Run.resize

    def __init__(self, page, rows=30, cols=110, tried=True, env=None):
        super().__init__(SHOWCASE, rows=rows, cols=cols, need="type to search", env=env)
        self.problem = []
        self.keys(":")
        self.see("Go to")
        self.keys(page)
        self.keys(ENTER)
        self.see("Tab try it out")
        if tried:
            self.keys("\t")
            self.see("▶ ")

    def text(self):
        return "\n".join(self.lines())

    def see(self, *texts, without=(), seconds=6):
        """Waits until all texts are there. A slow computer gets more time, a wrong picture is a problem."""
        end = time.time() + seconds
        fine = lambda: all(t in self.text() for t in texts) and not any(t in self.text() for t in without)
        while not fine() and time.time() < end:
            self.wait(quiet=0.05, limit=0.15)
        if not fine():
            self.problem.append(f"expected {texts}{f' and not {without}' if without else ''}, but the screen shows\n" + "\n".join("      |" + line for line in self.lines()))
        return self

    def until(self, fine, problem, seconds=6):
        """Waits until something is true. A frame that is only half drawn is not judged."""
        end = time.time() + seconds
        while not fine() and time.time() < end:
            self.wait(quiet=0.05, limit=0.15)
        if not fine():
            self.problem.append(problem)

    def leave(self, *keys):
        """The last keys. Then the terminal must be as it was before."""
        self.keys(*keys)
        self.end()
        if self.lines():
            self.problem.append(f"something is left on the screen: {self.lines()}")
        checks = (self.screen.alt is None, "the normal screen is not back"), (self.process.returncode == 0, f"exit code {self.process.returncode}")
        return self.problem + self.problems(*checks)[0]


def question():
    t = App("select")
    t.keys(ENTER)
    t.see("This has the keys", "❯ London")
    t.keys(DOWN, "du")
    t.see("❯ Durham", without=("Bolton ",))
    t.keys(ENTER)
    t.see('The program gets  "Durham"', "Enter ask again")
    t.keys(ENTER)
    t.see("❯ London", without=("The program gets",))
    t.keys(CTRL_E)
    t.see("▶ Style", without=("This has the keys",))
    return t.leave("q")


def esc_twice():
    t = App("textbox")
    t.keys(ENTER, "quick café")
    t.see("quick café")  # q does not quit, and c and r are letters
    t.keys(ESC)
    t.see("Left with Esc")
    t.keys(ESC)
    t.see("▶ Style", without=("This has the keys", "Done"))
    t.keys(ENTER)
    t.see("This has the keys")
    t.keys(ESC + ESC)  # a fast finger: both keys come at once
    t.see("▶ Style", without=("This has the keys", "Done"))
    t.keys(ESC)
    t.see("Tab try it out")
    t.keys(ESC)
    t.see("type to search")
    return t.leave(ESC)


def letters():
    t = App("rule")
    t.keys(DOWN, " traced quick")
    t.see('new Rule("Release 2.0 traced quick")')
    t.keys(UP, "/", "dou")
    t.see("RuleStyles.Double", "═")
    t.keys(ENTER, "r")
    t.see('new Rule("Release 2.0").Print();', without=("═",))
    return t.leave("q")


def copy():
    t = App("sparkline")
    t.keys(RIGHT, "c")
    t.see("The code is in the clipboard")
    copied = [base64.b64decode(code).decode() for code in re.findall(rb"\x1b\]52;c;([A-Za-z0-9+/=]+)", t.raw)]
    if len(copied) != 1 or not re.fullmatch(r"double\[\] values = \[[\d, ]+\];\n\nnew Sparkline\(values\)\s*\.Style\(SparklineStyles\.\w+\)\s*\.Print\(\);", copied[0]):
        t.problem.append(f"wrong text in the clipboard: {copied}")
    t.keys(DOWN)
    t.see("▶ Data", without=("clipboard",))
    return t.leave("q")


def cannot_copy():
    t = App("sparkline", env={"TERM_PROGRAM": "Apple_Terminal"})
    t.keys("c")
    t.see("This terminal cannot copy, use the mouse")
    if b"\x1b]52;" in t.raw:
        t.problem.append("the terminal gets a text for the clipboard all the same")
    t.keys(DOWN)
    t.see("▶ Data", without=("cannot copy",))
    return t.leave("q")


def moves():
    t = App("progress")
    t.see("✓ video.mp4", "✓ sound.wav", seconds=20)  # without a key it goes on to its end
    before = t.text()
    t.wait(quiet=0.5, limit=1)
    if t.text() != before:
        t.problem.append("it does not stand still at its end")
    t.send(ENTER)  # not "keys": they wait until nothing moves any more
    t.see("video.mp4", without=("✓ video.mp4", "✓ sound.wav"))
    t.see("✓ video.mp4", "✓ sound.wav", seconds=20)
    return t.leave("q")


def cannot_copy_a_mark():
    t = App("textbox", env={"TERM_PROGRAM": "Apple_Terminal"})
    t.keys(ENTER, "Ann ", *[SHIFT_LEFT] * 4)
    t.see("Ctrl+C copy")
    t.keys(CTRL_C)
    t.see("This terminal cannot copy, but Ctrl+V has the text", without=("Ctrl+C copy",))
    if b"\x1b]52;" in t.raw:
        t.problem.append("the terminal gets a text for the clipboard all the same")
    t.keys(CTRL_V)
    t.see("Ann Ann", without=("cannot copy",))
    return t.leave(CTRL_C)


def films():
    t, began = App("dialog", tried=False), []
    for picture in ("✓ Send the report?", "▐ Yes ▌", "▐ No ▌", "▐ Yes ▌", "✓ Send the report?"):
        t.see(picture, seconds=20)
        began.append(time.monotonic())
    stayed = [after - before for before, after in zip(began[1:], began[2:])]
    if min(stayed) < 0.8:  # they stay 1.4 seconds, and this program looks a moment later
        t.problem.append(f"the pictures of a dialog stay only {', '.join(f'{seconds:.2f}' for seconds in stayed)} seconds")
    return t.leave("q")


def windows():
    t = App("table", rows=30, cols=120)
    beside = lambda: any("api-1" in line and re.search(r"(Style|Data|Title) ", line) for line in t.lines())
    t.until(beside, "in a wide window the knobs do not stand beside the picture")
    t.resize(30, 70)
    t.see("api-1", "▶ Style")
    t.until(lambda: not beside(), "in a narrow window the knobs do not stand below the picture")
    t.resize(12, 34)
    t.see("▶ Style")
    t.resize(30, 120)
    t.see("api-1", "▶ Style")
    t.until(lambda: beside() and t.text().count("▶ Style") == 1, "the picture is wrong after three sizes")
    return t.leave("q")


def ctrl_c():
    t = App("confirm")
    t.keys(ENTER)
    t.see("This has the keys")
    return t.leave(CTRL_C)


def copies_a_mark():
    t = App("textbox")
    t.keys(ENTER, "Ann Smith", *[SHIFT_LEFT] * 5)
    t.see("Ctrl+C copy")
    t.keys(CTRL_C)
    t.see("The marked text is in the clipboard", without=("Ctrl+C copy",))
    copied = [base64.b64decode(code).decode() for code in re.findall(rb"\x1b\]52;c;([A-Za-z0-9+/=]+)", t.raw)]
    if copied != ["Smith"]:
        t.problem.append(f"wrong text in the clipboard: {copied}")
    t.keys(SHIFT_LEFT)
    t.see("Ctrl+C copy")
    t.keys(RIGHT)
    t.see("Ann Smith", without=("Ctrl+C copy",))
    return t.leave(CTRL_C)  # nothing is marked any more, so it ends the program as always


CASES = {"a question gets the keys": question, "Esc twice": esc_twice, "letters are text or commands": letters, "the clipboard": copy,
         "a terminal without a clipboard": cannot_copy,
         "what moves": moves, "the film of a dialog": films, "other windows": windows, "Ctrl+C": ctrl_c,
         "Ctrl+C with a marked text": copies_a_mark,
         "a marked text without a clipboard": cannot_copy_a_mark}


def run(name):
    try:
        return name, CASES[name]()
    except Exception as e:
        return name, [f"{type(e).__name__}: {e}"]


if __name__ == "__main__":
    if not os.path.exists(SHOWCASE):
        sys.exit("play_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    # A shell starts background jobs (`&`, as in tools/check.sh) with SIGINT ignored, and the programs
    # of this check would inherit that: Ctrl+C would do nothing.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    began = time.time()
    with ic.multiprocessing.get_context("fork").Pool(3) as pool:
        results = pool.map(run, CASES, chunksize=1)
    failed = 0
    for name, problems in results:
        failed += bool(problems)
        print(f"{'FAIL' if problems else 'ok  '} {name}")
        for problem in problems:
            print("     " + problem)
    print(f"play_check: {len(results) - failed} of {len(results)} are fine, {time.time() - began:.0f} s")
    sys.exit(1 if failed else 0)
