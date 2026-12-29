"""Uses the pages of the website like a person: the search, the menu, the light, the large window. play_check.py calls it.

search.txt has what people type and what they have to get first. Add a line when a word does not find what you want.
"""
import json, os

FINDER = "document.querySelector('.finder')"
OPEN = f"!!{FINDER}?.open"
CHOSEN = f"{FINDER}?.querySelector('[aria-selected=true] b')?.textContent ?? ''"
TITLES = f"[...{FINDER}.querySelectorAll('.hits h3')].map(h => h.textContent).join()"
FOCUS = "document.activeElement?.id || document.activeElement?.tagName"


def search_keys(self):
    """The keys open the search, move in it, and give the focus back."""
    page = self.open("table.html", lives=False)
    key = "Meta+k" if page.run("consolette.mac") else "Control+k"
    self.ok("nothing of the search is loaded before somebody wants it", not [r for r in page.requests() if "search.js" in r], page.requests())
    self.ok("the button says which keys open the search", page.run("document.querySelector('#search kbd').innerText") == ("⌘K" if key == "Meta+k" else "Ctrl K"))
    page.run("document.querySelector('.crumb a, main a').focus()")
    before = page.run("document.activeElement.outerHTML")
    wide = page.run("document.querySelector('main').getBoundingClientRect().width")
    for name in (key, "/"):
        page.press(name)
        self.ok(f"{name} opens the search", page.wait(OPEN, 5))
        self.ok(f"{name}: the field has the keys", page.run("document.activeElement.matches('.finder input')"), page.run(FOCUS))
        self.ok(f"{name}: the page behind it does not move", page.run("document.querySelector('main').getBoundingClientRect().width") == wide)
        page.press("Escape")
        self.ok(f"{name}: Esc closes it and gives the focus back", page.wait(f"!{OPEN} && document.activeElement.outerHTML === {json.dumps(before)}", 3), page.run(FOCUS))
    page.press(key)
    page.press(key)
    self.ok("the same keys close it again", page.wait(f"!{OPEN}", 3))

    page.press(key)
    self.has(page, "before typing it shows what is similar to this page", TITLES, "Similar to Table")
    self.ok("the similar components are in the list", page.run(f"{FINDER}.querySelectorAll('.hits a').length") > 8)
    first = page.run(CHOSEN)
    page.press("ArrowDown")
    self.ok("the arrow chooses the next line", page.run(CHOSEN) not in ("", first), page.run(CHOSEN))
    self.ok("a screen reader hears the chosen line", page.run(f"document.getElementById({FINDER}.querySelector('input').getAttribute('aria-activedescendant'))?.ariaSelected") == "true")
    page.press("ArrowUp", "ArrowUp")
    self.ok("the arrow goes around", page.run(CHOSEN) == page.run(f"[...{FINDER}.querySelectorAll('.hits b')].at(-1).textContent"), page.run(CHOSEN))
    page.press("t", "/")
    self.ok("the keys of the page are letters in the field", page.run(f"{FINDER}.querySelector('input').value") == "t/" and page.run(OPEN))
    page.press("Backspace", "Backspace", *"dropdown")
    self.ok("a word of other programs finds the component", page.run(CHOSEN) == "Select", page.run(CHOSEN))
    self.has(page, "the search shows what is similar to it", TITLES, "Similar to Select")
    self.ok("the picture of the component is there", (page.run(f"{FINDER}.querySelector('.look .screen')?.innerText.trim().length") or 0) > 20)
    page.press("Enter")
    self.ok("Enter opens the page", page.wait("location.pathname.endsWith('/select.html') && document.readyState === 'complete'", 10), page.run("location.href"))
    page.go(self.base + "tree.html")
    page.press(key)
    page.wait(OPEN, 5)
    self.has(page, "what the search opened before is in the list", TITLES, "Last opened")
    page.press("Escape")
    self.end(page, "the search")


def search_words(self):
    """What people type gives what they mean first, also with typing errors."""
    page = self.open("index.html", lives=False)
    page.press("/")
    page.wait(OPEN, 5)
    self.has(page, "the start page offers what people want to do", TITLES, "I want to …")
    with open(os.path.join(os.path.dirname(__file__), "search.txt"), encoding="utf-8") as file:
        lines = [[part.strip() for part in line.split("=")] for line in file if "=" in line]
    found = page.run(f"{json.dumps([typed for typed, _ in lines])}.map(q => consolette.find(q)[0] ?? 'nothing')")
    for (typed, wanted), first in zip(lines, found):
        self.ok(f"the search for '{typed}'", first in wanted.split("|"), f"first is {first}, not {wanted}")
    slow = page.run("(() => { const t = performance.now(); for (const q of ['table', 'tabel', 'yes or no', 'show how far the work is']) consolette.find(q); return (performance.now() - t) / 4; })()")
    self.ok("the search is there before the next key", slow < 50, f"{slow:.0f} ms")
    page.press(*"<b>x</b>")
    self.ok("signs stay signs", not page.run(f"!!{FINDER}.querySelector('.none b')") and page.run(f"{FINDER}.querySelector('.none')?.textContent.includes('<b>x</b>')"), page.run(f"{FINDER}.querySelector('.none')?.innerHTML"))
    page.run(f"(() => {{ const f = {FINDER}.querySelector('input'); f.value = 'nord'; f.dispatchEvent(new Event('input')); }})()")
    theme = page.run(CHOSEN)
    page.press("Enter")
    self.ok("a theme is taken at once and the search stays open", page.run(f"consolette.theme() === {json.dumps(theme)} && {OPEN}"), theme)
    page.click_at(5, 895)
    self.ok("a click beside the box closes it", page.wait(f"!{OPEN}", 3))
    self.end(page, "the words of the search")


def light(self):
    """The page follows the system until somebody decides, and keeps the decision."""
    ground = "getComputedStyle(document.body).backgroundColor + getComputedStyle(document.documentElement).colorScheme"
    page = self.open("table.html", lives=False, dark=True)
    dark = page.run(ground)
    page.click("#scheme")
    self.ok("the button makes a light page", page.run("document.documentElement.dataset.scheme") == "light" and page.run(ground) != dark, page.run(ground))
    page.go(self.base + "select.html")
    self.ok("the next page is light too", page.run("document.documentElement.dataset.scheme") == "light" and page.run(ground) != dark, page.run(ground))
    page.press("t")
    second = page.run("consolette.theme()")
    self.ok("t takes the next theme", second == page.run("consolette.names[1]"), second)
    page.go(self.base + "tree.html")
    self.ok("the next page has the theme", page.run("consolette.theme()") == second and page.run("document.getElementById('themepick').value") == second)
    self.end(page, "light and dark")


def window(self):
    """The large window of the start page: its edge can be dragged, and moved with the keys."""
    page = self.open("index.html", 1440, 900, lives=False)
    # The page holds only what is new in a later picture. The first and the last row are the same in all of them.
    films = "[...document.querySelectorAll('#progress .theme-combo')].map(e => e.textContent)"
    self.ok("every picture of a film is whole", page.run(f"{films}.length > 20 && {films}.every(text => /^Release 2\\.0\\n[^]*Build[^]*Tests[^]*Upload[^]*(one after the other|is online)$/.test(text.trim()))"), page.run(f"{films}[7]"))
    columns = lambda: int(page.run("document.getElementById('columncount').textContent").split()[0])
    whole = columns()
    self.ok("a large page shows a large window", whole >= 100, whole)
    page.drag("#monitor .edge", -200)
    small = columns()
    self.ok("the edge can be dragged", 15 < whole - small < 30, f"from {whole} to {small} columns")
    self.ok("the focus is on the control", page.run(FOCUS) == "width", page.run(FOCUS))
    page.order("Input.dispatchKeyEvent", type="rawKeyDown", key="ArrowRight", code="ArrowRight", windowsVirtualKeyCode=39)
    page.order("Input.dispatchKeyEvent", type="keyUp", key="ArrowRight", code="ArrowRight", windowsVirtualKeyCode=39)
    self.ok("the keys move it too", columns() != small, f"{columns()} columns")
    self.end(page, "the large window")

    # The row of looks takes its pictures from the examples below, also those that a theme draws with other characters.
    page = self.open("table.html", lives=False)
    rows = "[...document.querySelectorAll('.strip .thumb')].map(a => [a.querySelector('.screen').innerText.trim(), document.getElementById(a.hash.slice(1)).querySelector('.screen').textContent])"
    self.ok("the row of looks has the pictures of the looks", page.run(f"{rows}.length === 6 && {rows}.every(([small, look]) => small.length > 20 && look.includes(small.slice(0, 20)))"), page.run(f"{rows}[0][0]"))
    self.end(page, "the row of looks")

    page = self.open("spinner.html", lives=False)
    page.media(prefers_reduced_motion="reduce")
    page.go(self.base + "spinner.html")
    self.ok("nothing moves for a person who does not want it", not page.run("consolette.moves()"))
    # The first picture of a film is often empty, so the one in the middle is shown.
    first = page.run("document.querySelector('.frameno').textContent")
    self.ok("a picture says how many frames it has", page.run("(([at, all]) => +at === Math.floor(all / 2) + 1)(document.querySelector('.frameno').textContent.split('/'))"), first)
    page.click(".playbtn")
    self.ok("the button plays it all the same", page.wait(f"document.querySelector('.frameno').textContent !== '{first}'", 5))
    self.end(page, "less motion")


def phone(self):
    """The menu is a sheet, the search fills the screen, and everything is large enough for a finger."""
    page = self.open("table.html", 320, 640, touch=True, lives=False)
    self.ok("the menu starts closed", not page.run("document.querySelector('.menu').open"))
    page.click(".menu > summary")
    self.ok("the menu opens and the page behind it stands still", page.wait("document.querySelector('.menu').open && document.documentElement.style.overflow === 'hidden'", 3))
    self.ok("the main pages are in the menu", page.run("[...document.querySelectorAll('.menu .pages a')].filter(a => a.getClientRects().length).length") >= 5)
    page.press("Escape")
    self.ok("Esc closes the menu", page.wait("!document.querySelector('.menu').open && document.documentElement.style.overflow === ''", 3))
    small = page.run("[...document.querySelectorAll('.top a, .top button, .top summary, .menu summary')].filter(e => e.getClientRects().length && Math.min(e.offsetHeight, e.offsetWidth) < 40).map(e => e.outerHTML.slice(0, 60)).join('; ')")
    self.ok("the bar is large enough for a finger", not small, small)
    page.click("#search")
    self.ok("the search opens with a finger", page.wait(OPEN, 5))
    self.ok("the search fills the screen", page.run(f"{FINDER}.getBoundingClientRect().width") == 320 and page.run(f"{FINDER}.getBoundingClientRect().height") >= 630, page.run(f"JSON.stringify({FINDER}.getBoundingClientRect())"))
    page.order("Input.insertText", text="calendar")
    self.ok("typing finds", page.run(CHOSEN) == "Calendar", page.run(CHOSEN))
    page.click(".finder .close")
    self.ok("Close closes it", page.wait(f"!{OPEN}", 3))
    self.end(page, "a small phone")


def bar(self):
    """The bar has room in every window, also with a font that has wider letters: each system brings another one."""
    page = self.open("components.html", lives=False)
    for letters in ("normal", ".05em"):
        page.run(f"document.querySelector('.top').style.letterSpacing = '{letters}'")
        for wide in (320, 360, 414, 600, 860, 861, 900, 1000, 1100, 1101, 1180, 1240, 1241, 1280, 1366, 1500):
            page.size(wide, 800, touch=wide < 700)
            name = f"the bar at {wide} px, letters {letters}"
            over = page.run("document.documentElement.scrollWidth - innerWidth")
            self.ok(f"{name}: no sideways scroll", over <= 1, f"{over} px too wide")
            least = 40 if wide <= 860 else 36
            small = page.run(f"[...document.querySelectorAll('.brand, .find, .pick, .tool')].filter(e => e.getClientRects().length && e.getBoundingClientRect().width < {least}).map(e => e.className + ' ' + e.offsetWidth).join()")
            self.ok(f"{name}: nothing is squeezed", not small, small)
    page.size(861, 800)
    page.run("[...document.querySelectorAll('.links a')].at(-1).focus()")
    self.ok("a key reaches the last link of a full bar, and it is seen", page.run("(([a, b]) => a.top >= b.top && a.bottom <= b.bottom)([document.activeElement, document.querySelector('.links')].map(e => e.getBoundingClientRect()))"))
    self.end(page, "the bar")


ALL = (search_keys, search_words, light, window, phone, bar)
