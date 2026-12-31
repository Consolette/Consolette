// What somebody sees: colors, messages, and the rows as text in the page.

// ---------------------------------------------------------------- colors
const Flags = { 1: 'bold', 2: 'dim', 3: 'italic', 4: 'under', 5: 'blink', 7: 'reverse', 9: 'strike', 53: 'over' };
const Ends = { 22: ['bold', 'dim'], 23: ['italic'], 24: ['under'], 25: ['blink'], 27: ['reverse'], 29: ['strike'], 39: ['front'], 49: ['back'], 55: ['over'] };
const colorOf = n => n < 16 ? `var(--c${n})` : n > 231 ? `rgb(${Array(3).fill(8 + (n - 232) * 10)})` : `rgb(${[36, 6, 1].map(d => Math.floor((n - 16) / d) % 6).map(v => v && v * 40 + 55)})`;

function dress(codes) {
  const numbers = codes.split(/[;:]/).map(Number);
  for (let i = 0; i < numbers.length; i++) {
    const code = numbers[i], tens = Math.floor(code / 10);
    if (code === 0) style = { link: style.link, place: style.place };
    else if (code === 38 || code === 48) {
      const isWhole = numbers[i + 1] === 2;
      style[code === 38 ? 'front' : 'back'] = isWhole ? `rgb(${numbers.slice(i + 2, i + 5)})` : colorOf(numbers[i + 2]);
      i += isWhole ? 4 : 2;
    } else if (Flags[code]) style[Flags[code]] = true;
    else if (Ends[code]) Ends[code].forEach(name => { delete style[name]; });
    else if ([3, 4, 9, 10].includes(tens) && code % 10 < 8) style[tens === 3 || tens === 9 ? 'front' : 'back'] = colorOf(code % 10 + (tens > 4 ? 8 : 0));
  }

  look = lookOf(style);
}

// The colors of the theme as the program writes them. Text in them follows the next theme too, or nobody could read the older one any more.
const ours = {};
const follows = color => { const name = Object.keys(ours).find(name => ours[name] === color); return name ? `var(${name})` : ''; };

function follow(name, color) {
  if (!/^#[0-9a-f]{6}$/i.test(color)) return;
  document.documentElement.style.setProperty(name, color);
  ours[name] = `rgb(${[1, 3, 5].map(i => parseInt(color.substr(i, 2), 16))})`;
  looks.clear();
}

/** The same object for the same style, so parts of a row that look the same are found quickly. Null: only text. */
function lookOf(style) {
  const { bold, dim, italic, under, blink, reverse, strike, over, link, place } = style, key = [style.front, style.back, bold, dim, italic, under, blink, reverse, strike, over, link, place].join('|');
  if (key === '|||||||||||') return null;
  let found = looks.get(key), { front, back } = style;
  if (found) return found;
  if (!back || follows(back)) [front, back] = [front && follows(front) || front, back && follows(back)];
  const behind = reverse ? front || 'var(--text)' : back || '', color = reverse ? back || 'var(--page)' : front || 'var(--text)';
  const drawn = [under && 'underline', over && 'overline', strike && 'line-through'].filter(Boolean).join(' ');
  found = { back: behind, link, place, name: ['run', blink && 'blink', place && `at-${place[0]}`].filter(Boolean).join(' '), css: `color:${dim ? `color-mix(in srgb, ${color} 62%, ${behind || 'var(--page)'})` : color};${behind ? `background:${behind};` : ''}${bold ? 'font-weight:700;' : ''}${italic ? 'font-style:italic;' : ''}${drawn ? `text-decoration-line:${drawn};` : ''}` };
  if (looks.size > 4999) looks.clear();
  looks.set(key, found);
  return found;
}

/** The 16 basic colors are other ones on a light page. */
function paletteFor(page) {
  const [red, green, blue] = [1, 3, 5].map(i => parseInt(page.substr(i, 2), 16)), isLight = red * .3 + green * .59 + blue * .11 > 128;
  document.body.dataset[isLight ? 'light' : 'dark'].split(' ').forEach((color, i) => document.documentElement.style.setProperty(`--c${i}`, color));
}

// ---------------------------------------------------------------- messages of the program
const title = { own: document.title, name: document.title, progress: '' };
function message(text) {
  const [kind, ...parts] = text.split(';'), all = parts.join(';');
  const color = /^#[\da-f]{6}$/i.test(all) ? all : null;
  switch (kind) {
    case '0': case '2':
      title.name = all.slice(0, 200) || title.own; // a program gives the title back with an empty one
      break;
    case '8': {
      const address = parts.slice(1).join(';');
      style = { ...style, link: /^(https?|mailto):/i.test(address) ? address : undefined, place: address.startsWith('at:') ? address.slice(3) : undefined };
      look = lookOf(style);
      break;
    }
    case '9':
      if (parts[0] === '4' && parts.length > 1) title.progress = { 1: `${Number(parts[2]) || 0}% `, 2: '⚠ ', 3: '… ', 4: `${Number(parts[2]) || 0}% ` }[parts[1]] ?? '';
      else notify(all, '');
      break;
    case '10': case '11': case '12':
      if (!color) break;
      follow({ 10: '--text', 11: '--page', 12: '--accent' }[kind], color);
      if (kind === '11') paletteFor(color);
      break;
    case '52':
      try {
        if (parts[1]) copy(new TextDecoder().decode(Uint8Array.from(atob(parts[1]), letter => letter.charCodeAt(0))));
      } catch {
        // It is no text, for example a question for what is in the clipboard.
      }

      break;
    case '777':
      if (parts[0] === 'notify') notify(parts[1] ?? '', parts.slice(2).join(';'));
      else if (parts[0] === 'words') {
        document.documentElement.lang = parts[1];
        learn(parts.slice(2).join(';'));
        makeBar();
      }
      else if (parts[0] === 'colors') parts.slice(1).forEach((color, i) => follow('--theme' + i, color));
      else if (parts[0] === 'secret') page.answer.type = parts[1] === '1' ? 'password' : 'text';
      break;
  }

  document.title = title.progress + title.name;
}

function note(head, text, action, run) {
  const box = document.createElement('div'), leave = () => document.hidden ? document.addEventListener('visibilitychange', leave, { once: true }) : setTimeout(() => box.remove(), action ? 30000 : 8000);
  const add = (kind, words) => { const part = document.createElement(kind); part.textContent = words; box.append(part); return part; };
  if (head) add('b', head);
  if (text) add('span', text);
  if (action) add('button', action).onclick = () => { box.remove(); focusKeys(); run(); }; // some browsers copy only out of a field
  page.notes.append(box);
  if (page.notes.children.length > 5) page.notes.firstChild.remove();
  leave();
}

function notify(head, text) {
  const can = 'Notification' in window && isSecureContext ? Notification.permission : 'denied';
  if (can === 'granted' && document.hidden) {
    try {
      new Notification(head, { body: text });
    } catch {
      // A phone does not let a page do it.
    }
  }

  note(head, text, can === 'default' ? said.desktop : '', () => Notification.requestPermission());
}

/** Only a page that somebody uses may write to the clipboard. Some browsers want a click for it. */
function copy(text) {
  const byHand = () => {
    let done = false;
    const take = e => { e.clipboardData.setData('text/plain', text); e.preventDefault(); e.stopImmediatePropagation(); done = true; };
    document.addEventListener('copy', take, true);
    document.execCommand('copy');
    document.removeEventListener('copy', take, true);
    return done;
  };
  (navigator.clipboard?.writeText(text) ?? Promise.reject(new Error())).catch(() => { if (!byHand()) note(said.ready, '', said.copy, byHand); });
}

// ---------------------------------------------------------------- drawing
const fits = new Map(), Emoji = /^\p{Emoji}$/u, Colored = /^\p{Emoji_Presentation}$/u;
let isPlanned = false, isAtEnd = true, placed = 0;

function plan() {
  if (isPlanned) return;
  isPlanned = true;
  requestAnimationFrame(draw);
}

function draw() {
  isPlanned = false;
  // In the middle of a picture. Nobody waits longer than a moment for its end.
  if (together && performance.now() - together < 200) return plan();
  const selection = getSelection(), marked = selection.isCollapsed ? null : selection.getRangeAt(0);
  for (const row of gone) {
    row.node?.remove();
    fresh.delete(row);
  }

  gone.length = 0;
  if (now.box.hidden) {
    [page.rows.hidden, page.whole.hidden] = [now === whole, now === main];
    view.classList.toggle('full', now === whole);
  }

  view.classList.toggle('clicks', modes.has(1000));
  if (!isSimple) learnSigns();
  const { rows, top } = now;
  let first = rows.length;
  while (first > 0 && rows[first - 1].node?.parentNode !== now.box) first--;
  for (let i = first; i < rows.length; i++) {
    rows[i].node ??= document.createElement('div');
    fresh.add(rows[i]);
  }

  for (const row of fresh) {
    if (!row.node || row.node === pressed || (marked && row.node.parentNode && marked.intersectsNode(row.node))) continue; // marked text stays until the mark is gone
    paint(row);
    fresh.delete(row);
  }

  now.box.append(...rows.slice(first).map(row => row.node));
  const x = Math.min(now.x, columns - 1) * wide, y = (top + now.y) * high;
  page.caret.hidden = !modes.has(25) || !runs;
  page.caret.style.transform = keys.style.transform = `translate(${x}px, ${y}px)`;
  blink();
  if (!isAtEnd) return;
  // A message below takes some rows away. Then the last one with a text stays in sight, and not the empty ones behind it.
  const last = Math.max(top + now.y, rows.findLastIndex(row => row.signs.length));
  view.scrollTop = isSimple ? view.scrollHeight : Math.max(top, last + 1 - view.clientHeight / high) * high;
  placed = view.scrollTop;
}

// The cursor blinks with a clock. As long as something is animated, every answer of the program would wait for one more picture of the browser.
let blinks = 0;
function blink() {
  clearInterval(blinks);
  page.caret.classList.remove('off');
  if (!page.caret.hidden) blinks = setInterval(() => page.caret.classList.toggle('off'), 550);
}

/** How signs of other fonts fit into their columns. They are measured together, because the browser has to lay out the page for it. */
function learnSigns() {
  const strange = new Set();
  for (const row of fresh) {
    for (const sign of row.signs) {
      if ((sign > '~' || sign.length > 1) && !fits.has(sign) && !(isDrawn && Line.test(sign))) strange.add(sign);
    }
  }

  if (!strange.size) return;
  page.probe.replaceChildren(...[...strange].map(sign => { const part = document.createElement('span'); part.textContent = shownAs(sign); return part; }));
  [...strange].forEach((sign, i) => {
    const natural = page.probe.children[i].getBoundingClientRect().width, room = widthOf(sign) * wide;
    fits.set(sign, Math.abs(natural - room) < .02 ? 0 : Math.min(1, room / natural));
  });
  page.probe.replaceChildren();
}

/** Signs such as ✔ and ▶ are text, but a phone shows them as small pictures when nobody says so. */
const shownAs = sign => sign > '\u00ff' && Emoji.test(sign) && !Colored.test(sign) ? sign + '\ufe0e' : sign;

const Line = /^[\u2500-\u259f\u2800-\u28ff]$/;
const edge = column => dots % 1 ? column * wide : Math.round(column * wide * 64) / 64; // some browsers count in 64ths, and what they cut off would add up

/** A part of a row that is exactly as wide as its columns. */
function box(kind, name, text, from, to) {
  const part = document.createElement(kind);
  part.className = name;
  part.style.width = `${edge(to) - edge(from)}px`;
  part.textContent = text;
  return part;
}

/** Simple text has only words and links, and the browser breaks its lines. So nothing of it is new, and read aloud again, in a window of another size. */
function paintSimply(row) {
  const parts = [];
  row.signs.forEach((sign, i) => {
    const link = row.looks[i]?.link;
    if (!i || parts.at(-1).link !== link) parts.push({ link, text: '' });
    parts.at(-1).text += sign;
  });
  row.node.className = 'row';
  row.node.replaceChildren(...parts.map(({ link, text }) => link ? linkTo(link, text) : text));
}

function linkTo(address, text, part = document.createElement('a')) {
  [part.href, part.target, part.rel, part.textContent] = [address, '_blank', 'noopener noreferrer', text];
  return part;
}

function paint(row) {
  if (isSimple) return paintSimply(row);
  const { signs, looks } = row, parts = [];
  for (let i = 0; i < signs.length;) {
    const look = looks[i], first = i, inside = [];
    let text = '', from = i, letters = false;
    // A letter is nearly as wide as a column, but not exactly. So whatever stands behind other text begins where its column begins.
    const close = to => {
      if (text) inside.push(box('span', 'run', text, from, to));
      [text, letters, from] = ['', false, to];
    };
    while (i < signs.length && looks[i] === look) {
      const sign = signs[i], isPlain = sign <= '~' && sign.length < 2, width = signs[i + 1] === '' ? 2 : 1, isLine = !isPlain && isDrawn && Line.test(sign);
      const weak = isLine ? '░▒▓'.indexOf(sign) + 1 : 0, fit = isPlain || isLine ? 0 : fits.get(sign);
      if (isLine && letters || weak || fit) close(i);
      if (weak) {
        while (signs[i] === sign && looks[i] === look) [text, i] = [text + sign, i + 1];
        inside.push(box('span', `run weak${weak}`, text, from, i));
        [text, from] = ['', i];
      } else if (fit) {
        const part = box('span', 'sign', shownAs(sign), i, i += width);
        if (fit < 1) part.style.fontSize = `${fit}em`;
        inside.push(part);
        from = i;
      } else {
        text += sign;
        letters ||= sign !== ' ' && !isLine;
        i += width;
      }
    }

    if (look) {
      if (text) inside.push(text);
      const part = box(look.link ? 'a' : 'span', look.name, '', first, i);
      part.style.cssText += look.css;
      if (look.link) linkTo(look.link, '', part).tabIndex = -1; // Tab is a key of the program
      part.append(...inside);
      parts.push(part);
    } else {
      if (i < signs.length) close(i);
      else if (text) inside.push(text);
      parts.push(...inside);
    }
  }

  row.node.className = row.wraps ? 'row wraps' : 'row';
  row.node.replaceChildren(...parts);
}
