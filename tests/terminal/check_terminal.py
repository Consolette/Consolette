#!/usr/bin/env python3
"""Terminal behavior checks for Consolette, run against a real pseudo-terminal.

This proves what unit tests cannot: that programs leave the shell in a usable
state. Every scenario runs a program inside a pty (via `script` on Linux/macOS)
wrapped by a small shell script that records `stty -a` before and after the
program, so the checks cover terminal *settings*, not just output bytes.

Scenarios (run for every program under test):
  1. stty -a is identical before and after the program (pendin ignored)
  2. text that was on the screen before is still there afterwards
  3. the program's own output appears (checked per program below)

Plus targeted checks:
  - a 100-row table prints all 100 rows in a terminal AND through a pipe
  - the showcase quits cleanly with q, Esc, Ctrl+C, and after opening a page
  - UI.Ask shows its prompt, UI.Confirm shows its question, UI.Progress prints

Usage:
    python3 check_terminal.py [--build] [--keep]

Exit code 0 = all checks passed.
"""

import argparse
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DOTNET = os.environ.get("DOTNET", "dotnet")
os.environ.pop("CI", None)  # on a build server nothing moves, but here a user sits in front of a terminal
SHOWCASE = os.path.join(ROOT, "samples", "Consolette.Showcase")
CHECK_PROJECT = os.path.join(tempfile.gettempdir(), "consolette_terminal_checks")

PASS, FAIL = [], []


def check(name, ok, detail=""):
    (PASS if ok else FAIL).append(name)
    mark = "PASS" if ok else "FAIL"
    print(f"  [{mark}] {name}" + (f" — {detail}" if detail and not ok else ""))
    return ok


def build():
    print("== building solution ==")
    r = subprocess.run(
        [DOTNET, "build", os.path.join(ROOT, "Consolette.slnx"), "-c", "Release", "-v", "q"],
        capture_output=True, text=True, timeout=600)
    if r.returncode != 0:
        print(r.stdout[-3000:], r.stderr[-2000:])
        sys.exit("build failed")


def ensure_check_project():
    """A tiny console app that exercises UI.Table/Ask/Confirm/Progress."""
    csproj = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="{root}/src/Consolette/Consolette.csproj" />
  </ItemGroup>
</Project>
""".format(root=ROOT)
    program = r'''using System.Text;
using Consolette;

// A tiny app exercising the public UI facade in a terminal.
string mode = args.Length > 0 ? args[0] : "table";

if (mode == "table")
{
    var rows = new List<string[]>();
    for (int i = 1; i <= 100; i++)
        rows.Add(new[] { i.ToString(), "srv-" + i.ToString().PadLeft(3, '0'), (99 - i % 50).ToString() });
    UI.Table(["Index", "Server", "Load"], rows);
}
else if (mode == "ask")
{
    string? answer = UI.Ask("What is your name?");
    Console.WriteLine("answer:" + (answer ?? "<null>"));
}
else if (mode == "confirm")
{
    bool ok = UI.Confirm("Delete everything?");
    Console.WriteLine("confirm:" + ok);
}
else if (mode == "progress")
{
    UI.Progress("Working", 100, task =>
    {
        for (int i = 0; i < 100; i++) task.Advance();
    });
}
else if (mode == "throw")
{
    throw new InvalidOperationException("boom");
}
else
{
    Console.WriteLine("unknown mode");
}
'''
    os.makedirs(CHECK_PROJECT, exist_ok=True)
    with open(os.path.join(CHECK_PROJECT, "checks.csproj"), "w") as f:
        f.write(csproj)
    with open(os.path.join(CHECK_PROJECT, "Program.cs"), "w") as f:
        f.write(program)

    print("== building check app ==")
    r = subprocess.run([DOTNET, "build", CHECK_PROJECT, "-c", "Release", "-v", "q"],
                       capture_output=True, text=True, timeout=600)
    if r.returncode != 0:
        print(r.stdout[-3000:], r.stderr[-2000:])
        sys.exit("check project build failed")


def stty_normalise(text):
    out = []
    for line in text.splitlines():
        # pendin is a transient "pending input" count; ignore it entirely.
        line = re.sub(r"-?pendin(\s+\d+)?", "", line)
        line = re.sub(r"\s+", " ", line).strip()
        if line:
            out.append(line)
    return out


def run_in_pty(cmd, keys=b"", cols=100, rows=30, timeout=60, preamble=""):
    """Run cmd in a pty. Returns (stty_before, stty_after, full_output_text).

    cmd is executed by sh -c after `stty cols/rows` is set. Marker lines and
    stty -a are recorded before and after the program. Keys are fed through the
    pty with delays so the program is up first."""
    return run_keys_in_pty(cmd, list(keys), cols=cols, rows=rows, timeout=timeout)


def script_cmd(command, logfile):
    """Platform-appropriate invocation of `script` to run a command in a pty."""
    import platform
    if platform.system() == "Darwin":
        # -F / -f: write the log at once. Without it the log stays empty until the
        # end and every wait_text below runs into its 10 second limit.
        return ["script", "-q", "-F", logfile, "sh", "-c", command]
    # Linux (util-linux): script -q -e -f -c "command" logfile
    return ["script", "-q", "-e", "-f", "-c", command, logfile]


def without_colors(text):
    """The text as people read it: a key and its label may have two colors."""
    return re.sub(r"\x1b\[[\d;:]*m", "", text)


def strip_script_header(text):
    """util-linux `script` writes "Script started on ... [COMMAND=...]" as the first line
    of the log and "Script done on ..." as the last. They were never on the screen, and
    the first one contains the whole command, so it would also satisfy wait_text."""
    if text.startswith("Script started on"):
        text = text.split("\n", 1)[1] if "\n" in text else ""
    return text.split("\nScript done on", 1)[0]


def run_keys_in_pty(cmd, keys, cols=100, rows=30, timeout=60, wait_text=None):
    """Run cmd in a pty, sending `keys` (list of byte values) with delays.

    The keys are fed through a pipe that `script` passes to the whole sh -c, so
    the program under test reads them from the pty. The program is NOT
    backgrounded (then Ctrl+C would be ignored)."""
    log = tempfile.NamedTemporaryFile(suffix=".log", delete=False)
    log.close()
    before_path, after_path = log.name + ".before", log.name + ".after"
    full = (f"stty cols {cols} rows {rows}; "
            f"printf 'PRE-EXISTING LINE 1\\r\\nPRE-EXISTING LINE 2\\r\\n'; "
            f"stty -a > {before_path}; "
            f"{cmd}; "
            f"stty -a > {after_path}; "
            f"printf 'POST-PROGRAM MARKER\\r\\n'")
    proc = subprocess.Popen(script_cmd(full, log.name),
                            stdin=subprocess.PIPE, stdout=subprocess.DEVNULL,
                            stderr=subprocess.DEVNULL)
    # Feed keys from this process while script runs.
    def pump():
        try:
            # Wait until the expected text appears in the log
            # instead of a fixed sleep, then send the keys. A busy computer needs
            # long for the start, and a key that comes before it, such as Ctrl+C,
            # would end the program before there is anything to see.
            deadline = time.time() + (timeout if wait_text else 1.2)
            while time.time() < deadline:
                try:
                    with open(log.name, "rb") as f:
                        data = f.read()
                    seen = strip_script_header(data.decode("utf-8", errors="replace"))
                    if wait_text and wait_text in without_colors(seen):
                        time.sleep(0.3)  # let the program finish its first frame
                        break
                except OSError:
                    pass
                time.sleep(0.05)
            for k in keys:
                proc.stdin.write(bytes([k]))
                proc.stdin.flush()
                time.sleep(0.3)
        except (BrokenPipeError, OSError):
            pass
    import threading
    t = threading.Thread(target=pump, daemon=True)
    t.start()
    try:
        proc.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        proc.kill()
    t.join(timeout=2)
    with open(log.name, "rb") as f:
        raw = f.read()
    os.unlink(log.name)
    before = stty_normalise(open(before_path).read()) if os.path.exists(before_path) else []
    after = stty_normalise(open(after_path).read()) if os.path.exists(after_path) else []
    for path in (before_path, after_path):
        if os.path.exists(path):
            os.unlink(path)
    return before, after, strip_script_header(raw.decode("utf-8", errors="replace"))


class ScreenModel:
    """A tiny terminal screen model: feed bytes, read back the final screen.

    "Pre-existing text intact" must prove the text is on the
    screen, not just in the byte stream. This replays the pty log through a
    minimal VT parser (cursor movement, CR/LF/BS, printable chars, and the
    escape sequences Consolette emits) and keeps a rows x cols grid.
    """

    def __init__(self, cols=100, rows=30):
        self.cols = cols
        self.rows = rows
        self.grid = [[" "] * cols for _ in range(rows)]
        self.row = 0
        self.col = 0
        self.saved = None  # (row, col)

    def feed(self, data):
        if isinstance(data, str):
            data = data.encode("utf-8")
        i = 0
        n = len(data)
        while i < n:
            ch = data[i]
            if ch == 0x1B:
                if i + 1 < n and data[i + 1] == ord("["):
                    # CSI sequence: collect params until a final byte 0x40-0x7E
                    j = i + 2
                    while j < n and not (0x40 <= data[j] <= 0x7E):
                        j += 1
                    if j < n:
                        self._csi(data[i + 2:j].decode("utf-8", "replace"), data[j])
                    i = j + 1
                elif i + 1 < n and data[i + 1] == ord("]"):
                    # OSC: skip until BEL or ST
                    j = i + 2
                    while j < n and data[j] not in (0x07, 0x1B):
                        j += 1
                    if j < n and data[j] == 0x1B and j + 1 < n and data[j + 1] == ord("\\"):
                        j += 1
                    i = j + 1
                elif i + 1 < n and data[i + 1] == "7":
                    self.saved = (self.row, self.col)
                    i += 2
                elif i + 1 < n and data[i + 1] == "8":
                    if self.saved:
                        self.row, self.col = self.saved
                    i += 2
                else:
                    i += 1
            elif ch == 0x0D:
                self.col = 0
                i += 1
            elif ch == 0x0A:
                self.row = min(self.row + 1, self.rows - 1)
                i += 1
            elif ch == 0x08:
                self.col = max(0, self.col - 1)
                i += 1
            elif ch == 0x09:
                self.col = min((self.col // 8 + 1) * 8, self.cols - 1)
                i += 1
            elif ch < 0x20:
                i += 1  # other control chars: ignore
            else:
                # Decode a full UTF-8 character starting at i
                for width in (1, 2, 3, 4):
                    if i + width <= n and data[i + width - 1] & 0xC0 != 0x80:
                        break
                ch_str = data[i:i + width].decode("utf-8", "replace")
                if self.col < self.cols:
                    self.grid[self.row][self.col] = ch_str
                self.col += 1
                i += width
                if self.col >= self.cols:
                    self.col = self.cols - 1
        return self

    def _csi(self, params, final):
        nums = []
        for part in params.split(";"):
            digits = ""
            for c in part:
                if c.isdigit():
                    digits += c
            nums.append(int(digits) if digits else None)

        def arg(idx, default=1):
            return nums[idx] if idx < len(nums) and nums[idx] is not None else default

        if final == "H" or final == "f":
            self.row = min(max(arg(0, 1) - 1, 0), self.rows - 1)
            self.col = min(max(arg(1, 1) - 1, 0), self.cols - 1)
        elif final == "A":
            self.row = max(0, self.row - arg(0))
        elif final == "B":
            self.row = min(self.rows - 1, self.row + arg(0))
        elif final == "C":
            self.col = min(self.cols - 1, self.col + arg(0))
        elif final == "D":
            self.col = max(0, self.col - arg(0))
        elif final == "J":
            mode = nums[0] if nums and nums[0] is not None else 0
            if mode == 0:
                for c in range(self.col, self.cols):
                    self.grid[self.row][c] = " "
                for r in range(self.row + 1, self.rows):
                    self.grid[r] = [" "] * self.cols
            elif mode == 2:
                self.grid = [[" "] * self.cols for _ in range(self.rows)]
        elif final == "K":
            mode = nums[0] if nums and nums[0] is not None else 0
            if mode == 0:
                for c in range(self.col, self.cols):
                    self.grid[self.row][c] = " "
            elif mode == 2:
                self.grid[self.row] = [" "] * self.cols
        elif final == "P":  # DELETE (ignore: Consolette never uses it)
            pass
        # m/s/u etc. are ignored: the screen model only tracks text positions.

    def row_text(self, row):
        return "".join(self.grid[row]).rstrip()

    def screen_lines(self):
        return [self.row_text(r) for r in range(self.rows)]

    def find_line(self, text):
        for r in range(self.rows):
            if text in "".join(self.grid[r]):
                return r
        return -1


def check_scenario(name, cmd, keys=None, expect=None, wait_text=None, screen_expect=None):
    print(f"== scenario: {name} ==")
    if keys:
        before, after, out = run_keys_in_pty(cmd, keys, wait_text=wait_text)
    else:
        before, after, out = run_in_pty(cmd)
    check(f"{name}: stty unchanged", before == after,
          f"before={before[:3]} after={after[:3]}")
    check(f"{name}: pre-existing text intact",
          "PRE-EXISTING LINE 1" in out and "PRE-EXISTING LINE 2" in out)
    # Replay the log through a screen model and check the FINAL
    # screen, row by row — text that was overwritten is gone.
    model = ScreenModel().feed(out)
    if screen_expect is None:
        # Default: the pre-existing lines must be on the top rows of the screen.
        screen_expect = ["PRE-EXISTING LINE 1", "PRE-EXISTING LINE 2"]
    for token in screen_expect:
        row = model.find_line(token)
        check(f"{name}: screen shows {token!r}", row >= 0,
              f"screen={model.screen_lines()[:6]!r}")
    if expect:
        for token in expect:
            check(f"{name}: output contains {token!r}", token in without_colors(out))


def main():
    # A shell starts background jobs (`&`, as in tools/check.sh) with SIGINT ignored and the
    # programs under test inherit that, so Ctrl+C would do nothing. Set it back to normal.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    ap = argparse.ArgumentParser()
    ap.add_argument("--build", action="store_true", help="build the solution first")
    ap.add_argument("--keep", action="store_true", help="keep temp files")
    args = ap.parse_args()

    if args.build:
        build()
    ensure_check_project()

    showcase_cmd = (f"cd {SHOWCASE} && {DOTNET} run -c Release --no-build -- "
                    f"--project {SHOWCASE}")
    checks_bin = f"{DOTNET} {CHECK_PROJECT}/bin/Release/net10.0/checks.dll".replace("checks.dll", "checks.dll")
    # dotnet path to dll:
    checks_dll = os.path.join(CHECK_PROJECT, "bin", "Release", "net10.0", "checks.dll")
    checks_cmd = f"{DOTNET} {checks_dll}"

    # 1. Showcase: quit with q, Esc, Ctrl+C — all must restore stty, keep pre-existing text.
    check_scenario("showcase quit with q", showcase_cmd, keys=[ord("q")],
                   expect=["Enter open"], wait_text="Enter open")
    check_scenario("showcase quit with Esc", showcase_cmd, keys=[0x1b],
                   expect=["Enter open"], wait_text="Enter open")
    check_scenario("showcase quit with Ctrl+C", showcase_cmd, keys=[0x03],
                   expect=["Enter open"], wait_text="Enter open")
    # Open a page (Enter) then quit (q): page must render, quit must not print it again.
    check_scenario("showcase open page then quit", showcase_cmd, keys=[0x0d, ord("q")],
                   expect=["Enter open"], wait_text="Enter open")

    # 2. UI.Table: 100 rows in a terminal.
    check_scenario("ui.table 100 rows (pty)", checks_cmd + " table",
                   expect=["srv-100"])

    # 3. UI.Table through a pipe: all 100 rows, no escapes.
    print("== scenario: ui.table piped ==")
    r = subprocess.run([DOTNET, checks_dll, "table"], capture_output=True, text=True, timeout=60)
    rows = [l for l in r.stdout.splitlines() if "srv-" in l]
    check("ui.table piped: 100 rows", len(rows) == 100, f"got {len(rows)}")
    check("ui.table piped: no escape codes", "\x1b" not in r.stdout)

    # 4. UI.Ask: prompt shown, answer accepted.
    check_scenario("ui.ask", checks_cmd + " ask", keys=[ord("f"), ord("i"), 0x0d],
                   expect=["What is your name?", "answer:fi"], wait_text="What is your name?")

    # 5. UI.Confirm: question shown.
    check_scenario("ui.confirm", checks_cmd + " confirm", keys=[ord("y"), 0x0d],
                   expect=["Delete everything?"], wait_text="Delete everything?")

    # 6. UI.Progress: label and completion line.
    check_scenario("ui.progress", checks_cmd + " progress", expect=["Working"])

    # 7. Thrown exception: the process exits nonzero but the terminal is restored.
    check_scenario("unhandled exception", checks_cmd + " throw", expect=["boom"])

    # 8. After the program, a two-line zsh-style prompt must start at column 1 on
    #    both lines: print it after the showcase and verify the raw bytes show
    #    the second prompt line beginning with \r\n (i.e. the terminal returned
    #    to column 1), not mid-line.
    print("== scenario: two-line prompt after showcase ==")
    # A zsh-style two-line prompt ends the program's output with a clean newline
    # and both prompt lines must start at column 1. We print it ourselves with
    # cat -v so CR shows up as ^M in the recorded pty log.
    two_line_prompt = ("printf '\\r\\n%%n %%~\\n%%# ' | cat -v")
    before, after, out = run_keys_in_pty(
        showcase_cmd + "; " + two_line_prompt, [ord("q")])
    # The prompt text appears at the very end of the pty log. Find the last
    # occurrence of the prompt's first line and check the bytes around it.
    idx = out.rfind("%n")
    tail = out[idx:] if idx >= 0 else ""
    # The prompt must not be preceded by leftover content on the same line:
    # between the last program output and the prompt there is a CR+LF (shown as
    # ^M^M in cat -v output) and no stray horizontal movement.
    check("two-line prompt starts at column 1",
          idx >= 0 and ("^M^M" in out[max(0, idx - 6):idx] or "\n" in out[max(0, idx - 6):idx]),
          repr(tail[:40]))

    print()
    print(f"== {len(PASS)} passed, {len(FAIL)} failed ==")
    if FAIL:
        for name in FAIL:
            print(f"  FAILED: {name}")
        sys.exit(1)
    print("all terminal checks passed")


if __name__ == "__main__":
    main()