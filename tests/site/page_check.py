"""Uses the pages of the website like a person: the search, the menu, the light, the large window. play_check.py calls it.

search.txt has what people type and what they have to get first. Add a line when a word does not find what you want.
"""
import json, os

FINDER = "document.querySelector('.finder')"
OPEN = f"!!{FINDER}?.open"
CHOSEN = f"{FINDER}?.querySelector('[aria-selected=true] b')?.textContent ?? ''"
TITLES = f"[...{FINDER}.querySelectorAll('.hits h3')].map(h => h.textContent).join()"
FOCUS = "document.activeElement?.id || document.activeElement?.tagName"

# Texts, buttons and pictures that lie on each other. The button in the corner of a code may cover the end of its lines.
COVERED = r"""(() => {
  // What one sees of a rectangle in boxes that cut or scroll. Null for what is not there and for what stays while the page scrolls.
  const visible = (r, e) => {
    let { left, top, right, bottom } = r;
    for (; e && e !== document.body; e = e.parentElement) {
      const c = getComputedStyle(e);
      if (c.position === 'fixed' || c.position === 'sticky' || c.clipPath !== 'none' || c.clip !== 'auto') return null;
      if (c.overflowX === 'visible' && c.overflowY === 'visible') continue;
      const box = e.getBoundingClientRect();
      [left, top, right, bottom] = [Math.max(left, box.left), Math.max(top, box.top), Math.min(right, box.right), Math.min(bottom, box.bottom)];
    }
    return right - left > 1 && bottom - top > 1 ? { left, top, right, bottom } : null;
  };
  const parts = [], add = (r, e, from, name) => { const v = visible(r, from); if (v) parts.push({ ...v, e, name }); };
  const there = e => e.checkVisibility({ visibilityProperty: true, opacityProperty: true }) && !e.closest('dialog, script, style, svg, option');
  const texts = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; n = texts.nextNode();) {
    if (!n.data.trim() || !there(n.parentElement) || n.parentElement.closest('pre')) continue;
    const range = document.createRange();
    range.selectNodeContents(n);
    for (const r of range.getClientRects()) add(r, n.parentElement, n.parentElement, n.data.trim().slice(0, 30));
  }
  for (const e of document.querySelectorAll('button, input, select, .button, .small, pre')) {
    if (!there(e)) continue;
    let { left, top, right, bottom } = e.getBoundingClientRect();
    if (e.matches('pre')) {  // a code keeps a place free for its button
      const [t, r, b, l] = ['top', 'right', 'bottom', 'left'].map(side => parseFloat(getComputedStyle(e)['padding-' + side]));
      [left, top, right, bottom] = [left + l, top + t, right - r, bottom - b];
    }
    add({ left, top, right, bottom }, e, e, e.tagName.toLowerCase() + ' ' + e.className);
  }
  parts.sort((a, b) => a.top - b.top);
  const found = [];
  parts.forEach((a, i) => {
    for (let j = i + 1; j < parts.length && parts[j].top < a.bottom - 4; j++) {
      const b = parts[j], code = a.e.closest('.codebox');
      if (a.e.contains(b.e) || b.e.contains(a.e) || (code && code === b.e.closest('.codebox'))) continue;
      if (Math.min(a.right, b.right) - Math.max(a.left, b.left) > 2) found.push(`'${a.name}' and '${b.name}'`);
    }
  });
  return found;
})()"""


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
    tinted = """(() => { const e = document.createElement('i'); e.style.color = document.querySelector('meta[name=theme-color]').content; document.body.append(e);
      const color = getComputedStyle(e).color; e.remove(); return color === getComputedStyle(document.querySelector('.top')).backgroundColor; })()"""
    page = self.open("table.html", lives=False, dark=True)
    self.ok("the bar of the browser has the color of the bar of the page", page.run(tinted))
    dark = page.run(ground)
    page.click("#scheme")
    self.ok("the button makes a light page", page.run("document.documentElement.dataset.scheme") == "light" and page.run(ground) != dark, page.run(ground))
    page.go(self.base + "select.html")
    self.ok("the next page is light too", page.run("document.documentElement.dataset.scheme") == "light" and page.run(ground) != dark, page.run(ground))
    page.press("t")
    second = page.run("consolette.theme()")
    self.ok("t takes the next theme", second == page.run("consolette.names[1]"), second)
    self.ok("the bar of the browser takes it too", page.wait(tinted, 5), page.run("document.querySelector('meta[name=theme-color]').content"))
    page.go(self.base + "tree.html")
    self.ok("the next page has the theme", page.run("consolette.theme()") == second and page.run("document.getElementById('themepick').value") == second)
    self.ok("the bar of the browser has it on the next page", page.wait(tinted, 5), page.run("document.querySelector('meta[name=theme-color]').content"))
    self.end(page, "light and dark")


def window(self):
    """The windows with a dashboard: a film that goes on, other dashboards to choose from, and an edge that can be pulled."""
    page = self.open("index.html", 1440, 900, lives=False)
    # The page holds only what is new in a later picture. The first row is the same in all of them.
    films = "[...document.querySelectorAll('#show-how-far-it-is .theme-combo')].map(e => e.textContent)"
    self.ok("every picture of a film is whole", page.run(f"{films}.length > 5 && {films}.every(text => /^. Copy  [━─]+  \\d of 7( |$)/.test(text.trim()))"), page.run(f"{films}[7]"))

    shown = "(document.querySelector('#monitor .live pre')?.textContent ?? '')"
    loaded = lambda: [r.rsplit("/", 1)[1] for r in page.requests() if "/films/" in r]
    first = page.run(shown)
    self.ok("the dashboard goes on by itself", page.wait(f"{shown} !== {json.dumps(first)}", 6), first)
    self.ok("only the film that somebody sees is loaded", loaded() == ["monitor-124.js"], loaded())
    page.click(".monitor .playbtn")
    stopped = page.run(shown)
    page.run("new Promise(done => setTimeout(done, 1500))")
    self.ok("Pause stops it", page.run(shown) == stopped and page.run("document.querySelector('#monitor .playbtn').textContent") == "Play")
    page.run("document.querySelector('#monitor input[value=commits]').click()")
    self.has(page, "another dashboard can be chosen", shown, "Commits")
    self.ok("the link goes to its code", page.run("document.querySelector('#monitor .code').href").endswith("/dashboards.html#commits"), page.run("document.querySelector('#monitor .code').href"))
    self.ok("a screen reader hears what it is", "Git history" in page.run("document.querySelector('#monitor .live').ariaLabel"))

    columns = lambda: int(page.run("document.querySelector('#monitor output').textContent").split()[0])
    whole = columns()
    self.ok("a large page shows a large window", whole >= 100, whole)
    page.drag("#monitor .edge", -200)
    small = columns()
    self.ok("the edge can be dragged", 15 < whole - small < 30, f"from {whole} to {small} columns")
    self.ok("the focus is on the control", page.run(FOCUS) == "monitor-width", page.run(FOCUS))
    page.order("Input.dispatchKeyEvent", type="rawKeyDown", key="ArrowRight", code="ArrowRight", windowsVirtualKeyCode=39)
    page.order("Input.dispatchKeyEvent", type="keyUp", key="ArrowRight", code="ArrowRight", windowsVirtualKeyCode=39)
    self.ok("the keys move it too", columns() == small + 1, f"{columns()} columns")
    self.end(page, "the large window")

    # Four windows on one page. A film comes only when somebody can see it, and the program below it can be taken.
    page = self.open("dashboards.html", 1440, 900, lives=False)
    page.wait(f"performance.now() > 1500", 5)
    self.ok("the films further down wait", "uptime-124.js" not in loaded(), loaded())
    page.run("document.getElementById('uptime').scrollIntoView({ behavior: 'instant' })")
    self.ok("a film comes when its window is seen", page.wait("!!document.querySelector('#uptime-live pre:only-child')", 6), loaded())
    page.run("navigator.clipboard.writeText = async text => { window.taken = text; }")
    page.click("[data-copy=uptime-code]")
    self.ok("the button takes the whole program", page.run("window.taken?.startsWith('#:package Consolette@*\\n\\nusing System') && window.taken === document.getElementById('uptime-code').textContent"), page.run("window.taken?.slice(0, 60)"))
    self.ok("the button says that it is done", page.run("document.querySelector('[data-copy=uptime-code]').textContent") == "Copied")
    self.end(page, "the dashboards")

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
    page.go(self.base + "dashboards.html")
    first = page.run("document.querySelector('.live').innerText")
    page.run("new Promise(done => setTimeout(done, 1500))")
    self.ok("a dashboard stands still too", not page.run("consolette.moves()") and page.run("document.querySelector('.live').innerText") == first)
    page.click("#monitor-live .playbtn")
    self.ok("the button plays it all the same", page.wait(f"document.querySelector('.live').innerText !== {json.dumps(first)}", 6))
    self.end(page, "less motion")


def lists(self):
    """The lists of all options and all names: a field finds a row, a click takes a name, and an address leads to its row."""
    count, headings = "document.querySelector('.seek output').textContent", "[...document.querySelectorAll('.box h3')].filter(e => e.offsetParent).length"
    names = "[...document.querySelectorAll('.many > button')].filter(e => e.offsetParent).map(e => e.dataset.text)"
    rows = "[...document.querySelectorAll('.list dl > div')].filter(e => e.offsetParent).map(e => e.id)"
    # Below the bar and the field, and above the lower edge.
    seen = lambda id: f"(e => e.offsetParent && e.getBoundingClientRect().top >= (document.querySelector('.box ' + '#{id}') ? 0 : document.querySelector('.seek').getBoundingClientRect().bottom - 1) && e.getBoundingClientRect().bottom <= innerHeight)(document.getElementById('{id}'))"
    field = "document.querySelector('.seek').getBoundingClientRect()"
    page = self.open("emoji.html", lives=False)
    every, theme = int(page.run(count)), page.run("consolette.theme()")
    self.ok("the page has every emoji", every > 400 and len(page.run(names)) == every, every)
    page.click(".seek input")
    page.press(*"rocket")
    self.ok("the field finds an emoji", page.run(names) == [":rocket:"], page.run(names))
    self.ok("it says how many it found", page.run(count) == f"1 of {every}", page.run(count))
    self.ok("a heading without a row goes too", page.run(headings) == 1, page.run(headings))
    page.run("navigator.clipboard.writeText = async text => { window.taken = text; }")
    page.click("#names-rocket")
    self.ok("a click takes the name with its colons", page.run("window.taken") == ":rocket:", page.run("window.taken"))
    self.ok("the button says that it is done", page.run("document.querySelector('#names-rocket span').textContent") == "Copied")
    page.click(".seek input")
    page.press(*"tt")
    self.has(page, "a word that no name has", count, "Nothing found")
    self.ok("the keys of the page are letters in the field", page.run("consolette.theme()") == theme, page.run("consolette.theme()"))
    page.press(*["Backspace"] * 8)
    self.ok("an empty field shows all of them again", page.run(count) == str(every) and len(page.run(names)) == every, page.run(count))
    page.run("document.getElementById('options').scrollIntoView({ behavior: 'instant' })")
    self.ok("the field goes away with its list", page.run(f"{field}.bottom") < 0, page.run(f"{field}.bottom"))
    self.end(page, "the emojis")

    page = self.open("table.html", lives=False)
    every, shared = int(page.run(count)), "document.getElementById('type-uicomponent')"
    self.ok("what every component has is closed at first", not page.run(f"{shared}.open"))
    page.click(".seek input")
    page.press(*"maxrows")
    self.ok("the field finds an option", page.run(f"{rows}.length > 0 && {rows}.every(id => id.endsWith('-maxrows'))"), page.run(rows))
    self.ok("a part without a row is away", not page.run(f"!!{shared}.offsetParent"))
    page.run("location.hash = '#option-tablestyle-zebra'")
    self.ok("an address leads to a row that the field had hidden", page.wait(seen("option-tablestyle-zebra"), 5), page.run("scrollY"))
    self.ok("the field is empty again", page.run("document.querySelector('.seek input').value") == "" and page.run(count) == str(every), page.run(count))
    page.click(".seek input")
    page.press(*"totext")
    self.ok("a closed part opens when the row is in it", page.run(f"{shared}.open") and page.run(rows) == ["option-uicomponent-totext"], page.run(rows))
    page.press(*["Backspace"] * 6)
    self.ok("and closes again", not page.run(f"{shared}.open"))
    page.go(self.base + "table.html#option-uicomponent-totext")
    self.ok("an address opens the part and shows the row", page.wait(f"{shared}.open && {seen('option-uicomponent-totext')}", 5), page.run("scrollY"))
    page.run("document.getElementById('type-tablecolumn').scrollIntoView({ behavior: 'instant' })")
    self.ok("the field stays in sight above the list", page.run(f"{field}.top > 0 && {field}.bottom < innerHeight / 2"), page.run(f"{field}.top"))
    self.end(page, "the options of a component")

    page = self.open("table.html", lives=False)  # from the search of all pages to one row on another page
    page.press("/")
    page.wait(OPEN, 5)
    page.press(*"rocket")
    self.ok("the search knows the names", page.run(CHOSEN) == ":rocket:", page.run(CHOSEN))
    page.press("Enter")
    self.ok("Enter leads to the name", page.wait("location.href.endsWith('/emoji.html#names-rocket') && document.readyState === 'complete'", 10) and page.wait(seen("names-rocket"), 5), page.run("location.href"))
    page.go(self.base + "reference.html")
    page.click(".seek input")
    page.press(*"datagrid")
    found = "[...document.querySelectorAll('.index > div')].filter(e => e.offsetParent).map(e => e.querySelector('a').getAttribute('href'))"
    self.ok("the reference leads to the page of a class", "datagrid.html#options" in page.run(found), page.run(found))
    self.end(page, "the reference")

    page = self.open("emoji.html", 390, 844, touch=True, lives=False)
    small = page.run("[...document.querySelectorAll('.seek input, .many > button')].filter(e => e.offsetParent && e.offsetHeight < 40).length")
    self.ok("the names are large enough for a finger", small == 0, small)
    # A name that needs two lines is broken behind a "_" and never inside of a word.
    broken = page.run("""[...document.querySelectorAll('.many span')].filter(span => [...span.childNodes].some(node => {
      const range = document.createRange(); if (node.nodeType !== 3) return false; range.selectNodeContents(node); return range.getClientRects().length > 1; })).map(span => span.textContent)""")
    self.ok("no word of a name is broken", not broken, broken)
    # A phone enlarges the page when somebody goes into a field with smaller letters.
    self.ok("the field has large letters on a phone", page.run("parseFloat(getComputedStyle(document.querySelector('.seek input')).fontSize)") >= 16, page.run("getComputedStyle(document.querySelector('.seek input')).fontSize"))
    self.end(page, "the emojis on a phone")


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

    page = self.open("index.html", 390, 844, touch=True, lives=False)
    small = page.run("[...document.querySelectorAll('.monitor label, .monitor .playbtn, .hero .button, .end .button, .end button, .wall label, .thumb')].filter(e => e.getClientRects().length && e.offsetHeight < 36).map(e => e.outerHTML.slice(0, 60)).join('; ')")
    self.ok("the start page is large enough for a finger", not small, small)
    self.ok("a phone has no edge to pull", page.run("document.querySelector('.edge').hidden && document.querySelector('.monitor input[type=range]').hidden"))
    self.end(page, "the start page on a phone")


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


def room(self):
    """Every kind of page in windows between the two sizes in which site_check.py opens all pages: nothing lies on something else."""
    page = self.open("index.html", lives=False)
    for name in ("index", "dashboards", "programs", "components", "table", "spinner", "toast", "themes", "recipes", "shells", "getting-started", "playground", "emoji", "reference"):
        page.go(self.base + name + ".html")
        for wide in (320, 480, 640, 799, 800, 860, 916, 1024, 1100, 1920):
            page.size(wide, 900, touch=wide < 700)
            page.run("new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))")
            found = page.run(COVERED)
            self.ok(f"{name}.html at {wide} px: nothing lies on something else", not found, f"{len(found)} times, first {found[:1]}")
    self.end(page, "room for everything")


def behind(self):
    """The tests measure the time of films. A page behind another one keeps its time too, so they do not need a screen that is on."""
    page = self.open("index.html", lives=False)
    page.order("Emulation.setFocusEmulationEnabled", enabled=False)
    front = self.open("index.html", lives=False)
    front.order("Page.bringToFront")
    page.wait("document.hidden", 3)
    took = page.run("(async () => { const from = performance.now(); for (let i = 0; i < 4; i++) await new Promise(r => setTimeout(r, 100)); return performance.now() - from; })()")
    self.ok("a hidden page keeps its time", took < 1500, f"{took:.0f} ms for 400")
    front.close()
    page.close()


ALL = (search_keys, search_words, light, window, lists, phone, bar, room, behind)
