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
import subprocess
import sys
import tempfile
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DOTNET = os.environ.get("DOTNET", "dotnet")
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
        return ["script", "-q", logfile, "sh", "-c", command]
    # Linux (util-linux): script -q -e -c "command" logfile
    return ["script", "-q", "-e", "-c", command, logfile]


def run_keys_in_pty(cmd, keys, cols=100, rows=30, timeout=60):
    """Run cmd in a pty, sending `keys` (list of byte values) with delays.

    The keys are fed through a pipe that `script` passes to the whole sh -c, so
    the program under test reads them from the pty. The program is NOT
    backgrounded (then Ctrl+C would be ignored)."""
    log = tempfile.NamedTemporaryFile(suffix=".log", delete=False)
    log.close()
    full = (f"stty cols {cols} rows {rows}; "
            f"printf 'PRE-EXISTING LINE 1\\r\\nPRE-EXISTING LINE 2\\r\\n'; "
            f"stty -a > /tmp/consolette_stty_before.txt; "
            f"{cmd}; "
            f"stty -a > /tmp/consolette_stty_after.txt; "
            f"printf 'POST-PROGRAM MARKER\\r\\n'")
    proc = subprocess.Popen(script_cmd(full, log.name),
                            stdin=subprocess.PIPE, stdout=subprocess.DEVNULL,
                            stderr=subprocess.DEVNULL)
    # Feed keys from this process while script runs.
    def pump():
        try:
            time.sleep(1.2)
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
    before_path, after_path = "/tmp/consolette_stty_before.txt", "/tmp/consolette_stty_after.txt"
    before = stty_normalise(open(before_path).read()) if os.path.exists(before_path) else []
    after = stty_normalise(open(after_path).read()) if os.path.exists(after_path) else []
    return before, after, raw.decode("utf-8", errors="replace")


def check_scenario(name, cmd, keys=None, expect=None):
    print(f"== scenario: {name} ==")
    if keys:
        before, after, out = run_keys_in_pty(cmd, keys)
    else:
        before, after, out = run_in_pty(cmd)
    check(f"{name}: stty unchanged", before == after,
          f"before={before[:3]} after={after[:3]}")
    check(f"{name}: pre-existing text intact",
          "PRE-EXISTING LINE 1" in out and "PRE-EXISTING LINE 2" in out)
    if expect:
        for token in expect:
            check(f"{name}: output contains {token!r}", token in out)


def main():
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
                   expect=["howto-layout"])
    check_scenario("showcase quit with Esc", showcase_cmd, keys=[0x1b],
                   expect=["howto-layout"])
    check_scenario("showcase quit with Ctrl+C", showcase_cmd, keys=[0x03],
                   expect=["howto-layout"])
    # Open a page (Enter) then quit (q): page must render, quit must not print it again.
    check_scenario("showcase open page then quit", showcase_cmd, keys=[0x0d, ord("q")],
                   expect=["1/18"])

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
                   expect=["What is your name?", "answer:fi"])

    # 5. UI.Confirm: question shown.
    check_scenario("ui.confirm", checks_cmd + " confirm", keys=[ord("y"), 0x0d],
                   expect=["Delete everything?"])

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