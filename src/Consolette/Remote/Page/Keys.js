// Everything that somebody does: keys, pastes, the mouse and fingers.

// ---------------------------------------------------------------- keys
const Arrows = { ArrowUp: 'A', ArrowDown: 'B', ArrowRight: 'C', ArrowLeft: 'D' };
const Numbers = { Home: 1, Insert: 2, Delete: 3, End: 4, PageUp: 5, PageDown: 6, F1: 11, F2: 12, F3: 13, F4: 14, F5: 15, F6: 17, F7: 18, F8: 19, F9: 20, F10: 21, F11: 23, F12: 24, ContextMenu: 29 };
const held = { Ctrl: false, Alt: false }; // by a finger, until the next key
const isMarked = () => !getSelection().isCollapsed;

function codeOf(key, shift, alt, ctrl) {
  const number = 1 + shift + 2 * alt + 4 * ctrl, more = number > 1, escape = alt ? '\x1b' : '';
  if (Arrows[key]) return `\x1b[${more ? `1;${number}` : ''}${Arrows[key]}`;
  if (Numbers[key]) return `\x1b[${Numbers[key]}${more ? `;${number}` : ''}~`;
  if (key === 'Enter') return more && modes.has('all') ? `\x1b[13;${number}u` : `${escape}\r`;
  if (key === 'Backspace') return ctrl ? `\x1b[127;${number}u` : `${escape}\x7f`;
  if (key === 'Tab') return shift ? '\x1b[Z' : `${escape}\t`;
  if (key === 'Escape') return '\x1b';
  if (/^[A-Z][A-Za-z\d]+$/.test(key)) return ''; // Shift alone and the like
  if (!ctrl) return escape + key;
  const code = key.toUpperCase().charCodeAt(0);
  return key === ' ' ? '\0' : key === '/' ? '\x1f' : code > 63 && code < 96 ? escape + String.fromCharCode(code & 31) : '';
}

/** The letter of a key together with Ctrl. A keyboard with other letters, for example Russian ones, has the Latin ones at the same places. */
const letterOf = e => e.key > '~' && /^Key[A-Z]$/.test(e.code) ? e.code[3].toLowerCase() : e.key;

/** Copying, pasting, the size of the page and the tools of the browser stay as everywhere. */
function isOfTheBrowser(e) {
  if (e.metaKey || e.key === 'F11' || e.key === 'F12' || (e.shiftKey && e.key === 'Insert')) return true;
  const letter = letterOf(e).toLowerCase();
  if (isMac || !e.ctrlKey || e.altKey || letter.length > 1) return false;
  return e.shiftKey || 'v0+-='.includes(letter) || (letter === 'c' && isMarked());
}

function press(e) {
  if (e.keyCode === 229 && isMarked()) unmark(); // an input method begins
  if (e.isComposing || e.keyCode === 229 || isOfTheBrowser(e)) return;
  let { key, altKey: alt, ctrlKey: ctrl } = e;
  if (e.getModifierState('AltGraph') || (isMac && alt && !ctrl && [...key].length === 1)) alt = ctrl = false; // they type signs such as @
  else if (ctrl) key = letterOf(e);
  // The keyboard of a phone can still change a letter, for example into a Japanese one. So it goes through the field.
  if (isTouch && !alt && !ctrl && [...key].length === 1) return;
  if (e.shiftKey && !alt && !ctrl && now === main && /^Page(Up|Down)$/.test(key)) {
    e.preventDefault(); // older text, as in other terminals
    view.scrollBy(0, (key === 'PageUp' ? -1 : 1) * (view.clientHeight - high));
    return;
  }

  // The key with a small menu on it opens the menu of the browser when the program has none.
  const isMenu = key === 'ContextMenu';
  opens = isMenu ? now.rows.slice(now.top).some(row => row.looks.some(look => look?.place?.includes('m'))) : key === 'F10';
  if (isMenu && !opens) return;
  const code = codeOf(key, e.shiftKey, alt || held.Alt, ctrl || held.Ctrl);
  if (!code) return;
  e.preventDefault();
  send(code);
}

const tell = words => { if (runs && socket.readyState === 1) socket.send(words); };

/** Sends keys. False: nobody can take them now. */
function send(text) {
  forget();
  return type(text);
}

// A connection that is broken already still takes keys without a word. So the newest messages stay here, and the server says how many it has got.
let typed = 0, newest = [], weight = 0;
function sendAgain(taken) {
  const lost = typed - taken;
  if (lost > newest.length) typed = +taken; // too much
  else if (lost > 0) newest.slice(-lost).forEach(bytes => socket.send(bytes));
}

/** Sends something that is no key, such as the place of the mouse. */
function give(text) {
  if (!runs || socket.readyState !== 1 || !text) return false;
  const bytes = new TextEncoder().encode(text);
  newest.push(bytes);
  for (weight += bytes.length; weight > 4e6 || newest.length > 5000;) weight -= newest.shift().length;
  typed++;
  socket.send(bytes);
  return true;
}

function type(text) {
  if (!give(text)) return false;
  wasUsed = true;
  if (isMarked()) unmark();
  hold('Ctrl', false);
  hold('Alt', false);
  // Chrome gives the answer of the program to the page only after the next picture. So there is none before it, unless somebody has scrolled.
  if (!isAtEnd) plan();
  isAtEnd = true;
  return true;
}

function paste(text) {
  // Other signs of control in a text would be keys.
  const clean = text.replace(/\r?\n/g, '\r').replace(/[\x00-\x08\x0b\x0c\x0e-\x1f\x7f-\x9f]/g, '');
  if (new TextEncoder().encode(clean).length > document.body.dataset.most - 100) note(said.tooLarge);
  else send(modes.has(2004) ? `\x1b[200~${clean}\x1b[201~` : clean);
}

function focusKeys() {
  isFocusing = true;
  (isSimple ? page.answer : keys).focus({ preventScroll: true });
  isFocusing = false;
}
const hold = (name, yes) => { held[name] = yes; page.bar.querySelector(`[data-hold=${name}]`)?.setAttribute('aria-pressed', yes); };

// What does not come as a key: an input method, dictation, the list of emoji, the keyboard of a phone. It stays in the field until the next key,
// because it can still change: a phone corrects whole words, and Safari writes a Korean sign again and again over the one before. So everything new
// goes out at once, and what was wrong is taken back. On Android the field is never empty, or its keyboard would not say that somebody deletes more.
const Nothing = isAndroid ? '  ' : '';
let sent = Nothing, composes = false;
function takeField() {
  const text = keys.value.replace(/\n/g, '\r'), old = signsOf(sent), all = signsOf(text);
  let same = 0;
  while (same < old.length && old[same] === all[same]) same++;
  const code = '\x7f'.repeat(old.length - same) + all.slice(same).join(''), isHeld = held.Ctrl || held.Alt;
  sent = text;
  type(isHeld ? codeOf(code, false, held.Alt, held.Ctrl) : code);
  if (isHeld || text.length < Nothing.length || text.length > 500 || text.includes('\r')) forget();
}

/** The signs that the program takes back one by one. In Indian scripts a browser sees fewer of them, because it joins letters that .NET keeps apart. */
const signsOf = text => [...clusters.segment(text)].flatMap(({ segment }) => segment.replace(/([\p{M}\u200d])(?=[^\P{L}\u0e33\u0eb3])/gu, '$1\0').split('\0'));

/** The next key has nothing to do with the text in the field. An input method that is at work keeps it. */
function forget() {
  if (composes) return;
  if (keys.value !== Nothing) keys.value = Nothing;
  sent = Nothing;
}

keys.oninput = e => { if (!e.isComposing || isAndroid) takeField(); };
keys.addEventListener('compositionstart', () => { composes = true; });
keys.addEventListener('compositionupdate', e => {
  keys.classList.toggle('composes', !isAndroid);
  keys.style.width = `${([...clusters.segment(e.data)].reduce((sum, { segment }) => sum + widthOf(segment), 0) + 1) * wide}px`;
});
keys.addEventListener('compositionend', () => {
  composes = false;
  keys.classList.remove('composes');
  keys.style.width = '';
  takeField();
  if (!isAndroid) forget();
});

// Some extensions of a browser have commands on the keyboard. They take letters and digits as soon as nobody writes in a field, and they use Esc to
// leave one. Here Esc is a key of the program, and the field has the focus all the time. It gets it back at once, because the next key can come before
// any timer. Others take the focus away when a page is loaded or whenever a field gets it, some of them before the page hears that it has it. Nobody
// has pressed Esc then, and an answer to that would go on without an end. No finger is as quick as that four times.
let focusedAt = 0, openedAt = 0, quick = 0, hasFocus = false, isFocusing = false, isPointing = false;
keys.onfocus = () => {
  hasFocus = document.activeElement === keys;
  focusedAt = performance.now();
  openedAt ||= focusedAt;
  isPointing = false;
};
keys.onblur = () => {
  const time = performance.now(), wasTaken = !hasFocus || isFocusing;
  hasFocus = false;
  quick = time - focusedAt < 20 ? quick + 1 : 0;
  if (isTouch || wasTaken || quick > 3 || time - openedAt < 300) return;
  queueMicrotask(() => {
    if (!runs || isPointing || !document.hasFocus() || document.activeElement !== document.body) return;
    send('\x1b');
    focusKeys();
  });
};

/** After a click the keys go on coming. A text that is marked stays marked, so that it can be copied. */
function goBack(e) {
  if (document.activeElement === keys) isPointing = false; // the program or a menu has got the click, and nothing has left the field
  else if (!e.button && !isTouch && !isSimple && runs && document.activeElement.tagName !== 'BUTTON') focusAgain();
}
function focusAgain() {
  const { anchorNode, anchorOffset, focusNode, focusOffset, isCollapsed } = getSelection();
  focusKeys();
  if (isCollapsed) return;
  isPointing = true; // a browser can leave the field with the next line, and that is no Esc
  getSelection().setBaseAndExtent(anchorNode, anchorOffset, focusNode, focusOffset);
  isPointing = document.activeElement !== keys;
}
document.addEventListener('click', goBack);
document.onmouseup = e => {
  letGo();
  setTimeout(goBack, 0, e); // not every browser has a click when the mouse has marked several rows
};

/** Nothing is marked any more, and the field gets what comes next, also without a key. */
function unmark() {
  getSelection().removeAllRanges();
  if (document.activeElement === keys) keys.setSelectionRange(keys.value.length, keys.value.length);
}

document.onkeydown = e => {
  if (!runs) {
    if (e.key === 'Enter' && !page.state.lastChild.hidden && e.target.tagName !== 'BUTTON') page.state.lastChild.click();
    return;
  }

  if (e.target === keys) return press(e);
  if (e.target.tagName === 'BUTTON' || e.target === page.answer || isOfTheBrowser(e)) return;
  if (isSimple ? e.ctrlKey || e.key === ' ' || [...e.key].length > 1 : ['Shift', 'Control', 'Alt'].includes(e.key)) return; // the others go through the text and its links
  focusKeys();
  if (!isSimple) press(e);
};
document.onpaste = e => {
  if (e.target === page.answer) return;
  e.preventDefault();
  paste(e.clipboardData.getData('text/plain'));
};
document.ondragover = e => e.preventDefault();
document.ondrop = e => {
  e.preventDefault(); // a file would replace the page
  paste(e.dataTransfer.getData('text/plain'));
};
document.onbeforecut = document.onbeforecopy = e => { if (e.target === keys) e.preventDefault(); }; // Safari copies nothing without it when the page has no mark
document.oncut = document.oncopy = e => {
  const selection = getSelection();
  if (e.target === keys && selection.isCollapsed) tell(e.type); // the program may have marked something
  if (selection.isCollapsed || !page.text.contains(selection.anchorNode)) return;
  // A line that only the window has cut is one line, and nobody wants the empty signs at the end.
  const part = selection.getRangeAt(0).cloneContents(), rows = part.querySelectorAll('.row');
  const text = rows.length ? [...rows].map(row => row.classList.contains('wraps') ? row.textContent : `${row.textContent.trimEnd()}\n`).join('') : part.textContent;
  e.clipboardData.setData('text/plain', text.replaceAll('\ufe0e', '').replace(/\n+$/, ''));
  e.preventDefault();
};
document.onselectionchange = () => { if (!isMarked()) plan(); };

// ---------------------------------------------------------------- mouse and finger
let pointer = { kind: 'mouse', x: 0, y: 0 }, rolled = 0;
let marks = null; // the place of the mouse while its button is down for the program
let opens = false; // the program opens a menu, so the browser opens none
let rests = 0, over = ''; // a finger that stays where it is, and the last place that the program has heard of
let pressed = null; // the row where somebody begins to mark a text. With another content in it the browser would forget the beginning, so it waits
const heldWith = e => 4 * e.shiftKey + 8 * e.altKey + 16 * e.ctrlKey;
const report = (code, [column, line], last = 'M') => `\x1b[<${code};${column};${line}${last}`;
function placeOf(e) {
  const { left, top } = now.box.getBoundingClientRect(), within = (value, most) => Math.max(1, Math.min(most, Math.floor(value) + 1));
  return [within((e.clientX - left) / wide, columns), within((e.clientY - top) / high - now.top, lines)];
}

/**
 * What the program does with the mouse in a place, see ClickMap.cs: it marks a typed text ("t"), so that a key can replace it, or the rows of a table
 * ("w"), it moves a line ("c", "r"), or the place is a part that it has made itself ("p"). With "m" it has a menu. Behind the last letter of a row it is
 * still what stands at the left of it.
 */
function kindOf([column, line]) {
  const { signs, looks } = now.rows[now.top + line - 1], here = looks[column - 1]?.place;
  let x = Math.min(column, signs.length) - 1;
  while (x > 0 && !looks[x]?.place && !signs[x].trim()) x--;
  return here ?? (looks[x]?.place ?? '').replace(/[crp]/, '-');
}

const rightAt = place => report(2, place) + report(2, place, 'm');
function openMenu(place) {
  pointer.isTold = opens = true;
  send(rightAt(place));
}

const isOnMarked = e => isMarked() && [...getSelection().getRangeAt(0).getClientRects()]
  .some(({ left, right, top, bottom }) => e.clientX >= left && e.clientX <= right && e.clientY >= top && e.clientY <= bottom);

function roll(amount, e) {
  const reports = modes.has(1000), step = high * (reports ? 3 : 1);
  if (rolled * amount < 0) rolled = 0;
  rolled += amount;
  const times = Math.trunc(rolled / step);
  rolled -= times * step;
  const code = reports ? report((times < 0 ? 64 : 65) + heldWith(e), placeOf(e)) : modes.has(1007) ? codeOf(times < 0 ? 'ArrowUp' : 'ArrowDown', false, false, false) : '';
  send(code.repeat(Math.min(20, Math.abs(times))));
}

function letGo() {
  if (!pressed) return;
  pressed = null;
  plan();
}

view.addEventListener('wheel', e => {
  if (now !== whole || e.ctrlKey) return;
  e.preventDefault();
  roll(e.deltaY * (e.deltaMode === 1 ? high : e.deltaMode === 2 ? high * lines : 1), e);
}, { passive: false });
view.onpointerdown = e => {
  const isFinger = e.pointerType === 'touch', [column, line] = placeOf(e);
  pointer = { kind: e.pointerType, x: e.clientX, y: e.clientY, last: e.clientY };
  opens = false;
  clearTimeout(rests);
  if (!modes.has(1002) || !e.isPrimary) return;
  // A finger hits a thin line also beside it.
  const place = isFinger && [column, column - 1, column + 1].map(one => [one, line]).find(one => one[0] && kindOf(one).includes('c')) || [column, line];
  // A link is opened by the browser, and with its menu somebody copies the address or what is marked.
  const kind = kindOf(place), isLink = e.target.closest('a'), hasMenu = kind.includes('m'), opensIt = hasMenu && !e.shiftKey && !isLink && !isOnMarked(e);
  if (e.button === 2 || (isMac && !e.button && e.ctrlKey)) {
    if (opensIt) openMenu(place);
    else if (!hasMenu) give(rightAt(place)); // a menu that is open closes
    return;
  }

  if (isFinger && opensIt) {
    opens = true;
    rests = setTimeout(openMenu, 450, place); // a browser says it a little later, or never
    view.classList.add('waits');
  }

  if (e.button || isLink || !(isFinger ? /[cr]/ : e.shiftKey ? /[tcr]/ : /[twcrp]/).test(kind)) return;
  view.setPointerCapture(e.pointerId);
  pointer.isTold = true;
  marks = place;
  send(report(heldWith(e), marks));
};
view.onpointerup = view.onpointercancel = e => {
  clearTimeout(rests);
  view.classList.remove('waits');
  if (marks) send(report(heldWith(e), marks, 'm'));
  marks = null;
  letGo();
};
view.onpointermove = e => {
  if (!e.buttons) letGo(); // the button went up somewhere else
  if (marks) {
    const place = placeOf(e);
    if (`${place}` !== `${marks}`) send(report(32 + heldWith(e), place));
    marks = place;
    return;
  }

  if (e.pointerType !== 'touch') {
    // The program shows what is below the pointer: an entry of a menu, or a hint.
    const place = e.buttons || !modes.has(1003) ? '' : placeOf(e);
    if (place && `${place}` !== over) give(report(35 + heldWith(e), place));
    over = `${place}`;
    return;
  }

  if (Math.hypot(e.clientX - pointer.x, e.clientY - pointer.y) > 8) clearTimeout(rests);
  if (!e.isPrimary || now !== whole || (pointer.isTold && opens)) return;
  roll(pointer.last - e.clientY, e);
  pointer.last = e.clientY;
};
document.oncontextmenu = e => { if (opens) e.preventDefault(); };
document.onmousedown = e => {
  // It is for the program or opens the menu of the browser. Then the page marks nothing, and the field keeps the focus.
  const isElsewhere = marks || opens || (e.detail > 1 && modes.has(1000)) || (e.button === 2 && e.target !== page.answer);
  if (isElsewhere) e.preventDefault();
  else if (e.shiftKey && !isMarked()) getSelection().removeAllRanges(); // Shift goes on with an old mark, and here that would be the cursor in the field
  isPointing = !isElsewhere;
  pressed = isElsewhere || e.button ? null : e.target.closest('.row');
  if (e.button !== 2 || opens || isMarked() || !view.contains(e.target)) return;
  // The menu of the browser has "Paste" only for a field.
  const { left, top } = page.text.getBoundingClientRect();
  Object.assign(keys.style, { transform: `translate(${e.clientX - left - 10}px, ${e.clientY - top - 10}px)`, width: '20px', height: '20px', pointerEvents: 'auto' });
  keys.focus({ preventScroll: true });
  setTimeout(() => { Object.assign(keys.style, { width: '', height: '', pointerEvents: '' }); plan(); }, 300);
};
view.onclick = e => {
  if (isMarked() || e.target.closest('a')) return;
  if (modes.has(1000) && !pointer.isTold && Math.hypot(e.clientX - pointer.x, e.clientY - pointer.y) < 8) send(report(heldWith(e), placeOf(e)) + report(heldWith(e), placeOf(e), 'm'));
  if (pointer.kind !== 'touch' || !page.caret.hidden) focusKeys(); // on a phone this opens the keyboard, so only when somebody can type
  if (e.target === keys && !composes) keys.setSelectionRange(keys.value.length, keys.value.length); // what comes next stands behind the rest
};
view.onscroll = () => { isAtEnd = Math.abs(view.scrollTop - placed) < 1 || view.scrollTop + view.clientHeight >= view.scrollHeight - high; };

// The keys that the keyboard of a phone does not have.
function makeBar() {
  const all = [['Esc', 'Escape'], ['Tab', 'Tab'], ['Ctrl'], ['Alt'], ['←', 'ArrowLeft', said.left], ['↑', 'ArrowUp', said.up], ['↓', 'ArrowDown', said.down], ['→', 'ArrowRight', said.right],
    ['⏎', 'Enter', said.enter], ['⌨', '', said.keyboard], ['Home', 'Home'], ['End', 'End'], ['PgUp', 'PageUp'], ['PgDn', 'PageDown'], ...Array.from({ length: 12 }, (_, i) => [`F${i + 1}`, `F${i + 1}`])];
  page.bar.replaceChildren(...all.map(([text, key, name]) => {
    const button = document.createElement('button');
    let again = 0;
    button.textContent = `${text}\ufe0e`;
    if (name) button.setAttribute('aria-label', name);
    if (key === undefined) [button.dataset.hold, button.ariaPressed] = [text, 'false'];
    const act = () => {
      if (key === undefined) hold(text, !held[text]);
      else if (key) send(codeOf(key, false, held.Alt, held.Ctrl));
      else if (document.activeElement === keys) keys.blur();
      else focusKeys();
    };
    button.onmousedown = e => e.preventDefault(); // the keyboard stays open
    button.onclick = act;
    button.onpointerdown = () => { if (Arrows[key]) again = setTimeout(function repeat() { act(); again = setTimeout(repeat, 60); }, 400); };
    button.onpointerup = button.onpointercancel = button.onpointerleave = () => clearTimeout(again);
    button.oncontextmenu = e => e.preventDefault();
    return button;
  }));
}
