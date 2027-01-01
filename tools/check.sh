#!/bin/sh
# Runs everything that GitHub runs, on a clean copy of the files that are in the commit.
#   tools/check.sh            checks the staged files (used by .githooks/pre-commit)
#   tools/check.sh <commit>   checks that commit
# A clean copy also finds files that were forgotten in `git add`.
# Exit code 0 = everything green.
set -u

# Two checks at the same time make each other so slow that a program misses its time, and that looks like a mistake in it. So the second one waits
# for the first, also in another working folder. The system gives the lock back at the end, whatever happens.
if [ -z "${CONSOLETTE_CHECK_LOCKED:-}" ]; then
  export CONSOLETTE_CHECK_LOCKED=1
  lock="${TMPDIR:-/tmp}/consolette-check.$(id -u).lock"
  if command -v lockf > /dev/null; then exec lockf -k "$lock" "$0" "$@"; fi # macOS
  if command -v flock > /dev/null; then exec flock -o "$lock" "$0" "$@"; fi # Linux
fi

ROOT=$(git rev-parse --show-toplevel) || exit 1
cd "$ROOT" || exit 1
WORK=$(mktemp -d "${TMPDIR:-/tmp}/consolette-check.XXXXXX") || exit 1
WORK=$(cd "$WORK" && pwd -P)
parts= # the parts that run now
trap 'trap "" HUP INT TERM; kill $parts 2> /dev/null; wait; rm -rf "$WORK"' EXIT
trap 'exit 1' HUP INT TERM
SRC="$WORK/src"
mkdir -p "$SRC" "$WORK/tmp"

if [ $# -gt 0 ]; then
  git archive --format=tar "$1" > "$WORK/src.tar" || exit 1
  tar -xf "$WORK/src.tar" -C "$SRC" || exit 1
  git diff-tree -r -m --root --name-only --no-commit-id "$1" > "$WORK/changed.txt" || exit 1
else
  git checkout-index --all --prefix="$SRC/" || exit 1
  git diff --cached --name-only > "$WORK/changed.txt" || exit 1
fi

# Git sets these for hooks. The checks must not see them.
unset GIT_DIR GIT_INDEX_FILE GIT_WORK_TREE GIT_PREFIX
export TMPDIR="$WORK/tmp"
cd "$SRC" || exit 1

echo "check: build"
if ! dotnet build Consolette.slnx -c Release /p:TreatWarningsAsErrors=true -v q --nologo > "$WORK/build.log" 2>&1; then
  grep -E "error|warning" "$WORK/build.log" | sort -u | head -30
  echo "check: RED, the build failed (if a file is missing here, you forgot git add)"
  exit 1
fi

echo "check: tests, terminal checks, screen checks, code of README and website (in parallel)"
# A part that hangs must not hold up everybody for ever, so each one has a time limit. After it Ctrl+C lets Python say where it waits, and then all that
# the part has started ends. The same happens when somebody stops this script, also with Ctrl+C.
PART='
import os, signal, subprocess, sys, time

part = stopped = None

def end(sign, _):
    global stopped
    stopped = sign
    if part is None: return  # it begins in this moment and ends as soon as its number is known
    try:
        if sign == signal.SIGALRM:
            os.killpg(part.pid, signal.SIGINT)
            for _ in range(30):
                if part.poll() is None: time.sleep(0.1)
            print(f"FAIL: it did not end in {limit} seconds. CONSOLETTE_CHECK_LIMIT gives it more time on a slow computer.", flush=True)
        os.killpg(part.pid, signal.SIGKILL)
    except OSError:
        pass  # it has ended in this moment
    os._exit(1)

result, limit, command = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
# Before the part begins. A job in the background starts with Ctrl+C switched off, and with this line the part gets it back.
for sign in (signal.SIGALRM, signal.SIGINT, signal.SIGTERM, signal.SIGHUP): signal.signal(sign, end)
part = subprocess.Popen(command, start_new_session=True)
if stopped: end(stopped, None)
signal.alarm(limit)
code = part.wait()
with open(result, "w") as file: file.write(str(code))
'
export PYTHONUNBUFFERED=1 # else the last lines of a part that is stopped are lost
run() {
  name=$1
  shift
  python3 -c "$PART" "$WORK/$name.code" "${CONSOLETTE_CHECK_LIMIT:-1200}" "$@" > "$WORK/$name.log" 2>&1 &
  parts="$parts $!"
}
stopped=
trap 'stopped=1' HUP INT TERM # until every part stands in the list
run format   tools/format.sh --check
run tests    dotnet test Consolette.slnx -c Release --no-build --nologo --blame-hang-timeout 5m --blame-hang-dump-type none
run terminal python3 tests/terminal/check_terminal.py
run code     sh -c 'dotnet publish samples/Consolette.Web -c Release -o "$1/program" /p:TreatWarningsAsErrors=true /p:BuildProjectReferences=false -v q --nologo \
  && dotnet samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll --site "$1/site" --program "$1/program" && python3 tests/docs/check_code.py "$1/site"' code "$WORK"
run resize   python3 tests/terminal/resize_check.py samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll
run print    python3 tests/terminal/print_check.py
run fullscreen python3 tests/terminal/fullscreen_check.py
run pause    python3 tests/terminal/pause_check.py
run crash    python3 tests/terminal/crash_check.py
run mouse    python3 tests/terminal/mouse_check.py
run input    python3 tests/terminal/input_check.py
run mark     python3 tests/terminal/mark_check.py
run typing   python3 tests/terminal/typing_check.py
run files    python3 tests/terminal/files_check.py
run ask      python3 tests/terminal/ask_check.py
run agent    python3 tests/terminal/agent_check.py
run state    python3 tests/terminal/state_check.py
run layer    python3 tests/terminal/layer_check.py
run turn     python3 tests/terminal/turn_check.py
run grid     python3 tests/terminal/grid_check.py
run list     python3 tests/terminal/list_check.py
run live     python3 tests/terminal/live_check.py
run serve    python3 tests/remote/serve_check.py --changed "$WORK/changed.txt"
run people   python3 tests/remote/people_check.py
run ssh      python3 tests/remote/ssh_check.py
run features python3 tests/docs/check_features.py
run plays    python3 tests/docs/check_play.py
run play     python3 tests/terminal/play_check.py
run shells   python3 tests/shell/shell_check.py src/Consolette.Cli/bin/Release/net10.0
run size     python3 tests/size/size_check.py
run release  python3 tests/tools/release_check.py
run package  python3 tests/package/package_check.py
run homebrew python3 tests/tools/homebrew_check.py
run winget   python3 tests/tools/winget_check.py
run wiki     python3 tests/tools/wiki_check.py
run screen   python3 tests/terminal/screen_check.py samples/Consolette.Showcase/bin/Release/net10.0/Consolette.Showcase.dll
trap 'exit 1' HUP INT TERM
[ -z "$stopped" ] || exit 1
wait
parts=

red=0
for name in format tests terminal screen code resize print fullscreen pause crash mouse input mark typing files turn grid list live layer ask agent state serve people ssh features plays play shells release homebrew winget wiki package size; do
  if [ "$(cat "$WORK/$name.code" 2>/dev/null)" = "0" ]; then
    echo "check: $name green"
  else
    red=1
    echo "check: $name RED"
    grep -E "FAIL|Failed |error|Error|Assert|Expected|Actual|Traceback|File .*/tests/|^ {6}" "$WORK/$name.log" | cut -c1-240 | head -30
    grep -A3 "Error Message:" "$WORK/$name.log" | cut -c1-240 | head -30 # what a unit test says, for example a number
    grep -A1 "^The test running when" "$WORK/$name.log" | cut -c1-240 | head -9 # the name of a test that hangs
    echo "  ... last lines:"
    tail -8 "$WORK/$name.log" | cut -c1-240
  fi
done
[ $red -eq 0 ] && echo "check: ALL GREEN"
exit $red
