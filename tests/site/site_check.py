#!/usr/bin/env python3
"""Opens every page of the generated site in headless Chrome and tests what is VISIBLE.

usage: site_check.py <site folder>       (exit code 1 on any FAIL)

On a Mac Chrome is started ONCE per run: every start shows an icon in the Dock. All pages
load as frames of one harness page, at desktop and at phone width, a few at a time. Frames
from the disk share one processor, so elsewhere several Chromes divide the pages.
Every picture is in the page once and takes its colors from CSS variables, so the contrast is
measured for every kind of text after each of the themes was chosen like a visitor does it.
A second Chrome then uses the pages with real keys: the search, the menu, the light (page_check.py),
and the components of a site that was made with --program (play_check.py).
"""
import concurrent.futures, glob, html, json, os, platform, re, shutil, subprocess, sys, tempfile, time
import chrome, page_check, play_check

CHROME = next((c for c in ["/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                           shutil.which("google-chrome"), shutil.which("chromium")] if c and os.path.exists(c)), None)

PROBE = r"""
<script>
window.addEventListener('load', () => setTimeout(async () => {
  const R = [], ok = (n, c, d) => R.push([n, !!c, String(d ?? '')]);
  const tell = () => parent.postMessage({ id: location.hash.slice(1), results: R, dark: matchMedia('(prefers-color-scheme: dark)').matches }, '*');
  addEventListener('unhandledrejection', ev => { ok('no script stops with an error', false, ev.reason?.stack ?? ev.reason); tell(); });
  const wait = ms => new Promise(r => setTimeout(r, ms));
  const shown = e => e.getClientRects().length > 0;
  // Every color as red, green, blue: also oklab() and color-mix().
  const ctx = Object.assign(document.createElement('canvas'), { width: 1, height: 1 }).getContext('2d', { willReadFrequently: true }), known = new Map();
  const rgb = c => {
    if (!known.has(c)) { ctx.clearRect(0, 0, 1, 1); ctx.fillStyle = c; ctx.fillRect(0, 0, 1, 1); known.set(c, [...ctx.getImageData(0, 0, 1, 1).data]); }
    return known.get(c);
  };
  const lum = c => { const v = rgb(c).slice(0, 3).map(x => { x /= 255; return x <= .03928 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4; }); return .2126 * v[0] + .7152 * v[1] + .0722 * v[2]; };
  const contrast = (x, y) => { const a = lum(x), b = lum(y); return (Math.max(a, b) + .05) / (Math.min(a, b) + .05); };
  const css = (e, p) => getComputedStyle(e).getPropertyValue(p);
  const back = e => { for (; e; e = e.parentElement) { const c = css(e, 'background-color'); if (rgb(c)[3] === 255) return c; } return 'white'; };

  const ex = [...document.querySelectorAll('.example')], small = [...document.querySelectorAll('.thumb')].filter(t => t.querySelector('.theme-combo'));
  const pictures = [...ex, ...small];
  const terms = e => [...e.querySelectorAll('.theme-combo')].filter(shown);
  const bad = () => pictures.filter(e => shown(e) && terms(e).length !== 1);
  const pick = document.getElementById('themepick');
  const setTheme = name => new Promise(done => {
    const end = () => { document.removeEventListener('themechange', end); clearTimeout(late); done(); };
    const late = setTimeout(() => { ok('the colors of every theme load', false, name); end(); }, 5000);
    document.addEventListener('themechange', end);
    pick.value = name;
    pick.dispatchEvent(new Event('change'));
  });
  ok('every page has the theme picker', pick && pick.options.length > 10, pick?.options.length);

  if (pictures.length) {
    ok('one preview visible per example', !bad().length, bad().length + ' of ' + pictures.length + ' wrong, first shows ' + terms(pictures[0]).length);
    const look = e => { const t = e.querySelector('.theme-combo'); return [css(t.querySelector('pre'), 'background-color'), css(t.querySelector('pre'), 'color'), ...[...t.querySelectorAll('b')].map(s => css(s, 'color'))].join(); };
    const names = [...pick.options].map(o => o.value);
    await setTheme(names[0]);
    const before = pictures.map(look);
    await setTheme(names[2]);
    const after = pictures.map(look), page = rgb(css(document.documentElement, '--bg').trim()).join();
    const own = e => e.dataset.fixedTheme || e.querySelector('.screen[style*="--bg"]');
    const still = pictures.filter((e, i) => own(e) ? before[i] !== after[i] : before[i] === after[i] || rgb(back(e.querySelector('pre.term'))).join() !== page);
    ok('theme picker changes every example', !still.length && !bad().length, still.length + ' wrong in ' + names[2] + ', first ' + (still[0]?.id || still[0]?.textContent.trim().slice(0, 20)));
    ok('most examples follow the picker', pictures.filter(own).length <= pick.options.length + 2, pictures.filter(own).length + ' keep their own theme');
    const blank = pictures.filter(e => /\n[ \n]*\n[ \n]*\n\s*$/.test(terms(e)[0]?.innerText ?? ''));
    ok('no empty rows at the end of a preview', !blank.length, blank.length + ' previews');
    const empty = pictures.filter(e => shown(e) && ![...e.querySelectorAll('.theme-combo')].some(t => t.textContent.trim()));
    ok('no empty picture', !empty.length, empty.length + ' pictures, first ' + (empty[0]?.id ?? ''));
    const cut = pictures.flatMap(terms).map(t => t.querySelector('pre')).filter(p => p.scrollWidth > p.clientWidth + 2);
    ok('every picture fits into its box', !cut.length, cut.length + ' cut, first in ' + (cut[0]?.closest('[id]')?.id ?? '') + ': ' + cut[0]?.scrollWidth + ' px in ' + cut[0]?.clientWidth);

    // Runs with the same class have the same colors, so one of each is enough. In a drawing with letters they are pixels.
    const kinds = where => {
      const found = new Map();
      document.querySelectorAll(where).forEach(e => { const key = e.className + e.closest('[style*="--bg"]')?.getAttribute('style') + e.closest('.theme-combo')?.dataset.theme; if (!found.has(key) && !e.closest('[data-drawing]') && /[\p{L}\p{N}]/u.test(e.textContent)) found.set(key, e); });
      return [...found.values()];
    };
    const printed = kinds('pre.term:not(.live *) b'), unreadable = [];
    for (const name of names) {
      await setTheme(name);
      const runs = [...printed, ...kinds('.live pre.term b')];  // a dashboard goes on meanwhile and has new ones
      for (const pre of new Set(runs.map(e => e.closest('pre')))) if (contrast(css(pre, 'color'), back(pre)) < 2.5) unreadable.push(['the text color', name]);
      for (const e of runs) {
        const drawnFor = e.closest('.theme-combo')?.dataset.theme ?? '*';  // other themes have a picture of their own
        if (drawnFor !== '*' && !e.closest('[data-fixed-theme]') && !drawnFor.split(' ').includes(name.replaceAll(' ', '-'))) continue;
        if (contrast(css(e, 'color'), back(e)) < 2.5) unreadable.push([e.textContent.trim().slice(0, 20), name]);
      }
    }
    ok('text is readable in every theme', !unreadable.length, unreadable.length + ' runs, for example "' + unreadable[0]?.[0] + '" in ' + unreadable[0]?.[1]);
    await setTheme(names[0]);

    const play = ex.find(e => e.querySelector('.playbtn'));
    if (play) {
      play.scrollIntoView();
      const btn = play.querySelector('.playbtn'), no = () => play.querySelector('.frameno').textContent;
      if (!/Pause/.test(btn.textContent)) btn.click();
      const seen = new Set();
      for (let i = 0; i < 14 || (i < 80 && seen.size < 3); i++) { seen.add(no() + terms(play)[0]?.innerText); await wait(130); }
      ok('animation plays', seen.size > 2, seen.size + ' different frames seen');
      // Every picture stays as long as the page says. The first one that is seen has begun before.
      const times = play.dataset.times.split(' ').map(Number), stays = [];
      let at = no(), since = performance.now(), whole = false;
      while (stays.length < 4) {
        await wait(10);
        if (no() === at) { if (performance.now() - since > 5000) break; continue; }
        if (whole) stays.push([Math.round(performance.now() - since), times[at.split('/')[0] - 1]]);
        [at, since, whole] = [no(), performance.now(), true];
      }
      ok('every picture of a film has its time', stays.length === 4 && stays.every(([is, should]) => Math.abs(is - should) <= Math.max(100, should / 10)), stays.map(s => s.join(' ms for ')).join(', '));
      ok('other examples stay visible while it plays', !bad().length, bad().length + ' wrong');
      btn.click();
      const stopped = no();
      await wait(500);
      ok('animation stops', /Play/.test(btn.textContent) && no() === stopped, no() + ' after ' + stopped);
      scrollTo(0, 0);
    }
  }

  // The page itself takes its accent from the theme, so its own text must be readable in every theme too.
  if (pick) {
    const faint = new Set();
    const texts = [...document.querySelectorAll('h1, h2, h3, .lead, .desc, main a, main p, nav a, .top a, .top button, .button, .what, .source b, .source code, summary, footer p, td, th, .toc a, .monitor label span, .monitor output, .monitor .playbtn, .said')].filter(e => shown(e) && e.textContent.trim());
    const some = [...new Map(texts.map(e => [e.tagName + e.className + e.parentElement.tagName + e.parentElement.className + e.getAttribute('aria-current'), e])).values()];
    for (const option of pick.options) {
      await setTheme(option.value);
      for (const e of some) { const c = contrast(css(e, 'color'), back(e)); if (c < 4.5) faint.add(e.tagName + '.' + e.className + ' ' + c.toFixed(1) + ' in ' + option.value); }
    }
    ok('the text of the page is readable in every theme', !faint.size, faint.size + ', for example ' + [...faint][0]);
    await setTheme(pick.options[0].value);
  }

  // Every window with a dashboard: its film comes, also from a disk, and one picture of it stands there at every width.
  for (const monitor of document.querySelectorAll('.monitor')) {
    monitor.scrollIntoView({ block: 'center' });
    const box = monitor.querySelector('.live'), fader = monitor.querySelector('input[type=range]'), label = () => monitor.querySelector('output').textContent;
    const wrong = [], widths = new Set(), tabs = [...monitor.querySelectorAll('input[name=shot]')], place = () => box.dataset.live + ' at ' + label();
    const look = () => {
      const now = [...box.querySelectorAll('pre')].filter(shown), rows = now[0]?.textContent.split('\n') ?? [];
      const right = Math.max(...[...now[0]?.children ?? []].map(row => row.getBoundingClientRect().right));
      if (now.length !== 1 || rows.length !== Number(box.dataset.rows) || right > box.getBoundingClientRect().right + 1) wrong.push(place() + ': ' + now.length + ' pictures, ' + rows.length + ' rows, ' + Math.round(right - box.getBoundingClientRect().right) + ' px too wide');
      return now[0];
    };
    for (const tab of tabs.length ? tabs : [null]) {
      tab?.click();
      for (const v of new Set([Number(fader.max), 80, 79, 44, Number(fader.min), Number(fader.max)]).values()) {
        if (v > fader.max) continue;
        fader.value = v;
        fader.dispatchEvent(new Event('input'));
        const wide = v >= 124 ? 124 : v >= 80 ? 80 : 44;
        for (let i = 0; i < 100 && !box.querySelector(`pre:only-child[data-columns="${wide}"]`); i++) await wait(50);
        if (!box.querySelector(`pre:only-child[data-columns="${wide}"]`)) wrong.push(place() + ': the film did not come');
        look();
      }
    }
    ok('a dashboard fits at every width', !wrong.length, wrong.length + ' wrong, ' + wrong[0]);
    for (let v = Number(fader.max); v >= Number(fader.min); v--) { fader.value = v; fader.dispatchEvent(new Event('input')); widths.add(label()); }
    const places = Number(fader.max) - Number(fader.min) + 1;
    ok('every place of the control for the width has its own width', widths.size === places, places + ' places for ' + [...widths].join(', '));
    ok('the control for the width is there when it can change something', shown(fader) === Number(fader.max) >= 80, fader.max + ' columns');
    fader.value = fader.max;
    fader.dispatchEvent(new Event('input'));
    const before = box.textContent;
    for (let i = 0; i < 100 && box.textContent === before; i++) await wait(50);
    ok('a dashboard goes on by itself', box.textContent !== before, place());
  }
  scrollTo(0, 0);

  // Each small window of the start page wears its own theme.
  const pads = [...document.querySelectorAll('.wall label')], dim = pads.filter(e => contrast(css(e.querySelector('span'), 'color'), back(e.querySelector('span'))) < 4.5);
  ok('the name of every theme can be read in its own colors', !dim.length, dim.length + ', for example ' + dim[0]?.innerText);
  if (pads.length) {
    pads[3].querySelector('input').click();
    await wait(300);
    ok('a press on a theme gives it to the page', pick.value === pads[3].querySelector('input').value && document.querySelector('[data-theme-name]').textContent === pick.value.replaceAll(' ', ''), pick.value);
    await setTheme(pick.options[0].value);
  }

  // A row that is not a whole number of dots high leaves thin lines in a picture made of blocks.
  const seams = [...document.querySelectorAll('.cells pre.term')].filter(shown).filter(pre => {
    const row = pre.getBoundingClientRect().height / pre.textContent.replace(/\n$/, '').split('\n').length * devicePixelRatio;
    return Math.abs(row - Math.round(row)) > .02;
  });
  ok('the rows of a drawing touch each other', !seams.length, seams.length + ' pictures, first in ' + seams[0]?.closest('[id]')?.id);

  // The search works from a disk too. Its text is readable in every theme, also in the row that is chosen.
  document.getElementById('search').click();
  for (let i = 0; i < 100 && !document.querySelector('.finder[open] .hits a'); i++) await wait(50);
  const field = document.querySelector('.finder input');
  if (field) {
    field.value = 'table';
    field.dispatchEvent(new Event('input'));
    const hits = [...document.querySelectorAll('.finder .hits a')];
    ok('search finds pages', hits.length > 2 && hits[0].getAttribute('href') === 'table.html', hits.length + ' results, first ' + hits[0]?.textContent);
    const faint = new Set();
    for (const option of pick.options) {
      await setTheme(option.value);
      for (const e of document.querySelectorAll('.finder .hits a:nth-of-type(-n+2) > *, .finder .hits mark, .finder h3, .finder .look p, .finder .look a, .finder .hints, .finder .close')) {
        const c = shown(e) && e.textContent.trim() ? contrast(css(e, 'color'), back(e)) : 21;
        if (c < 4.5) faint.add(e.tagName + ' in ' + e.parentElement.className + ' ' + c.toFixed(1) + ' in ' + option.value);
      }
    }
    ok('the search is readable in every theme', !faint.size, faint.size + ', for example ' + [...faint][0]);
    await setTheme(pick.options[0].value);
    document.querySelector('.finder').close();
  } else ok('the search opens', false);

  const codes = [...document.querySelectorAll('details.code pre')].map(e => e.textContent);
  if (codes.length) {
    ok('every example has its own code', new Set(codes).size === codes.length && codes.length === ex.length, new Set(codes).size + ' different of ' + codes.length + ' for ' + ex.length + ' examples');
    const names = codes.filter(c => /<\/?example:|private static|ScreenBuffer\.Create/.test(c));
    ok('code is what a user would write', !names.length, names.length + ' show markers or internal render methods');
  }
  for (const nav of document.querySelectorAll('nav, .menu .pages')) {  // on a phone the main pages stand above the list of all components
    const links = [...nav.querySelectorAll('a')].filter(a => nav.matches('.pages') || !a.closest('.pages')).map(a => a.getAttribute('href'));
    ok('no duplicate links in a menu', new Set(links).size === links.length, links.length - new Set(links).size + ' duplicate in ' + (nav.ariaLabel || nav.className));
  }
  const ids = [...document.querySelectorAll('[id]')].map(e => e.id);
  ok('no address twice on a page', new Set(ids).size === ids.length, ids.filter((d, i) => ids.indexOf(d) !== i).slice(0, 3).join());
  ok('no sideways scroll', document.documentElement.scrollWidth <= innerWidth + 1, document.documentElement.scrollWidth + ' px in ' + innerWidth);
  const covered = COVERED;
  ok('nothing lies on something else', !covered.length, covered.length + ' times, first ' + covered[0]);
  tell();
}, 100));
</script>
"""


HARNESS = r"""<!DOCTYPE html><meta charset="utf-8"><body><script>
const jobs = JOBS, done = [];
function run(job) {
  return new Promise(resolve => {
    const frame = document.createElement('iframe');
    frame.style.cssText = `position:absolute;left:0;top:0;border:0;width:${job.width}px;height:${job.height}px;color-scheme:${job.scheme}`;
    const finish = (results, dark) => { clearTimeout(timer); removeEventListener('message', onMessage); frame.remove(); done.push({ ...job, results, dark }); resolve(); };
    const onMessage = ev => { if (ev.source === frame.contentWindow && ev.data.id === job.id) finish(ev.data.results, ev.data.dark); };
    const timer = setTimeout(() => finish(null), 60000);
    addEventListener('message', onMessage);
    frame.src = 'site/' + job.page + '#' + job.id;
    document.body.append(frame);
  });
}
(async () => {
  const queue = [...jobs];
  await Promise.all([1, 2, 3].map(async () => { while (queue.length) await run(queue.shift()); }));
  const out = document.createElement('pre'); out.id = 'site-check'; out.textContent = JSON.stringify(done); document.body.append(out);
})();
</script>"""


def broken_links(site):
    """Links to files and parts of pages that do not exist. All links must be relative, so the site works in any folder."""
    pages = {os.path.relpath(p, site): open(p, encoding="utf-8").read() for p in glob.glob(os.path.join(site, "**", "*.html"), recursive=True)}
    parts = {name: set(re.findall(r'\bid="([^"]+)"', text)) for name, text in pages.items()}
    if "playground.html" in parts:  # "#banner" opens a component there
        parts["playground.html"] |= {name.lower() for name in re.findall(r'\bdata-play="([^"]+)"', pages["playground.html"])}
    for name, text in pages.items():
        for link in map(html.unescape, re.findall(r'<(?:a|link|script|img)\b[^>]*?\b(?:href|src)="([^"]*)"', text)):
            if re.match(r"(https?:|mailto:|data:)", link):
                continue
            file, _, part = link.partition("#")
            part = part.partition("?")[0]  # "#try?Style=Rounded" opens a look in the part "try"
            target = os.path.normpath(os.path.join(os.path.dirname(name), file)) if file else name
            if link.startswith("/") or not os.path.exists(os.path.join(site, target)):
                yield f"{name}: broken link {link}"
            elif part and part not in parts.get(target, {part}):
                yield f"{name}: no part {part} in {target}"
        for picture in re.findall(r'<meta property="og:image" content="([^"]*)"', text):  # with the whole address, for other servers
            if not os.path.exists(os.path.join(site, picture.rpartition("/")[2])):
                yield f"{name}: broken picture {picture}"


CHROMES = 1 if platform.system() == "Darwin" else max(1, min(4, os.cpu_count() or 1))
SECONDS = 300  # a computer of GitHub needs about four times as long as a Mac


def look_at(jobs, folder, number):
    """What the pages say about themselves. A page that is missing in the answer did not finish."""
    harness = os.path.join(folder, f"harness{number}.html")
    open(harness, "w", encoding="utf-8").write(HARNESS.replace("JOBS", json.dumps(jobs), 1))
    try:
        dom = subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--no-first-run", *chrome.AWAKE,
                              f"--user-data-dir={folder}/profile{number}", "--window-size=1400,1000",
                              "--virtual-time-budget=2000000", "--dump-dom", "file://" + harness],
                             capture_output=True, text=True, timeout=SECONDS).stdout
    except subprocess.TimeoutExpired:
        print(f"[FAIL] Chrome {number} was not ready after {SECONDS} seconds")
        return []
    found = re.search(r'<pre id="site-check">(.*?)</pre>', dom, re.S)
    return json.loads(html.unescape(found.group(1))) if found else []


def main():
    if not CHROME:
        sys.exit("Chrome or Chromium not found")
    source = os.path.abspath(sys.argv[1])
    links = sorted(set(broken_links(source)))
    for link in links:
        print("[FAIL]", link)
    failed = len(links)
    with tempfile.TemporaryDirectory() as tmp:
        site = shutil.copytree(source, os.path.join(tmp, "site"))
        jobs = []
        for page in sorted(glob.glob(os.path.join(site, "*.html"))):
            text = open(page, encoding="utf-8").read()
            text = re.sub(r"<base [^>]*>", "", text)  # only for a web server, here the pages come from the disk
            open(page, "w", encoding="utf-8").write(text.replace("</body>", PROBE.replace("COVERED", page_check.COVERED) + "</body>"))
            small = [(360, 740, "light")] if os.path.basename(page) == "index.html" else []  # room for one width of the large picture
            for width, height, scheme in ((1280, 900, "light"), (390, 844, "dark"), *small):
                jobs.append({"id": f"job{len(jobs)}-{scheme}", "page": os.path.basename(page), "width": width, "height": height, "scheme": scheme})
        if not jobs:
            sys.exit(f"no pages in {source}")
        start = time.monotonic()
        with concurrent.futures.ThreadPoolExecutor(CHROMES) as pool:
            answers = [job for part in pool.map(lambda n: look_at(jobs[n::CHROMES], tmp, n), range(CHROMES)) for job in part]
        done = {job["id"]: job["results"] for job in answers}
        for job in jobs:
            name = f"{job['page']} {job['width']}px"
            results = done.get(job["id"])
            if results is None:
                print(f"[FAIL] {name}: the page script did not finish"); failed += 1; continue
            for label, passed, detail in results:
                if not passed:
                    print(f"[FAIL] {name}: {label} ({detail})"); failed += 1
        dark = sum(1 for job in answers if job.get("dark"))
        print(f"site check: {len(glob.glob(os.path.join(site, '*.html')))} pages, {len(jobs) - dark} times light and {dark} times dark, {time.monotonic() - start:.0f} s with {CHROMES} x Chrome")
    program = os.path.exists(os.path.join(source, "play", "dotnet.js"))
    failed += play_check.run(CHROME, source, program)
    if not program:
        print("site check: this site was made without --program, so its components were not tried out")
    print("site check:", "PASS" if not failed else f"{failed} FAILED")
    sys.exit(1 if failed else 0)


main()
