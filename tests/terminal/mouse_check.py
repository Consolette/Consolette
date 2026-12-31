#!/usr/bin/env python3
"""Clicks in a real terminal: they reach the right part, and after the program the terminal does not report the mouse any
more. That holds for the normal end, an exception, Environment.Exit, Ctrl+C, "kill" and Ctrl+Z.

  python3 tests/terminal/mouse_check.py [name …] [--show]     build the solution first (Release)
"""
import multiprocessing, os, re, shutil, signal, subprocess, sys, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
SHOW = "--show" in sys.argv
import fullscreen_check as fc  # sets sys.argv for the next one
import resize_check as rc
import screen_check as sc

PROGRAM = r'''
using Consolette;
Console.WriteLine("line before");
int count = 0;
string town = "-", answer = "-";
var towns = new Select<string>("Town").Items("Ann", "Evan", "Marty").OnMove(to => town = to).OnAnswer(to => answer = to)
    .OnMenu((menu, who) => menu.Add("Greet " + who, () => answer = "hello " + who).Add("Wave", () => answer = "wave " + who).Line()
        .Add("Crash", () => throw new InvalidOperationException("boom in the menu")));
var name = new TextBox("Name").Default("London");
UiComponent add = UI.Line("add one").OnClick(() => count++);
if (args[0] == "hint") add = add.Hint("Counts by one");
if (args[0] == "border")
{
    Split page = Split.Columns("left", "right").Area("left", a => a.Size(20)).Show("left", towns).Show("right", "beside it").Movable();
    UI.FullScreen(page, keys => keys.Mouse());
    Console.WriteLine($"line after {string.Join(", ", page.Sizes)}");
    return;
}

UiComponent Draw() => new Stack($"count {count}, town {town}, answer {answer}", add, towns, name);
bool normal = UI.FullScreen(screen =>
{
    if (args[0] != "none") screen.Mouse();
    screen.Run(Draw, keys => keys
        .On("F5", "reload", () => count += 10)
        .On("x", "crash", () => throw new InvalidOperationException("boom in the work"))
        .On("e", "exit", () => Environment.Exit(3))
        .On("d", "ask", () => answer = new Dialog("Really?").Button("Yes").Button("No").Ask())
        .On("s", "slow", () => answer = new Select<string>("Place").Items("Leeds", "Durham", "Hull").OnMove(_ => Thread.Sleep(600)).Ask())
        .On("m", "mouse off", () => screen.Mouse(false)));
});
Console.WriteLine($"line after {normal}, {count}, {town}, {answer}");
'''


class Watched(sc.Screen):
    """The screen, and the codes that switch something on or off."""

    def __init__(self):
        super().__init__()
        self.on, self.ever, self.rest = set(), set(), b""

    def feed(self, data):
        self.rest = (self.rest + data)[-4000:]
        last = 0
        for m in re.finditer(rb"\x1b\[\?([\d;]+)([hl])", self.rest):
            for number in m.group(1).split(b";"):
                (self.on.add if m.group(2) == b"h" else self.on.discard)(int(number))
                if m.group(2) == b"h": self.ever.add(int(number))
            last = m.end()
        self.rest = self.rest[last:]
        super().feed(data)


MOUSE = {9, 1000, 1001, 1002, 1003, 1005, 1006, 1015, 1016}


def check(job):
    name, app = job
    if "ctrl+z" in name:
        app = [*fc.JOB, *app]
    rc.Screen = Watched
    r = rc.Run([*app, "none" if name == "without" else next((mode for mode in ("hint", "border") if name.startswith(mode)), "mouse")], *((30, 200) if "exception" in name else (16, 70)), "close", limit=20)
    problems = []
    count = lambda t: sum(t in l for l in r.lines())

    def expect(ok, why, seconds=8):
        rc.until(r, ok, seconds)
        if not ok():
            problems.append(why)

    def send(codes):
        """The bytes as they are: keys() of the other checks reads "<" as the beginning of the name of a key."""
        os.write(r.master, codes.encode())
        r.wait(quiet=0.2 * r.slow, limit=0.8 * r.slow)

    def mouse(text, codes):
        """What a terminal sends for something that the mouse does on the first place that shows the text."""
        for y, line in enumerate(r.lines()):
            if text in line:
                send(codes.replace("@", f"{line.index(text) + 1};{y + 1}"))
                return
        problems.append(f"'{text}' is not on the screen")

    def click(text, times=1):
        mouse(text, "\x1b[<0;@M\x1b[<0;@m" * times)

    def right_click(text):
        """Opens the menu. Terminals tell a movement without a button too when they were asked for it."""
        mouse(text, "\x1b[<2;@M\x1b[<2;@m")
        expect(lambda: count("Greet") == 1, f"the right button opens no menu on '{text}'")
        expect(lambda: 1003 in r.screen.on, "an open menu does not know where the pointer is")

    def rest(text):
        """The pointer rests on the text until the hint is there."""
        mouse(text, "\x1b[<35;@M")
        expect(lambda: count("Counts by one") == 1, f"the pointer rests on '{text}', but there is no hint")

    def is_closed(why):
        expect(lambda: count("Greet") == 0, f"the menu is still there {why}")
        expect(lambda: 1003 not in r.screen.on and {1000, 1002, 1006} <= r.screen.on, f"the terminal does not tell clicks only {why}")

    def line_at(column, why):
        """The line between the areas stands in this column of every row."""
        expect(lambda: all(l[column : column + 1] in ("│", "┋", "┃") for l in r.lines()[:15]), why)

    expect(lambda: count("beside it" if name == "border" else "add one") == 1, "the window is not there")
    code, end = 0, None
    if name == "without":
        if r.screen.ever & MOUSE:
            problems.append(f"the terminal reports the mouse although nobody wants it: {sorted(r.screen.ever & MOUSE)}")
        r.keys("q")
        end = "line after True, 0, -, -"
    else:
        expect(lambda: {1000, 1002, 1006} <= r.screen.on, "the terminal was not asked for clicks")
    if name == "clicks":
        click("add one")
        expect(lambda: count("count 1,") == 1, "the click on the text did nothing")
        click("Evan")
        expect(lambda: count("town Evan") == 1, "the click in the list did nothing")
        click("Marty", times=2)
        expect(lambda: count("answer Marty") == 1, "two clicks do not answer")
        click("F5")
        expect(lambda: count("count 11,") == 1, "the click on the name of a key did nothing")
        r.resize(12, 50)
        expect(lambda: count("add one") == 1 and count("close") == 1, "no picture in the smaller window")
        click("add one")
        expect(lambda: count("count 12,") == 1, "after a new size the click did nothing")
        click("close")
        end = "line after True, 12, Marty, Marty"
    elif name == "many at once":
        click("add one", times=40)
        expect(lambda: count("count 40,") == 1, "clicks are lost")
        send("\x1b[<65;10;5M" * 3)
        send("\x1b[<64;10;5M" * 30 + "\x1b[<35;10;5M" * 200)
        # .NET reads 1,024 bytes at once, so it cuts a report. Longer ones in front move the cut to every place of a report.
        for longer in range(11):
            send("\x1b[<35;100;5M" * longer + "\x1b[<35;10;5M" * (180 - longer))
        expect(lambda: count("Nothing matches") == 0 and count("count 40,") == 1, "a part of a report became text")
        r.keys("q")
        end = "line after True, 40,"
    elif name == "cut in the middle":
        # Over a slow line a report comes in two pieces, and on a busy computer the rest needs a moment.
        y = next(i for i, l in enumerate(r.lines()) if "add one" in l)
        for piece, pause in (("\x1b[<0;", 0.02), (f"3;{y + 1}", 0.02), ("M", 0.02), ("\x1b[<0;3", 0.02), (f";{y + 1}m", 0.02),
                             ("\x1b", 0.05), (f"[<0;3;{y + 1}M\x1b[", 0.05), (f"<0;3;{y + 1}m", 0.02), ("\x1b[", 0.05), ("<65;10;5M\x1b[<35;10;5M", 0.02)):
            os.write(r.master, piece.encode())
            time.sleep(pause)
        expect(lambda: count("count 2,") == 1, "a click in pieces does not arrive")
        r.keys("q")
        end = "line after True, 2,"
    elif name == "question":
        r.keys("d")
        expect(lambda: count("Really?") == 1, "the question is not there")
        click("No")
        expect(lambda: count("answer No") == 1 and count("Really?") == 0, "the click on the button did nothing")
        click("add one")
        expect(lambda: count("count 1,") == 1, "after the question the click did nothing")
        # The hand is on the mouse while the other one presses Esc: only the question ends, and not the window too.
        r.keys("d")
        expect(lambda: count("Really?") == 1, "the question does not come again")
        send("\x1b\x1b[<65;60;14M")
        expect(lambda: count("Really?") == 0, "Esc does not end the question")
        click("add one")
        expect(lambda: count("count 2,") == 1, "after Esc with the hand on the mouse the click did nothing")
        r.keys("s")
        expect(lambda: count("Durham") == 1, "the slow question is not there")
        click("Durham", times=2)
        expect(lambda: count("answer Durham") == 1, "while the program works after a click it does not know the second one")
        r.keys("q")
        end = "line after True, 2, -, Durham"
    elif name == "menu":
        right_click("Evan")
        mouse("Wave", "\x1b[<35;@M")
        r.keys("<Enter>")
        expect(lambda: count("answer wave Evan") == 1, "the pointer does not go to an entry")
        is_closed("after Enter")
        right_click("Marty")
        click("Greet Marty")
        expect(lambda: count("answer hello Marty") == 1, "a click on an entry does nothing")
        is_closed("after a click")
        right_click("Ann")
        click("add one")
        is_closed("after a click beside it")
        expect(lambda: count("count 0,") == 1 and count("answer hello Marty") == 1, "the click that closes a menu does something else too")
        for keys in ("\x1b[21;2~", "\x1b[32~", "\x1b[29~"):  # Shift+F10, the same in the Terminal of macOS, and the key for menus
            send(keys)
            expect(lambda: count("Greet Ann") == 1, f"{keys[1:]} opens no menu")
            send("\x1b")
            is_closed("after Esc")
        # An open menu makes the terminal tell every movement, so one can stand right behind an Esc.
        right_click("Evan")
        send("\x1b\x1b[<35;30;9M\x1b[<35;31;9M")
        is_closed("after Esc with the hand on the mouse")
        r.keys("q")
        end = "line after True, 0, Evan, hello Marty"
    elif name == "menu, ctrl+z and back":
        right_click("Evan")
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and not r.screen.on & MOUSE, "while the program is stopped the shell gets the mouse")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and 1003 in r.screen.on and count("Greet Evan") == 1, "after fg the menu is not there")
        click("Greet Evan")
        expect(lambda: count("answer hello Evan") == 1, "after fg the click did nothing")
        is_closed("after fg")
        r.keys("q")
        end = "line after True, 0, Evan, hello Evan"
    elif name == "menu and exception":
        right_click("Evan")
        click("Crash")
        code = -signal.SIGABRT
        expect(lambda: count("boom in") >= 1, "the message of the exception is not on the normal screen")
    elif name == "menu and ctrl+c":
        right_click("Evan")
        r.process.send_signal(signal.SIGINT)
        end = "line after False"
    elif name == "menu and kill":
        right_click("Evan")
        r.process.send_signal(signal.SIGTERM)
        code = None
    elif name == "hint":
        expect(lambda: 1003 in r.screen.on, "the terminal does not tell where the pointer is")
        rest("add one")
        mouse("Marty", "\x1b[<35;@M")
        expect(lambda: count("Counts by one") == 0, "the hint stays although the pointer has left")
        rest("add one")
        click("add one")
        expect(lambda: count("count 1,") == 1 and count("Counts by one") == 0, "a click does not count, or the hint is still there")
        right_click("Evan")
        send("\x1b")
        expect(lambda: count("Greet") == 0 and 1003 in r.screen.on, "after the menu the terminal does not tell where the pointer is")
        # Over a slow line the movements come in one long piece. None of them may hold up the click behind them.
        y = next(i for i, l in enumerate(r.lines()) if "add one" in l) + 1
        send("".join(f"\x1b[<35;{x % 60 + 1};{x % 12 + 1}M" for x in range(3000)) + f"\x1b[<0;3;{y}M\x1b[<0;3;{y}m")
        expect(lambda: count("count 2,") == 1, "a click behind many movements is lost")
        r.keys("q")
        end = "line after True, 2,"
    elif name == "hint, ctrl+z and back":
        rest("add one")
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and not r.screen.on & MOUSE, "while the program is stopped the shell gets every movement")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and 1003 in r.screen.on and count("add one") == 1, "after fg the terminal does not tell where the pointer is")
        expect(lambda: count("Counts by one") == 0, "after fg the hint is there before the pointer has moved")
        rest("add one")
        r.keys("q")
        end = "line after True, 0,"
    elif name == "hint and exception":
        rest("add one")
        r.keys("x")
        code = -signal.SIGABRT
        expect(lambda: count("boom in") >= 1, "the message of the exception is not on the normal screen")
    elif name == "hint and ctrl+c":
        rest("add one")
        r.process.send_signal(signal.SIGINT)
        end = "line after False"
    elif name == "hint and kill":
        rest("add one")
        r.process.send_signal(signal.SIGTERM)
        code = None
    elif name == "border":
        line_at(20, "there is no line between the areas")
        send("\x1b[<0;21;5M")
        for column in range(22, 32):
            send(f"\x1b[<32;{column};6M")
        line_at(30, "the line does not follow the pointer")
        send("\x1b[<0;31;6m\x1b[<35;50;6M\x1b[<32;50;6M")
        line_at(30, "the line follows the pointer although the button is up")
        r.keys("<Tab>")
        send("\x1b[D")
        line_at(29, "after Tab an arrow does not move the line")
        # Over a slow line the way of the pointer comes in one long piece. The last place counts.
        send("\x1b[<0;30;5M" + "".join(f"\x1b[<32;{x % 60 + 1};{x % 12 + 1}M" for x in range(3000)) + "\x1b[<32;41;5M\x1b[<0;41;5m")
        line_at(40, "the line is not where the button went up")
        send("\x1b[<0;41;5M\x1b[<0;41;5m" * 2)
        line_at(20, "two clicks do not bring the first size back")
        send("\x1b[<0;21;5M\x1b[<32;26;5M\x1b[<0;26;5m")
        line_at(25, "after two clicks the line does not follow the pointer")
        r.keys("q")
        end = "line after [left, 25]"
    elif name == "off again":
        r.keys("m")
        expect(lambda: not r.screen.on & MOUSE, "Mouse(false) does not switch it off")
        r.keys("q")
        end = "line after True"
    elif name == "exception":
        r.keys("x")
        code = -signal.SIGABRT
        expect(lambda: count("boom in") >= 1, "the message of the exception is not on the normal screen")
    elif name == "exit":
        r.keys("e")
        code = 3
    elif name == "ctrl+c":
        r.process.send_signal(signal.SIGINT)
        end = "line after False"
    elif name == "kill":
        r.process.send_signal(signal.SIGTERM)
        code = None
    elif name == "ctrl+z and back":
        r.process.send_signal(signal.SIGTSTP)
        expect(lambda: r.screen.alt is None and not r.screen.on & MOUSE, "while the program is stopped the shell gets the clicks")
        r.process.send_signal(signal.SIGCONT)
        expect(lambda: r.screen.alt is not None and {1000, 1002, 1006} <= r.screen.on and count("add one") == 1, "after fg there are no clicks")
        click("add one")
        expect(lambda: count("count 1,") == 1, "after fg the click did nothing")
        r.keys("q")
        end = "line after True, 1,"

    rc.until(r, lambda: r.process.poll() is not None, 12)
    if r.process.poll() is None:
        problems.append("the program did not end")
    r.wait(quiet=0.3, limit=1)
    if code is not None and r.process.returncode not in (code, 128 - code if code < 0 else code):
        problems.append(f"exit code {r.process.returncode} instead of {code}")
    if r.screen.on & MOUSE:
        problems.append(f"the terminal still reports the mouse: {sorted(r.screen.on & MOUSE)}")
    expect(lambda: r.screen.alt is None and r.screen.visible, "the terminal was not given back", 1)
    expect(lambda: count("[<0;") == 0 and count(";1M") == 0, "the code of a click is on the screen", 1)
    if end:
        expect(lambda: count(end) == 1, f"'{end}' is missing", 1)
    picture = "\n".join("      |" + l for l in r.lines() if l.strip())
    r.close()
    return name, problems, picture


def safe(job):
    try:
        return check(job)
    except Exception as e:
        return job[0], [f"{type(e).__name__}: {e}"], ""


def main():
    signal.signal(signal.SIGINT, signal.default_int_handler)  # tools/check.sh starts this with SIGINT ignored
    if not os.path.exists(rc.LIBRARY):
        sys.exit("mouse_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-mouse-"))
    with open(os.path.join(work, "mouse.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                f'<Reference Include="Consolette"><HintPath>{rc.LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w") as f:
        f.write(PROGRAM)
    if os.path.exists(os.path.join(rc.ROOT, "global.json")):
        shutil.copy(os.path.join(rc.ROOT, "global.json"), work)
    r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if r.returncode:
        print(r.stdout[-2000:])
        sys.exit("mouse_check: the test program does not build")
    app = ["dotnet", os.path.join(work, "bin", "Release", "net10.0", "mouse.dll")]
    names = fc.ONLY or ["clicks", "without", "many at once", "cut in the middle", "question", "off again", "exception", "exit", "ctrl+c", "kill", "ctrl+z and back",
             "menu", "menu, ctrl+z and back", "menu and exception", "menu and ctrl+c", "menu and kill",
             "hint", "hint, ctrl+z and back", "hint and exception", "hint and ctrl+c", "hint and kill", "border"]
    failed = 0
    with multiprocessing.get_context("fork").Pool(4) as pool:
        for name, problems, picture in pool.imap(safe, [(n, app) for n in names]):
            print(("FAIL " if problems else "PASS ") + name)
            for p in problems:
                print("     ", p)
            if problems and SHOW:
                print(picture)
            failed += bool(problems)
    shutil.rmtree(work)
    print(f"mouse_check: {len(names)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
