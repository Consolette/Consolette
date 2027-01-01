#!/usr/bin/env python3
"""Uses programs as pages of UI.Serve like a person does: in a headless Chrome with real keys, a mouse, a finger, an input method and a connection
that breaks.

usage: python3 tests/remote/serve_check.py [part ...] [--pictures <folder>] [--changed <file>]     build the solution first (Release)

  keys      every key arrives as the same key as in a terminal, on a Mac and on other computers
  text      marking, copying, cutting and pasting in a field of the program, input methods, the keyboard of a phone
  languages keyboards with other letters, and signs that change while somebody writes them
  mouse     clicks, the wheel, text that is marked in the page, links
  menus     what the program does with the mouse: menus, hints, lines that move, rows and parts of its own, also with a finger
  size      the program has the size of the page, long lines wrap and come back, older text can be read again
  look      light, dark, a theme of the program, its title, its messages and its texts for the clipboard
  end       what the page says at the end, and a new start
  lost      a connection that breaks: nothing gets lost and nothing comes twice
  hidden    a page in the background, and a contrast theme of the system
  doors     no key in the address, no free place, nobody there for a long time, the end of the server
  simple    the text for a screen reader
  phone     a small window, a finger and the keys below the text
  pictures  every example of the showcase looks as in the memory, with every sign in its column
  showcase  the showcase itself as a page, with "--serve", for two people at the same time
  quick     the time from a key to its new picture
Chrome starts once, because on a Mac every start shows an icon in the Dock. Its clipboard is its own, so the one of the person here stays as it is.
Before a commit the file of --changed has the names of what it changes, and Chrome does not start when a page has nothing to do with them. GitHub
always looks at everything.
"""
import json, os, re, shutil, signal, socket, struct, subprocess, sys, tempfile, textwrap, threading, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tests", "site"))
from chrome import Chrome

CHROME = next((c for c in ["/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                           shutil.which("google-chrome"), shutil.which("chromium")] if c and os.path.exists(c)), None)
SHOWCASE = os.path.join(ROOT, "samples", "Consolette.Showcase", "bin", "Release", "net10.0")
PICTURES = sys.argv[sys.argv.index("--pictures") + 1] if "--pictures" in sys.argv else None
CHANGED = sys.argv[sys.argv.index("--changed") + 1] if "--changed" in sys.argv else None
PROGRAM = r'''
using System.Text.Json;
using Consolette;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;

string kind = args[0], folder = args[1];
if (int.TryParse(kind, out int port)) UI.CatchErrors();
ManualResetEventSlim flood = new(), over = new(), said = new();
await UI.Serve(() => Run(UI.Ask("What")), server =>
{
    server.Title("Check & <i>co</i>").Port(0).OnStart(address => Console.Error.WriteLine("ADDRESS " + address));
    if (kind == "network") server.Network("127.0.0.1").MaxPeople(1).MaxIdle(TimeSpan.FromSeconds(1.5));
    if (port > 0) server.Port(port).Network();
});
over.Set();
if (flood.IsSet) said.Wait(5000);

void Run(string what)
{
    switch (what)
    {
        case "keys":
            UI.FullScreen(screen =>
            {
                for (string last = "none"; last != "None Q 113";)
                {
                    screen.Show(UI.Line($"Key: {last}."));
                    ConsoleKeyInfo key = screen.ReadKey();
                    last = $"{key.Modifiers} {key.Key} {(int)key.KeyChar}";
                }
            });
            break;
        case "words":
            for (string word = ""; word != "end"; UI.Say($"got <{word}>")) word = UI.Ask("Word");
            break;
        case "note":
            UI.Say($"got <{new TextArea("Note").EnterSends().Ask().Replace("\n", "|")}>");
            UI.Ask("Go");
            break;
        case "list":
            string took = "-";
            var numbers = new Select<int>("Number").Items(Enumerable.Range(1, 300)).OnAnswer(number => took = $"{number}");
            UI.FullScreen(() => new Stack($"at {numbers.SelectedItem}, took {took}.", numbers), keys => keys.Mouse());
            break;
        case "notes":
            string saved = "-";
            var notes = new TextArea("Notes").StartWith("Call Ann and Evan\nThey moved to Leeds\n\nCheck the order");
            UI.FullScreen(() => new Stack($"saved {saved}.", notes, UI.Line("The other text has no owner")), keys => keys.Mouse().On("F2", "save", () => saved = notes.Text.Replace("\n", "|")));
            break;
        case "beats":
            int beat = 0;
            UI.FullScreen(() => new Stack($"<b>London</> {++beat}", $"beat {beat}"), every: TimeSpan.FromMilliseconds(20));
            break;
        case "desk":
            string did = "nothing";
            var people = new DataGrid<(string Name, string Town)>("People", [("Ann", "London"), ("Bob", "Leeds"), ("Evan", "York"), ("Ian", "Bath")])
                .Column("Name", p => p.Name).Column("Town", p => p.Town)
                .OnMenu((menu, _, p) => menu.Add("Call", () => did = $"called {p.Name}").Add("Write", () => did = $"wrote to {p.Name}"));
            var board = new Board();
            var sides = Split.Columns("left", "right").Area("left", a => a.Size(20).Min(10)).Movable();
            sides["left"].Show(people);
            UI.WindowTitle = "Orders";
            UI.FullScreen(() =>
            {
                sides["right"].Show(new Stack($"did {did}.", $"sizes {string.Join(" ", sides.Sizes)}.", new Pane("Load").Hint("Reads it again"), board));
                return sides;
            }, keys => keys.Mouse().On("F5", "close", keys.Close));
            break;
        case "size":
            for (int i = 1; i <= 120; i++) UI.Say($"line {i}");
            Console.WriteLine(string.Join(' ', Enumerable.Range(1, 60).Select(i => $"word{i}")));
            Console.Write(new string('x', UI.Output.Width)); // the next sign would stand in the next row, but a line end does not make an empty one
            Console.WriteLine();
            Console.WriteLine("right below");
            while (UI.Ask("Go") != "end") UI.Say($"{UI.Output.Width} columns");
            break;
        case "look":
            string strange = "javascript:alert(1)";
            UI.Say($"<link=https://example.com/a?b=c>a link</>, <link={strange}>no link</>, <bold>bold</>, <accent>accent</>, <muted>muted</>, <success>good</>, <warning>careful</>, <error>bad</>");
            UI.Ask("Go");
            UI.Theme = UiThemes.Paper;
            UI.Say("paper");
            UI.Ask("Go");
            UI.Notify("Backup", "All <b>files</b> are safe");
            UI.Copy("text of the program");
            Console.Write("\e]0;Two & three\a");
            UI.Ask("Go");
            UI.Say("again");
            UI.Copy("another text");
            UI.Ask("Go");
            break;
        case "hello": UI.Ok("Bye"); break;
        case "narrow":
            Console.Write(new string('y', 40));
            while (UI.Output.Width != 40) Thread.Sleep(5);
            Console.Write("→ goes on"); // it could belong to the sign before, but that one stands in another row now
            Console.Write("\e]52;c;*wrong*\a behind a code that is wrong");
            Console.WriteLine();
            UI.Ask("Go");
            break;
        case "much":
            for (int i = 1; i <= 30_000; i++) Console.WriteLine($"{i} {new string('.', 90)}");
            for (int i = 1; i <= 20; i++) UI.Notify($"Message {i}");
            UI.Ask("Go");
            break;
        case "flood":
            new Thread(() => { flood.Wait(); while (true) Console.Write(new string('x', 1000)); }) { IsBackground = true }.Start();
            new Thread(() => { over.Wait(); try { Console.WriteLine("words of somebody who was there"); } finally { said.Set(); } }) { IsBackground = true }.Start(); // not for the console of the server
            UI.Ask("Word");
            break;
        case "begin": flood.Set(); break; // another person does it, because a key would come before the question is ready for it
        case "fails": throw new InvalidOperationException("boom of Ann");
        case "lost":
            using (var stop = new CancellationTokenSource())
            {
                Task ticks = Task.Run(async () => { for (int i = 1; !stop.IsCancellationRequested; i++) { UI.Say($"tick {i}."); await Task.Delay(40); } });
                string word = UI.Ask("Word");
                stop.Cancel();
                ticks.Wait();
                UI.Say($"got <{word}>");
            }

            UI.Ask("Go");
            break;
        case "answers":
            UI.Say($"got <{UI.Ask("Name")}>");
            UI.Say($"got {UI.AskPassword("Password").Length} signs");
            UI.Say($"got {UI.Select("Color", ["Red", "Green", "Blue"])}");
            UI.Ask("Go");
            break;
        case "pictures":
            int width = Math.Min(100, UI.Output.Width), part = 0;
            var cells = new List<string[]>();
            Example[] all = [.. Catalog.Entries.SelectMany(entry => entry.Examples)];
            for (int i = 0; i < all.Length; i++)
            {
                if (cells.Count == 0) Console.WriteLine($"== {++part}");
                ScreenBuffer picture = all[i].Draw(UI.Theme, width);
                picture.Print();
                for (int y = 0; y < picture.Height; y++) cells.Add([.. Enumerable.Range(0, picture.Width).Select(x => picture.ReadCell(x, y).Text)]);
                if (cells.Count < 1200 && i < all.Length - 1) continue;
                File.WriteAllText(Path.Combine(folder, $"part{part}.json"), JsonSerializer.Serialize(cells));
                Console.WriteLine($"== end of {part}{(i == all.Length - 1 ? ", the last one" : "")}");
                UI.Ask("Go");
                cells.Clear();
            }

            break;
    }
}

/// <summary>Shows the way of the mouse while its button is down.</summary>
internal sealed class Board : UiPart, IKeyTaker
{
    private string _way = "none";

    public bool HasFocus { get; set; }

    public bool TakeKey(ConsoleKeyInfo key) => false;

    public bool TakeClick(UiClick click)
    {
        _way = $"{click.Column}";
        return true;
    }

    public bool TakeDrag(UiDrag drag)
    {
        _way += drag.IsOver ? "." : $"-{drag.Column}";
        return true;
    }

    protected override UiComponent Build() => UI.Line($"way {_way,-10} <link=https://example.com>help</>");
}
'''
PROJECT = f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><Reference Include="Consolette"><HintPath>{SHOWCASE}/Consolette.dll</HintPath></Reference>
<Reference Include="Consolette.Showcase"><HintPath>{SHOWCASE}/Consolette.Showcase.dll</HintPath></Reference></ItemGroup></Project>'''
passed, failures = 0, []


def test(name, good, detail=""):
    global passed
    if good:
        passed += 1
    else:
        failures.append(name)
        print(f"FAIL {name}" + ("\n" + textwrap.indent(str(detail)[:1500], " " * 6, lambda line: True) if detail != "" else ""), flush=True)  # tools/check.sh looks for the blanks
    return good


def same(name, found, wanted):
    more = ""
    if isinstance(found, str) and isinstance(wanted, str) and "\n" in found + wanted and found != wanted:  # only the first line that is different
        number, found, wanted = next((i, a, b) for i, (a, b) in enumerate(zip(found.split("\n") + [None], wanted.split("\n") + [None])) if a != b)
        more = f"line {number}: "
    return test(name, found == wanted, f"{more}found  {found!r}\n      wanted {wanted!r}")


class Server:
    """A program that shows itself as a page."""

    def __init__(self, folder, kind="usual", words=None):
        # What a shell starts with "&" ignores Ctrl+C, and so would everything that it starts.
        self.process = subprocess.Popen(words or [os.path.join(folder, "out", "check"), kind, folder], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                        text=True, encoding="utf-8", preexec_fn=lambda: signal.signal(signal.SIGINT, signal.SIG_DFL))
        # Byte by byte, because "communicate" does not see what "readline" has read too much.
        line = b""
        while not line.endswith(b"\n") and (byte := os.read(self.process.stdout.fileno(), 1)):
            line += byte
        self.address = re.search(r"http://\S+", line.decode()).group()
        self.port = int(re.search(r":(\d+)", self.address).group(1))

    def end(self):
        """Ends it as Ctrl+C does and returns what it has written."""
        if self.process.poll() is None:
            self.process.send_signal(signal.SIGINT)
        try:
            return self.process.communicate(timeout=15)[0]
        except subprocess.TimeoutExpired:
            self.process.kill()
            return self.process.communicate()[0] + "\nthe server did not end"


class Wire:
    """Stands between the browser and the server, so that the connection can break."""

    def __init__(self, port):
        self.port, self.pairs, self.works, self.swallows = port, [], True, False
        self.door = socket.create_server(("127.0.0.1", 0))
        self.address = f"http://127.0.0.1:{self.door.getsockname()[1]}"
        threading.Thread(target=self._accept, daemon=True).start()

    def _accept(self):
        while True:
            try:
                here, _ = self.door.accept()
            except OSError:
                return
            if not self.works:
                here.close()
                continue
            there = socket.create_connection(("127.0.0.1", self.port))
            for one in (here, there):
                one.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            self.pairs.append((here, there))
            for one, other in ((here, there), (there, here)):
                threading.Thread(target=self._carry, args=(one, other, one is here), daemon=True).start()

    def _carry(self, one, other, is_page):
        try:
            while data := one.recv(1 << 16):
                if not (is_page and self.swallows):  # the network can take something and say nothing, though it never arrives
                    other.sendall(data)
            other.shutdown(socket.SHUT_WR)
        except OSError:
            pass

    def cut(self, works=False):
        """Breaks every connection without a word. As long as it does not work, no new one comes through."""
        self.works, self.swallows = works, False
        pairs, self.pairs = self.pairs, []
        for one in (one for pair in pairs for one in pair):
            try:
                one.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("ii", 1, 0))
                one.shutdown(socket.SHUT_RDWR)
            except OSError:
                pass
            one.close()

    def end(self):
        self.door.close()
        self.cut()


NUMBERS = {"Enter": 13, "Tab": 9, "Escape": 27, "Backspace": 8, " ": 32, "Home": 36, "End": 35, "PageUp": 33, "PageDown": 34, "Insert": 45, "Delete": 46, "ContextMenu": 93,
           "ArrowLeft": 37, "ArrowUp": 38, "ArrowRight": 39, "ArrowDown": 40, **{f"F{i}": 111 + i for i in range(1, 13)}}
HELD = {"Alt": 1, "Control": 2, "Meta": 4, "Shift": 8}
SYSTEMS = {"Mac": ("MacIntel", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36"),
           "Windows": ("Win32", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36"),
           "Android": ("Linux armv81", "Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36")}
# An extension with commands on the keyboard. It hears every key before the page does. Letters and digits are its commands, unless somebody writes in a
# field, and Esc leaves the field. What it has taken stands in "taken".
EXTENSION = """(() => {
  window.taken = '';
  const writes = one => one && (one.matches('input, textarea') || one.isContentEditable);
  addEventListener('keydown', e => {
    if (e.ctrlKey || e.altKey || e.metaKey) return;
    const field = document.activeElement;
    if (writes(field) ? e.key !== 'Escape' : !/^[a-z\\d]$/i.test(e.key)) return;
    if (writes(field)) field.blur();
    else window.taken += e.key;
    e.preventDefault();
    e.stopImmediatePropagation();
  }, true);
})();"""
SHOWN = "[...document.querySelectorAll('#view .row')].filter(row => row.offsetParent).map(row => row.textContent.replaceAll('\\ufe0e', '').trimEnd())"


class Visit:
    """Somebody with a browser who has opened the page."""

    def __init__(self, chrome, address, what=None, width=1000, height=640, dark=True, touch=False, system="Windows", language=None, extension=None):
        self.page = chrome.page("about:blank", width, height, dark, touch)
        self.order, self.run = self.page.order, self.page.run
        self.order("Log.enable")
        platform, agent = SYSTEMS[system]
        self.order("Emulation.setUserAgentOverride", userAgent=agent, platform=platform, **({"acceptLanguage": language} if language else {}))
        if extension:
            self.order("Page.addScriptToEvaluateOnNewDocument", source=extension)
        self.page.go(address)
        if what:
            self.sees("What")
            self.types(what, "Enter")

    def rows(self):
        return self.run(SHOWN)

    def text(self):
        return "\n".join(self.rows()).rstrip()

    def until(self, script, seconds=10):
        """Waits in the page itself, so it knows it at once. The page can be loaded again in the meantime."""
        end = time.monotonic() + seconds
        while (left := end - time.monotonic()) > 0:
            try:
                return self.run(f"new Promise(done => {{ const end = performance.now() + {left * 1000}, look = async () => {{ let found = false; try {{ found = await ({script}); }} catch {{ }}"
                                " if (found || performance.now() > end) done(found); else setTimeout(look, 4); }; look(); })")
            except RuntimeError:
                time.sleep(.02)
        return False

    def sees(self, text, seconds=10):
        """Waits until the program shows this. A page without it is a mistake."""
        found = self.until(f"{SHOWN}.join('\\n').includes({json.dumps(text)})", seconds)
        if not found:
            raise AssertionError(f"\"{text}\" does not come. The page shows:\n{self.text()}\n[{self.state()}]")
        return self

    def says(self, text, seconds=10):
        """Waits until the page itself says this below the program."""
        return self.until(f"!document.querySelector('#state').hidden && document.querySelector('#state').textContent.includes({json.dumps(text)})", seconds)

    def again(self, act, ready="document.querySelectorAll('.row').length > 0"):
        """Does something that loads the page again, and waits for the new one."""
        self.run("void (window.isOld = true)")
        act()
        if not self.until(f"!window.isOld && {ready}"):
            raise AssertionError(f"the page is not loaded again [{self.state()}]")
        return self

    def hides(self, hidden):
        """The page is in a tab in the background, or in front again. All pages share one window, and with the focus of a test each of them can be seen."""
        self.order("Emulation.setFocusEmulationEnabled", enabled=not hidden)
        window = self.order("Browser.getWindowForTarget")["windowId"]
        self.order("Browser.setWindowBounds", windowId=window, bounds={"windowState": "minimized" if hidden else "normal"})
        test("the page knows whether it can be seen", self.until(f"document.hidden === {str(hidden).lower()}", 3), hidden)
        return self

    def state(self):
        return self.run("document.querySelector('#state').hidden ? '' : document.querySelector('#state').textContent")

    def types(self, *keys):
        """Whole words letter by letter, and keys by their names: "Control+Shift+ArrowLeft"."""
        for word in keys:
            for key in [word] if word in NUMBERS or re.match(r"(Alt|Control|Meta|Shift)\+", word) else word:
                self.strike(key)
        return self

    def strike(self, keys, *commands, up=True, letter_on_it=None):
        """One key. With "letter_on_it" the keyboard is one of another country, and this is what stands on the key."""
        *held, key = re.split(r"\+(?!$)", keys)
        shift = "Shift" in held
        letter = len(key) == 1
        if letter and shift:
            key = key.upper()
        is_text = letter and not set(held) - {"Shift"}
        code = f"Key{key.upper()}" if letter and key.isascii() and key.isalpha() else f"Digit{key}" if letter and key.isdigit() else "Space" if key == " " else key if not letter else ""
        values = {"key": key, "code": code, "windowsVirtualKeyCode": NUMBERS.get(key, ord(key.upper()) if letter and ord(key) < 128 else 0), "modifiers": sum(HELD[one] for one in held)}
        if letter_on_it:
            values["key"] = letter_on_it
        text = values["key"] if is_text else "\r" if key == "Enter" else ""
        self.order("Input.dispatchKeyEvent", type="keyDown", **values, **({"text": text} if text else {}), **({"commands": list(commands)} if commands else {}))
        if up:
            self.order("Input.dispatchKeyEvent", type="keyUp", **values)

    def writes(self, text, instead=0):
        """What an input method writes without saying that it is at work. It can replace the last signs of the field with it."""
        self.run(f"(field => {{ const end = field.value.length; field.setRangeText({json.dumps(text)}, Math.max(0, end - {instead}), end, 'end');"
                 " field.dispatchEvent(new InputEvent('input', { inputType: 'insertReplacementText', bubbles: true })); })(document.querySelector('#keys'))")
        return self

    def rubs(self, times=1):
        """The key on the keyboard of a phone that deletes. The page hears only that the field has changed, and nothing at all when the field is empty."""
        for _ in range(times):
            self.order("Input.dispatchKeyEvent", type="rawKeyDown", key="Unidentified", code="", windowsVirtualKeyCode=229, commands=["deleteBackward"])
        return self

    def place(self, column, row):
        """The middle of a sign of the program on the screen."""
        return self.run(f"(() => {{ const box = [...document.querySelectorAll('#view .row')].filter(row => row.offsetParent).slice(-{self.size()[1]})[{row}].getBoundingClientRect(),"
                        f" wide = {self.WIDE}; return [box.left + ({column} + .5) * wide, box.top + box.height / 2]; }})()")

    def row_of(self, number):
        """Where a number stands in a list below its first line."""
        rows = self.rows()
        return next(i for i, row in enumerate(rows) if i > 1 and re.search(rf"(^|\D){number}(\D|$)", row))

    WIDE = ("(() => { const probe = document.querySelector('#probe'); probe.textContent = '0'.repeat(100); const width = probe.getBoundingClientRect().width / 100;"
            " probe.textContent = ''; return width; })()")

    def size(self):
        """The columns and rows that fit into the page."""
        return self.run(f"(() => {{ const view = document.querySelector('#view'); return [Math.floor(view.clientWidth / {self.WIDE} + .01),"
                        " Math.floor(view.clientHeight / [...document.querySelectorAll('.row')].find(row => row.offsetParent).getBoundingClientRect().height + .01)]; })()")

    def mouse(self, kind, x, y, **more):
        # Whole points, as a mouse sends them: Chrome marks nothing on any page when a press between two points is just behind the middle of a letter.
        self.order("Input.dispatchMouseEvent", type=kind, x=round(x), y=round(y), **more)

    def click(self, x, y, count=1, button="left", held=()):
        for number in range(1, count + 1):
            for kind in ("mousePressed", "mouseReleased"):
                self.mouse(kind, x, y, button=button, clickCount=number, modifiers=sum(HELD[one] for one in held))

    def drag(self, start, end, held=()):
        """Moves the mouse with its button down, for example to mark text."""
        modifiers = sum(HELD[one] for one in held)
        self.mouse("mousePressed", *start, button="left", clickCount=1, modifiers=modifiers)
        for part in (.3, .7, 1):
            self.mouse("mouseMoved", *[a + (b - a) * part for a, b in zip(start, end)], button="left", buttons=1, modifiers=modifiers)
        self.mouse("mouseReleased", *end, button="left", clickCount=1, modifiers=modifiers)

    def tap(self, x, y):
        self.order("Input.dispatchTouchEvent", type="touchStart", touchPoints=[{"x": x, "y": y}])
        self.order("Input.dispatchTouchEvent", type="touchEnd", touchPoints=[])

    def begins(self, x, y):
        """A finger on the text opens the keyboard of a phone, but only when the program shows that somebody can type."""
        self.until("!document.querySelector('#caret').hidden")
        self.tap(x, y)
        return self.until("document.activeElement.id === 'keys'")

    def swipe(self, x, y, down):
        self.order("Input.dispatchTouchEvent", type="touchStart", touchPoints=[{"x": x, "y": y}])
        for part in range(1, 11):
            self.order("Input.dispatchTouchEvent", type="touchMove", touchPoints=[{"x": x, "y": y + down * part / 10}])
        self.order("Input.dispatchTouchEvent", type="touchEnd", touchPoints=[])

    def in_sight(self, text):
        """True when somebody can see this text now, because nobody has scrolled it away."""
        self.run("new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true))))")
        return self.until(f"""(() => {{ const view = document.querySelector('#view').getBoundingClientRect();
          return [...document.querySelectorAll('#view .row')].some(row => {{
            const place = row.getBoundingClientRect();
            return row.textContent.includes({json.dumps(text)}) && place.height > 0 && place.top >= view.top - 1 && place.bottom <= view.bottom + 1; }}); }})()""", 2)

    def clipboard(self, wanted=None):
        """What is in the clipboard. When the program has to bring something there, it needs a moment."""
        end = time.monotonic() + 5
        while (text := self.run("navigator.clipboard.readText()")) != wanted and wanted is not None and time.monotonic() < end:
            time.sleep(.01)
        return text

    def picture(self, name):
        if PICTURES:
            os.makedirs(PICTURES, exist_ok=True)
            self.page.picture(os.path.join(PICTURES, name + ".png"))
        return self

    def leave(self):
        """Closes the page. Nothing may have gone wrong in it, and it may have asked nobody else for anything."""
        problems = self.page.errors() + [e["params"]["entry"]["text"] for e in self.page.chrome.events
                                         if e.get("method") == "Log.entryAdded" and e.get("sessionId") == self.page.session and e["params"]["entry"]["level"] == "error"]
        strangers = [url for url in self.page.requests() if not re.match(r"(http://127\.0\.0\.1:|data:|about:)", url)]
        self.page.close()
        return problems + strangers


class Parts:
    """The parts of the check. Each of them opens pages of its own."""

    def __init__(self, chrome, server, folder):
        self.chrome, self.server, self.folder = chrome, server, folder

    def visit(self, *args, **more):
        return Visit(self.chrome, self.server.address, *args, **more)

    def done(self, *visits, but=()):
        for visit in visits:
            problems = [problem for problem in visit.leave() if not any(known in problem for known in but)]
            same("nothing goes wrong in the page", problems, [])

    # -------------------------------------------------------------- keys

    def keys(self):
        everywhere = {
            "a": "None A 97", "Shift+a": "Shift A 65", "5": "None D5 53", " ": "None Spacebar 32", "é": "None None 233", "€": "None None 8364",
            "Enter": "None Enter 13", "Tab": "None Tab 9", "Shift+Tab": "Shift Tab 9", "Escape": "None Escape 27", "Backspace": "None Backspace 8",
            "ArrowUp": "None UpArrow 0", "ArrowDown": "None DownArrow 0", "ArrowLeft": "None LeftArrow 0", "ArrowRight": "None RightArrow 0",
            "Shift+ArrowLeft": "Shift LeftArrow 0", "Shift+ArrowDown": "Shift DownArrow 0", "Control+ArrowRight": "Control RightArrow 0",
            "Control+Shift+ArrowLeft": "Shift, Control LeftArrow 0", "Alt+ArrowUp": "Alt UpArrow 0",
            "Home": "None Home 0", "End": "None End 0", "Shift+Home": "Shift Home 0", "Shift+End": "Shift End 0", "Control+Home": "Control Home 0",
            "PageUp": "None PageUp 0", "PageDown": "None PageDown 0", "Shift+PageUp": "Shift PageUp 0", "Insert": "None Insert 0", "Delete": "None Delete 0", "Control+Delete": "Control Delete 0",
            **{f"F{i}": f"None F{i} 0" for i in range(1, 11)}, "Shift+F5": "Shift F5 0",
            "Control+a": "Control A 1", "Control+x": "Control X 24", "Control+z": "Control Z 26", "Control+ ": "Control Spacebar 0",
            "Control+Backspace": "Control Backspace 8", "Alt+Backspace": "Alt Backspace 8", "Alt+Enter": "Alt Enter 13",
        }
        # On a Mac Alt types signs, and Ctrl+V is no key of the browser.
        for system, more in (("Windows", {"Alt+b": "Alt B 98"}), ("Mac", {"Control+v": "Control V 22", "Control+k": "Control K 11"})):
            visit = self.visit("keys", system=system)
            visit.sees("Key: none.")
            wrong = []
            for pressed, wanted in {**everywhere, **more}.items():
                visit.strike(pressed)
                if not visit.until(f"{SHOWN}[0] === {json.dumps(f'Key: {wanted}.')}", 3):
                    wrong.append(f"{pressed}: {visit.rows()[0]} and not {wanted}")
                    if not visit.run("document.querySelector('#state').hidden"):
                        break
            test(f"every key arrives, {system}", not wrong, "\n      ".join(wrong))
            # AltGr is Ctrl and Alt together, and on a Mac Alt alone types such signs too.
            held = "ctrlKey: true, altKey: true, modifierAltGraph: true" if system == "Windows" else "altKey: true"
            visit.run(f"void document.querySelector('#keys').dispatchEvent(new KeyboardEvent('keydown', {{ key: '@', code: 'KeyQ', {held}, bubbles: true, cancelable: true }}))")
            test(f"a sign with AltGr or Option is only this sign, {system}", visit.until(f"{SHOWN}[0] === 'Key: None None 64.'", 3), visit.rows()[0])
            # On a keyboard with other letters Ctrl+Я is what stands on the key: Ctrl+Z.
            visit.run("void document.querySelector('#keys').dispatchEvent(new KeyboardEvent('keydown', { key: '\\u044f', code: 'KeyZ', ctrlKey: true, bubbles: true, cancelable: true }))")
            test(f"Ctrl and a letter works on every keyboard, {system}", visit.until(f"{SHOWN}[0] === 'Key: Control Z 26.'", 3), visit.rows()[0])
            visit.types("q")
            test("the program ends as it does in a terminal", visit.says("The program has ended."), visit.text())
            self.done(visit)

    # -------------------------------------------------------------- extension

    def extension(self):
        def comes(name, visit, wanted):
            test(name, visit.until(f"{SHOWN}[0] === 'Key: {wanted}.'", 3), f"{visit.rows()[0]} and not {wanted}, the extension has taken {visit.run('window.taken')!r}")

        visit = self.visit("keys", system="Mac", extension=EXTENSION)
        visit.sees("Key: none.")
        time.sleep(.3)  # nobody is quicker after a page has opened
        for key, wanted in (("5", "None D5 53"), ("i", "None I 105"), ("Escape", "None Escape 27"), ("7", "None D7 55")):
            visit.strike(key)
            comes(f"{key} is for the program and not for an extension", visit, wanted)
        for key, wanted in (("Escape", "None Escape 27"), ("a", "None A 97"), ("Escape", "None Escape 27"), ("Escape", "None Escape 27"), ("8", "None D8 56")):
            visit.strike(key)  # one after the other, without a pause
        comes("Esc twice at once does not lose the field", visit, "None D8 56")
        x, y = visit.place(3, 0)
        visit.click(x, y)
        visit.strike("1")
        comes("a click on the text does not lose the field", visit, "None D1 49")
        visit.click(3, 3)
        visit.strike("2")
        comes("a click beside the text does not lose it either", visit, "None D2 50")
        visit.drag(visit.place(0, 0), visit.place(3, 0))
        visit.strike("Escape")
        comes("Esc with a marked text is for the program too", visit, "None Escape 27")
        visit.strike("3")
        comes("and the keys come after it", visit, "None D3 51")
        for name, at in (("the text", visit.place(1, 0)), ("the edge", (3, 3))):
            visit.click(*at, button="right")
            visit.strike("4")
            comes(f"the menu of the browser does not lose the field, on {name}", visit, "None D4 52")
            visit.strike("Escape")
            comes(f"and Esc is still for the program, on {name}", visit, "None Escape 27")
        same("the extension has taken nothing", visit.run("taken"), "")
        self.done(visit)

        for name, press in (("a double click", {"button": "left", "count": 2}), ("the menu of the browser", {"button": "right"})):
            visit = self.visit("list", system="Mac", extension=EXTENSION)
            visit.sees("at 1, took")
            time.sleep(.3)
            visit.click(*visit.place(4, 3), **press)
            visit.strike("Escape")
            test(f"in a program with the mouse Esc arrives after {name}", visit.says("The program has ended.", 3), visit.run("document.activeElement.id"))
            self.done(visit)

        visit = self.visit("size", system="Mac", extension=EXTENSION)
        visit.sees("? Go")
        row = next(i for i, text in enumerate(visit.rows()[-visit.size()[1]:]) if text == "right below")
        visit.drag(visit.place(0, row), visit.place(4.3, row))
        same("a text can be marked", visit.run("getSelection().toString()"), "right")
        visit.strike("Meta+c", "copy")
        same("and copied", visit.clipboard("right"), "right")
        same("it stays marked", visit.run("getSelection().toString()"), "right")
        visit.types("4", "2").sees("? Go  42")
        same("and the next key is for the program", visit.run("[taken, getSelection().isCollapsed]"), ["", True])
        visit.drag(visit.place(0, row - 1), visit.place(3, row - 1))
        visit.types("Backspace").sees("? Go  4")
        visit.order("Input.insertText", text="é 東")
        visit.sees("? Go  4é 東")
        self.done(visit)

        visit = self.visit("look", system="Mac", extension=EXTENSION)
        visit.sees("? Go")
        visit.run("void document.addEventListener('click', e => e.preventDefault(), true)")  # nobody has to open the other page
        visit.click(*visit.run("(box => [box.left + 5, box.top + 5])(document.querySelector('#view a').getBoundingClientRect())"))
        visit.types("6").sees("? Go  6")
        same("a link that somebody has followed does not keep the keys", visit.run("taken"), "")
        self.done(visit)

        # Some take the focus away as long as nobody has done anything, at once or a moment later. A page that always takes it back would never come to
        # an end with them, and the program would get one Esc after the other.
        for name, act, wanted in (("at once", "e.target.blur()", 2), ("a moment later", "setTimeout(() => e.target.blur())", 4)):
            visit = self.visit("keys", system="Mac", extension="(() => { window.times = 0; window.isUsed = true; const uses = () => { window.isUsed = true; };"
                                                               " addEventListener('mousedown', uses, true); addEventListener('keydown', uses, true);"
                                                               f" addEventListener('focus', e => {{ if (e.target.id !== 'keys' || window.isUsed) return; window.times++; {act}; }}, true); }})();")
            visit.sees("Key: none.")
            time.sleep(.4)  # the page takes the first moment for the time in which it is loaded
            visit.run("void (window.isUsed = false, document.querySelector('#keys').blur(), document.querySelector('#keys').focus())")
            time.sleep(.3)
            times = visit.run("times")
            test(f"an extension that takes the focus away {name} gets no answer without an end", times <= wanted, f"{times} times and not {wanted}")
            visit.click(*visit.place(3, 0))
            visit.strike("9")
            comes(f"after a click the keys come, {name}", visit, "None D9 57")
            self.done(visit)

    # -------------------------------------------------------------- text

    def text(self):
        for system in ("Windows", "Mac"):
            visit = self.visit("words", system=system)
            visit.sees("? Word").types("one two").sees("one two")
            visit.types("Shift+Home", "Control+x").until(f"!{SHOWN}.join().includes('one two')")
            same(f"a cut text is in the clipboard, {system}", visit.until("navigator.clipboard.readText().then(text => text === 'one two')") and visit.clipboard(), "one two")
            # On Windows the browser puts in what is in the clipboard, on a Mac the program puts in what it has cut.
            visit.strike("Control+v", *(["paste"] if system == "Windows" else []))
            visit.sees("one two").types("Shift+Home", "Control+c")
            visit.types("End", "!", "Enter").sees("got <one two!>")
            test("Ctrl+C on a marked text ends nothing", visit.state() == "", visit.state())
            self.done(visit)

        visit = self.visit("note")
        visit.sees("Shift+Enter new line").types("first", "Shift+Enter")
        visit.run("navigator.clipboard.writeText('second\\r\\nthird \\u{1F469}\\u200D\\u{1F4BB}\\n\\x1b[31mfourth')")
        visit.strike("Control+v", "paste")
        visit.sees("fourth").types("Enter")
        same("a paste of several lines stays one, and codes in it do nothing", visit.sees("got <").run(f"{SHOWN}.find(row => row.startsWith('got'))"),
             "got <first|second|third 👩‍💻|[31mfourth>")
        self.done(visit)

        visit = self.visit("words", system="Windows")
        visit.sees("? Word")
        visit.run("navigator.clipboard.writeText('x'.repeat(1048576))")
        visit.strike("Control+v", "paste")
        test("a paste that is too large is not sent, and the page says it", visit.until("document.querySelector('#notes').textContent.includes('too large')"), visit.text())
        visit.types("Enter").sees("got <>")

        # An input method shows its own signs first and gives them to the program when they are ready.
        visit.order("Input.imeSetComposition", text="とう", selectionStart=2, selectionEnd=2)
        visit.order("Input.imeSetComposition", text="とうきょう", selectionStart=5, selectionEnd=5)
        same("the text of an input method can be seen while it is written", visit.run("[keys.value, getComputedStyle(keys).opacity]".replace("keys", "document.querySelector('#keys')")), ["とうきょう", "1"])
        visit.order("Input.insertText", text="東京")
        visit.sees("東京").types("Enter").sees("got <東京>")
        visit.order("Input.insertText", text="👩‍💻 é")  # the list of emoji of the system
        visit.sees("👩‍💻 é").types("Enter").sees("got <👩‍💻 é>")
        self.done(visit)

        # The keyboard of a phone sends no keys but words, and it corrects them later.
        visit = self.visit("words", 390, 844, dark=False, touch=True, system="Android")
        visit.sees("? Word")
        test("a tap on the text opens the keyboard", visit.begins(120, 300), visit.run("document.activeElement.outerHTML.slice(0, 80)"))
        for part in ("L", "Lo", "Lon", "Lond", "Londn"):
            visit.order("Input.imeSetComposition", text=part, selectionStart=len(part), selectionEnd=len(part))
        visit.sees("Londn")
        visit.order("Input.insertText", text="London")
        visit.sees("London").types("Enter").sees("got <London>")
        self.done(visit)

    # -------------------------------------------------------------- languages

    def languages(self):
        # On a Russian keyboard the key C has the letter С of that alphabet, and Ctrl+С copies a marked text all the same.
        visit = self.visit("words", system="Windows")
        visit.sees("? Word").types("ab")
        visit.strike("d", letter_on_it="в")
        visit.sees("? Word  abв")
        for letter in (None, "с", "γ", "ב"):
            row = next(i for i, row in enumerate(visit.rows()) if "? Word  abв" in row)
            visit.click(*visit.place(40, row))  # takes the old mark away, or the mouse would move the marked text
            visit.run("navigator.clipboard.writeText('')")
            visit.drag(visit.place(7.6, row), visit.place(9.6, row))
            visit.strike("Control+c", "copy", letter_on_it=letter)
            test(f"Ctrl+C copies with {letter or 'c'} on the key and ends nothing", visit.clipboard("ab") == "ab" and visit.state() == "", (visit.clipboard(), visit.state()))
        visit.run("navigator.clipboard.writeText('put in')")
        visit.strike("Control+v", "paste", letter_on_it="м")
        visit.sees("abвput in").types("Enter").sees("got <abвput in>")
        self.done(visit)

        # Safari writes Korean without saying that an input method is at work: it puts every new state of a sign over the one before.
        visit = self.visit("words", system="Mac")
        visit.sees("? Word")
        for text, instead in (("ㅎ", 0), ("하", 1), ("한", 1), ("ㄱ", 0), ("구", 1), ("국", 1)):
            visit.writes(text, instead)
        visit.sees("한국").types("Enter").sees("got <한국>")
        # Dictation writes a whole text and changes it later.
        visit.writes("I scream").writes("Ice cream", 8).types("!", "Enter").sees("got <Ice cream!>")
        self.done(visit)

        visit = self.visit("words", 390, 844, dark=False, touch=True, system="Android")
        visit.sees("? Word").begins(120, 300)
        def composes(*parts):
            for part in parts:
                visit.order("Input.imeSetComposition", text=part, selectionStart=len(part), selectionEnd=len(part))
        # One sign for the eye can be several letters, and .NET and a browser do not always count the same signs.
        composes("न", "नम", "नमस", "नमस्", "नमस्त", "नमस्ते", "नमस्त", "नमस्ते")
        visit.order("Input.insertText", text="नमस्ते ")
        composes("क", "क्", "क्ष", "क्", "क्य")
        visit.order("Input.insertText", text="क्या")
        visit.sees("क्या").types("Enter").sees("got <नमस्ते क्या>")
        # A word that is finished can still be deleted or changed.
        visit.order("Input.insertText", text="Londn ")
        visit.sees("Londn").rubs(3)
        test("the phone deletes signs of a word that is finished", visit.until(f"{SHOWN}.some(row => row.trim() === '? Word  Lon')"), visit.text())
        visit.order("Input.insertText", text="don ")
        visit.sees("London").writes("Leeds ", 7).types("Enter").sees("got <Leeds >")
        # Behind the last key the field knows nothing of the text, but the phone can delete it all the same.
        visit.types("abcd", "End").rubs(3).types("Enter").sees("got <a>")
        visit.until(f"{SHOWN}.join('\\n').trimEnd().endsWith('? Word')")  # the next question comes in a picture of its own
        same("nothing else has happened", [visit.state(), visit.text().split("\n")[-1]], ["", "? Word"])
        self.done(visit)

    # -------------------------------------------------------------- mouse

    def mouse(self):
        visit = self.visit("list", system="Mac")
        visit.sees("at 1, took -.")
        at = visit.row_of("7")
        visit.click(*visit.place(2, at))
        visit.sees("at 7, ")
        visit.click(*visit.place(2, at), count=2)
        visit.sees("at 7, took 7.")
        x, y = visit.place(2, at)
        visit.mouse("mouseWheel", x, y, deltaX=0, deltaY=300)
        moved = visit.until(f"!{SHOWN}[0].startsWith('at 7,')")
        test("the wheel moves the list", moved, visit.text())
        before = visit.rows()[0]
        visit.mouse("mouseWheel", x, y, deltaX=0, deltaY=-3000)
        test("and back", visit.until(f"{SHOWN}[0] !== {json.dumps(before)}"), visit.text())
        self.done(visit)

        # A typed text is marked by the program, so that a key can replace it. All other text is marked by the page as everywhere.
        visit = self.visit("notes", system="Mac")
        visit.sees("saved -.")
        def at(text, letter=0):
            row = next(i for i, row in enumerate(visit.sees(text).rows()) if text in row)
            return visit.place(visit.rows()[row].index(text) + letter, row)
        same("the pointer shows where a text can be typed", [visit.run(f"getComputedStyle(document.elementFromPoint({x}, {y})).cursor") for x, y in (at("Evan"), at("other"))], ["text", "default"])
        visit.drag(at("Evan"), at("Evan", 3))
        test("the program marks its text and not the page", visit.until(f"{SHOWN}.join().includes('Ctrl+C')") and visit.run("getSelection().isCollapsed"), visit.text())
        visit.strike("Meta+c", "copy")
        same("Cmd+C copies what the program has marked", visit.clipboard("Evan"), "Evan")
        test("and takes the mark away, as in a terminal", visit.until(f"!{SHOWN}.join().includes('Ctrl+C')"), visit.text())
        visit.drag(at("Evan"), at("Evan", 3))
        visit.types("Joe").sees("Ann and Joe")
        visit.click(*at("moved", 2), count=2)
        visit.strike("Meta+x", "cut")
        test("two clicks take a word, and Cmd+X cuts it out", visit.until(f"{SHOWN}.join().includes('They  to')"), visit.text())
        same("it is in the clipboard", visit.clipboard("moved"), "moved")
        end = at("Check the order", 14)
        visit.drag((end[0] + 150, end[1]), at("Ann"))  # from behind the last letter, over several rows
        visit.types("Bob", "F2").sees("saved Call Bob.")
        visit.drag(at("other"), at("other", 4.4))
        visit.strike("Meta+c", "copy")
        same("the page marks everything else", visit.clipboard(), "other")
        self.done(visit)

        # A program can change a row at any time, also between the press and the first move of the mouse.
        visit = self.visit("beats", system="Mac")
        visit.sees("London")
        start, end, away = visit.place(2, 0), visit.place(5.4, 0), visit.place(20, 5)
        together = f"new Set({SHOWN}.slice(0, 2).map(row => row.split(' ')[1])).size === 1"
        visit.mouse("mousePressed", *start, button="left", clickCount=1)
        beat = visit.rows()[1]
        visit.until(f"{SHOWN}[1] !== {json.dumps(beat)}")
        for x, y in (end, start, end):
            visit.mouse("mouseMoved", x, y, button="left", buttons=1)
        visit.mouse("mouseReleased", *end, button="left", clickCount=1)
        visit.strike("Meta+c", "copy")
        same("a text can be marked in a row that changes all the time", visit.clipboard(), "ndon")
        visit.click(*away)
        test("without the mark the row goes on", visit.until(together), visit.text())
        visit.click(*start)
        test("and after a click on it too", visit.until(together), visit.text())
        visit.mouse("mousePressed", *start, button="left", clickCount=1)
        visit.mouse("mouseMoved", *away)
        test("and when the page has not heard that the button is up again", visit.until(together), visit.text())
        self.done(visit)

        visit = self.visit("size", system="Mac")
        visit.sees("? Go")
        rows = visit.rows()[-visit.size()[1]:]
        first, last = next(i for i, row in enumerate(rows) if row.startswith("word1 ")), next(i for i, row in enumerate(rows) if row.endswith("word60"))
        test("a long line takes several rows", last > first, rows)
        start, end = visit.place(-.5, first), visit.place(len(rows[last]) - .5, last)
        visit.drag(start, end)
        visit.strike("Meta+c", "copy")
        same("a marked line that the window has cut is one line", visit.clipboard(), " ".join(f"word{i}" for i in range(1, 61)))
        visit.drag(visit.place(-.5, last + 2), visit.place(10.5, last + 3))
        visit.strike("Meta+c", "copy")
        same("nothing else is in the clipboard", visit.clipboard().split("\n")[0], "right below")
        visit.types("a").sees("? Go  a")
        test("a key takes the mark away", visit.run("getSelection().isCollapsed"))

        # With the right button the menu of the browser has "Paste" only over a field.
        x, y = visit.place(20, 3)
        visit.mouse("mousePressed", x, y, button="right", clickCount=1)
        same("the menu of the browser can paste", visit.run(f"document.elementFromPoint({x}, {y}).id"), "keys")
        visit.mouse("mouseReleased", x, y, button="right", clickCount=1)
        self.done(visit)

    # -------------------------------------------------------------- menus

    def menus(self):
        visit = self.visit("desk", system="Mac")
        def at(text, letter=0):
            row = next(i for i, row in enumerate(visit.sees(text).rows()) if text in row)
            return visit.place(visit.rows()[row].index(text) + letter, row)
        def gone(text):
            return visit.until(f"!{SHOWN}.join().includes({json.dumps(text)})")
        visit.sees("did nothing.")
        same("the program gives the tab its title", visit.run("document.title"), "Orders")
        visit.run("void (window.own = 0, addEventListener('contextmenu', e => { own += !e.defaultPrevented; }))")  # the menus of the browser that open

        visit.click(*at("Leeds"), button="right")
        visit.sees("Write").picture("menu")
        x, y = at("Write")
        color = f"getComputedStyle(document.elementFromPoint({x}, {y})).backgroundColor"
        before = visit.run(color)
        visit.mouse("mouseMoved", x, y)
        test("the entry below the pointer is the chosen one", visit.until(f"{color} !== {json.dumps(before)}"), before)
        visit.click(x, y)
        visit.sees("did wrote to Bob.")
        visit.click(*at("York"), held=["Control"])
        visit.sees("Write").types("Escape")
        test("Esc closes the menu", gone("Write"), visit.text())
        for key in ("ContextMenu", "Shift+F10"):
            visit.types(key).sees("Write").types("Escape")
            test(f"{key} opens it at the cursor", gone("Write"), visit.text())
        same("where the program has a menu the browser opens none", visit.run("own"), 0)

        visit.click(*at("sizes"), button="right")
        same("everywhere else it opens the one of the browser", visit.run("own"), 1)
        visit.click(*at("York"), button="right")
        visit.sees("Write").click(*at("sizes"), button="right")
        test("then the one of the program goes", gone("Write") and visit.run("own") == 2, (visit.run("own"), visit.text()))
        visit.click(*at("help"), button="right")
        same("so it does on a link", visit.run("own"), 3)
        visit.drag(at("London"), at("London", 5.4), held=["Shift"])
        visit.click(*at("London", 2), button="right")
        same("and for a marked text, which can be copied with it", visit.run("[own, getSelection().toString()]"), [4, "London"])
        visit.click(*at("York"), button="right", held=["Shift"])
        same("with Shift it always does", visit.run("own"), 5)
        visit.types("ArrowUp").sees("❯ Bob")
        test("and none of them opens the one of the program", "Write" not in visit.text(), visit.text())

        visit.mouse("mouseMoved", *at("Load"))
        visit.sees("Reads it again").picture("hint")
        visit.mouse("mouseMoved", *at("sizes"))
        test("a hint comes to the pointer that rests, and goes with it", gone("Reads it again"), visit.text())

        line = visit.rows()[1].index("│")
        x, y = visit.place(line, 6)
        same("the pointer shows that a line can be moved", visit.run(f"getComputedStyle(document.elementFromPoint({x}, {y})).cursor"), "col-resize")
        visit.drag((x, y), visit.place(line + 10, 9))
        visit.sees("sizes [left, 30].")
        visit.click(*visit.place(line + 10, 6), count=2)
        visit.sees("sizes .")
        test("nothing is marked by that", visit.run("getSelection().isCollapsed"))

        people = {"Ann": "London", "Bob": "Leeds", "Evan": "York"}
        rows = "\n".join("\t".join(row) for row in people.items())
        visit.drag(at("London"), at("York"))
        visit.strike("Meta+c", "copy")
        same("the mouse marks the rows of a table, and a spreadsheet gets their cells", visit.clipboard(rows), rows)
        visit.drag(at("London"), at("London", 5.4), held=["Shift"])
        visit.strike("Meta+c", "copy")
        same("with Shift it marks the text itself", visit.clipboard(), "London")
        visit.types("ArrowDown", "ArrowUp")
        visit.click(*at("London"))
        visit.click(*at("York"), held=["Shift"])
        visit.strike("Meta+c", "copy")
        same("a click with Shift marks the rows up to there", visit.clipboard(rows), rows)

        way = "way 0"
        visit.mouse("mousePressed", *at("way"), button="left", clickCount=1)
        for column in (3, 7, 10):  # each one waits for the one before, because of all that a busy program has not read yet only the last place counts
            visit.sees(way + " ").mouse("mouseMoved", *visit.place(line + 2 + column, 12), button="left", buttons=1)
            way += f"-{column}"
        visit.sees(way + " ").mouse("mouseReleased", *visit.place(line + 12, 12), button="left", clickCount=1)
        test("a part of the program hears where the mouse is while its button is down", visit.until(f"{SHOWN}.join().includes('{way}. ')"), visit.text())
        way = next(row for row in visit.rows() if "way 0-" in row).split("│")[1]
        visit.mouse("mousePressed", *at("help"), button="left", clickCount=1)
        visit.mouse("mouseReleased", *at("sizes"), button="left", clickCount=1)
        visit.types("ArrowDown")
        test("but a link in it belongs to the browser", way in visit.text(), visit.text())

        visit.types("F5").says("The program has ended.")
        same("at the end the tab has its own title again", visit.run("document.title"), "Check & <i>co</i>")
        self.done(visit)

        visit = self.visit("desk", width=390, height=844, touch=True, system="Android")
        visit.sees("did nothing.")
        def finger(kind, *place):
            visit.order("Input.dispatchTouchEvent", type=kind, touchPoints=[dict(zip("xy", place))] if place else [])
        finger("touchStart", *at("Leeds"))
        visit.sees("Write")
        finger("touchEnd")
        test("a finger that stays on a row opens its menu and marks nothing", visit.run("getSelection().isCollapsed"))
        visit.picture("menu-phone")
        visit.tap(*at("Write"))
        visit.sees("did wrote to Bob.")
        line = visit.rows()[1].index("│")
        finger("touchStart", *visit.place(line + 1, 6))  # a line is thinner than a finger
        for column in (line - 2, line - 6):
            finger("touchMove", *visit.place(column, 7))
        finger("touchEnd")
        visit.sees(f"sizes [left, {line - 6}].")
        self.done(visit)

    # -------------------------------------------------------------- size

    def size(self):
        visit = self.visit("size", width=1000, height=640, system="Mac")
        visit.sees("? Go").types("Enter")
        columns, lines = visit.size()
        visit.sees(f"{columns} columns\n? Go")
        rows = visit.rows()
        at = rows.index("right below")
        same("a full row makes no empty one below it", rows[at - 1], "x" * columns)
        words, whole = " ".join(f"word{i}" for i in range(1, 61)), "\n".join(rows[:rows.index("? Go")])
        visit.picture("size-wide")

        visit.page.size(520, 420)
        test("the page takes the new size", visit.until(f"{SHOWN}.filter(row => row.startsWith('x')).length > 1"), visit.text())
        smaller = visit.size()
        visit.types("Enter").sees(f"{smaller[0]} columns\n? Go")
        test("nothing stands beside the window", visit.run("document.documentElement.scrollWidth <= innerWidth && document.querySelector('#view').scrollWidth <= document.querySelector('#view').clientWidth"))
        rows = visit.rows()
        first = next(i for i, row in enumerate(rows) if row.startswith("word1 "))
        same("a long line is cut at the new edge", len(max(rows, key=len)), smaller[0])
        same("and no word gets lost", "".join(visit.run("[...document.querySelectorAll('#view .row')].map(row => row.textContent)")[first:first + 10]).split("xxx")[0].strip(), words)
        visit.picture("size-narrow")
        visit.page.size(1000, 640)
        visit.until(f"{SHOWN}.some(row => row === 'x'.repeat({columns}))")
        visit.types("Enter").sees(f"{columns} columns\n? Go")
        same("in the old size everything stands as before", "\n".join(visit.rows())[:len(whole)], whole)

        # Older text can be read again, and a key goes back to the program.
        test("the page shows the newest text", visit.run("(view => view.scrollTop + view.clientHeight > view.scrollHeight - 2)(document.querySelector('#view'))"))
        visit.mouse("mouseWheel", 300, 300, deltaX=0, deltaY=-1500)
        test("the wheel goes back to older text", visit.until("(view => view.scrollTop + view.clientHeight < view.scrollHeight - 500)(document.querySelector('#view'))"))
        visit.types("b")
        atEnd = "(view => view.scrollTop + view.clientHeight > view.scrollHeight - 2)(document.querySelector('#view'))"
        test("a key shows the program again", visit.until(atEnd))
        visit.sees("? Go  b")
        visit.types("Shift+PageUp", "Shift+PageUp")
        test("the keyboard goes back to older text too", visit.until("(view => view.scrollTop + view.clientHeight < view.scrollHeight - 1.5 * view.clientHeight)(document.querySelector('#view'))"))
        visit.types("Shift+PageDown", "Shift+PageDown")
        test("and to the newest one", visit.until(atEnd))
        same("the program knows nothing of it", visit.text().split("\n")[-1], "? Go  b")
        self.done(visit)

        visit = self.visit("narrow", system="Mac")
        visit.sees("y" * 40)
        visit.page.size(1000 - round((visit.size()[0] - 40) * visit.run(visit.WIDE)), 640)
        visit.sees("? Go")
        same("a text goes on in a window that has become narrower", visit.text().split("\n")[-3:-1], ["y" * 40, "→ goes on behind a code that is wrong"])
        self.done(visit)

    # -------------------------------------------------------------- look

    def look(self):
        contrast = """(() => {
          const pen = Object.assign(document.createElement('canvas'), { width: 1, height: 1 }).getContext('2d');
          const light = color => { pen.fillStyle = color; pen.fillRect(0, 0, 1, 1); const [r, g, b] = [...pen.getImageData(0, 0, 1, 1).data].map(v => (v /= 255) <= .03928 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4); return .2126 * r + .7152 * g + .0722 * b; };
          const back = light(getComputedStyle(document.body).backgroundColor), rows = [...document.querySelectorAll('.row')].flatMap(row => [row, ...row.querySelectorAll('*')]).filter(part => part.textContent.trim());
          return rows.map(part => { const color = light(getComputedStyle(part).color); return [(Math.max(color, back) + .05) / (Math.min(color, back) + .05), part.textContent, part.style.cssText]; }).sort((a, b) => a[0] - b[0])[0];
        })()"""
        for dark in (True, False):
            visit = self.visit("look", dark=dark, system="Mac")
            visit.sees("a link").sees("? Go")
            name = "dark" if dark else "light"
            before = visit.run("getComputedStyle(document.body).backgroundColor")
            test(f"the page is {name} when the person wants it", (sum(map(int, re.findall(r"\d+", before))) < 200) == dark, before)
            worst = visit.run(contrast)
            test(f"every text can be read, {name}", worst[0] >= 4.5, worst)
            same("only an address of the web is a link", visit.run("[...document.querySelectorAll('.row a')].map(a => [a.href, a.target, a.rel, a.textContent])"),
                 [["https://example.com/a?b=c", "_blank", "noopener noreferrer", "a link"]])
            visit.types("Enter").sees("paper")
            paper = visit.run("getComputedStyle(document.body).backgroundColor")
            test("a theme of the program changes the whole page", visit.until(f"getComputedStyle(document.body).backgroundColor !== {json.dumps(before)}"), paper)
            worst = visit.run(contrast)
            test(f"every text can be read in another theme, after {name}", worst[0] >= 3, worst)
            same("the title is only text", visit.run("document.title"), "Check & <i>co</i>")
            visit.types("Enter")
            test("a message of the program stands in a corner", visit.until("[...document.querySelectorAll('#notes b, #notes span')].map(part => part.textContent).join('|').startsWith('Backup|All <b>files</b> are safe')"),
                 visit.run("document.querySelector('#notes').innerHTML"))
            test("a text of the program is in the clipboard", visit.until("navigator.clipboard.readText().then(text => text === 'text of the program')"), visit.clipboard())
            if dark:  # some browsers let a program copy only after a click, and then only out of a field
                visit.run("""void (() => {
                  navigator.clipboard.writeText = () => Promise.reject(new Error());
                  document.execCommand = () => { window.from = document.activeElement.id; return false; };
                })()""")
                visit.types("Enter").sees("again")
                test("the page asks for a click before it copies", visit.until("[...document.querySelectorAll('#notes button')].some(button => button.textContent === 'Copy it')"), visit.run("document.querySelector('#notes').innerHTML"))
                visit.click(*visit.run("(place => [place.x + place.width / 2, place.y + place.height / 2])([...document.querySelectorAll('#notes button')].find(button => button.textContent === 'Copy it').getBoundingClientRect())"))
                same("and copies out of the field with the keys", visit.run("window.from"), "keys")
            test("the program can have another title", visit.until("document.title === 'Two & three'"), visit.run("document.title"))
            visit.picture(f"look-{name}")
            self.done(visit)

    # -------------------------------------------------------------- end

    def end(self):
        visit = self.visit("hello", system="Mac")
        test("the page says that the program has ended", visit.says("The program has ended."), visit.state())
        test("what the program has written stays in sight", visit.sees("✓ Bye").in_sight("✓ Bye"))
        test("and there is nothing to scroll", visit.until("document.querySelector('#view').scrollHeight <= document.querySelector('#view').clientHeight", 2))
        visit.picture("end").page.size(400, 640)
        test("it fits into another window too", visit.in_sight("✓ Bye") and visit.until("document.querySelector('#view').scrollWidth <= document.querySelector('#view').clientWidth", 2))
        visit.page.size(1000, 640)
        visit.again(lambda: visit.strike("Enter")).sees("? What").types("fails", "Enter")
        test("an error has a text of its own, without the error", visit.says("The program has ended with an error.") and "boom" not in visit.run("document.body.textContent"), visit.run("document.body.innerText"))
        visit.again(lambda: visit.page.click("#state button")).sees("? What").types("Control+c")
        test("Ctrl+C ends a question and the program", visit.says("The program has ended."), visit.state())
        self.done(visit)

    # -------------------------------------------------------------- lost

    def lost(self):
        wire = Wire(self.server.port)
        try:
            visit = Visit(self.chrome, wire.address, "lost", system="Mac")
            visit.sees("tick 5.").types("one").sees("? Word  one")
            for turn in range(3):
                wire.cut()
                test("the page says that the connection is lost", visit.says("The connection is lost."), visit.state())
                visit.types("no")  # nobody can take these keys
                time.sleep(.1 * turn)
                wire.works = True
                visit.until("document.querySelector('#state').hidden", 15)
                visit.sees("? Word  one")
            wire.cut(works=True)  # the page comes back before anybody sees it
            visit.sees("tick 60.", 15).types("two", "Enter").sees("got <onetwo>")
            ticks = [int(n) for n in re.findall(r"tick (\d+)\.", visit.text())]
            same("every line of the program came once", ticks, list(range(1, len(ticks) + 1)))
            self.done(visit, but=("WebSocket", "ERR_"))

            visit = Visit(self.chrome, wire.address, "words", system="Mac")
            visit.sees("? Word")
            wire.cut()
            visit.says("The connection is lost.")
            test("a short text stays in sight when the connection is lost", visit.in_sight("? Word"))
            wire.works = True
            visit.until("document.querySelector('#state').hidden", 15)
            test("and it stands where it was when the connection is there again", visit.types("w").sees("? Word  w").in_sight("What"))
            self.done(visit, but=("WebSocket", "ERR_"))

            # The connection is broken for a while before the page knows it. What somebody does meanwhile must not get lost, or come twice.
            visit = Visit(self.chrome, wire.address, "size", system="Mac")
            visit.sees("? Go").types("one").sees("? Go  one")
            wire.swallows = True
            visit.types("two", "Enter").page.size(700, 500)
            visit.until("document.querySelector('#view').clientWidth < 690")
            time.sleep(.1)
            wire.cut(works=True)
            columns, _ = visit.size()
            visit.sees(f"{columns} columns")
            text = visit.text()
            test("keys on their way into a broken connection come once", text.count(" columns") == 1 and "✓ Go  onetwo" in text, text)

            wire.cut()
            visit.says("The connection is lost.")
            visit.page.close()  # the server waits for this page, but its end does not

            wire.works = True
            visit = Visit(self.chrome, wire.address, "keys", system="Mac")
            visit.sees("Key: none.")
            wire.swallows = True
            visit.types("Escape", "b")
            time.sleep(.1)
            wire.cut(works=True)
            test("and an Esc does not become a part of the next key", visit.until(f"{SHOWN}[0] === 'Key: None B 98.'", 10), visit.rows()[0])
            visit.types("q").says("The program has ended.")
            self.done(visit, but=("WebSocket", "ERR_"))
        finally:
            wire.end()

    # -------------------------------------------------------------- hidden

    def hidden(self):
        visit = self.visit(system="Mac")
        visit.sees("? What")
        visit.hides(True)
        visit.types("much", "Enter")
        size = 0
        for _ in range(100):  # a page in the background draws nothing, so nobody can wait for a text
            time.sleep(.1)
            before, size = size, visit.run("document.querySelectorAll('#notes div').length")
            if before and size == before:
                break
        same("only the newest messages wait for somebody who comes back", visit.run("[...document.querySelectorAll('#notes span')].map(part => part.textContent)"), [f"Message {i}" for i in range(16, 21)])
        visit.order("HeapProfiler.collectGarbage")
        memory = visit.order("Runtime.getHeapUsage")["usedSize"] / 1e6
        test("a page in the background keeps only what somebody can see again", memory < 15, f"{memory:.0f} MB")
        visit.hides(False)
        visit.sees("? Go")
        test("it shows everything when somebody comes back", visit.in_sight("30000 ....") and visit.run("document.querySelectorAll('.row').length") > 3000, visit.rows()[-3:])
        self.done(visit)

        # The colors of a program say something, so a contrast theme of the system leaves them as they are. Only the simple text follows it.
        visit = self.visit("list", system="Windows")
        visit.sees("at 1, took -.")
        look = "(caret => [getComputedStyle(caret).backgroundColor, getComputedStyle(document.body).backgroundColor, ...[...document.querySelectorAll('#whole .run')].map(part => getComputedStyle(part).color)])(document.querySelector('#caret'))"
        before = visit.run(look)
        visit.page.media(forced_colors="active", prefers_color_scheme="dark")
        same("a contrast theme of the system takes no color away", visit.run(look), before)
        test("the cursor can be seen", before[0] != before[1], before[:2])
        self.done(visit)

    # -------------------------------------------------------------- doors

    def doors(self):
        server = Server(self.folder, "network")
        try:
            inside = server.address
            test("the address has a key", re.fullmatch(r"http://127\.0\.0\.1:\d+/#[\w-]{22}", inside), inside)
            stranger = Visit(self.chrome, inside.split("#")[0])
            test("without the key nobody comes in", stranger.says("This address is not complete"), stranger.state())
            visit = Visit(self.chrome, inside)
            visit.sees("? What")
            other = Visit(self.chrome, inside)
            test("a page without a place says it", other.says("All places are taken."), other.state())
            # The stranger types the right address into the same tab.
            visit.types("hello", "Enter")
            visit.says("The program has ended.")
            stranger.again(lambda: stranger.run(f"void (location.hash = {json.dumps(inside.split('#')[1])})")).sees("? What")
            test("a page that somebody looks at stays, also without a key", not stranger.says("Nobody has pressed a key", 2.5), stranger.state())
            stranger.hides(True)
            test("a page in the background where nobody does anything ends", stranger.says("Nobody has pressed a key"), stranger.state())
            stranger.hides(False)
            stranger.again(lambda: stranger.page.click("#state button")).sees("? What")
            output = server.end()
            test("the page says that the server has ended", stranger.says("The server has ended."), stranger.state())
            stranger.page.click("#state button")
            test("and later that it does not answer", stranger.says("The server does not answer."), stranger.state())
            test("the server ends without an error", "xception" not in output and "did not end" not in output, output)
            self.done(stranger, visit, other, but=("ERR_CONNECTION_REFUSED",))
        finally:
            server.end()

    # -------------------------------------------------------------- simple

    def simple(self):
        visit = self.visit(system="Mac")
        visit.sees("? What")
        visit.run("void document.body.focus()")
        visit.page.click("#view")
        same("the keys have a name for a screen reader", visit.run("document.querySelector('#keys').ariaLabel.split('.')[0]"), "Keys for the program")
        visit.run("document.querySelector('#simpler').focus()")
        same("the first button of the page changes to simple text", visit.run("[document.querySelector('button, a, input, textarea').id, document.activeElement.textContent]"), ["simpler", "Simple text for a screen reader"])
        visit.again(lambda: visit.strike("Enter"), "document.body.classList.contains('simple')").sees("What")
        same("the text is a log that is read aloud", visit.run("[document.querySelector('#rows').role, document.activeElement.id, document.querySelector('#answer').labels[0].textContent]"), ["log", "answer", "Your answer"])
        visit.types("answers", "Enter").sees("Name").types("Ann", "Enter").sees("got <Ann>").sees("Password")
        test("a password is not shown", visit.until("document.querySelector('#answer').type === 'password'"))
        visit.types("secret", "Enter").sees("got 6 signs")
        test("the next answer is shown again", visit.until("document.querySelector('#answer').type === 'text'"))
        visit.sees("Color").types("2", "Enter").sees("got Green\nGo:\n>")
        text = visit.text()
        test("nothing is there twice and no sign is a drawing", text.count("got <Ann>") == 1 and not re.search(r"[─-╿⠀-⣿✓❯]", text), text)
        names = [(node["role"]["value"], node["name"]["value"]) for node in visit.order("Accessibility.getFullAXTree")["nodes"] if node.get("name", {}).get("value") and not node["ignored"]]
        test("a screen reader finds the field and the way back", ("textbox", "Your answer") in names and ("button", "Back to the whole picture") in names, names)
        visit.picture("simple")

        # Everything new in the text is read aloud. So nothing of it may be new when only the window changes.
        visit.run("""void (() => { window.added = 0;
          new MutationObserver(all => all.forEach(one => { window.added += one.addedNodes.length; })).observe(document.querySelector('#rows'), { childList: true, subtree: true }); })()""")
        visit.page.size(420, 500)
        visit.until("document.querySelector('#view').clientWidth < 420")
        visit.order("Emulation.setDeviceMetricsOverride", width=420, height=500, deviceScaleFactor=3, mobile=False)
        same("nothing is read aloud again when the window changes", visit.run("new Promise(done => setTimeout(() => done(window.added), 100))"), 0)
        test("and nothing stands beside a narrow window", visit.run("document.querySelector('#view').scrollWidth <= document.querySelector('#view').clientWidth"))
        visit.again(lambda: visit.run("document.querySelector('#simpler').click()"), "!document.body.classList.contains('simple')").sees("? What")
        self.done(visit)

        wire = Wire(self.server.port)
        try:
            visit = Visit(self.chrome, wire.address, system="Mac")
            visit.sees("? What").again(lambda: visit.run("document.querySelector('#simpler').click()"), "document.body.classList.contains('simple')").sees("What")
            wire.cut()
            visit.says("The connection is lost.")
            visit.types("look", "Enter")
            same("an answer stays in its field as long as nobody can take it", visit.run("document.querySelector('#answer').value"), "look")
            wire.works = True
            visit.until("document.querySelector('#state').hidden", 15)
            visit.types("Enter").sees("a link")
            visit.types("Shift+Tab")
            same("the keyboard comes to the links", visit.run("document.activeElement.href"), "https://example.com/a?b=c")
            visit.run("void document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))")
            same("and stays there for Enter", visit.run("document.activeElement.textContent"), "a link")
            visit.types("e")
            same("a letter begins an answer", visit.run("[document.activeElement.id, document.querySelector('#answer').value]"), ["answer", "e"])
            visit.again(lambda: visit.run("document.querySelector('#simpler').click()"), "!document.body.classList.contains('simple')").sees("? What")
            self.done(visit, but=("WebSocket", "ERR_"))
        finally:
            wire.end()

    # -------------------------------------------------------------- phone

    def phone(self):
        visit = self.visit("list", width=390, height=844, dark=False, touch=True, system="Android")
        visit.sees("at 1, took -.")
        columns, lines = visit.size()
        test("a phone has enough columns and rows", columns >= 44 and lines >= 35, (columns, lines))
        test("nothing is wider than the phone", visit.run("document.documentElement.scrollWidth <= innerWidth"))
        bar = visit.run("[...document.querySelectorAll('#bar button')].map(b => [b.textContent.replaceAll('\\ufe0e', ''), b.ariaLabel, b.offsetWidth, b.offsetHeight, b.getBoundingClientRect().x + b.offsetWidth / 2, b.getBoundingClientRect().y + b.offsetHeight / 2])")
        test("the keys below the text are large enough for a finger", bar and all(b[2] >= 44 and b[3] >= 40 for b in bar), bar)
        place = {b[0]: (b[4], b[5]) for b in bar}
        test("the important keys can be seen without moving them", all(place[key][0] < 390 for key in ("Esc", "Tab", "Ctrl", "Alt", "↑", "↓")), place)
        for _ in range(3):
            visit.tap(*place["↓"])
        visit.sees("at 4, ")
        visit.tap(*place["↑"])
        visit.sees("at 3, ")
        # A finger that stays on an arrow presses it again and again.
        visit.order("Input.dispatchTouchEvent", type="touchStart", touchPoints=[{"x": place["↓"][0], "y": place["↓"][1]}])
        held = visit.until(f"Number({SHOWN}[0].match(/at (\\d+)/)[1]) > 6")
        visit.order("Input.dispatchTouchEvent", type="touchEnd", touchPoints=[])
        test("a key that is held down repeats", held, visit.rows()[0])
        rows = visit.rows()
        at = next(i for i, row in enumerate(rows) if row.startswith("❯")) - 2
        visit.tap(*visit.place(2, at))
        visit.sees(f"at {rows[at].split()[0]}, ")
        before = visit.rows()[0]
        x, y = visit.place(2, 9)
        visit.swipe(x, y, -y / 2)
        test("a finger moves the list", visit.until(f"{SHOWN}[0] !== {json.dumps(before)}"), visit.rows()[0])
        visit.picture("phone")
        visit.page.size(844, 390, touch=True)
        test("the phone can be turned", visit.until(f"document.querySelectorAll('#whole .row').length < {lines}"), visit.size())
        self.done(visit)

        visit = self.visit("words", width=390, height=844, touch=True, system="Android")
        visit.sees("? Word").types("abc").sees("abc")
        bar = {b[0]: (b[1], b[2]) for b in visit.run("[...document.querySelectorAll('#bar button')].map(b => [b.textContent.replaceAll('\\ufe0e', ''), b.getBoundingClientRect().x + b.offsetWidth / 2, b.getBoundingClientRect().y + b.offsetHeight / 2])")}
        visit.tap(*bar["Ctrl"])
        same("Ctrl stays down until the next key", visit.run("document.querySelector('[data-hold=Ctrl]').ariaPressed"), "true")
        visit.order("Input.insertText", text="u")  # Ctrl+U takes the text away
        test("and works with the letters of the keyboard", visit.until(f"!{SHOWN}.join().includes('abc')"), visit.text())
        same("and is up again", visit.run("document.querySelector('[data-hold=Ctrl]').ariaPressed"), "false")
        visit.types("x")
        visit.tap(*bar["⏎"]) if bar["⏎"][0] < 390 else visit.types("Enter")
        visit.sees("got <x>").types("Le").sees("? Word  Le")
        x, y = visit.place(10, next(i for i, row in enumerate(visit.rows()[-visit.size()[1]:]) if row == "? Word  Le"))
        same("a finger on the cursor is over a field, so that the phone offers to paste", visit.run(f"document.elementFromPoint({x}, {y}).id"), "keys")
        visit.tap(x, y)
        for part in ("e", "ed", "eds"):
            visit.order("Input.imeSetComposition", text=part, selectionStart=len(part), selectionEnd=len(part))
        visit.types("Enter").sees("got <Leeds>")
        self.done(visit)

    # -------------------------------------------------------------- pictures

    COMPARE = r"""((marker, wanted) => {
      const rows = [...document.querySelectorAll('#rows .row')], from = rows.findIndex(row => row.textContent === marker) + 1, wrong = [], segments = new Intl.Segmenter();
      const wide = WIDE;
      for (let y = 0; y < wanted.length && wrong.length < 8; y++) {
        const row = rows[from + y], left = row.getBoundingClientRect().left, cells = wanted[y], found = cells.map(cell => cell === '' ? '' : ' '), texts = document.createTreeWalker(row, NodeFilter.SHOW_TEXT);
        let worst = 0;
        for (let node; node = texts.nextNode();) {
          const isSign = node.parentNode.classList.contains('sign'), range = document.createRange();
          range.selectNodeContents(node);
          const x = ((isSign ? node.parentNode : range).getBoundingClientRect().left - left) / wide;
          let column = Math.round(x);
          if (Math.abs(x - column) > Math.abs(worst)) worst = x - column;
          for (const { segment } of segments.segment(node.data.replaceAll('\ufe0e', ''))) {
            found[column] = segment;
            column += cells[column + 1] === '' ? 2 : 1;
          }
        }
        const text = cells.join('').replaceAll('\ufe0e', '').trimEnd(), seen = found.join('').trimEnd();
        if (seen !== text) wrong.push(`row ${y}\n      page   ${seen}\n      memory ${text}`);
        else if (Math.abs(worst) > .02) wrong.push(`row ${y} is ${worst.toFixed(3)} columns away: ${text}`);
      }
      return wrong;
    })"""

    def pictures(self):
        visit = self.visit("pictures", width=1000, height=640, system="Mac")
        rows, part = 0, 1
        while True:
            visit.sees(f"== end of {part}", 30)
            wanted = json.load(open(os.path.join(self.folder, f"part{part}.json"), encoding="utf-8"))
            rows += len(wanted)
            wrong = visit.run(f"{self.COMPARE.replace('WIDE', visit.WIDE)}({json.dumps(f'== {part}')}, {json.dumps(wanted)})")
            test(f"the examples of part {part} look as in the memory", not wrong, "\n      ".join(wrong))
            if "the last one" in visit.text():
                break
            part += 1
            visit.types("Enter")
        test("there are many of them", rows > 2000, rows)
        self.done(visit)

    # -------------------------------------------------------------- showcase

    def showcase(self):
        server = Server(self.folder, words=["dotnet", os.path.join(SHOWCASE, "Consolette.Showcase.dll"), "--serve"])
        try:
            ann, evan = Visit(self.chrome, server.address, width=1100, height=700, system="Mac"), Visit(self.chrome, server.address, width=390, height=844, dark=False, touch=True, system="Android")
            for visit in (ann, evan):
                visit.sees("type to search")
            color = "getComputedStyle(document.documentElement).getPropertyValue('--page')"
            dark, light = ann.run(color), evan.run(color)
            test("one of them has a dark and the other one a light window", dark != light, (dark, light))
            ann.picture("showcase-menu")
            ann.types("monitor", "Enter")
            test("one of them opens a page", ann.until(f"!{SHOWN}.join().includes('type to search')"), ann.text())
            test("a guest sees made-up numbers and not this computer", ann.until(f"{SHOWN}.join().includes('london-1')"), ann.text())
            ann.picture("showcase-page")
            ann.types("t")
            test("and takes another theme", ann.until(f"{color} !== {json.dumps(dark)}"), ann.run(color))
            evan.types("ArrowDown")
            time.sleep(.3)
            same("the other one still has the menu and the own theme", ("type to search" in evan.text(), evan.run(color)), (True, light))
            evan.picture("showcase-phone")
            ann.types("q")
            test("the program of one person ends alone", ann.says("The program has ended.") and evan.state() == "", (ann.state(), evan.state()))
            output = server.end()
            same("the server says how to end it, and nothing more", output.strip(), "Ctrl+C ends it.")
            same("and Ctrl+C is a normal end", server.process.returncode, 0)
            test("the page of the other one says it", evan.says("The server has ended."), evan.state())
            self.done(ann, evan)
        finally:
            server.end()

    # -------------------------------------------------------------- quick

    def quick(self):
        """From the event of the key to the moment after its picture was painted. The keys come at any moment between two pictures of the browser."""
        for what, first, keys in (("words", "? Word", "abcdefghijklmnopqrstuvwxyzabcdefghijkl"), ("list", "at 1,", ["ArrowDown"] * 38)):
            visit = self.visit(what, system="Mac")
            visit.sees(first)
            same("nothing is animated, or every answer would wait for one more picture", visit.run("document.getAnimations().length"), 0)
            if what == "words":
                test("the cursor blinks", visit.until("document.querySelector('#caret').className === 'off'", 3) and visit.until("document.querySelector('#caret').className === ''", 3))
                visit.until("document.querySelector('#caret').className === 'off'", 3)
            visit.run("""(() => {
              window.times = [];
              document.addEventListener('keydown', () => {
                const at = performance.now(), changes = new MutationObserver(() => { changes.disconnect(); setTimeout(() => times.push(performance.now() - at)); });
                changes.observe(document.querySelector('#text'), { childList: true, subtree: true });
              }, true);
            })()""")
            for again in range(3):  # a computer that has much other work can be slow for a moment
                visit.run("times = []")
                for number, key in enumerate(keys, 1):
                    time.sleep(number * 7 % 17 / 1000)
                    visit.strike(key)
                    visit.until(f"times.length >= {number}", 5)
                    if number == 1 and not again:
                        same("after a key the cursor is there at once", visit.run("document.querySelector('#caret').className"), "")
                times = sorted(visit.run("times"))
                print(f"     {what}: {len(times)} keys, the new picture came after {times[len(times) // 2]:.0f} ms (the worst {times[-1]:.0f})")
                if times[len(times) // 2] < 30:
                    break
            test(f"a new picture comes quickly, {what}", len(times) == len(keys) and times[len(times) // 2] < 30, times)
            self.done(visit)


def build(folder):
    with open(os.path.join(folder, "check.csproj"), "w") as file:
        file.write(PROJECT)
    with open(os.path.join(folder, "Program.cs"), "w", encoding="utf-8") as file:
        file.write(PROGRAM)
    shutil.copy(os.path.join(ROOT, "global.json"), folder)
    return subprocess.Popen(["dotnet", "build", folder, "-c", "Release", "-o", os.path.join(folder, "out"), "-v", "q", "--nologo"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)


def matters(names):
    """Whether a commit with these files can have changed a page."""
    return any(name.startswith(("src/Consolette/", "tests/remote/", "tests/site/chrome.py", "Directory.Build.props", "global.json")) for name in names)


def main():
    if CHANGED and not matters(open(CHANGED, encoding="utf-8").read().splitlines()):
        print("serve check: this commit changes nothing that a page needs, so Chrome does not start")
        return
    if not CHROME:
        if os.environ.get("CI"):
            sys.exit("serve check: Chrome or Chromium not found")
        print("serve check: there is no Chrome on this computer, so nobody has looked at the page")
        return
    if not os.path.exists(os.path.join(SHOWCASE, "Consolette.Showcase.dll")):
        sys.exit("serve check: build the solution first (dotnet build Consolette.slnx -c Release)")
    names = [name for name in Parts.__dict__ if callable(getattr(Parts, name)) and not name.startswith("_") and name not in ("visit", "done")]
    chosen = [arg for arg in sys.argv[1:] if arg in names] or names
    folder, start = os.path.realpath(tempfile.mkdtemp(prefix="consolette-serve-")), time.monotonic()
    server = None
    try:
        builds = build(folder)
        with Chrome(CHROME) as chrome:
            chrome.order("Browser.grantPermissions", permissions=["clipboardReadWrite", "clipboardSanitizedWrite"])
            said, _ = builds.communicate(timeout=240)
            if builds.returncode:
                sys.exit("serve check: the program for the test does not build\n" + said[-3000:])
            server = Server(folder)
            parts = Parts(chrome, server, folder)
            for name in chosen:
                began = time.monotonic()
                before = len(failures)
                try:
                    getattr(parts, name)()
                except (AssertionError, RuntimeError, StopIteration, IndexError, TypeError, KeyError, ValueError) as error:
                    test(f"the part {name} comes to its end", False, f"{type(error).__name__}: {error}")
                print(f"{'PASS' if len(failures) == before else 'FAIL'} {name:<9} {time.monotonic() - began:4.1f} s", flush=True)
            output = server.end()
            errors = re.findall(r"boom of Ann|\b(?!InvalidOperation)[A-Z]\w+Exception\b|Unhandled|did not end", output)
            test("the server shows the error of the program once and has none of its own", errors == (["boom of Ann"] if "end" in chosen else []), output)
    finally:
        if server:
            server.end()
        shutil.rmtree(folder, ignore_errors=True)
    print(f"serve check: {passed} good, {len(failures)} FAILED, {time.monotonic() - start:.0f} s")
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
