// No library, no request to another server. The page also works without this script, with the first theme.
(() => {
  const all = (selector, root = document) => [...root.querySelectorAll(selector)];
  const slug = name => name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  const calm = matchMedia('(prefers-reduced-motion: reduce)'), finger = matchMedia('(hover: none) and (pointer: coarse)');
  const page = document.documentElement, spoken = document.getElementById('spoken');
  const keep = (name, value) => { try { if (value) localStorage.setItem(name, value); else localStorage.removeItem(name); } catch { } };
  const kept = name => { try { return localStorage.getItem(name); } catch { return null; } };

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
    const label = document.getElementById('padname');
    if (label) label.textContent = name;
    all('[data-use]').forEach(b => { b.setAttribute('aria-pressed', b.dataset.use === name); b.textContent = b.dataset.use === name ? 'In use' : 'Use ' + b.dataset.use; });
    all('.example, .thumb, .text, .stage, .look, main, .body').forEach(paint);
    if (stays) keep('consolette-theme', name);
  }
  const nextTheme = step => setTheme(names[(names.indexOf(theme) + step + names.length) % names.length]);

  if (pick) {
    for (const [kind, some] of Object.entries(themes)) {
      const group = document.createElement('optgroup');
      group.label = kind;
      group.append(...some.map(name => new Option(name, name)));
      pick.append(group);
    }
    pick.parentElement.hidden = false;
    const saved = kept('consolette-theme');
    pick.addEventListener('change', () => setTheme(pick.value));
    document.addEventListener('change', ev => { if (ev.target.name === 'pad') setTheme(ev.target.value); });
    document.addEventListener('pointerover', ev => {
      const name = ev.target.closest?.('.pads label')?.querySelector('input').value ?? ev.target.closest?.('[data-use]')?.dataset.use;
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

  // One clock for all films. Every picture stays as long as the page says, and the showcase in a terminal has the same times.
  // Pictures outside of the window stand still.
  const moving = new Map();
  let clock = 0;
  const timesOf = box => box.dataset.times.split(' ').map(Number);
  function tick() {
    const now = performance.now();
    const due = [...moving].filter(([box, film]) => now >= film.next && seen(box));
    for (const [box, film] of due) {
      const frame = (Number(box.dataset.current || 0) + 1) % film.times.length;
      box.dataset.current = frame;
      paint(box);
      // The time counts from the moment when the picture was due. Else this clock would make every film a little slower.
      film.next = (now - film.next < 100 ? film.next : now) + film.times[frame];
    }
  }
  function seen(box) {
    const r = box.getBoundingClientRect();
    return r.height > 0 && r.bottom > 0 && r.top < innerHeight;
  }
  function play(box, on) {
    const times = timesOf(box);
    if (on) moving.set(box, { times, next: performance.now() + times[Number(box.dataset.current || 0)] });
    else moving.delete(box);
    const button = box.querySelector('.playbtn');
    if (button) {
      button.textContent = on ? 'Pause' : 'Play';
      button.ariaLabel = `${button.textContent} ${box.querySelector('.name').textContent}`;
    }
    if (moving.size && !clock) clock = setInterval(tick, 40);
    if (!moving.size && clock) clock = clearInterval(clock) ?? 0;
  }
  for (const box of all('.example')) {
    if (!box.querySelector('.playbar')) continue;
    if (!calm.matches) { play(box, true); continue; }
    // A person who asked for less motion sees the middle, because the first picture is often empty. Play goes on from there.
    box.dataset.current = Math.floor(box.dataset.frames / 2);
    paint(box);
  }

  // ---------------------------------------------------------------- the large window of the start page
  const monitor = document.getElementById('monitor');
  if (monitor) {
    const shots = all('.shot', monitor), keys = all('input[name=shot]');
    const fader = document.getElementById('width'), columns = document.getElementById('columncount'), edge = columns.parentElement;
    const widths = monitor.dataset.widths.split(' ').map(Number);
    const cell = () => parseFloat(getComputedStyle(monitor).getPropertyValue('--step')), space = () => parseFloat(getComputedStyle(monitor).paddingLeft);
    let places = widths;

    function show(id) {
      shots.forEach(s => {
        const on = s.id === id;
        s.classList.toggle('on', on);
        s.dataset.current = '0';
        paint(s);
        if (s.dataset.frames) play(s, on && !calm.matches);
        // A person who asked for less motion sees the end of the work.
        if (on && s.dataset.frames && calm.matches) { s.dataset.current = String(s.dataset.frames - 1); paint(s); }
      });
      keys.forEach(k => { k.checked = k.value === id; });
    }
    // The control has one place for every width that the page has room for. When there is room for one, it is not needed.
    function measure() {
      const whole = fader.value === fader.max, before = places[places.length - 1 - fader.value];
      const box = getComputedStyle(monitor.parentElement), room = monitor.parentElement.clientWidth - parseFloat(box.paddingLeft) - parseFloat(box.paddingRight) - 2 * space();
      places = widths.filter(w => w * cell() <= room + 1);
      if (!places.length) places = widths.slice(-1);
      fader.max = places.length - 1;
      fader.value = whole ? fader.max : places.filter(w => w < before).length;
      fader.hidden = edge.hidden = places.length < 2;
      monitor.style.setProperty('--room', places[0]);
      slide();
    }
    const slide = () => {
      const width = places[places.length - 1 - fader.value];
      monitor.style.setProperty('--w', width);
      columns.textContent = fader.ariaValueText = `${width} columns`;
    };

    keys.forEach(k => k.addEventListener('change', () => show(k.value)));
    fader.addEventListener('input', slide);
    // The edge of the window can be taken with the mouse or a finger.
    edge.addEventListener('pointerdown', ev => { ev.preventDefault(); edge.setPointerCapture(ev.pointerId); fader.focus({ preventScroll: true }); });
    edge.addEventListener('pointermove', ev => {
      if (!edge.hasPointerCapture(ev.pointerId)) return;
      const wish = (ev.clientX - monitor.getBoundingClientRect().left - space()) / cell();
      const nearest = places.reduce((best, w) => Math.abs(w - wish) < Math.abs(best - wish) ? w : best);
      fader.value = places.length - 1 - places.indexOf(nearest);
      slide();
    });
    addEventListener('resize', measure);
    measure();
    show(shots[0].id);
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
  // The program that runs the components comes with play.js, and only when somebody wants it. From a disk a browser does not load it.
  const section = document.getElementById('try'), living = document.querySelector('[data-living]');
  if ((section || living) && 'WebAssembly' in window && 'DecompressionStream' in window && location.protocol.startsWith('http')) {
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
      const keys = [], hint = Object.assign(document.createElement('p'), { className: 'said', innerHTML: finger.matches ? 'Touch the picture, then the keys come below it.' : 'Click the picture, then press <kbd>↓</kbd> and <kbd>Enter</kbd>.' });
      const stage = Object.assign(document.createElement('div'), { className: 'stage' });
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
    copyText((button.closest('.codebox') ?? button.closest('.example')).querySelector('pre.source').textContent);
    button.textContent = 'Copied';
    setTimeout(() => { button.textContent = 'Copy'; }, 1400);
  }
  document.addEventListener('click', ev => {
    const button = ev.target.closest('button');
    if (!button) return;
    if (button.matches('.playbtn')) { const box = button.closest('.example'); play(box, !moving.has(box)); }
    if (button.matches('.copybtn')) copy(button);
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
    all, mac, finger, names, theme: () => theme, setTheme, nextTheme, setScheme, copyText, paint, keep, kept, spoken,
    moves: () => moving.size > 0, still: () => [...moving.keys()].forEach(box => play(box, false)),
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
