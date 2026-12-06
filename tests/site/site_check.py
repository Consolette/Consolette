#!/usr/bin/env python3
"""Opens every page of the generated site in headless Chrome and tests what is VISIBLE.

usage: site_check.py <site folder>       (exit code 1 on any FAIL)

Chrome is started ONCE per run: every start shows an icon in the macOS Dock. All pages
load as frames of one harness page, at desktop and at phone width, a few at a time.
"""
import glob, html, json, os, re, shutil, subprocess, sys, tempfile

CHROME = next((c for c in ["/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                           shutil.which("google-chrome"), shutil.which("chromium")] if c and os.path.exists(c)), None)

PROBE = r"""
<script>
window.addEventListener('load', () => setTimeout(async () => {
  const R = [], ok = (n, c, d) => R.push([n, !!c, String(d ?? '')]);
  const shown = e => e.getClientRects().length > 0;
  const ex = [...document.querySelectorAll('.example')];
  const terms = e => [...e.querySelectorAll('.theme-combo')].filter(shown);
  const bad = () => ex.filter(e => shown(e) && terms(e).length !== 1);
  if (ex.length) {
    ok('one preview visible per example', !bad().length, bad().length + ' of ' + ex.length + ' wrong, first shows ' + terms(ex[0]).length);
    const pick = document.getElementById('themepick');
    if (pick) {
      pick.value = pick.options[2].value; pick.dispatchEvent(new Event('change'));
      ok('theme picker changes every example', !bad().length && ex.every(e => terms(e)[0].dataset.theme === (e.dataset.fixedTheme || pick.value)), pick.value);
      ok('most examples follow the picker', ex.filter(e => e.dataset.fixedTheme).length <= pick.options.length + 2, ex.filter(e => e.dataset.fixedTheme).length + ' keep their own theme');
      pick.value = pick.options[0].value; pick.dispatchEvent(new Event('change'));
    }
    const blank = ex.filter(e => /\n[ \n]*\n[ \n]*\n\s*$/.test(terms(e)[0]?.innerText ?? ''));
    ok('no empty rows at the end of a preview', !blank.length, blank.length + ' previews');
    const lum = c => { const v = c.match(/\d+(\.\d+)?/g).slice(0, 3).map(x => { x /= 255; return x <= .03928 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4; }); return .2126 * v[0] + .7152 * v[1] + .0722 * v[2]; };
    const unreadable = [...document.querySelectorAll('.theme-combo pre span')].filter(e => {
      if (!/[A-Za-z0-9]/.test(e.textContent)) return false;
      const s = getComputedStyle(e), own = s.backgroundColor;
      const back = own === 'rgba(0, 0, 0, 0)' ? getComputedStyle(e.closest('pre')).backgroundColor : own;
      const a = lum(s.color), b = lum(back);
      return (Math.max(a, b) + .05) / (Math.min(a, b) + .05) < 2.5;
    });
    ok('text is readable in every theme', !unreadable.length, unreadable.length + ' runs, for example "' + (unreadable[0]?.textContent.trim().slice(0, 20) ?? '') + '" in ' + (unreadable[0]?.closest('.theme-combo').dataset.theme ?? ''));
    const play = ex.find(e => e.querySelector('.playbtn'));
    if (play) {
      const btn = play.querySelector('.playbtn'), no = () => play.querySelector('.frameno').textContent;
      if (!/Pause/.test(btn.textContent)) btn.click();
      const seen = new Set();
      for (let i = 0; i < 8; i++) { seen.add(no() + terms(play)[0]?.innerText); await new Promise(r => setTimeout(r, 130)); }
      ok('animation plays', seen.size > 2, seen.size + ' different frames seen');
      ok('other examples stay visible while it plays', !bad().length, bad().length + ' wrong');
    }
  }
  const codes = [...document.querySelectorAll('details.code pre')].map(e => e.textContent);
  if (codes.length) {
    ok('every example has its own code', new Set(codes).size === codes.length, new Set(codes).size + ' different of ' + codes.length);
    const names = codes.filter(c => /<\/?example:|private static|ScreenBuffer\.Create/.test(c));
    ok('code is what a user would write', !names.length, names.length + ' show markers or internal render methods');
  }
  const nav = [...document.querySelectorAll('nav a')].map(a => a.getAttribute('href'));
  ok('no duplicate links in the menu', new Set(nav).size === nav.length, nav.length - new Set(nav).size + ' duplicate');
  ok('no sideways scroll', document.documentElement.scrollWidth <= innerWidth + 1, document.documentElement.scrollWidth + ' px in ' + innerWidth);
  parent.postMessage({ id: location.hash.slice(1), results: R }, '*');
}, 100));
</script>
"""


HARNESS = r"""<!DOCTYPE html><meta charset="utf-8"><body><script>
const jobs = JOBS, done = [];
function run(job) {
  return new Promise(resolve => {
    const frame = document.createElement('iframe');
    frame.style.cssText = `position:absolute;left:0;top:0;border:0;width:${job.width}px;height:${job.height}px`;
    const finish = results => { clearTimeout(timer); removeEventListener('message', onMessage); frame.remove(); done.push({ ...job, results }); resolve(); };
    const onMessage = ev => { if (ev.source === frame.contentWindow && ev.data.id === job.id) finish(ev.data.results); };
    const timer = setTimeout(() => finish(null), 30000);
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


def main():
    if not CHROME:
        sys.exit("Chrome or Chromium not found")
    source = os.path.abspath(sys.argv[1])
    failed = 0
    with tempfile.TemporaryDirectory() as tmp:
        site = shutil.copytree(source, os.path.join(tmp, "site"))
        jobs = []
        for page in sorted(glob.glob(os.path.join(site, "*.html"))):
            text = open(page, encoding="utf-8").read()
            open(page, "w", encoding="utf-8").write(text.replace("</body>", PROBE + "</body>"))
            for width, height in ((1280, 900), (390, 844)):
                jobs.append({"id": f"job{len(jobs)}", "page": os.path.basename(page), "width": width, "height": height})
        if not jobs:
            sys.exit(f"no pages in {source}")
        harness = os.path.join(tmp, "harness.html")
        open(harness, "w", encoding="utf-8").write(HARNESS.replace("JOBS", json.dumps(jobs), 1))
        dom = subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--no-first-run",
                              f"--user-data-dir={tmp}/profile", "--window-size=1400,1000",
                              "--virtual-time-budget=200000", "--dump-dom", "file://" + harness],
                             capture_output=True, text=True, timeout=120).stdout
        found = re.search(r'<pre id="site-check">(.*?)</pre>', dom, re.S)
        if not found:
            sys.exit("[FAIL] the test did not finish")
        done = {job["id"]: job["results"] for job in json.loads(html.unescape(found.group(1)))}
        for job in jobs:
            name = f"{job['page']} {job['width']}px"
            results = done.get(job["id"])
            if results is None:
                print(f"[FAIL] {name}: the page script did not finish"); failed += 1; continue
            for label, passed, detail in results:
                if not passed:
                    print(f"[FAIL] {name}: {label} ({detail})"); failed += 1
    print("site check:", "PASS" if not failed else f"{failed} FAILED")
    sys.exit(1 if failed else 0)


main()
