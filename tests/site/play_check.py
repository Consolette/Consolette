"""Tries the website and its components out in a headless Chrome, with real keys and a real web server. site_check.py calls it.

The search, the menu and the light of the pages are in page_check.py.

The site is served below /Consolette/, as GitHub Pages does it, so an address that begins at the root would be found here.
"""
import functools, http.server, json, os, re, tempfile, threading, time
import page_check
from chrome import Chrome

LIVES = "!!document.querySelector('.living pre')"
PICTURE = "document.querySelector('.living pre')?.innerText ?? ''"
CODE = "document.querySelector('#try .codebox pre')?.innerText ?? ''"
LINE = "document.querySelector('.said')?.innerText ?? ''"
# The frame around the question is whole: nothing cuts it off, and it does not touch the text.
FRAMED = """(() => { const box = document.querySelector('[data-living]'), text = [...box.children].find(e => e.offsetHeight), own = text.getBoundingClientRect(), room = box.getBoundingClientRect(), look = getComputedStyle(text);
  const away = parseFloat(look.outlineOffset), out = away + parseFloat(look.outlineWidth);
  return look.outlineStyle === 'solid' && away >= 6 && own.top - out >= room.top - .5 && own.left - out >= room.left && own.bottom + out <= room.bottom + .5 && own.right + out <= room.right; })()"""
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
        self.ok("the picture takes the theme", page.wait("getComputedStyle(document.querySelector('.living')).backgroundColor === getComputedStyle(document.querySelector('.intro')).backgroundColor", 5))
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
        page.press("Enter")

        # What the program has marked is nothing for the browser, so the page puts it into the clipboard.
        page.run("navigator.clipboard.writeText = async text => { window.taken = text; }")
        page.press(*"Leeds by train", *["Shift+ArrowLeft"] * 5)
        self.has(page, "Shift and an arrow mark a text", PICTURE, "Ctrl+C copy")
        page.press("Control+c")
        self.ok("Ctrl+C copies what is marked", page.run("window.taken") == "train", page.run("window.taken"))
        self.ok("then nothing is marked any more", "Ctrl+C" not in page.run(PICTURE), page.run(PICTURE))
        page.press("Control+c")
        self.ok("without a mark Ctrl+C does not end the question", "Leeds by train" in page.run(PICTURE) and "no answer" not in page.run(LINE), page.run(PICTURE))
        page.press(*["Shift+ArrowLeft"] * 3, "Meta+x")
        self.ok("Cmd+X cuts it", page.run("window.taken") == "by ", page.run("window.taken"))
        page.press("Enter")
        self.has(page, "what was cut is gone", LINE, 'The program gets "Leeds train"')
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
        self.ok("a frame stands around the question that has the keys", page.run(FRAMED))
        page.press("ArrowDown", "ArrowDown")
        self.ok("the first key makes the example alive", page.wait(LIVES, 30))
        self.has(page, "no key is lost", PICTURE, "❯ Durham")
        page.press("Enter")
        self.has(page, "the start page shows the answer", "document.querySelector('#ask-a-question .said')?.innerText ?? ''", '"Durham"')
        self.end(page, "index.html")

    def dashboard(self):
        """The first key or click brings the library in the place of the film, at the same moment and with all keys."""
        shown, hint = "(document.querySelector('#monitor .live pre')?.innerText ?? '')", "document.querySelector('#monitor .said').innerText"
        marked = f"({shown}.split('\\n').find(row => row.includes('❯')) ?? '')"
        place = "document.querySelector('#monitor .live').getBoundingClientRect().top + scrollY"
        page = self.open("index.html", 1024, 900, lives=False)
        self.has(page, "a line says that it takes keys", hint, "Click it and use the keys")
        # In the first pictures it would not be seen that the library begins anew.
        self.ok("the film goes on", page.wait(f"/14:32:(09|[1-4]\\d|5[0-3])/.test({shown})", 15), page.run(shown)[:120])
        page.click("#monitor .playbtn")
        moment, top = page.run(shown), page.run(place)
        page.run("document.querySelector('#monitor .live').focus()")
        first = page.run(marked)
        page.press("ArrowDown", "ArrowDown")
        self.ok("the first key brings the library", page.wait("!!document.querySelector('#monitor .living pre')", 30), page.run(hint))
        self.ok("no key of the dashboard is lost", page.wait(f"{marked} !== {json.dumps(first)}", 5) and page.run(f"{shown}.split('\\n').findIndex(row => row.includes('❯'))") == moment.split("\n").index(next(r for r in moment.split("\n") if "❯" in r)) + 2, page.run(marked))
        clock = lambda text: text.split("\n")[0].split()[-1]
        numbers = lambda text: [clock(text), *re.findall(r"(?:Processor|Memory) ([\d.]+)", text), *re.findall(r"(\w+) +[━┄╺╸]+ +([\d.]+)", text)]
        after = page.run(shown)
        self.ok("it goes on from the moment of the film", len(numbers(moment)) > 8 and numbers(after) == numbers(moment), f"{numbers(after)} after {numbers(moment)}")
        self.ok("the window stays where it is", page.run(place) == top, f"it was at {top} and is at {page.run(place)}")
        page.click("#monitor .playbtn")
        moved, coming = page.wait(f"!{shown}.includes({quoted(clock(moment))})", 5), clock(page.run(shown))
        self.ok("Play lets it go on with the next seconds", moved and 0 < int(coming[-2:]) - int(clock(moment)[-2:]) < 5, f"{coming} after {clock(moment)}")

        page.run("document.querySelector('#monitor .live').focus()")
        page.press("/", *"wor")
        self.has(page, "a list can be searched", shown, "/wor")
        self.ok("the search shows what fits", page.run(f"{shown}.split('Name')[1].split('\\n').slice(1, 3).every(row => row.includes('worker'))"), page.run(shown)[-900:])
        page.press("Escape")
        self.ok("Esc ends the search", page.wait(f"!{shown}.includes('/wor')", 3))
        page.press("p")
        self.has(page, "the keys are still there, and p stops it", shown, "● paused")
        page.press("p", "Escape")
        self.ok("the next Esc gives the keys back", not page.run("document.activeElement.matches('.living')"), page.run(FOCUSED))

        whole = len(page.run(shown).split("\n")[1])
        page.drag("#monitor .edge", -200)
        self.ok("the picture follows the edge", page.wait(f"{shown}.split('\\n')[1].length < {whole - 15}", 5), page.run(shown)[:300])
        page.run("document.querySelector('#monitor input[value=uptime]').click()")
        self.has(page, "another dashboard lives too", shown, "Time for an answer")
        self.ok("it is the library that draws it", page.run("!!document.querySelector('#monitor .living')"))
        page.run("consolette.setTheme('Paper', false)")
        self.ok("it takes the theme", page.wait("getComputedStyle(document.querySelector('#monitor .living')).backgroundColor === getComputedStyle(document.querySelector('.hero')).backgroundColor", 5))
        self.end(page, "the dashboard of the start page")

        # Two of them on one page do not disturb each other.
        page = self.open("dashboards.html", 1440, 900, lives=False)
        for name, title in (("commits", "History"), ("traffic", "Last requests")):
            page.click(f"#{name}-live .live")
            self.ok(f"{name} lives", page.wait(f"!!document.querySelector('#{name}-live .living pre')", 30))
            self.has(page, f"{name} shows its own numbers", f"document.querySelector('#{name}-live .living pre').innerText", title)
        self.has(page, "the first one is still the first one", "document.querySelector('#commits-live .living pre').innerText", "History")
        self.end(page, "two dashboards")
        self.commit()

        page = self.open("index.html", 390, 844, touch=True, lives=False)
        self.has(page, "a phone says it in its words", hint, "Touch it")
        top = page.run(place)
        page.click("#monitor .live")
        self.ok("a finger brings the library", page.wait("!!document.querySelector('#monitor .living pre')", 30), page.run(hint))
        self.has(page, "the line says that it lives", hint, "Live in your browser")
        self.ok("the window stays where it is on a phone too", page.run(place) == top, f"it was at {top} and is at {page.run(place)}")
        first = page.run(marked)
        page.click("#monitor .touch button[aria-label=Down]")
        self.ok("a phone has keys for it", page.wait(f"{marked} !== {json.dumps(first)}", 5), page.run(marked))
        small = page.run("[...document.querySelectorAll('#monitor .touch button')].filter(e => e.offsetHeight < 40).length")
        self.ok("they are large enough for a finger", small == 0, f"{small} are smaller than 40 px")
        place = "document.querySelector('[data-living]').getBoundingClientRect().top + scrollY"
        top = page.run(place)
        page.click("#ask-a-question .screen")
        self.ok("a finger brings the question to life", page.wait("!!document.querySelector('#ask-a-question .living pre')", 30))
        self.ok("the question stays under the finger", page.run(place) == top, f"it was at {top} and is at {page.run(place)}")
        self.ok("a frame stands around it too", page.run(FRAMED))
        self.end(page, "the start page on a phone")

    def commit(self):
        """A click on a commit shows its diff: beside the list, after one more click in the whole window, and on a phone at once."""
        box, shown = "#commits-live .live", "(document.querySelector('#commits-live .living pre')?.innerText ?? '')"
        page = self.open("dashboards.html", 1440, 900, lives=False)
        page.middle(box)  # the film comes when somebody can see its window
        self.ok("the film of the history is there", page.wait("!!document.querySelector('#commits-live .live > pre:only-child')", 15))
        page.click("#commits-live .playbtn")
        page.click_text(box, "one class for every state")
        self.ok("a click on a commit brings the library", page.wait(f"!!{shown}", 30))
        self.has(page, "the first click is not lost", f"{shown}.split('\\n').find(row => row.includes('❯'))", "refactor(orders)")
        self.has(page, "the diff stands beside the list", shown, "OrderState.cs")
        self.ok("the list is still there", page.run(f"{shown}.includes('History')"))
        page.click_text(box, "❯")
        self.has(page, "one more click shows it in the whole window", shown, "Esc back")
        top, scrolled = page.run(shown), "scrollY"
        page.middle(box)
        before = page.run(scrolled)
        page.turn(box, 120)
        self.ok("the wheel scrolls the diff", page.wait(f"{shown} !== {json.dumps(top)}", 5))
        self.ok("the page stays where it is", page.run(scrolled) == before, f"it was at {before} and is at {page.run(scrolled)}")
        page.turn(box, 9000)
        page.turn(box, 400)
        self.ok("at the end of the diff the page goes on", page.wait(f"{scrolled} > {before}", 5), page.run(scrolled))
        page.press("Escape")
        self.has(page, "Esc goes back to the history", shown, "Enter show the diff")
        self.ok("the keys are still there", page.run("document.activeElement.matches('.living')"))
        page.press("Enter")
        self.has(page, "Enter shows the diff too", shown, "Esc back")
        page.click_text(box, "Esc")
        self.has(page, "the name of a key can be clicked", shown, "Enter show the diff")
        page.click_text(box, "Ann, ")
        self.has(page, "a click on the diff beside the list shows all of it", shown, "Esc back")
        self.end(page, "a commit")

        page = self.open("dashboards.html", 390, 844, touch=True, lives=False)
        page.middle(box)
        page.wait("!!document.querySelector('#commits-live .live > pre:only-child')", 15)
        page.click("#commits-live .playbtn")
        page.click_text(box, "feat(products)")
        self.ok("on a phone one touch of a commit shows its diff", page.wait(f"{shown}.includes('Comparison.cs')", 30), page.run(shown)[:300])
        page.click("#commits-live .touch button[aria-label=Esc]")
        self.has(page, "the key below the picture goes back", shown, "Title")
        self.end(page, "a commit on a phone")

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
                for check in (checks.still, checks.keys, checks.phone, checks.playground, checks.home, checks.dashboard, checks.calm, checks.every) if program else ():
                    check()
            if program:
                with Chrome(chrome_path, NO_MOUSE) as checks.chrome:
                    checks.no_mouse()
        finally:
            server.shutdown()
            server.server_close()
        tell(f"site check: {checks.number} checks of using the pages in Chrome")
        return checks.failed
