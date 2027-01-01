#!/usr/bin/env python3
"""Checks the questions for long texts and for files (UI.AskText, UI.PickFile) in a real pseudo-terminal.

usage: python3 tests/terminal/files_check.py [--show]

  1. pasted text with many lines, with and without the marks of the terminal, loses nothing and never ends the question;
  2. the editor of the user gets the terminal as it was before, and the question comes back after it;
  3. a low window, a window that changes its size, Ctrl+C, a pipe on every side, TERM=dumb;
  4. the file picker goes through real folders, also when its answer goes into a pipe.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import json, os, shutil, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import BACK, CTRL_C, DOWN, END, ENTER, ESC, HOME, LEFT, RIGHT, TAB, UP, Tool
from resize_check import Run

CTRL_D, CTRL_O, ALT_ENTER = b"\x04", b"\x0f", b"\x1b\r"
PASTE, PASTE_END = b"\x1b[200~", b"\x1b[201~"
ic.PROGRAM = '''using System.Text.Encodings.Web;
using System.Text.Json;
using Consolette;
if (args.Contains("tty")) UI.Prompts.Input = PromptInput.Terminal;
static void Got(string text) => Console.WriteLine("got " + JsonSerializer.Serialize(text, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
switch (args[0])
{
    case "text": Got(UI.AskText("Notes")); break;
    case "file": File.WriteAllText(args[1], UI.AskText("Notes")); break;
    case "long": Got(new TextArea("Notes").StartWith(string.Join("\\n", Enumerable.Range(1, 60).Select(i => $"row {i}"))).Ask()[..5]); break;
    case "data": string data = Console.In.ReadToEnd(); Got(data.Length + UI.AskText("Notes")); break;
    case "form":
        FormAnswers sent = new Form("Release").Text("name", "Name").Question("notes", new TextArea("Notes")).Ask();
        Got(sent.Text("name") + "|" + sent.Get<string>("notes"));
        break;
    case "pick": Console.WriteLine(new FilePicker("File").StartIn(args[1]).Ask()); break;
    case "default": Console.WriteLine(string.Join(";", new MultiFilePicker("Files").Default(["photos/cat.png", "b.txt"]).StartIn(args[1]).Ask())); break;
    case "many": Console.WriteLine(string.Join(";", new FilePicker("Files").StartIn(args[1]).Many().Ask())); break;
}
'''


class FileTool(Tool):
    size, resize = staticmethod(Run.size), Run.resize


def cases(app):
    def text(*args, **more):
        return FileTool(app, *args, **{"need": "Notes", "cols": 70, **more})

    def got(t):
        """The answer. It can be longer than the window, so all rows of it are put together."""
        rows = "".join("".join(row) for row in t.screen.g).split("got ", 1)
        try:
            return json.JSONDecoder().decode(rows[1].strip())
        except (IndexError, ValueError):
            return None

    def write_some_lines():
        t = text("text")
        t.keys("Fast export", ENTER, "two themes", UP, END, "s", ENTER, "Éric 🙂", BACK, "€", CTRL_D)
        t.end()
        return t.problems((got(t) == "Fast exports\nÉric €\ntwo themes", f"wrong text: {got(t)!r}"), (t.lines()[0] == "✓ Notes  Fast exports … 3 lines", "not exactly one line is left"),
                          (b"\x1b[?2004h" in t.raw and t.raw.rfind(b"\x1b[?2004l") > t.raw.rfind(b"\x1b[?2004h"), "the marks for pasted text stay on"))

    def alt_enter_ends():
        t = text("text")
        t.keys("a", ENTER, "b", ALT_ENTER)
        t.end()
        return t.problems((got(t) == "a\nb", f"wrong text: {got(t)!r}"),)

    def paste_with_marks():
        t = text("text")
        t.keys("> ", PASTE + "one\r\n\ttwo\x04\rthree\n".encode() + PASTE_END, "end")
        shown = t.lines()
        t.keys(CTRL_D)
        t.end()
        return t.problems((got(t) == "> one\n\ttwo\nthree\nend", f"wrong text: {got(t)!r}"), ("│     two" in shown, f"the tab is not visible: {shown}"))

    def long_paste(marks, new_line):
        lines = [f"line {i} with some text, žćš and 🙂" for i in range(400)]
        folder = tempfile.mkdtemp(prefix="consolette-text-")
        try:
            path = os.path.join(folder, "answer")
            t = text("file", path)
            t.keys((PASTE if marks else b"") + new_line.join(lines).encode() + (PASTE_END if marks else b""))
            t.wait(quiet=0.6, limit=8, need="line 399")
            t.keys(CTRL_D)
            t.end()
            answer = open(path).read() if os.path.exists(path) else ""
        finally:
            shutil.rmtree(folder, ignore_errors=True)
        return t.problems((answer == "\n".join(lines), f"{len(answer.splitlines())} lines arrived, {sum(a != b for a, b in zip(answer.splitlines(), lines))} are wrong"),
                          (len(t.lines()) == 1 and "400 lines" in t.lines()[0], "not exactly one line is left"))

    def long_paste_with_marks():
        return long_paste(True, "\r")

    def long_paste_without_marks():
        return long_paste(False, "\r")

    def long_paste_with_line_feeds():
        return long_paste(False, "\n")

    def paste_from_the_device():
        t = text("data", "tty", stdin="1234")
        t.keys(PASTE + b"one\ntwo" + PASTE_END, ENTER, "x", CTRL_D)
        t.end()
        return t.problems((got(t) == "4one\ntwo\nx", f"wrong text: {got(t)!r}"),)

    def ctrl_c():
        t = text("text")
        t.keys("a", ENTER, "b", CTRL_C)
        t.end()
        return t.problems((t.process.returncode == 130, "the exit code is not 130"), (t.lines() == ["✗ Notes  cancelled"], "not only one line is left"),
                          (t.raw.rfind(b"\x1b[?2004l") > t.raw.rfind(b"\x1b[?2004h"), "the marks for pasted text stay on"))

    def esc_asks_once():
        t = text("text")
        t.keys("much work", ESC)
        t.wait(need="Esc again", limit=5)
        shown = t.lines()
        t.keys(ESC)
        t.end()
        return t.problems((any("Esc again" in row for row in shown), f"no question before the text is lost: {shown}"), (t.lines() == ["✗ Notes  cancelled"], "Esc does not cancel"))

    def low_window():
        t = text("long", rows=7)
        first = t.lines()
        t.keys(b"\x1b[1;5H", DOWN, DOWN, "X")
        top = t.lines()
        t.keys(CTRL_D)
        t.end()
        return t.problems((len(first) <= 6 and any("row 60" in r for r in first), f"the end is not visible: {first}"), (len(top) <= 6 and any("Xrow 3" in r for r in top), f"the cursor is not visible: {top}"),
                          (len(t.lines()) == 2, "old lines are left"))

    def window_changes_its_size():
        t = text("long", rows=24)
        high = len(t.lines())
        t.resize(8, 70)
        low = t.lines()
        t.resize(24, 40)
        t.keys("!")
        again = t.lines()
        t.keys(CTRL_D)
        t.end()
        return t.problems((high >= 12, f"only {high} rows in a window with 24"), (len(low) <= 8 and any("row 60" in r for r in low), f"wrong after the window is lower: {low}"),
                          (sum("? Notes" in r for r in again) == 1 and any("row 60!" in r for r in again), f"wrong after the window is high again: {again}"))

    def a_pipe_gives_all_lines():
        t = text("text", stdin="one\n\nthree\n", stdout=False, stderr=False, need=None)
        t.end()
        return t.problems((t.out == 'got "one\\n\\nthree"\n', "not the whole text"), (t.error == "✓ Notes  one … 3 lines\n", "the answered question is not in stderr"))

    def simple_terminal():
        t = text("text", env={"TERM": "dumb", "COLORTERM": ""})
        t.keys("one\n", "two\n", CTRL_D)
        t.end()
        return t.problems((b"\x1b" not in t.raw, "control codes for a terminal that has none"), (got(t) == "one\ntwo", f"wrong text: {got(t)!r}"))

    def in_a_form():
        t = text("form", need="Name")
        t.keys("2.4", TAB, "one", ENTER, "two", PASTE + b"\n3\n4" + PASTE_END, TAB, ENTER)
        t.end()
        return t.problems((got(t) == "2.4|one\ntwo\n3\n4", f"wrong text: {got(t)!r}"),)

    def editor(*args, **more):
        folder = tempfile.mkdtemp(prefix="consolette-editor-")
        try:
            # It looks at the terminal like a real editor: the settings, the keys and what is on the screen.
            tool = os.path.join(folder, "my editor")
            with open(tool, "w") as f:
                f.write(f'#!/bin/sh\nstty -g >{folder}/stty\nprintf "EDITOR "\nread key\necho "from the editor, $key" >>"$2"\necho "$1" >{folder}/option\n')
            os.chmod(tool, 0o755)
            t = text(*args, env={"VISUAL": f"'{tool}' --wait"}, **more)
            t.keys("mine", ENTER, CTRL_O)
            t.wait(need="EDITOR", limit=5)
            inside, marks = t.lines(), t.raw.rfind(b"\x1b[?2004l") > t.raw.rfind(b"\x1b[?2004h")
            t.keys("typed\n")
            t.wait(need="from the editor", limit=5)
            t.keys("!", CTRL_D)
            t.end()
            settings, option = (open(os.path.join(folder, name)).read() if os.path.exists(os.path.join(folder, name)) else "" for name in ("stty", "option"))
        finally:
            shutil.rmtree(folder, ignore_errors=True)
        plain = lambda one: ic.re.sub(r"lflag=(\w+)", lambda m: f"lflag={int(m.group(1), 16) & ~0x20000000:x}", one)
        same = plain(settings) == plain(t.settings[0])
        return t, ((any(r.startswith("EDITOR") for r in inside), f"the editor does not run: {inside}"), (not any("? Notes" in r for r in inside), "the question stays on the screen"),
                   (marks, "the editor gets the marks for pasted text"), (same, f"the editor gets other settings: {settings!r} {t.settings[0]!r}"), (option == "--wait\n", "the option of the command is lost"))

    def editor_of_the_user():
        t, checks = editor("text")
        return t.problems(*checks, (got(t) == "mine\nfrom the editor, typed!", f"wrong text: {got(t)!r}"))

    def editor_while_the_streams_are_pipes():
        t, checks = editor("data", "tty", stdin="1234", stdout=False, stderr=False)
        return t.problems(*checks, (t.out == 'got "4mine\\nfrom the editor, typed!"\n', f"wrong text: {t.out!r}"))

    def with_folder(run):
        folder = os.path.realpath(tempfile.mkdtemp(prefix="consolette-files-"))
        try:
            for path in ["photos/2026/beach.png", "photos/cat.png", "b.txt", ".hidden", *[f"many/file{i}.txt" for i in range(1, 301)]]:
                os.makedirs(os.path.dirname(os.path.join(folder, path)), exist_ok=True)
                with open(os.path.join(folder, path), "w") as f:
                    f.write("text\n")
            return run(folder)
        finally:
            shutil.rmtree(folder, ignore_errors=True)

    def file_into_a_pipe():
        def run(folder):
            t = FileTool(app, "pick", folder, stdout=False, need="many/", cols=100)
            t.keys(DOWN, RIGHT, "20", ENTER, ENTER)
            t.end()
            return t.problems((t.out == f"{folder}/photos/2026/beach.png\n", "the pipe has not only the path"), (len(t.lines()) == 1 and t.lines()[0].endswith("beach.png"), "not exactly one line is left"))
        return with_folder(run)

    def typed_paths_and_the_way_back():
        def run(folder):
            t = FileTool(app, "pick", folder, need="many/", cols=100)
            t.keys("photos/2026/")
            inside = t.lines()
            t.keys(LEFT, BACK)
            back = t.lines()
            t.keys("..", ENTER, os.path.basename(folder) + "/b", ENTER)
            t.end()
            return t.problems((any("beach.png" in r for r in inside), f"the typed folder is not open: {inside}"), (any(r.startswith("❯ photos/") for r in back), f"the cursor is not on the folder: {back}"),
                              (t.lines()[1:] == wrapped(f"{folder}/b.txt", 100), f"wrong answer: {t.lines()}"))
        return with_folder(run)

    def files_in_a_low_window():
        def run(folder):
            t = FileTool(app, "pick", folder + "/many", rows=7, need="file1.txt")
            t.keys(*[DOWN] * 11)
            rows = t.lines()
            t.resize(20, 60)
            high = t.lines()
            t.keys(HOME, CTRL_C)
            t.end()
            return t.problems((len(rows) <= 6 and any(r.startswith("❯ file12.txt") for r in rows), f"the cursor is not visible: {rows}"), (len(high) >= 10 and any(r.startswith("❯ file12.txt") for r in high), f"the new height is not used: {high}"),
                              (t.lines() == ["✗ File  cancelled"] and t.process.returncode == 130, "Ctrl+C does not end it"))
        return with_folder(run)

    def many_files():
        def run(folder):
            t = FileTool(app, "many", folder, need="many/", cols=100)
            t.keys(END, " ", "photos/", END, " ", ENTER)
            t.end()
            return t.problems((t.lines() == ["✓ Files  b.txt, cat.png", *wrapped(f"{folder}/b.txt;{folder}/photos/cat.png", 100)], "wrong files"),)
        return with_folder(run)

    def files_that_are_chosen_already():
        def run(folder):
            t = FileTool(app, "default", folder, need="Files", cols=100)
            shown = t.lines()
            t.keys(ENTER)
            t.end()
            piped = FileTool(app, "default", folder, stdin="\n", stdout=False, stderr=False, need=None)
            piped.end()
            both = f"{folder}/photos/cat.png;{folder}/b.txt"
            return t.problems((any(r.startswith("❯ ■ cat.png") for r in shown) and any("2 chosen" in r for r in shown), f"the default is not chosen: {shown}"),
                              (t.lines() == ["✓ Files  cat.png, b.txt", *wrapped(both, 100)], "wrong files"), (piped.out == both + "\n", f"wrong files in a pipe: {piped.out} {piped.error}"))
        return with_folder(run)

    def wrapped(line, width):
        return [line[i:i + width] for i in range(0, len(line), width)]

    def a_path_from_a_pipe():
        def run(folder):
            t = FileTool(app, "pick", folder, stdin="photos/../b.txt\n", stdout=False, stderr=False, need=None)
            t.end()
            wrong = FileTool(app, "pick", folder, stdin="nowhere.txt\n", stdout=False, stderr=False, need=None)
            wrong.end()
            return t.problems((t.out == f"{folder}/b.txt\n", "wrong path"), (wrong.process.returncode != 0 and 'There is no file "nowhere.txt"' in wrong.error, f"no clear error: {wrong.error}"))
        return with_folder(run)

    helpers = {text, got, long_paste, editor, with_folder, wrapped}
    return [value for value in locals().values() if callable(value) and value not in helpers]


ic.cases = cases
if __name__ == "__main__":
    ic.main()
