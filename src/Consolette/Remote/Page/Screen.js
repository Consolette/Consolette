// The terminal without its looks: the rows in memory, and the codes that change them.

// ---------------------------------------------------------------- the picture in memory
const MostRows = 3000; // so many rows can be scrolled back
class Row { signs = []; looks = []; wraps = false; node = null; }
class Screen {
  rows = []; x = 0; y = 0; kept = [0, 0];
  constructor(box) { this.box = box; }
  get top() { return Math.max(0, this.rows.length - lines); } // the first row that is not scrolled away
  get row() { return this.rows[this.top + this.y]; }
}

let columns = 0, lines = 0, look = null, style = {}, joins = false, together = 0;
const main = new Screen(page.rows), whole = new Screen(page.whole), fresh = new Set(), gone = [], modes = new Set([25]), looks = new Map(), widths = new Map();
let now = main;
const clusters = new Intl.Segmenter(), wides = document.body.dataset.wide.split(' ').map(part => part.split('+').map(digits => parseInt(digits, 16)));

/** These rows are gone for good. One that was never drawn is gone at once: a page in the background draws nothing for hours. */
function drop(rows) {
  for (const row of rows) {
    if (row.node) gone.push(row);
    else fresh.delete(row);
  }
}

/** So many columns a sign has, by the same rules as in the library. */
function widthOf(sign) {
  let width = widths.get(sign);
  if (width !== undefined) return width;
  const letters = [...sign], codes = letters.map(letter => letter.codePointAt(0));
  width = letters.reduce((sum, letter, i) => sum + (/[\p{Mn}\p{Me}\p{Cf}\u1160-\u11ff]/u.test(letter) ? 0 : wides.some(([first, count]) => codes[i] >= first && codes[i] < first + count) ? 2 : 1), 0);
  // One picture made of several emoji takes two columns.
  if (codes.length > 1 && codes.some(code => code === 0xfe0f || code === 0x20e3 || (code >= 0x1f1e6 && code <= 0x1f1ff) || (code >= 0x1f3fb && code <= 0x1f3ff)
    || (code >= 0xe0020 && code <= 0xe007f) || (code === 0x200d && codes[0] >= 0x2000))) width = 2;
  if (widths.size > 9999) widths.clear();
  widths.set(sign, width);
  return width;
}

function put(sign, width) {
  if (!width || width > columns) return;
  if (now.x + width > columns) {
    // The next sign goes into the next row only when it comes, so a full row does not make an empty one.
    now.row.wraps = true;
    fresh.add(now.row);
    now.x = 0;
    down();
  }

  const { row, x } = now, { signs, looks } = row;
  for (let i = signs.length; i < x; i++) [signs[i], looks[i]] = [' ', null];
  if (signs[x] === '') signs[x - 1] = ' '; // half of a wide sign is nothing
  if (signs[x + width] === '') signs[x + width] = ' ';
  [signs[x], looks[x]] = [sign, look];
  if (width === 2) [signs[x + 1], looks[x + 1]] = ['', look];
  now.x += width;
  fresh.add(row);
}

function print(text) {
  if (/^[ -~]+$/.test(text)) {
    for (const sign of text) put(sign, 1);
  } else {
    // An accent or the rest of an emoji can come in the next message. Then the sign before it is written once more, as a whole.
    if (joins && text[0] > '\u02ff') {
      now.x -= now.row.signs[now.x - 1] === '' ? 2 : 1;
      text = now.row.signs[now.x] + text;
    }

    for (const { segment } of clusters.segment(text)) put(segment, widthOf(segment));
  }

  joins = now.x > 0;
}

function down() {
  if (now.y < lines - 1) {
    now.y++;
    return;
  }

  now.rows.push(new Row());
  if (now === whole) drop(now.rows.splice(0, 1));
  else if (now.rows.length > lines + MostRows + 100) drop(now.rows.splice(0, 100));
}

function erase(row, from, to) {
  const { signs, looks } = row, filled = look?.back ? lookOf({ back: style.back }) : null;
  if (signs[from] === '') signs[from - 1] = ' ';
  if (signs[to] === '') signs[to] = ' ';
  if (!filled && to >= signs.length) signs.length = looks.length = Math.min(from, signs.length);
  else {
    for (let i = signs.length; i < from; i++) [signs[i], looks[i]] = [' ', null];
    for (let i = from; i < to; i++) [signs[i], looks[i]] = [' ', filled];
  }

  if (to >= columns) row.wraps = false;
  fresh.add(row);
}

function go(x, y) {
  now.x = Math.max(0, Math.min(columns - 1, x));
  now.y = Math.max(0, Math.min(lines - 1, y));
}

function showWhole(yes) {
  if (yes === (now === whole)) return;
  now = yes ? whole : main;
  if (!yes) return;
  drop(whole.rows);
  whole.rows = Array.from({ length: lines }, () => new Row());
  whole.x = whole.y = 0;
}

/** Another size of the window. In the text of the program a long row takes more rows in a narrower window, as in every terminal. */
function resize(newColumns, newLines) {
  for (const screen of [main, whole]) {
    let at = screen.top + screen.y;
    if (screen === main && newColumns !== columns && columns) at = reflow(newColumns, at);
    const { rows } = screen;
    while (rows.length > newLines && (screen === whole || (at < rows.length - 1 && (!rows.at(-1).signs.length || at < rows.length - newLines)))) drop([rows.pop()]);
    while (rows.length < newLines) rows.push(new Row());
    screen.y = Math.max(0, Math.min(newLines - 1, at - rows.length + newLines));
    screen.x = Math.min(screen.x, newColumns);
  }

  [columns, lines, joins] = [newColumns, newLines, false];
}

function reflow(newColumns, cursor) {
  const old = main.rows, rows = [];
  let at = 0;
  for (let i = 0; i < old.length;) {
    // One line of the program, which only the edge of the window has cut. Empty signs at its end are nothing.
    let signs = [], looks = [], place = -1, wraps;
    do {
      if (i === cursor) place = signs.length + main.x;
      signs = signs.concat(old[i].signs);
      looks = looks.concat(old[i].looks);
      ({ wraps } = old[i++]);
    } while (wraps && i < old.length);
    while (signs.length && signs.at(-1) === ' ' && !looks.at(-1)) signs.pop();
    for (let start = 0, isFirst = true; isFirst || start < signs.length || start <= place; isFirst = false) {
      let end = start + newColumns;
      if (signs[end] === '') end--; // a wide sign stays whole
      const row = new Row();
      [row.signs, row.looks, row.wraps] = [signs.slice(start, end), looks.slice(start, Math.min(end, signs.length)), end < signs.length || end <= place];
      if (place >= start && place < end) [at, main.x] = [rows.length, place - start];
      rows.push(row);
      start = Math.max(end, start + 1);
    }
  }

  drop(old);
  main.rows = rows;
  for (const row of rows) fresh.add(row);
  return at;
}

// ---------------------------------------------------------------- the codes of the program
const Code = /\x1b\[([<=>?]?)([\d;:]*)[ -/]*([@-~])/y, Message = /\x1b([\]P_^X])([^\x07\x1b]*)(?:\x07|\x1b\\)/y, Short = /\x1b[ -/]*[0-Z\\^-~]/y;
const Text = /[^\x00-\x1f\x7f-\x9f]+/y, Begun = /\x1b(?:\[[<=>?]?[\d;:]*[ -/]*|[\]P_^X][^\x07\x1b]*\x1b?|[ -/]*)$/y;
let rest = '';

function read(text) {
  text = rest + text;
  rest = '';
  let at = 0, found;
  const next = pattern => { pattern.lastIndex = at; found = pattern.exec(text); return found; };
  while (at < text.length) {
    if (next(Text)) {
      print(found[0]);
      at += found[0].length;
      continue;
    }

    joins = false;
    if (text[at] !== '\x1b') control(text[at++]);
    else if (next(Code)) {
      at += found[0].length;
      command(found[1], found[2], found[3]);
    } else if (next(Message)) {
      at += found[0].length;
      if (found[1] === ']') message(found[2]);
    } else if (text.length - at < 1e6 && next(Begun)) {
      rest = text.slice(at); // the end of this code is still on its way
      return;
    } else if (next(Short)) {
      at += found[0].length;
      if (found[0] === '\x1b7') now.kept = [now.x, now.y];
      else if (found[0] === '\x1b8') go(...now.kept);
    } else at++;
  }
}

function control(sign) {
  if (sign === '\r') now.x = 0;
  else if (sign === '\n') down();
  else if (sign === '\t') now.x = Math.min(columns - 1, (now.x >> 3) * 8 + 8);
  else if (sign === '\b') {
    if (now.x > 0) now.x--;
    else if (now.y > 0 && now.rows[now.top + now.y - 1].wraps) go(columns - 1, now.y - 1); // back over the edge of the window
  }
}

function command(mark, codes, last) {
  if (last === 'm' && !mark) return dress(codes);
  const numbers = codes.split(/[;:]/).map(Number), first = Math.max(1, numbers[0]), { x, y } = now;
  if (mark === '>' && last === 'u') modes.add('all'); // the program wants to know Shift+Enter
  else if (mark === '<' && last === 'u') modes.delete('all');
  else if (mark === '?') {
    for (const mode of numbers) {
      const on = last === 'h';
      if (!on && last !== 'l' && last !== 'r') continue;
      if (on) modes.add(mode);
      else modes.delete(mode);
      if (mode === 1049) showWhole(on);
      if (mode === 2026) together = on ? performance.now() : 0;
    }
  } else if (!mark) {
    switch (last) {
      case 'A': return go(x, y - first);
      case 'B': return go(x, y + first);
      case 'C': return go(Math.min(x, columns - 1) + first, y);
      case 'D': return go(Math.min(x, columns - 1) - first, y);
      case 'E': return go(0, y + first);
      case 'F': return go(0, y - first);
      case 'G': return go(first - 1, y);
      case 'd': return go(x, first - 1);
      case 'H': case 'f': return go(Math.max(1, numbers[1] || 1) - 1, first - 1);
      case 's': now.kept = [x, y]; return;
      case 'u': return go(...now.kept);
      case 'X': return erase(now.row, x, Math.min(columns, x + first));
      case 'K': return erase(now.row, numbers[0] ? 0 : Math.min(x, columns - 1), numbers[0] === 1 ? Math.min(x, columns - 1) + 1 : columns);
      case 'J':
        if (numbers[0] === 3) drop(main.rows.splice(0, main.top));
        else {
          erase(now.row, numbers[0] ? 0 : Math.min(x, columns - 1), numbers[0] === 1 ? x + 1 : columns);
          now.rows.forEach((row, i) => { if (i >= now.top && (numbers[0] === 2 || (numbers[0] === 1 ? i < now.top + y : i > now.top + y))) erase(row, 0, columns); });
        }
    }
  }
}
