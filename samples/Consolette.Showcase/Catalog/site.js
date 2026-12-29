// No library, no request to another server. The page also works without this script, with the first theme.
(() => {
  const all = (selector, root = document) => [...root.querySelectorAll(selector)];
  const slug = name => name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  const calm = matchMedia('(prefers-reduced-motion: reduce)');

  // ---------------------------------------------------------------- themes
  // Every theme is a small file with the colors. The old file leaves when the new one is ready, so nothing flickers.
  const pick = document.getElementById('themepick');
  const names = pick ? [...pick.options].map(o => o.value) : [];
  let theme = names[0], wanted = 0;

  function link(name) {
    return `themes/${slug(name)}.css`;
  }

  function setTheme(name, keep = true) {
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
    document.documentElement.dataset.theme = name;
    pick.value = name;
    all('input[name=pad]').forEach(p => { p.checked = p.value === name; });
    const label = document.getElementById('padname');
    if (label) label.textContent = name;
    all('[data-use]').forEach(b => { b.setAttribute('aria-pressed', b.dataset.use === name); b.textContent = b.dataset.use === name ? 'In use' : 'Use ' + b.dataset.use; });
    all('.example, .thumb, .text, .stage, main').forEach(paint);
    if (keep) try { localStorage.setItem('consolette-theme', name); } catch { }
  }

  if (pick) {
    let saved = null;
    try { saved = localStorage.getItem('consolette-theme'); } catch { }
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

  // ---------------------------------------------------------------- pictures
  // Shows one frame, and the drawing for the theme when a theme has other characters than the rest.
  function paint(box) {
    const frame = box.dataset.current || '0';
    for (const el of box.children) (el.matches('.screen') ? [...el.children] : [el]).forEach(combo => {
      if (!combo.matches('.theme-combo') || box.matches('.thumb') && combo.dataset.theme === '*') return;
      const fits = combo.dataset.theme === '*' || box.dataset.fixedTheme || combo.dataset.theme.split(' ').includes(theme.replaceAll(' ', '-'));
      combo.hidden = !fits || !box.matches('.thumb') && combo.dataset.frame !== frame;
    });
    const number = box.querySelector(':scope .frameno');
    if (number) number.textContent = `${Number(frame) + 1}/${box.dataset.frames}`;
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
    if (button) button.textContent = on ? 'Pause' : 'Play';
    if (moving.size && !clock) clock = setInterval(tick, 40);
    if (!moving.size && clock) clock = clearInterval(clock) ?? 0;
  }
  for (const box of all('.example')) {
    const bar = box.querySelector('.playbar');
    if (!bar) continue;
    Object.assign(box.dataset, { frames: bar.dataset.frames, times: bar.dataset.times });
    if (!calm.matches) { play(box, true); continue; }
    // A person who asked for less motion sees the middle, because the first picture is often empty. Play goes on from there.
    box.dataset.current = Math.floor(bar.dataset.frames / 2);
    paint(box);
  }

  // ---------------------------------------------------------------- the large picture of the start page
  const monitor = document.getElementById('monitor');
  if (monitor) {
    const shots = all('.shot', monitor), keys = all('input[name=shot]'), turn = document.getElementById('turn');
    const fader = document.getElementById('width'), columns = document.getElementById('columncount');
    const widths = monitor.dataset.widths.split(' ').map(Number);
    let timer = 0, places = widths;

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
    function change(on) {
      timer = clearTimeout(timer) ?? 0;
      if (on) timer = setTimeout(next, stays());
      turn.setAttribute('aria-pressed', on);
      turn.textContent = on ? 'Stop changing' : 'Change by itself';
    }
    // A picture stays for some seconds, and a film until its end.
    const shown = () => shots.findIndex(s => s.matches('.on'));
    const stays = () => Math.max(6500, shots[shown()].dataset.times && !calm.matches ? timesOf(shots[shown()]).reduce((all, time) => all + time) : 0);
    function next() {
      if (seen(monitor) && !document.hidden) show(shots[(shown() + 1) % shots.length].id);
      timer = setTimeout(next, stays());
    }
    // The control has one place for every width that the page has room for. A small phone has room for one, and needs no control.
    function measure() {
      const whole = fader.value === fader.max, before = places[places.length - 1 - fader.value];
      monitor.style.removeProperty('--w');
      const one = document.createElement('span');
      one.textContent = '0'.repeat(50);
      one.style.position = 'absolute';
      monitor.append(one);
      const room = monitor.clientWidth - 2 * parseFloat(getComputedStyle(monitor).paddingLeft), fit = Math.floor((room + 1) / (one.getBoundingClientRect().width / 50));
      one.remove();
      places = widths.filter(w => w <= fit);
      if (!places.length) places = widths.slice(-1);
      fader.max = places.length - 1;
      fader.value = whole ? fader.max : places.filter(w => w < before).length;
      fader.parentElement.hidden = places.length < 2;
      slide();
    }
    const slide = () => {
      const width = places[places.length - 1 - fader.value];
      // The right end is the whole page, all other places are exactly as wide as their columns.
      if (width === places[0]) monitor.style.removeProperty('--w'); else monitor.style.setProperty('--w', width);
      columns.textContent = `${width} columns`;
    };

    keys.forEach(k => k.addEventListener('change', () => { change(false); show(k.value); }));
    turn.addEventListener('click', () => change(!timer));
    fader.addEventListener('input', () => { change(false); slide(); });
    monitor.addEventListener('click', () => change(false));
    addEventListener('resize', measure);
    measure();
    show(shots[0].id);
    change(!calm.matches);
  }

  // ---------------------------------------------------------------- the menu
  // The menu is a list on a wide page and closed on a narrow one.
  const menu = document.querySelector('.menu'), narrow = matchMedia('(max-width: 860px)');
  const fold = () => { menu.open = !narrow.matches; };
  if (menu) { fold(); narrow.addEventListener('change', fold); }
  // Only the menu may move here: scrollIntoView would also move the page away from the part in its address.
  const here = menu?.querySelector('[aria-current]');
  if (here && !narrow.matches) menu.scrollTop = here.offsetTop - menu.clientHeight / 2;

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
    playable.forEach(link => link.addEventListener('click', () => { if (narrow.matches) menu.open = false; }));
    starter?.addEventListener('click', () => { history.replaceState(null, '', '#try'); begin(true); });
    addEventListener('hashchange', () => { if (wanted()) begin(false); });
    if (wanted()) begin(false);

    // The living example: the first key or click brings the program, the keys that come before it is there are kept.
    if (living) {
      const keys = [], hint = Object.assign(document.createElement('p'), { className: 'said', innerHTML: matchMedia('(hover: none) and (pointer: coarse)').matches ? 'Touch the picture, then the keys come below it.' : 'Click the picture, then press <kbd>↓</kbd> and <kbd>Enter</kbd>.' });
      const stage = Object.assign(document.createElement('div'), { className: 'stage' });
      living.before(stage);
      stage.append(living, hint);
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
    for (const link of all('[data-play]')) link.hidden = !words.every(w => `${link.dataset.play} ${link.dataset.blurb}`.toLowerCase().includes(w));
    for (const group of all('.menu nav div')) if (group.querySelector('[data-play]')) group.hidden = !group.querySelector('[data-play]:not([hidden])');
  });
  filter?.addEventListener('keydown', ev => {
    const first = document.querySelector('[data-play]:not([hidden])');
    if (ev.key === 'Enter' && first) first.click();
  });

  // ---------------------------------------------------------------- buttons
  async function copy(button) {
    const code = button.parentElement.querySelector('pre').textContent;
    try {
      await navigator.clipboard.writeText(code);
    } catch {
      const area = Object.assign(document.createElement('textarea'), { value: code });
      document.body.append(area);
      area.select();
      document.execCommand('copy');
      area.remove();
    }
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

  // ---------------------------------------------------------------- search
  // The list of all pages comes with the first use, as a script, so it also works from a disk.
  const field = document.getElementById('search'), found = document.getElementById('found');
  let pages = null, asked = false, chosen = -1;
  window.searchPages = list => { pages = list; search(); };

  function search() {
    const words = field.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
    chosen = -1;
    field.removeAttribute('aria-activedescendant');
    if (!words.length || !pages) { close(); return; }
    const hits = [];
    for (const [title, address, kind, text] of pages) {
      const name = title.toLowerCase(), rest = `${name} ${kind} ${text}`.toLowerCase();
      if (!words.every(w => rest.includes(w))) continue;
      // Pages first, then examples, then single looks such as "TableStyles.Rounded".
      const place = !address.includes('#') ? 0 : title.includes('.') ? 4 : 2;
      hits.push([place + (name.startsWith(words[0]) ? 0 : words.every(w => name.includes(w)) ? .5 : 2.5), title, address, kind, text]);
    }
    hits.sort((a, b) => a[0] - b[0]);
    found.replaceChildren(...hits.slice(0, 12).map(([, title, address, kind, text], i) => {
      const a = Object.assign(document.createElement('a'), { href: address, id: 'hit' + i, tabIndex: -1, textContent: title });
      a.role = 'option';
      a.append(Object.assign(document.createElement('small'), { textContent: text ? `${kind}: ${text}` : kind }));
      return a;
    }));
    if (!hits.length) found.append(Object.assign(document.createElement('p'), { textContent: `Nothing found for “${field.value.trim()}”. Try the name of a component, for example table.` }));
    found.hidden = false;
    field.setAttribute('aria-expanded', 'true');
  }
  function close() {
    found.hidden = true;
    field.setAttribute('aria-expanded', 'false');
  }
  function choose(step) {
    const hits = all('a', found);
    if (!hits.length) return;
    chosen = (chosen + step + hits.length) % hits.length;
    hits.forEach((h, i) => h.setAttribute('aria-selected', i === chosen));
    hits[chosen].scrollIntoView({ block: 'nearest' });
    field.setAttribute('aria-activedescendant', hits[chosen].id);
  }
  if (field) {
    field.addEventListener('focus', () => {
      if (asked) { if (field.value) search(); return; }
      asked = true;
      document.head.append(Object.assign(document.createElement('script'), { src: 'search.js' }));
    });
    field.addEventListener('input', search);
    field.addEventListener('keydown', ev => {
      if (ev.key === 'ArrowDown' || ev.key === 'ArrowUp') { ev.preventDefault(); choose(ev.key === 'ArrowDown' ? 1 : -1); }
      else if (ev.key === 'Enter') { const hit = all('a', found)[Math.max(0, chosen)]; if (hit && !found.hidden) { ev.preventDefault(); hit.click(); close(); } }
      else if (ev.key === 'Escape') { close(); field.blur(); }
    });
    document.addEventListener('click', ev => { if (!ev.target.closest('.find')) close(); else if (ev.target.closest('#found a')) close(); });
    document.addEventListener('focusin', ev => { if (!ev.target.closest('.find')) close(); });
  }

  // ---------------------------------------------------------------- keys
  document.addEventListener('keydown', ev => {
    if (ev.ctrlKey || ev.metaKey || ev.altKey || ev.target.closest('input:not([type=radio], [type=range]), select, textarea')) return;
    if (ev.key === '/' && field) { ev.preventDefault(); field.focus({ preventScroll: true }); field.select(); }
    if (ev.key.toLowerCase() === 't' && names.length) setTheme(names[(names.indexOf(theme) + (ev.shiftKey ? names.length - 1 : 1)) % names.length]);
  });
})();
