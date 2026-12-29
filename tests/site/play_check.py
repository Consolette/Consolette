"""Tries the website and its components out in a headless Chrome, with real keys and a real web server. site_check.py calls it.

The search, the menu and the light of the pages are in page_check.py.

The site is served below /Consolette/, as GitHub Pages does it, so an address that begins at the root would be found here.
"""
import functools, http.server, os, tempfile, threading, time
import page_check
from chrome import Chrome

LIVES = "!!document.querySelector('.living pre')"
PICTURE = "document.querySelector('.living pre')?.innerText ?? ''"
CODE = "document.querySelector('#try .codebox pre')?.innerText ?? ''"
LINE = "document.querySelector('.said')?.innerText ?? ''"
FOCUSED = "document.activeElement?.className + ' ' + document.activeElement?.innerText.slice(0, 20)"


class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *_):
        pass


def quoted(text):
    return "'" + text.replace("'", "\\'") + "'"


class Checks:
    def __init__(self, chrome, base, tell):
        self.chrome, self.base, self.tell = chrome, base, tell
        self.failed = self.number = 0

    def ok(self, what, good, detail=""):
        self.number += 1
        if not good:
            self.failed += 1
            self.tell(f"[FAIL] {what} ({detail})")

    def has(self, page, what, script, wanted):
        """The page shows this text now or in a moment."""
        good = page.wait(f"({script}).includes({quoted(wanted)})", 6)
        self.ok(what, good, "" if good else f"'{wanted}' is not in: {page.run(script)}")

    def open(self, address, width=1280, height=900, dark=False, touch=False, lives=True, calm=False):
        page = self.chrome.page(self.base + address, width, height, dark, touch, calm)
        if lives:
            self.ok(f"{address} at {width} becomes alive", page.wait(LIVES, 30), page.run("document.body.innerText.slice(0, 300)"))
        return page

    def end(self, page, name):
        self.ok(f"{name}: no errors in the page", not page.errors(), "; ".join(page.errors())[:400])
        wide = page.run("document.documentElement.scrollWidth - innerWidth")
        self.ok(f"{name}: no sideways scroll", wide <= 1, f"{wide} px too wide")
        page.run("localStorage.clear()")  # the next page begins with the first theme again
        page.close()

    # ---------------------------------------------------------------- the page of a component

    def still(self):
        page = self.open("table.html", lives=False)
        self.ok("nothing is loaded before the click", not [r for r in page.requests() if "/play" in r], page.requests())
        page.click("[data-start]")
        self.ok("Try it shows the component", page.wait(LIVES, 30))
        self.ok("everything comes from the folder of the site", all(r.startswith((self.base, "data:")) for r in page.requests()), page.requests())
        page.run("location.hash = '#try'")
        self.has(page, "the picture is the table", PICTURE, "worker-1")
        before = page.run(PICTURE)
        page.run("(() => { const s = document.getElementById('knob-style'); s.value = 'Rounded'; s.dispatchEvent(new Event('change')); })()")
        self.has(page, "a look changes the code", CODE, ".Style(TableStyles.Rounded)")
        self.ok("a look changes the picture", page.run(PICTURE) != before)
        page.click("#knob-totals")
        self.has(page, "a switch changes the picture", PICTURE, "Total")
        page.click("#knob-title")
        page.press(*"Load <b>")
        self.has(page, "a text is in the picture as it was typed", PICTURE, "Load <b>")
        self.has(page, "a text is in the code as it was typed", CODE, '.Title("Load <b>")')
        page.run("(() => { const r = document.getElementById('knob-rows'); r.value = 2; r.dispatchEvent(new Event('input')); })()")
        self.has(page, "a slider changes the code", CODE, ".MaxRows(2)")
        address = page.run("location.hash")
        self.ok("the address keeps the values", all(v in address for v in ("#try?", "Style=Rounded", "Totals=on", "Rows=2")), address)
        shared, picture = self.open("table.html" + address), page.run(PICTURE)
        self.ok("the address opens the same picture", shared.run(PICTURE) == picture, shared.run(PICTURE))
        self.ok("the address opens the same knobs", shared.run("document.getElementById('knob-totals').checked && document.getElementById('knob-title').value") == "Load <b>")
        self.end(shared, "a shared address")
        page.run("(() => { const p = document.getElementById('themepick'); p.value = 'Paper'; p.dispatchEvent(new Event('change')); })()")
        self.ok("the picture takes the theme", page.wait("getComputedStyle(document.querySelector('.living')).backgroundColor === getComputedStyle(document.querySelector('.example .screen')).backgroundColor", 5))
        rows = page.run("document.querySelector('#try .choice button:last-of-type').click(), document.getElementById('knob-style').value")
        self.ok("the button beside a list goes to the next one", rows != "Rounded", rows)
        page.click(".tools button:nth-child(1)")
        self.ok("Reset takes everything back", page.wait(f"!({CODE}).includes('.Totals()') && !document.getElementById('knob-totals').checked", 5), page.run(CODE))
        self.ok("the theme is in the address", page.run("location.hash") == "#try?in=Paper", page.run("location.hash"))
        # A change that is not drawn yet must not write its address after the end.
        left = page.run("(() => { const s = document.getElementById('knob-style'); s.value = 'Rounded'; s.dispatchEvent(new Event('change')); document.querySelector('.tools button:nth-child(3)').click();"
                        " return new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(location.hash)))); })()")
        self.ok("nothing is written into the address after Close", left == "", left)
        page.click("[data-start]")
        self.ok("Try it opens it again", page.wait("!document.getElementById('try').hidden && location.hash.startsWith('#try')", 10), page.run("location.hash"))
        page.click(".tools button:nth-child(3)")
        self.ok("Close brings the button back", page.run("document.getElementById('try').hidden && document.activeElement.matches('[data-start]') && !location.hash"), page.run(FOCUSED))
        self.end(page, "table.html")

    # ---------------------------------------------------------------- keys

    def keys(self):
        page = self.open("select.html", lives=False, dark=True)
        page.click("[data-start]")
        page.wait(LIVES, 30)
        self.has(page, "the question has the keys after the click", FOCUSED, "living")
        self.has(page, "a line says how the keys come back", LINE, "gives them back")
        page.press("ArrowDown", "ArrowDown")
        self.has(page, "the arrows move in the list", PICTURE, "❯ Durham")
        page.press("Enter")
        self.has(page, "the answer is shown as the program gets it", LINE, 'The program gets "Durham"')
        page.press("Enter")
        self.has(page, "Enter asks again", PICTURE, "❯ London")
        page.press("/")
        self.ok("the keys of the page do not work in the terminal", page.run("document.activeElement.matches('.living')"), page.run(FOCUSED))
        page.press("Backspace", *"bur")
        self.has(page, "letters filter", PICTURE, "Bury")
        page.press("Escape")
        self.has(page, "Esc says that there is no answer", LINE, "no answer")
        self.ok("Esc gives the focus back", not page.run("document.activeElement.matches('.living')"), page.run(FOCUSED))
        page.click(".said button")
        self.has(page, "Ask again begins from the start", PICTURE, "❯ London")
        page.press("Tab")
        self.ok("Tab does not catch anybody", not page.run("document.activeElement.matches('.living')"), page.run(FOCUSED))
        self.end(page, "select.html")

        page = self.open("textbox.html#try")
        page.click(".living")
        page.press(*"Ann @ 5%")
        self.has(page, "a text can be typed", PICTURE, "Ann @ 5%")
        page.press("Backspace", "Enter")
        self.has(page, "Backspace works", LINE, 'The program gets "Ann @ 5"')
        self.end(page, "textbox.html")

    # ---------------------------------------------------------------- a computer without a mouse

    def no_mouse(self):
        page = self.open("select.html#try")
        self.ok("this Chrome has no mouse", page.run("matchMedia('(pointer: none)').matches"))
        self.ok("the keys for a finger are not there", page.run("getComputedStyle(document.querySelector('.touch')).display") == "none")
        page.run("document.querySelector('.living').focus()")
        self.has(page, "without a mouse a line says how the keys come back too", LINE, "gives them back")
        self.ok("the names of the keys are there", page.run("[...document.querySelectorAll('kbd')].some(k => k.getClientRects().length)"))
        self.end(page, "select.html without a mouse")

    # ---------------------------------------------------------------- a phone

    def phone(self):
        page = self.open("textbox.html#try", 390, 844, dark=True, touch=True)
        self.ok("a phone has its own keys", page.run("getComputedStyle(document.querySelector('.touch')).display") == "grid")
        page.run("document.querySelector('.touch input').focus()")
        page.order("Input.insertText", text="shop")
        self.has(page, "the field gives its text to the question", PICTURE, "shop")
        page.press("Backspace")
        self.ok("the field takes letters back", page.wait(f"!({PICTURE}).includes('shop')", 3), page.run(PICTURE))
        page.click(".touch .long")
        self.has(page, "the button Enter answers", LINE, 'The program gets "sho"')
        small = page.run("[...document.querySelectorAll('.touch button, .choice button, .switch')].filter(e => e.offsetHeight < 40).length")
        self.ok("everything is large enough for a finger", small == 0, f"{small} are smaller than 40 px")
        self.end(page, "textbox.html on a phone")

        page = self.open("playground.html#try", 390, 844, touch=True)
        self.ok("the list of the playground is closed on a phone", not page.run("document.querySelector('.menu').open"))
        self.end(page, "playground.html on a phone")

    # ---------------------------------------------------------------- the playground, what moves, the start page

    def playground(self):
        page = self.open("playground.html", lives=False)
        self.ok("the playground waits for a click", not [r for r in page.requests() if "/play/" in r])
        page.click("#filter")
        page.press(*"yes or no")
        shown = page.run("[...document.querySelectorAll('[data-play]')].filter(a => a.offsetParent).map(a => a.innerText).join()")
        self.ok("the list has a filter", shown == "Confirm", shown)
        page.press("Enter")
        self.has(page, "Enter opens what the filter found", PICTURE, "Deploy version")
        self.ok("the address is the component", page.run("location.hash") == "#confirm", page.run("location.hash"))
        columns = lambda: page.run("Math.round(document.querySelector('.living').clientWidth)")
        page.run("location.hash = '#rule'")
        self.has(page, "another address opens another component", CODE, "new Rule(")
        wide = len(page.run(PICTURE).rstrip())
        page.size(1000, 900)
        page.size(700, 900)
        self.ok("the picture follows the window", page.wait(f"({PICTURE}).trimEnd().length < {wide}", 5) or wide < 60, f"{wide} columns, {columns()} px")
        self.end(page, "playground.html")

        page = self.open("spinner.html#try")
        seen = {page.run("new Promise(done => setTimeout(() => done(document.querySelector('.living pre').innerText), 130))") for _ in range(8)}
        self.ok("what moves runs", len(seen) > 2, f"{len(seen)} pictures")
        page.click(".said button")
        stopped = page.run(PICTURE)
        page.run("new Promise(done => setTimeout(done, 400))")
        self.ok("Pause stops it", page.run(PICTURE) == stopped)
        self.end(page, "spinner.html")

        page = self.open("tasklist.html#try")
        self.has(page, "steps work without a second thread", PICTURE, "Build")
        self.end(page, "tasklist.html")

    def home(self):
        page = self.open("index.html", lives=False)
        self.ok("the start page loads no program", not [r for r in page.requests() if "/play" in r])
        page.run("document.querySelector('[data-living]').focus()")
        page.press("ArrowDown", "ArrowDown")
        self.ok("the first key makes the example alive", page.wait(LIVES, 30))
        self.has(page, "no key is lost", PICTURE, "❯ Durham")
        page.press("Enter")
        self.has(page, "the start page shows the answer", LINE, '"Durham"')
        self.end(page, "index.html")

    def calm(self):
        """Who asked for less motion sees pictures that stand still, and can start each of them."""
        page = self.open("dialog.html", lives=False, calm=True)
        number = "document.querySelector('.frameno').textContent"
        page.run("new Promise(done => setTimeout(done, 1800))")
        self.ok("nothing plays by itself for less motion", page.run(number) == "3/4", page.run(number))
        page.click(".playbtn")
        since = time.monotonic()
        page.run("new Promise(done => setTimeout(done, 700))")
        self.ok("a film has the same times for less motion", page.run(number) == "3/4", page.run(number))
        self.ok("Play works for less motion", page.wait(f"{number} === '4/4'", 5) and time.monotonic() - since > 1.2, page.run(number))
        self.end(page, "dialog.html")

        page = self.open("toast.html#try", calm=True)
        page.run("(() => { const s = document.getElementById('knob-style'); s.value = 'Timer'; s.dispatchEvent(new Event('change')); })()")
        self.has(page, "a message with its time stands still for less motion", PICTURE, "╰━━━━━━━━━━━━━━━━━━━━━━╯")
        page.run("new Promise(done => setTimeout(done, 900))")
        self.has(page, "and it stays like this", PICTURE, "╰━━━━━━━━━━━━━━━━━━━━━━╯")
        page.click(".said button")
        self.has(page, "Play lets its time pass", PICTURE, "━─╯")
        self.end(page, "toast.html")

    def every(self):
        """Every component opens, draws something and takes a key."""
        page = self.open("playground.html#try")
        for name in page.run("[...document.querySelectorAll('[data-play]')].map(a => a.dataset.play)"):
            page.run(f"document.querySelector('[data-play=\"{name}\"]').click()")
            good = page.wait(f"document.querySelector('.playhead h2').innerText === {quoted(name)} && ({PICTURE}).trim().length > 0", 5)
            if good and page.run("document.querySelector('.living').tabIndex === 0"):
                page.run("document.querySelector('.living').focus()")
                page.press("ArrowDown")
            self.ok(f"{name} can be tried out", good, page.errors())
            cut = page.run("(() => { const p = document.querySelector('.living pre'); return p.scrollWidth - p.clientWidth; })()")
            self.ok(f"{name} fits into its box", cut <= 1, f"{cut} px too wide")
        self.end(page, "all components")


# 1 is "none" for Chrome. The computers of GitHub have no mouse, all others get this from here.
NO_MOUSE = "--blink-settings=primaryHoverType=1,availableHoverTypes=1,primaryPointerType=1,availablePointerTypes=1"
MOUSE = "--blink-settings=primaryHoverType=2,availableHoverTypes=2,primaryPointerType=4,availablePointerTypes=4"


def run(chrome_path, site, program, tell=print):
    """Returns the number of failures. program: the site can run its components."""
    with tempfile.TemporaryDirectory() as root:
        os.symlink(site, os.path.join(root, "Consolette"))
        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Quiet, directory=root))
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            with Chrome(chrome_path, MOUSE) as chrome:
                checks = Checks(chrome, f"http://127.0.0.1:{server.server_port}/Consolette/", tell)
                for check in page_check.ALL:
                    check(checks)
                for check in (checks.still, checks.keys, checks.phone, checks.playground, checks.home, checks.calm, checks.every) if program else ():
                    check()
            if program:
                with Chrome(chrome_path, NO_MOUSE) as checks.chrome:
                    checks.no_mouse()
        finally:
            server.shutdown()
            server.server_close()
        tell(f"site check: {checks.number} checks of using the pages in Chrome")
        return checks.failed
