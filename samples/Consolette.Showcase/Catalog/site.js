// No library, no request to another server. The page also works without this script, with the first theme.
(() => {
  const all = (selector, root = document) => [...root.querySelectorAll(selector)];
  const slug = name => name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  const calm = matchMedia('(prefers-reduced-motion: reduce)'), finger = matchMedia('(hover: none) and (pointer: coarse)');
  const page = document.documentElement, spoken = document.getElementById('spoken');
  const keep = (name, value) => { try { if (value) localStorage.setItem(name, value); else localStorage.removeItem(name); } catch { } };
  const kept = name => { try { return localStorage.getItem(name); } catch { return null; } };

  // The program that runs the components and the dashboards comes with play.js, and only when somebody wants it. From a disk a browser does not load it.
  const canRun = 'WebAssembly' in window && 'DecompressionStream' in window && location.protocol.startsWith('http');

  // ---------------------------------------------------------------- themes
  // Every theme is a small file with the colors. The old file leaves when the new one is ready, so nothing flickers.
  const pick = document.getElementById('themepick');
  const themes = { /* the generator writes them here */ }, names = Object.values(themes).flat();
  let theme = names[0], wanted = 0;

  function link(name) {
    return `themes/${slug(name)}.css`;
  }

  function setTheme(name, stays = true) {
    if (!names.includes(name)) return;
    theme = name;
    const number = ++wanted, old = all('link[data-theme-file], link#theme');
    if (old.length !== 1 || old[0].getAttribute('href') !== link(name)) {
      const next = document.createElement('link');
      next.rel = 'stylesheet';
      next.dataset.themeFile = '';
      next.href = link(name);
      next.onload = () => { if (number === wanted) { old.forEach(l => l.remove()); next.id = 'theme'; document.dispatchEvent(new CustomEvent('themechange', { detail: name })); } };
      next.onerror = () => next.remove();
      old.at(-1).after(next);
    } else {
      document.dispatchEvent(new CustomEvent('themechange', { detail: name }));
    }
    page.dataset.theme = name;
    pick.value = name;
    all('input[name=pad]').forEach(p => { p.checked = p.value === name; });
    all('[data-theme-name]').forEach(e => { e.textContent = name.replaceAll(' ', ''); });
    all('[data-use]').forEach(b => { b.setAttribute('aria-pressed', b.dataset.use === name); b.textContent = b.dataset.use === name ? 'In use' : 'Use ' + b.dataset.use; });
    all('.example, .thumb, .text, .stage, .look, main, .body').forEach(paint);
    if (stays) keep('consolette-theme', name);
  }
  const nextTheme = step => setTheme(names[(names.indexOf(theme) + step + names.length) % names.length]);

  // On a phone the bar of the browser stands on the ground of the theme too, so the page begins at the top of the screen.
  function tint() { document.querySelector('meta[name=theme-color]').content = getComputedStyle(page).getPropertyValue('--bg'); }
  document.addEventListener('themechange', tint);
  addEventListener('load', tint);

  if (pick) {
    for (const [kind, some] of Object.entries(themes)) {
      const group = document.createElement('optgroup');
      group.label = kind;
      group.append(...some.map(name => new Option(name, name)));
      pick.append(group);
    }
    pick.parentElement.hidden = false;
    all('.wall fieldset').forEach(f => { f.disabled = false; });
    const saved = kept('consolette-theme');
    pick.addEventListener('change', () => setTheme(pick.value));
    document.addEventListener('change', ev => { if (ev.target.name === 'pad') setTheme(ev.target.value); });
    document.addEventListener('pointerover', ev => {
      const name = ev.target.closest?.('.wall label')?.querySelector('input').value ?? ev.target.closest?.('[data-use]')?.dataset.use;
      if (!name || name === theme || document.querySelector(`link[rel=prefetch][href="${link(name)}"]`)) return;
      const early = document.createElement('link');
      early.rel = 'prefetch';
      early.href = link(name);
      document.head.append(early);
    });
    setTheme(names.includes(saved) ? saved : names[0], false);
  }

  // The page follows the system until somebody presses the button.
  const scheme = document.getElementById('scheme'), night = matchMedia('(prefers-color-scheme: dark)');
  function setScheme(value = (page.dataset.scheme ?? (night.matches ? 'dark' : 'light')) === 'dark' ? 'light' : 'dark') {
    if (value) page.dataset.scheme = value; else delete page.dataset.scheme;
    keep('consolette-scheme', value);
  }
  if (scheme) {
    scheme.hidden = false;
    scheme.addEventListener('click', () => setScheme());
  }

  // ---------------------------------------------------------------- pictures
  // Shows one frame, and the drawing for the theme when a theme has other characters than the rest.
  function paint(box) {
    const frame = box.dataset.current || '0';
    for (const el of box.children) (el.matches('.screen') ? [...el.children] : [el]).forEach(combo => {
      if (!combo.matches('.theme-combo') || box.matches('.thumb, .look') && combo.dataset.theme === '*') return;
      const fits = combo.dataset.theme === '*' || box.dataset.fixedTheme || combo.dataset.theme.split(' ').includes(theme.replaceAll(' ', '-'));
      combo.hidden = !fits || !box.matches('.thumb, .look') && combo.dataset.frame !== frame;
    });
    const number = box.querySelector(':scope .frameno');
    if (number) number.textContent = `${Number(frame) + 1}/${box.dataset.frames}`;
  }

  // The row of looks shows the first pictures of the examples further down.
  for (const thumb of all('.strip .thumb')) {
    const look = document.getElementById(thumb.hash.slice(1)), from = look.querySelector('.screen'), to = thumb.querySelector('.screen');
    const pictures = [...from.children].filter(e => e.dataset.frame === '0'), small = pictures.at(-1).className;
    to.style.cssText = from.style.cssText;
    Object.assign(thumb.dataset, { ...look.dataset });
    for (const picture of pictures.filter(e => e.className === small)) {
      const copy = picture.cloneNode(true);
      copy.className = 'theme-combo';
      copy.querySelectorAll('a').forEach(a => a.replaceWith(...a.childNodes)); // a link in a link
      to.append(copy);
    }
    paint(thumb);
  }

  // A later picture of a film holds only what is new in it. The other parts come from the picture before it.
  for (const box of all('[data-same]')) {
    const [first, last] = box.dataset.same.split(' ').map(Number), pre = box.querySelector('pre');
    let before = box.previousElementSibling;
    while (before.dataset.theme !== box.dataset.theme) before = before.previousElementSibling;
    const parts = [...before.querySelector('pre').childNodes].map(part => part.cloneNode(true));
    pre.prepend(...parts.slice(0, first));
    pre.append(...parts.slice(parts.length - last));
    box.removeAttribute('data-same');
  }

  // One clock for everything that moves. A thing says how it goes on, and gets the milliseconds until the next time. The showcase in a
  // terminal has the same times. What is outside of the window stands still.
  const moving = new Map();
  let clock = 0;
  const timesOf = box => box.dataset.times.split(' ').map(Number);
  function tick() {
    const now = performance.now();
    for (const [box, film] of [...moving].filter(([box, film]) => now >= film.next && seen(box))) {
      const stays = film.forward();
      // The time counts from the moment when the picture was due. Else this clock would make every film a little slower.
      film.next = (now - film.next < 100 ? film.next : now) + stays;
    }
  }
  function keepMoving(box, film) {
    if (film) moving.set(box, film); else moving.delete(box);
    if (moving.size && !clock) clock = setInterval(tick, 40);
    if (!moving.size && clock) clock = clearInterval(clock) ?? 0;
  }
  function seen(box) {
    const r = box.getBoundingClientRect();
    return r.height > 0 && r.bottom > 0 && r.top < innerHeight;
  }
  function play(box, on) {
    const times = timesOf(box), at = () => Number(box.dataset.current || 0);
    keepMoving(box, on && { next: performance.now() + times[at()], forward() { box.dataset.current = (at() + 1) % times.length; paint(box); return times[at()]; } });
    const button = box.querySelector('.playbtn');
    if (button) {
      button.textContent = on ? 'Pause' : 'Play';
      button.ariaLabel = `${button.textContent} ${box.querySelector('.name').textContent}`;
    }
  }
  for (const box of all('.example')) {
    if (!box.querySelector('.playbar')) continue;
    if (!calm.matches) { play(box, true); continue; }
    // A person who asked for less motion sees the middle, because the first picture is often empty. Play goes on from there.
    box.dataset.current = Math.floor(box.dataset.frames / 2);
    paint(box);
  }

  // ---------------------------------------------------------------- the dashboards
  // A film is a small script of its own, and the page gets it when somebody can see the window. Then only the rows that are new are written.
  const films = {}, arrived = {}, unpacks = 'DecompressionStream' in window;
  const film = name => films[name] ??= new Promise((done, failed) => {
    arrived[name] = done;
    document.head.append(Object.assign(document.createElement('script'), { src: `films/${name}.js`, onerror: () => { delete films[name]; failed(); } }));
  }).then(async packed => {
    const bytes = Uint8Array.from(atob(packed), sign => sign.charCodeAt(0));
    const lines = (await new Response(new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'))).text()).split('\n');
    const count = Number(lines[0]), numbers = text => text ? text.split(' ').map(change => change.split(':').map(Number)) : [];
    return { first: lines[1].split(' ').map(Number), changes: lines.slice(2, count + 2).map(numbers), rows: lines.slice(count + 2) };
  });

  // Letters are not equally large in every font: with the real sizes, and with the size of a dot of the screen, letters and lines touch
  // each other in all rows and columns, see "--row" in site.css.
  const pen = document.createElement('canvas').getContext('2d');
  pen.font = `1000px ${getComputedStyle(page).getPropertyValue('--mono')}`;
  const letter = pen.measureText('0');
  page.style.setProperty('--ratio', letter.width / 1000);
  page.style.setProperty('--rise', letter.fontBoundingBoxAscent / 1000);
  page.style.setProperty('--fall', letter.fontBoundingBoxDescent / 1000);
  (function dots() {
    page.style.setProperty('--dot', `${1 / devicePixelRatio}px`);
    page.dataset.dot = '';
    matchMedia(`(resolution: ${devicePixelRatio}dppx)`).addEventListener('change', dots, { once: true });
  })();

  for (const monitor of all('.monitor')) {
    const box = monitor.querySelector('.live'), button = monitor.querySelector('.playbtn'), hint = monitor.querySelector('.said');
    const fader = monitor.querySelector('input[type=range]'), edge = monitor.querySelector('.edge'), count = monitor.querySelector('output');
    const code = monitor.querySelector('.under .code');
    const widths = all('pre', box).map(pre => Number(pre.dataset.columns));
    const tabs = all('input[name=shot]', monitor), seconds = Number(monitor.dataset.seconds), runs = 'runs' in monitor.dataset && canRun;
    let on = !calm.matches && !navigator.connection?.saveData, at = 0, width = 0, shown = '', later = 0, now = null, program = null, waking = null;
    const least = runs ? 36 : widths.at(-1); // a film has nothing for a smaller window, the library has
    const most = () => Number(getComputedStyle(monitor).getPropertyValue('--across')), columns = () => Math.min(width || most(), most());
    const fits = () => widths.find(wide => wide <= columns()) ?? widths.at(-1);

    // The film for this dashboard and this width, at the same moment as before.
    function load() {
      const wide = fits(), name = `${box.dataset.live}-${wide}`;
      if (program || !unpacks || name === shown || performance.now() < later) return;
      shown = name;
      film(name).then(got => {
        if (shown !== name || program) return;
        const rows = [...got.first];
        for (let i = 1; i <= at; i++) for (const [row, text] of got.changes[i]) rows[row] = text;
        now = { ...got, name, wide };
        box.innerHTML = `<pre class="term" data-columns="${wide}">${rows.map(row => `<span>${got.rows[row]}</span>`).join('\n')}</pre>`;
      }, () => { shown = ''; later = performance.now() + 10000; }); // without a connection it tries again after a while
    }
    function forward() {
      if (!now || now.name !== shown || fits() !== now.wide) { load(); return 200; }
      at = (at + 1) % now.changes.length;
      const rows = box.firstElementChild.children;
      for (const [row, text] of now.changes[at]) rows[row].innerHTML = now.rows[text];
      return 1000 * seconds;
    }
    function go(value) {
      on = value;
      button.textContent = on ? 'Pause' : 'Play';
      if (program) program.isPaused = !on; else keepMoving(monitor, on && { forward, next: performance.now() + 1000 * seconds });
    }

    // The right edge can be pulled with the mouse, a finger or the arrow keys.
    function slide(value) {
      width = value >= most() ? 0 : value;
      if (width) monitor.style.setProperty('--w', width); else monitor.style.removeProperty('--w');
      fader.value = columns();
      count.textContent = fader.ariaValueText = `${columns()} columns`;
      if (program) program.draw(); else if (seen(monitor)) load();
    }
    function measure() {
      Object.assign(fader, { min: least, max: most() });
      fader.hidden = edge.hidden = most() < 80;
      slide(width || most());
    }

    // The letter of the film on which somebody clicks: its column, its row and the columns of the film.
    function letter(ev) {
      const picture = all('pre', box).find(pre => pre.offsetHeight), place = picture.getBoundingClientRect();
      return [Math.floor((ev.clientX - place.left) / place.width * columns()), Math.floor((ev.clientY - place.top) / place.height * box.dataset.rows), Number(picture.dataset.columns)];
    }

    // The library itself takes the place of the film with the first key or click. It gets all keys and clicks that came before it was there, and
    // until then the film stands still: so a click means what was under it.
    const pressed = [];
    function wake(ev) {
      if (!runs || program) return;
      if (ev?.type === 'keydown') {
        if (ev.key === 'Tab' || ev.key === 'Shift' || ev.ctrlKey || ev.metaKey || ev.altKey) return;
        ev.preventDefault();
        ev.stopPropagation();
        pressed.push(ev);
      }
      if (ev?.type === 'click' && !ev.target.closest('a')) pressed.push(letter(ev));
      if (waking) return;
      hint.textContent = 'Loading the library …';
      keepMoving(monitor, false);
      waking = import('./play.js').then(play => play.run(box, { theme: () => theme }, { name: () => box.dataset.live, picture: () => at, rows: Number(box.dataset.rows), columns, isPaused: () => !on }, pressed)).then(made => {
        program = made;
        hint.textContent = 'Live in your browser.';
      }, () => { waking = null; pressed.length = 0; hint.textContent = 'No connection? Try again.'; go(on); });
    }

    if (unpacks) {
      button.hidden = false;
      button.addEventListener('click', () => go(!on));
      tabs.forEach(tab => tab.addEventListener('change', () => {
        Object.assign(box, { ariaLabel: tab.dataset.label });
        box.dataset.live = tab.value;
        code.hash = tab.value;
        at = 0;
        if (program) program.open(tab.value, 0); else load();
      }));
      if (tabs.length) tabs[0].closest('fieldset').hidden = false;
      fader.addEventListener('input', () => { slide(Number(fader.value)); wake(); });
      edge.addEventListener('pointerdown', ev => { ev.preventDefault(); edge.setPointerCapture(ev.pointerId); fader.focus({ preventScroll: true }); wake(); });
      edge.addEventListener('pointermove', ev => {
        if (edge.hasPointerCapture(ev.pointerId)) slide(Math.max(least, Math.round((ev.clientX - 13 - box.getBoundingClientRect().left) / box.getBoundingClientRect().width * columns())));
      });
      addEventListener('resize', measure);
      measure();
      go(on);
    }
    if (runs) {
      hint.hidden = false;
      hint.textContent = finger.matches ? 'Touch it to use it.' : 'Click it and use the keys.';
      box.tabIndex = 0;
      box.addEventListener('keydown', wake);
      box.addEventListener('click', wake);
    }
  }

  // ---------------------------------------------------------------- the menu
  // The menu is a column on a wide page, and a sheet that starts closed on a narrow one.
  const menu = document.querySelector('.menu'), narrow = matchMedia('(max-width: 860px)');
  const fold = () => { menu.open = !narrow.matches; };
  const parts = document.querySelector('.toc'), wide = matchMedia('(min-width: 1360px)'), unfold = () => { parts.open = wide.matches; };
  if (parts) {
    unfold();
    wide.addEventListener('change', unfold);
    // Beside the text the list is always open.
    parts.querySelector('summary').addEventListener('click', ev => { if (wide.matches) ev.preventDefault(); });
  }
  if (menu) {
    fold();
    narrow.addEventListener('change', fold);
    menu.addEventListener('toggle', () => { page.style.overflow = menu.open && narrow.matches ? 'hidden' : ''; });
    menu.addEventListener('keydown', ev => { if (ev.key === 'Escape' && narrow.matches) { menu.open = false; menu.querySelector('summary').focus(); } });
    menu.addEventListener('click', ev => { if (ev.target.closest('a') && narrow.matches) menu.open = false; });
  }
  // Only the menu may move here: scrollIntoView would also move the page away from the part in its address.
  const here = menu?.querySelector('.names [aria-current]');
  if (here && !narrow.matches) menu.scrollTop = here.offsetTop - menu.clientHeight / 2;

  // The list of the parts of a page, and the groups of all components: the one that is on the screen is marked.
  const marks = all('.toc nav a, .groups a').map(a => [a, document.getElementById(decodeURIComponent(a.hash.slice(1)))]).filter(([, part]) => part);
  if (marks.length) {
    let waits = false;
    const mark = () => {
      waits = false;
      const above = marks.filter(([, part]) => part.getBoundingClientRect().top < innerHeight / 3), now = above.at(-1)?.[0];
      for (const [a] of marks) if (a !== now) a.removeAttribute('aria-current');
      if (!now || now.ariaCurrent) return;
      now.setAttribute('aria-current', 'true');
      const list = now.parentElement, place = now.getBoundingClientRect(), room = list.getBoundingClientRect();
      if (place.top < room.top || place.bottom > room.bottom) list.scrollTop += place.top - room.top - room.height / 2;
      if (place.left < room.left || place.right > room.right) list.scrollLeft += place.left - room.left - 20;
    };
    addEventListener('scroll', () => { if (!waits) { waits = true; requestAnimationFrame(mark); } }, { passive: true });
    mark();
  }

  // ---------------------------------------------------------------- trying out
  const section = document.getElementById('try'), living = document.querySelector('[data-living]');
  if ((section || living) && canRun) {
    const site = { slug, setTheme, theme: () => theme, first: names[0], closed: () => { starter.closest('.start').hidden = false; starter.focus(); } };
    const starter = document.querySelector('[data-start]'), playable = all('[data-play]');
    all('[data-living-only]').forEach(e => { e.hidden = false; });
    all('[data-no-living]').forEach(e => { e.hidden = true; });

    // "#try?Style=Rounded" on the page of a component, "#table?Style=Rounded" in the playground.
    const place = () => location.hash.slice(1).split('?')[0];
    const wanted = () => section && (place() === 'try' || playable.some(link => slug(link.dataset.play) === place()));
    const begin = byHand => {
      all('.start').forEach(e => { e.hidden = true; });
      import('./play.js').then(play => play.open(section, site, byHand));
    };
    playable.forEach(link => { link.dataset.page = link.getAttribute('href'); link.href = '#' + slug(link.dataset.play); });
    starter?.addEventListener('click', () => { history.replaceState(null, '', '#try'); begin(true); });
    addEventListener('hashchange', () => { if (wanted()) begin(false); });
    if (wanted()) begin(false);

    // The living example: the first key or click brings the program, the keys that come before it is there are kept.
    if (living) {
      const keys = [], hint = Object.assign(document.createElement('p'), { className: 'said', innerHTML: finger.matches ? 'Touch the question. The library itself runs in your browser.' : 'Click the question and press <kbd>↓</kbd> and <kbd>Enter</kbd>. The library itself runs in your browser.' });
      const stage = Object.assign(document.createElement('div'), { className: 'stage ground' });
      living.before(stage);
      stage.append(living);
      living.closest('.example').querySelector('.head').append(hint);
      living.tabIndex = 0;
      living.role = 'application';
      living.ariaLabel = 'A question to try out';
      const wake = ev => {
        if (ev.type === 'keydown') {
          if (ev.key === 'Tab' || ev.key === 'Shift' || ev.ctrlKey || ev.metaKey || ev.altKey) return;
          ev.preventDefault();
          ev.stopPropagation();
          keys.push(ev);
        }
        if (hint.dataset.loading) return;
        hint.dataset.loading = '';
        hint.textContent = 'Loading the library …';
        import('./play.js').then(play => play.wake(living, site, keys)).then(() => { living.removeEventListener('keydown', wake); living.removeEventListener('click', wake); },
          () => { hint.textContent = 'This could not be loaded. Is there a connection?'; delete hint.dataset.loading; });
      };
      living.addEventListener('keydown', wake);
      living.addEventListener('click', wake);
    }
  }

  // The list of the playground shows what fits to the words.
  const filter = document.getElementById('filter');
  filter?.addEventListener('input', () => {
    const words = filter.value.trim().toLowerCase().split(/\s+/);
    for (const link of all('[data-play]')) link.hidden = !words.every(w => `${link.dataset.play} ${link.dataset.words} ${link.dataset.blurb}`.toLowerCase().includes(w));
    for (const group of all('.menu details')) { group.hidden = !group.querySelector('[data-play]:not([hidden])'); group.open = true; }
  });
  filter?.addEventListener('keydown', ev => {
    const first = document.querySelector('[data-play]:not([hidden])');
    if (ev.key === 'Enter' && first) first.click();
  });

  // ---------------------------------------------------------------- lists with a field above them
  // A row stays when all words are in it or in the heading above it. "Table.Border" is two words.
  const seeks = all('.seek').map(seek => {
    const field = seek.querySelector('input'), count = seek.querySelector('output'), total = count.textContent, lists = all('.list', seek.parentElement);
    let known = null;
    const read = () => known ??= lists.map(list => ({
      list, wasOpen: list.open, head: (list.querySelector('h3, summary b')?.textContent ?? '').toLowerCase(),
      rows: all('dl > div, .many > button', list).map(row => [row, `${row.textContent} ${row.title} ${row.dataset.text ?? ''}`.toLowerCase()]),
    }));
    const show = () => {
      const words = field.value.toLowerCase().split(/[\s.()]+/).filter(Boolean);
      let found = 0;
      for (const { list, wasOpen, head, rows } of read()) {
        let here = 0;
        for (const [row, text] of rows) {
          row.hidden = !words.every(word => text.includes(word) || head.includes(word));
          if (!row.hidden) here++;
        }
        list.hidden = here === 0;
        if (list.matches('details')) list.open = words.length ? here > 0 : wasOpen;
        found += here;
      }
      count.textContent = !words.length ? total : found ? `${found} of ${total}` : 'Nothing found';
    };
    seek.hidden = false;
    field.addEventListener('input', show);
    return () => { if (field.value) { field.value = ''; show(); } };
  });
  // An address can lead into a part that is closed, or to a row that the field hides.
  function openHere() {
    const place = location.hash.length > 1 && document.getElementById(decodeURIComponent(location.hash.slice(1))), part = place && place.closest('.list');
    if (!part) return;
    if (place.closest('[hidden]')) seeks.forEach(reset => reset());
    else if (!part.matches('details:not([open])')) return;
    if (part.matches('details')) part.open = true;
    place.scrollIntoView();
  }
  addEventListener('hashchange', openHere);
  openHere();

  // ---------------------------------------------------------------- buttons
  async function copyText(text) {
    try {
      await navigator.clipboard.writeText(text);
    } catch {
      const area = Object.assign(document.createElement('textarea'), { value: text });
      (document.querySelector('dialog[open]') ?? document.body).append(area);
      area.select();
      document.execCommand('copy');
      area.remove();
    }
    if (spoken) { spoken.textContent = ''; setTimeout(() => { spoken.textContent = 'Copied'; }, 50); }
  }
  function copy(button) {
    const from = document.getElementById(button.dataset.copy) ?? (button.closest('.codebox') ?? button.closest('.example'))?.querySelector('pre.source');
    copyText(button.dataset.text ?? from.textContent);
    const words = button.querySelector('span') ?? button, label = button.dataset.label ??= words.innerHTML;
    words.textContent = 'Copied';
    setTimeout(() => { words.innerHTML = label; }, 1400);
  }
  document.addEventListener('click', ev => {
    const button = ev.target.closest('button');
    if (!button) return;
    if (button.matches('.example .playbtn')) { const box = button.closest('.example'); play(box, !moving.has(box)); }
    if (button.matches('.copybtn, [data-copy], [data-text]')) copy(button);
    if (button.dataset.use) setTheme(button.dataset.use);
  });

  // ---------------------------------------------------------------- the search
  // Its script and the list of all pages come when somebody reaches for it. They are plain scripts, so they also work from a disk.
  const finder = document.getElementById('search');
  const mac = /mac|iphone|ipad/i.test(navigator.userAgentData?.platform ?? navigator.platform ?? '');
  const typing = e => e?.closest?.('input:not([type=radio], [type=range], [type=checkbox]), select, textarea, [contenteditable]');
  let loading = null;
  const load = () => loading ??= Promise.all(['find.js', 'search.js'].map(src => new Promise((done, failed) => {
    document.head.append(Object.assign(document.createElement('script'), { src, onload: done, onerror: failed, async: false }));
  })));
  window.consolette = {
    all, mac, finger, names, slug, theme: () => theme, setTheme, nextTheme, setScheme, copyText, paint, keep, kept, spoken,
    moves: () => moving.size > 0, still: () => [...moving.keys()].forEach(box => keepMoving(box, false)),
    film: (name, packed) => arrived[name]?.(packed),
  };
  function openFinder() {
    if (window.consolette.toggle) { window.consolette.toggle(); return; }
    load().then(() => window.consolette.toggle(), () => { loading = null; location.href = 'components.html'; });
  }
  if (finder && 'showModal' in HTMLDialogElement.prototype) {
    finder.hidden = false;
    finder.setAttribute('aria-keyshortcuts', 'Meta+K Control+K /');
    finder.querySelector('kbd').textContent = mac ? '⌘K' : 'Ctrl K';
    finder.addEventListener('click', openFinder);
    for (const early of ['pointerenter', 'focus']) finder.addEventListener(early, () => load().catch(() => { loading = null; }), { once: true });
  }

  // ---------------------------------------------------------------- keys
  // On the window and not earlier: a living component keeps the keys that it uses, also Ctrl+K.
  addEventListener('keydown', ev => {
    if (ev.defaultPrevented || ev.isComposing || ev.altKey) return;
    const k = ev.key.toLowerCase() === 'k' || ev.code === 'KeyK' && !/^[a-z]$/i.test(ev.key), inField = typing(ev.target), open = document.querySelector('dialog[open]');
    if (k && !ev.shiftKey && !ev.repeat && finder && !finder.hidden && (mac ? ev.metaKey && !ev.ctrlKey || ev.ctrlKey && !ev.metaKey && !inField : ev.ctrlKey && !ev.metaKey)) {
      ev.preventDefault();
      openFinder();
      return;
    }
    if (ev.ctrlKey || ev.metaKey || inField || open) return;
    if (ev.key === '/' && finder && !finder.hidden) { ev.preventDefault(); openFinder(); }
    if (ev.key.toLowerCase() === 't' && names.length) nextTheme(ev.shiftKey ? -1 : 1);
  });
})();
