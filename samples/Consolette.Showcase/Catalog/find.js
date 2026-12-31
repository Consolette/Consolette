// The search: Ctrl+K, ⌘K or /. site.js loads this file and search.js, the list of all pages, when somebody reaches for it.
(() => {
  const site = window.consolette;

  // ---------------------------------------------------------------- the order
  const small = new Set('a an the i to do does how can my me our your in on of for with is are it that this and or let user want need show make create add get use from which one some'.split(' '));
  const plain = text => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  // "DatePicker" is "date picker", "yes/no" is "yes no", "c#" and ".net" keep their signs.
  const parts = text => plain(text.replace(/([a-z0-9])([A-Z])/g, '$1 $2')).replace(/[^a-z0-9#+.]+/g, ' ').replace(/([a-z])\./g, '$1 ').replace(/\.(?= |$)/g, ' ').trim().split(' ').filter(Boolean);
  const joined = text => parts(text).join('');
  const stem = word => word.length > 3 ? word.replace(/([^s])s$/, '$1') : word;

  // Letters that are wrong, missing, too many or have changed places. Stops above "most".
  function far(a, b, most) {
    if (Math.abs(a.length - b.length) > most) return most + 1;
    let two = [], one = [...Array(b.length + 1).keys()];
    for (let i = 1; i <= a.length; i++) {
      const row = [i];
      for (let j = 1; j <= b.length; j++) {
        row[j] = Math.min(row[j - 1] + 1, one[j] + 1, one[j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1));
        if (i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) row[j] = Math.min(row[j], two[j - 2] + 1);
      }
      if (Math.min(...row) > most) return most + 1;
      two = one;
      one = row;
    }
    return one[b.length];
  }

  const weight = { component: 60, page: 50, action: 45, theme: 40, example: 20, looks: 15, option: 10, name: 8, look: 0 };
  const isDetail = e => e.kind === 'option' || e.kind === 'name';
  let index = [], covers = {}, byAddress = new Map();

  function word(w, e) {
    const s = stem(w), same = x => x === w || stem(x) === s, starts = x => w.length > 1 && x.startsWith(w);
    if (e.words.some(same)) return 100;
    if (e.words.some(starts)) return 80;
    if (e.also.some(a => a.words.some(same))) return 70;
    if (w.length > 2 && e.also.some(a => a.words.some(starts))) return 50;
    if (e.rest.some(same)) return 30;
    return w.length > 2 && e.rest.some(starts) ? 20 : 0;
  }
  function near(w, e) {
    const slips = w.length < 4 ? 0 : w.length < 8 ? 1 : 2;
    const close = x => slips > 0 && x.length > 3 && x[0] === w[0] && far(w, x, slips) <= slips;
    if (close(e.whole) || close(stem(e.whole))) return 60;
    if (e.words.some(close)) return 45;
    return e.also.some(a => a.words.some(close) || close(a.whole)) ? 35 : 0;
  }
  function score(e, words, whole, text, loose) {
    const said = text.replaceAll(' ', '');
    let points = 0, hit = 0, why = '';
    for (const w of words) {
      const p = word(w, e) || (loose ? near(w, e) : 0);
      if (p) hit++;
      points += p;
    }
    points /= words.length;
    const all = (value, name = '') => { points = Math.max(points, value); hit = words.length; why = name; };
    const at = e.also.findIndex(a => a.whole === whole || a.whole === stem(whole) || stem(a.whole) === whole);
    const begun = whole.length > 2 ? e.also.find(a => a.whole.startsWith(whole)) : null;
    // "let the user pick one of many" has "pick one" in it.
    const phrase = e.also.find(a => a.words.length > 1 && ` ${text} `.includes(` ${a.words.join(' ')} `));
    if (e.whole === whole || stem(e.whole) === stem(whole)) all(e.kind === 'example' ? 105 : isDetail(e) ? 160 : 400);
    else if (e.kind === 'look' && e.last === words.at(-1)) points += 25;
    else if (at >= 0) all(e.kind === 'name' ? 100 : 300 - at * 4, e.also[at].text);
    else if (e.own === said) all(130); // "OnClick" and "maxrows" are names of options
    else if (whole.length > 2 && e.whole.startsWith(whole)) all(150);
    else if (begun) all(110, begun.text);
    if (phrase && points < 150) all(150, phrase.text);
    return { e, hit, why, score: points + weight[e.kind] };
  }
  function find(query) {
    const typed = parts(query), words = typed.filter(w => !small.has(w)), use = words.length ? words : typed, whole = use.join('');
    if (!use.length) return { hits: [], closest: false };
    const order = found => found.sort((a, b) => b.score - a.score || a.e.title.length - b.e.title.length || a.e.title.localeCompare(b.e.title));
    // First without typing errors, and every word has to fit.
    const strict = index.map(e => score(e, use, whole, typed.join(' '), false)).filter(f => f.hit === use.length);
    if (strict.some(f => f.score >= 110 && !isDetail(f.e))) return { hits: order(strict), closest: false };
    // Else typing errors are fine, and a word may be missing. But an option or a name has to fit: there are thousands of them.
    const close = index.filter(e => !isDetail(e)).map(e => score(e, use, whole, typed.join(' '), true)).filter(f => f.hit), details = strict.filter(f => isDetail(f.e));
    for (const f of close) if (f.hit === use.length) f.score += 30;
    return { hits: order([...order(close).slice(0, 6), ...details]), closest: close.length > 0 && !details.length };
  }

  // ---------------------------------------------------------------- what can be found
  const page = location.pathname.split('/').pop() || 'index.html';
  const install = 'dotnet add package Consolette';
  const say = text => { live.textContent = text; };
  const actions = [
    ['Next theme', 'Other colors for all pictures', ['change theme', 'theme', 'colors'], () => { site.nextTheme(1); say(site.theme()); }],
    ['Light or dark page', 'Changes the page, not the pictures', ['dark mode', 'light mode', 'night', 'dark', 'light'], () => site.setScheme()],
    ['Page like the system', 'Light or dark, as your system says', ['system', 'auto', 'reset'], () => site.setScheme('')],
    ['Copy the install line', 'dotnet add package Consolette', ['install', 'nuget', 'package', 'add to project'], () => site.copyText(install).then(() => say('Copied'))],
    ['Copy the link to this page', '', ['share', 'url', 'address'], () => site.copyText(location.href).then(() => say('Copied'))],
    ['Open GitHub', 'Source, questions and releases', ['source', 'issues', 'license', 'repository', 'releases', 'bug'], null, 'https://github.com/Consolette/Consolette'],
  ];
  const wishes = [
    ['Table', 'Show rows and columns'], ['Select', 'Let somebody choose'], ['Progress', 'Show how far the work is'], ['LineChart', 'Draw numbers over time'], ['Form', 'Ask several questions'], ['Dialog', 'Wait for a decision'],
  ];

  window.searchPages = (list, pictures, options, lists) => {
    covers = pictures;
    index = list.map(([kind, title, address, group, text, also = [], similar = []]) =>
      ({ kind: kind === 'example' && group === 'Themes' && site.names.includes(title) ? 'theme' : kind, title, address, group, text, similar, also }));
    for (const [title, text, also, run, address = ''] of actions) index.push({ kind: 'action', title, address, group: '', text, similar: [], also, run });
    // "TableStyle" and "TableStyle.Zebra": every class and all of its options. The address says the same. A component has a page already.
    const add = (title, address, own) => index.push({ kind: 'option', title, address, own: own && joined(own), group: '', text: '', similar: [], also: [] });
    const pages = new Set(['UI', ...index.filter(e => e.kind === 'component').map(e => e.title)]);
    for (const [file, classes] of Object.entries(options)) for (const [type, all] of Object.entries(classes)) {
      const name = type.split('<')[0];
      if (!pages.has(name)) add(name, `${file}#type-${site.slug(type)}`);
      for (const option of all.split(' ')) add(`${name}.${option}`, `${file}#option-${site.slug(name)}-${site.slug(option)}`, option);
    }
    // Names of emojis, tags, formats, keys and languages.
    for (const [address, page, all] of lists) for (const line of all.split('\n')) {
      const [title, picture, about] = line.split('\t');
      index.push({ kind: 'name', title, address: `${address}-${site.slug(title)}`, group: '', text: picture ? `${picture} ${page}` : page, similar: [], also: about ? [about] : [] });
    }
    for (const e of index) {
      e.whole = joined(e.title);
      e.words = parts(e.title);
      e.last = e.words.at(-1);
      e.also = e.also.map(text => ({ text, whole: joined(text), words: parts(text) }));
      e.rest = parts(`${e.group} ${e.text}`);
    }
    byAddress = new Map(index.filter(e => e.address).map(e => [e.address, e]));
  };
  const component = name => index.find(e => e.kind === 'component' && e.title === name);

  // ---------------------------------------------------------------- the dialog
  const make = (tag, values = {}, ...inside) => {
    const e = Object.assign(document.createElement(tag), values);
    e.append(...inside);
    return e;
  };
  const field = make('input', { type: 'search', placeholder: 'Component, option or theme', autocomplete: 'off', autocapitalize: 'none', spellcheck: false, enterKeyHint: 'go', role: 'combobox', ariaExpanded: 'true', ariaAutoComplete: 'list', ariaLabel: 'Find a component' });
  field.setAttribute('autocorrect', 'off');
  field.setAttribute('aria-controls', 'finder-hits');
  const hits = make('div', { className: 'hits', id: 'finder-hits', role: 'listbox', ariaLabel: 'Results' });
  const look = make('div', { className: 'look' });
  const live = make('p', { className: 'quiet', role: 'status' });
  const close = make('button', { type: 'button', className: 'close', textContent: 'Close', onclick: () => dialog.close() });
  const hints = make('div', { className: 'hints', ariaHidden: 'true' });
  hints.innerHTML = `<span><kbd>↑</kbd> <kbd>↓</kbd> choose</span><span><kbd>Enter</kbd> open</span><span><kbd>${site.mac ? '⌘' : 'Ctrl'}</kbd> <kbd>Enter</kbd> in a new tab</span><span><kbd>Esc</kbd> close</span>`;
  const glass = document.querySelector('#search .icon').cloneNode(true);
  const dialog = make('dialog', { className: 'finder', ariaLabel: 'Find a component' }, make('div', { className: 'ask' }, glass, field, close), make('div', { className: 'both' }, hits, look), hints, live);
  dialog.setAttribute('closedby', 'any');
  document.body.append(dialog);

  let rows = [], chosen = -1, later = 0, listed = null; // listed: the component whose similar ones are in the list already

  // The letters that were typed are marked in the title.
  function marked(title, words) {
    const text = plain(title), b = make('b');
    if (text.length !== title.length) return make('b', { textContent: title });
    const on = new Array(title.length).fill(false);
    for (const w of words) for (let at = text.indexOf(w); w.length > 0 && at >= 0; at = text.indexOf(w, at + w.length)) on.fill(true, at, at + w.length);
    for (let i = 0; i < title.length;) {
      let end = i;
      while (end < title.length && on[end] === on[i]) end++;
      b.append(on[i] ? make('mark', { textContent: title.slice(i, end) }) : title.slice(i, end));
      i = end;
    }
    return b;
  }

  function row(e, words = [], note = '') {
    const about = note || (e.kind === 'example' || e.kind === 'look' || e.kind === 'looks' ? [e.group, e.text].filter(Boolean).join(' · ') : e.kind === 'theme' ? 'Theme' : e.kind === 'option' ? byAddress.get(e.address.split('#')[0])?.title : e.text);
    const a = make('a', { role: 'option', id: 'finder-' + rows.length, tabIndex: -1, ariaSelected: 'false', className: ['component', 'look', 'looks', 'option', 'name'].includes(e.kind) ? 'mono' : '' }, marked(e.title, words), make('span', { textContent: about }));
    a.href = e.address || '#';
    a.entry = e;
    rows.push(a);
    return a;
  }
  function group(title, entries) {
    if (entries.length) hits.append(make('h3', { role: 'presentation', textContent: title }), ...entries);
  }

  const groups = [['Components', ['component'], 6], ['Examples', ['example'], 5], ['Options', ['option'], 5], ['Names', ['name'], 5], ['Looks', ['looks', 'look'], 4], ['Pages', ['page'], 4], ['Themes', ['theme'], 4], ['Actions', ['action'], 3]];

  function opened() {
    try { return JSON.parse(site.kept('consolette-opened') ?? '[]').map(a => byAddress.get(a)).filter(Boolean); } catch { return []; }
  }
  function remember(e) {
    if (e.address && e.kind !== 'action') site.keep('consolette-opened', JSON.stringify([e.address, ...opened().map(o => o.address).filter(a => a !== e.address)].slice(0, 4)));
  }
  const similarTo = e => e.similar.map(([name, when]) => [component(name), when]).filter(([other]) => other);

  function start() {
    const here = index.find(e => e.kind === 'component' && e.address === page), last = opened().filter(e => e.address !== page);
    listed = here;
    if (here) group(`Similar to ${here.title}`, similarTo(here).map(([e, when]) => row(e, [], when)));
    group('Last opened', last.map(e => row(e)));
    if (!here) group('I want to …', wishes.map(([name, wish]) => [component(name), wish]).filter(([e]) => e).map(([e, wish]) => row(e, [], wish)));
    group('Pages', index.filter(e => e.kind === 'page' && e.address !== page).slice(0, 6).map(e => row(e)));
    group('Actions', index.filter(e => e.kind === 'action').map(e => row(e)));
  }

  function search() {
    const query = field.value.trim();
    rows = [];
    listed = null;
    hits.replaceChildren();
    clearTimeout(later);
    if (!query) {
      start();
      live.textContent = '';
    } else {
      const { hits: found, closest } = find(query), words = parts(query).filter(w => !small.has(w)), looksOf = new Set();
      const shown = groups.map(([title, kinds, most]) => [title, found.filter(f => {
        if (!kinds.includes(f.e.kind)) return false;
        // One line for all looks of a component is enough, unless one of them was meant.
        if (f.e.kind !== 'looks') return true;
        if (looksOf.has(f.e.group)) return false;
        looksOf.add(f.e.group);
        return true;
      }).slice(0, most)]).filter(([, list]) => list.length).sort((a, b) => b[1][0].score - a[1][0].score);
      if (closest) hits.append(make('p', { className: 'none', textContent: `Nothing is called “${query}”. The closest:` }));
      for (const [title, list] of shown) group(title, list.map(f => row(f.e, closest ? [] : words, f.why && f.e.kind !== 'action' ? `${f.why} · ${f.e.text}` : '')));
      const best = found[0]?.e, seen = new Set(rows.map(r => r.entry));
      if (best?.kind === 'component') listed = best;
      if (listed) group(`Similar to ${best.title}`, similarTo(best).filter(([e]) => !seen.has(e)).slice(0, 4).map(([e, when]) => row(e, [], when)));
      if (!found.length) {
        hits.append(make('p', { className: 'none', textContent: `Nothing found for “${query}”.` }));
        start();
      }
      later = setTimeout(() => { live.textContent = found.length ? `${rows.length} results. First: ${rows[0].entry.title}, ${rows[0].entry.kind}.` : 'Nothing found.'; }, 500);
    }
    hits.scrollTop = 0;
    field.removeAttribute('aria-activedescendant');
    choose(rows.length ? 0 : -1, false);
  }

  function choose(at, aloud = true) {
    rows[chosen]?.setAttribute('aria-selected', 'false');
    chosen = at;
    const a = rows[at];
    if (!a) { look.replaceChildren(); return; }
    a.setAttribute('aria-selected', 'true');
    // Only the list moves. The heading above the first row stays in sight.
    if (aloud) {
      field.setAttribute('aria-activedescendant', a.id);
      const place = a.getBoundingClientRect(), room = hits.getBoundingClientRect();
      if (at === 0) hits.scrollTop = 0;
      else if (place.top < room.top + 30) hits.scrollTop += place.top - room.top - 30;
      else if (place.bottom > room.bottom - 12) hits.scrollTop += place.bottom - room.bottom + 12;
    }
    preview(a.entry);
  }

  // The picture of the component and what is similar to it.
  function preview(e) {
    const file = e.address.split('#')[0], of = index.find(o => o.kind === 'component' && o.address === file);
    look.innerHTML = e.kind === 'theme' || e.kind === 'action' ? '' : covers[file] ?? '';
    look.append(make('h3', { textContent: e.title }), make('p', { textContent: e.kind === 'theme' ? 'Takes this theme for all pictures.' : [of && of !== e ? `In ${of.title}.` : '', e.text].filter(Boolean).join(' ') }));
    const others = of && of !== listed ? similarTo(of) : [];
    if (others.length) look.append(make('h4', { textContent: 'Similar' }), make('ul', {}, ...others.map(([o, when]) => make('li', {}, make('a', { href: o.address, textContent: o.title, entry: o }), when))));
    look.scrollTop = 0;
    site.paint(look);
  }

  function open(e, aside) {
    if (aside && e.address) { remember(e); window.open(e.address, '_blank', 'noopener'); return; }
    if (e.kind === 'theme') { site.setTheme(e.title); say(`Theme ${e.title}`); return; }
    if (e.run) { e.run(); return; }
    remember(e);
    const [file, hash] = e.address.split('#');
    if (file !== page) { location.href = e.address; return; }
    dialog.close();
    if (hash) location.hash = hash; else scrollTo(0, 0);
    // The keyboard goes on from the place that was found.
    const to = (hash && document.getElementById(hash)) || document.querySelector('h1');
    if (to) { to.tabIndex = -1; to.focus({ preventScroll: true }); }
  }

  field.addEventListener('input', search);
  dialog.addEventListener('keydown', ev => {
    if (ev.isComposing || ev.keyCode === 229) return;
    const step = { ArrowDown: 1, ArrowUp: -1, PageDown: 5, PageUp: -5 }[ev.key];
    if (step && rows.length) {
      ev.preventDefault();
      const next = chosen + step;
      choose(Math.abs(step) === 1 ? (next + rows.length) % rows.length : Math.max(0, Math.min(rows.length - 1, next)));
    } else if (ev.key === 'Enter' && ev.target === field) {
      ev.preventDefault();
      if (rows[chosen]) open(rows[chosen].entry, ev.ctrlKey || ev.metaKey);
    }
  });
  dialog.addEventListener('click', ev => {
    const a = ev.target.closest('a');
    if (a?.entry && !ev.ctrlKey && !ev.metaKey && !ev.shiftKey) { ev.preventDefault(); open(a.entry); }
    // Older browsers do not know closedby. A click beside the box has the dialog itself as its target.
    if (ev.target === dialog) {
      const box = dialog.getBoundingClientRect();
      if (ev.clientX < box.left || ev.clientX > box.right || ev.clientY < box.top || ev.clientY > box.bottom) dialog.close();
    }
  });
  // Only a mouse that moves chooses. A list that moves below a still mouse changes nothing.
  hits.addEventListener('pointermove', ev => {
    const at = rows.indexOf(ev.target.closest('a'));
    if (at >= 0 && at !== chosen) { choose(at, false); field.setAttribute('aria-activedescendant', rows[at].id); }
  });

  // The page behind the dialog stands still and does not become wider when its scrollbar goes.
  const root = document.documentElement, view = window.visualViewport;
  const fit = () => { dialog.style.height = view && matchMedia('(max-width: 860px)').matches ? `${view.height}px` : ''; };
  dialog.addEventListener('close', () => {
    root.style.overflow = root.style.paddingRight = '';
    view?.removeEventListener('resize', fit);
  });

  site.find = query => find(query).hits.map(f => f.e.title);
  site.toggle = () => {
    if (dialog.open) { dialog.close(); return; }
    if (document.querySelector('dialog[open]')) return;
    const bar = innerWidth - root.clientWidth;
    root.style.overflow = 'hidden';
    if (bar > 0) root.style.paddingRight = `${bar}px`;
    dialog.showModal();
    fit();
    view?.addEventListener('resize', fit);
    search();
    field.focus();
    field.select();
  };
})();
