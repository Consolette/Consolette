// The size of the window and the way to the program.

// ---------------------------------------------------------------- the size
function fit() {
  if (!page.state.hidden && !isOver) return; // the message takes some rows, but the program does not have to know it
  const limit = (value, most) => Math.max(1, Math.min(most, Math.floor(value + .01)));
  const newColumns = limit(view.clientWidth / wide, 500), newLines = limit(view.clientHeight / high, 200);
  if (newColumns !== size.columns || newLines !== size.lines) {
    size = { columns: newColumns, lines: newLines };
    if (isSimple) resize(1000, 1); // it only grows at its end, and the browser breaks its lines
    else resize(newColumns, newLines);
    tell(`size ${newColumns} ${newLines}`);
  }

  plan();
}

let size = {};
new ResizeObserver(async () => {
  if (dots !== (devicePixelRatio || 1)) await measure();
  fit();
}).observe(view);
function fitToKeyboard() {
  const { height, scale, offsetTop } = visualViewport;
  if (scale > 1.01) return; // somebody looks closer
  document.body.style.height = `${height}px`;
  document.body.style.top = `${offsetTop}px`;
}
if (isTouch && window.visualViewport) visualViewport.onresize = visualViewport.onscroll = fitToKeyboard;

// ---------------------------------------------------------------- the connection
const Reasons = { 1000: 'ended', 1008: 'strange', 1009: 'tooLarge', 4001: 'failed', 4002: 'full', 4003: 'idle', 4004: 'noKey', 4005: 'closed', 4006: 'gone' };
const ComesBack = 10 * 60 * 1000, key = /^#[\w-]+$/.test(location.hash) ? location.hash.slice(1) : '-';
let socket, id = '', got = 0, told = 0, runs = false, isOver = false, wasUsed = false, lostAt = 0, tries = 0, waits = 0, decoder = new TextDecoder();

function connect() {
  clearTimeout(waits);
  const address = new URL('terminal', location.href), one = new WebSocket(address.href.replace(/^http/, 'ws').replace(/#.*/, ''));
  socket = one;
  one.binaryType = 'arraybuffer';
  one.onopen = () => {
    const isDark = matchMedia('(prefers-color-scheme: dark)').matches;
    one.send(id ? `resume ${id} ${got} ${key}` : `start ${size.columns} ${size.lines} ${isDark ? 'dark' : 'light'} ${isSimple ? 'plain' : 'full'} ${key}`);
  };
  one.onmessage = e => {
    if (typeof e.data === 'string') {
      const [, name, taken] = e.data.split(' ');
      id = name;
      [runs, lostAt, tries, told] = [true, 0, 0, got];
      show('');
      tell(`size ${size.columns} ${size.lines}`); // the last one can have gone into a connection that was broken already
      sendAgain(taken);
      return;
    }

    got += e.data.byteLength;
    read(decoder.decode(e.data, { stream: true }));
    if (got - told >= 16384) {
      told = got;
      one.send(`got ${got}`);
    }

    plan();
  };
  one.onclose = e => { if (socket === one) end(Reasons[e.code]); };
}

function end(reason) {
  runs = false;
  lostAt ||= Date.now();
  plan();
  isOver = !!reason || Date.now() - lostAt > ComesBack;
  if (isOver) {
    title.progress = '';
    message('0;'); // the title of the program goes with it
    return show(said[reason ?? (id ? 'gone' : 'silent')], said.again);
  }

  show(said.lost);
  waits = setTimeout(connect, [500, 1000, 2000, 4000][tries++] ?? 5000);
}

function show(text, action = '') {
  const [words, button] = page.state.children;
  page.state.hidden = !text;
  [words.textContent, button.textContent, button.hidden] = [text, action, !action];
  if (!text) fit();
}

/** A new run of the program. The page is loaded again, but only when the server answers. */
async function restart() {
  try {
    await fetch(location.pathname, { cache: 'no-store' });
  } catch {
    return show(said.silent, said.again);
  }

  location.reload();
}

page.state.lastChild.onclick = restart;
page.simpler.onclick = () => {
  remembered(isSimple ? 'no' : 'yes');
  runs = false; // nobody has to ask whether the page may go
  location.reload();
};
onhashchange = () => location.reload();
onbeforeunload = e => { if (runs && wasUsed) e.preventDefault(); }; // Ctrl+W is a key in many programs, and here it closes the page
onfocus = onblur = () => document.body.classList.toggle('away', !document.hasFocus());
function isHere() { // somebody who looks at the page has not left
  if (!document.hidden) tell('here');
}
setInterval(isHere, +document.body.dataset.here);
ononline = document.onvisibilitychange = () => {
  isHere();
  if (waits && !runs && lostAt && !document.hidden && socket.readyState === 3 && page.state.lastChild.hidden) connect();
};

if (isSimple) {
  document.body.classList.add('simple');
  page.rows.setAttribute('role', 'log');
  view.tabIndex = 0;
  page.line.onsubmit = e => {
    e.preventDefault();
    if (send(`${page.answer.value}\r`)) page.answer.value = '';
  };
  page.answer.onkeydown = e => {
    if (!e.ctrlKey || !/^[cd]$/i.test(letterOf(e)) || page.answer.value.slice(page.answer.selectionStart, page.answer.selectionEnd)) return;
    e.preventDefault();
    send(letterOf(e).toLowerCase() === 'c' ? '\x03' : '\x04');
  };
}

learn(document.body.dataset.words);
makeBar();
forget();
paletteFor(getComputedStyle(document.documentElement).getPropertyValue('--page').trim());
await measure();
fit();
connect();
if (!isTouch || isSimple) focusKeys();
