// The living components. site.js loads this file with the first press of "Try it" and never before. The program behind it is
// samples/Consolette.Web: it makes the pictures and the code, this file gives it values, keys and the size of the box. Everything that
// lives on a page has a place in the program, and its number goes with every call.

const all = (selector, root = document) => [...root.querySelectorAll(selector)];

function make(tag, properties = {}, ...children) {
  const element = Object.assign(document.createElement(tag), properties);
  element.append(...children);
  return element;
}

const button = (text, press, properties = {}) => make('button', { type: 'button', textContent: text, onclick: press, ...properties });

// ---------------------------------------------------------------- the program

let app, loading, places = 0;

/** Loads the program once. "step" gets a number from 0 to 1 while the files come. */
function load(step = () => { }) {
  return loading ??= (async () => {
    const { dotnet } = await import('./play/dotnet.js');
    const { getAssemblyExports, getConfig } = await dotnet
      .withModuleConfig({ onDownloadResourceProgress: (done, of) => step(done / Math.max(1, of)) })
      .withResourceLoader(unpacked)
      .create();
    app = (await getAssemblyExports(getConfig().mainAssemblyName)).Consolette.Web.Program;
  })();
}

/** The large files are packed, so they are small from every web server. */
function unpacked(type, name, address) {
  if (!address.endsWith('.wasm')) return address;
  return fetch(address + '.bin').then(answer => {
    if (!answer.ok) throw new Error(`${answer.status} ${address}`);
    return new Response(answer.body.pipeThrough(new DecompressionStream('gzip')), { headers: { 'Content-Type': 'application/wasm' } });
  });
}

function styles() {
  return document.querySelector('link[href="play.css"]') ? Promise.resolve() : new Promise(done => {
    document.head.append(make('link', { rel: 'stylesheet', href: 'play.css', onload: done, onerror: done }));
  });
}

// ---------------------------------------------------------------- keys

const Finger = matchMedia('(hover: none) and (pointer: coarse)');
const Named = new Set(['Enter', 'Escape', 'Backspace', 'Delete', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown']);

// A Mac pastes with Cmd+V. Ctrl+V is free there, and the program puts in what was copied in it.
const Letters = 'adekuyz' + (/mac/i.test(navigator.userAgentData?.platform ?? navigator.platform ?? '') ? 'v' : '');

/** The name of a key for the program, or nothing when the key belongs to the browser: Tab, Ctrl+C, F5 and others. */
function nameOf(ev) {
  if (ev.metaKey || ev.isComposing) return undefined;
  const ctrl = ev.ctrlKey && !ev.getModifierState('AltGraph');
  if ([...ev.key].length === 1) return !ctrl ? ev.key : !ev.altKey && Letters.includes(ev.key.toLowerCase()) ? 'Ctrl+' + ev.key.toLowerCase() : undefined;
  return Named.has(ev.key) ? (ctrl ? 'Ctrl+' : '') + (ev.altKey ? 'Alt+' : '') + (ev.shiftKey ? 'Shift+' : '') + ev.key : undefined;
}

// ---------------------------------------------------------------- the terminal

/** The picture in its box, the line below it and the keys for a finger. */
class Terminal {
  place = places++; state = {}; isPaused = matchMedia('(prefers-reduced-motion: reduce)').matches;
  #site; #rows; #html = ''; #columns = 0; #wheel; #played = 0; #ended = 0; #before; #clock;

  /** @param screen The box of the picture. @param rows The rows of the window that the program sees. */
  constructor(screen, site, rows) {
    this.#site = site;
    this.#rows = rows;
    this.screen = screen;
    this.line = make('p', { className: 'said' });
    this.field = make('input', { type: 'text', placeholder: 'Type here', autocomplete: 'off', autocapitalize: 'off', spellcheck: false, enterKeyHint: 'enter' });
    this.field.setAttribute('aria-label', 'Type into the component');
    this.field.setAttribute('autocorrect', 'off');
    const key = (text, name, label) => button(text, () => this.press(name), { ariaLabel: label, onpointerdown: ev => ev.preventDefault() });
    this.keys = make('div', { className: 'touch', role: 'group', ariaLabel: 'Keys' },
      key('←', 'ArrowLeft', 'Left'), key('↑', 'ArrowUp', 'Up'), key('↓', 'ArrowDown', 'Down'), key('→', 'ArrowRight', 'Right'),
      key('Enter', 'Enter', 'Enter'), key('Space', ' ', 'Space'), key('Esc', 'Escape', 'Esc'), this.field);
    this.keys.children[4].classList.add('long');
    screen.classList.add('living');
    screen.addEventListener('keydown', ev => this.#key(ev));
    screen.addEventListener('paste', ev => { if (this.#takes()) { ev.preventDefault(); this.press(...ev.clipboardData.getData('text').slice(0, 200)); } });
    screen.addEventListener('focus', ev => { if (ev.relatedTarget && !this.line.contains(ev.relatedTarget)) this.#before = ev.relatedTarget; this.say(); });
    screen.addEventListener('blur', () => this.say());
    screen.addEventListener('click', ev => this.#click(ev));
    screen.addEventListener('wheel', ev => this.#turn(ev), { passive: false });
    this.#typing();
    new ResizeObserver(() => { if (app && this.#html && this.columns() !== this.#columns) this.draw(); }).observe(screen);
    document.addEventListener('themechange', () => { if (this.#html) this.draw(); });
  }

  /** The width of one letter. */
  letter() {
    const ruler = make('pre', { className: 'term ruler', textContent: '0'.repeat(100) });
    this.screen.append(ruler);
    const width = ruler.getBoundingClientRect().width;
    ruler.remove();
    return width / 100;
  }

  /** The number of columns that fit into the box. */
  columns() {
    const style = getComputedStyle(this.screen), room = this.screen.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
    return Math.min(160, Math.max(12, Math.floor((room + .5) / this.letter())));
  }

  /** Begins from the start: after a new value, or when a question is asked again. */
  begin() {
    this.screen.style.minHeight = '';
    this.field.value = '';
    this.#played = performance.now();
    this.#ended = 0;
    this.draw();
    // Who does not want motion sees the end of the work. What takes keys has no end.
    if (this.state.moves && !this.state.takesKeys && this.isPaused) { app.Pass(this.place, 3600); this.draw(); }
    clearInterval(this.#clock);
    if (this.state.moves) this.#clock = setInterval(() => this.#move(), 100);
  }

  again() {
    app.Restart(this.place);
    this.begin();
  }

  draw() {
    if (!this.screen.isConnected) { clearInterval(this.#clock); return; }
    this.#columns = this.columns();
    const html = app.Draw(this.place, this.#site.theme(), this.#columns, this.#rows);
    this.state = JSON.parse(app.State(this.place));
    if (html !== this.#html) {
      this.#html = html;
      this.screen.innerHTML = html;
      const picture = this.screen.firstElementChild;
      Object.assign(this.screen.style, { backgroundColor: picture.style.backgroundColor, color: picture.style.color });
      for (const link of all('a', picture)) Object.assign(link, { target: '_blank', rel: 'noopener nofollow' });
      // A list that becomes shorter while somebody types must not move the page.
      this.screen.style.minHeight = this.screen.getBoundingClientRect().height + 'px';
    }
    const takes = Boolean(this.state.takesKeys);
    if (takes) this.screen.tabIndex = 0; else this.screen.removeAttribute('tabindex');
    this.screen.role = takes ? 'application' : 'img';
    this.keys.hidden = !takes;
    this.say();
  }

  #takes() {
    return this.state.takesKeys && !this.state.isDone;
  }

  /** Gives keys to the component. After its end Enter begins again. */
  press(...names) {
    if (!this.state.takesKeys) return;
    if (this.state.isDone) {
      if (names[0] === 'Enter') this.again();
      return;
    }
    for (const name of names) app.Press(this.place, name);
    this.draw();
  }

  /** The letter under the mouse gets the click. Who marks some text or follows a link does not click. */
  #click(ev) {
    if (!this.state.takesClicks || ev.target.closest('a') || ev.detail < 2 && String(getSelection())) return;
    this.#wheel = null;
    const picture = this.screen.firstElementChild.getBoundingClientRect();
    this.click(Math.floor((ev.clientX - picture.left) / this.letter()), Math.floor((ev.clientY - picture.top) / picture.height * this.#rows), this.#columns);
  }

  /** A click in the picture that was drawn for so many columns. */
  click(column, row, columns) {
    app.Click(this.place, column, row, columns, this.#rows);
    this.draw();
  }

  /** The wheel moves a text that is longer than its window. At the end of the text the page goes on, as with every box that scrolls. */
  #turn(ev) {
    if (!this.state.scrolls || ev.ctrlKey || !ev.deltaY || document.activeElement !== this.screen) return;
    const down = ev.deltaY > 0, before = this.#html;
    if (this.#wheel?.down !== down) this.#wheel = { down, turned: 0, isAtEnd: false };
    const wheel = this.#wheel;
    wheel.turned += Math.abs(ev.deltaMode ? ev.deltaY : ev.deltaY / (this.screen.firstElementChild.offsetHeight / this.#rows));
    const rows = Math.min(Math.floor(wheel.turned), this.#rows);
    if (rows) {
      wheel.turned %= 1;
      this.press(...Array(rows).fill(down ? 'ArrowDown' : 'ArrowUp'));
      wheel.isAtEnd = this.#html === before;
    }
    if (!wheel.isAtEnd) ev.preventDefault();
  }

  /** Ctrl+C and Ctrl+X when a text is marked in the program. The browser knows nothing of it and would copy nothing. */
  #copies(ev) {
    const letter = ev.key.toLowerCase();
    if (letter !== 'c' && letter !== 'x' || !(ev.ctrlKey || ev.metaKey) || ev.altKey || ev.shiftKey || !this.#takes() || String(getSelection())) return false;
    const text = app.Copy(this.place, letter === 'x');
    if (!text) return false;
    navigator.clipboard.writeText(text);
    this.draw();
    return true;
  }

  #key(ev) {
    const name = nameOf(ev);
    if (ev.target === this.screen && this.#copies(ev)) { ev.preventDefault(); return; }
    if (ev.target !== this.screen || !name || !this.#takes() && name !== 'Enter' && name !== 'Escape') return;
    ev.preventDefault();
    ev.stopPropagation();
    this.#wheel = null;
    const before = this.#html;
    this.press(name);
    // Esc can also be for the picture: it ends the search in a list, and only the next one gives the keys back.
    if (name === 'Escape' && (this.state.isDone || this.#html === before)) this.#leave();
  }

  /** The focus goes back to where it was. After an answer the next thing is to ask again. */
  #leave() {
    const next = this.line.querySelector('button') ?? (this.#before?.isConnected && this.#before.offsetParent ? this.#before : null);
    if (next) next.focus({ preventScroll: true }); else this.screen.blur();
  }

  /** The keyboard of a phone does not send keys. What changes in the field becomes keys. */
  #typing() {
    let last = '';
    this.field.addEventListener('input', () => {
      const before = [...last], now = [...this.field.value];
      let same = 0;
      while (same < before.length && same < now.length && before[same] === now[same]) same++;
      last = this.field.value;
      this.press(...before.slice(same).map(() => 'Backspace'), ...now.slice(same));
    });
    this.field.addEventListener('keydown', ev => {
      if (ev.key === 'Enter' || ev.key === 'Backspace' && !this.field.value || ev.key === 'ArrowUp' || ev.key === 'ArrowDown') {
        ev.preventDefault();
        this.press(ev.key);
        if (ev.key === 'Enter') this.field.value = '';
      }
      last = this.field.value;
    });
    this.field.addEventListener('focus', () => { last = this.field.value; });
  }

  // -------------------------------------------------------------- what moves

  #move() {
    const now = performance.now(), place = this.screen.getBoundingClientRect(), passed = (now - this.#played) / 1000;
    this.#played = now;
    if (this.isPaused || document.hidden || place.bottom < 0 || place.top > innerHeight) return;
    if (!this.state.isDone) { if (app.Pass(this.place, passed)) this.draw(); this.#ended = now; }
    else if (now - this.#ended > 3000) this.again();
  }

  #pause() {
    this.isPaused = !this.isPaused;
    if (!this.isPaused && this.state.isDone) this.again(); else this.say();
    this.line.querySelector('button').focus({ preventScroll: true });
  }

  // -------------------------------------------------------------- the line below it

  say() {
    const { takesKeys, moves, isDone, isCancelled, answer } = this.state, focused = document.activeElement === this.screen;
    const kbd = text => make('kbd', { textContent: text });
    const parts = moves ? [button(this.isPaused ? 'Play' : 'Pause', () => this.#pause())]
      : !takesKeys ? []
      : isDone ? [
        ...isCancelled ? ['Left with Esc, the program gets no answer.'] : answer ? ['The program gets ', make('code', { textContent: answer })] : ['The program has ended.'],
        button(answer || isCancelled ? 'Ask again' : 'Start again', () => { this.again(); this.screen.focus({ preventScroll: true }); })]
      : Finger.matches ? ['Use the keys below, or type into the field.']
      : focused ? ['Arrows, letters and ', kbd('Enter'), ' go to the picture, ', kbd('Esc'), ' gives them back.']
      : ['Click the picture to use it with the keys.'];
    // The same words stay, so that nothing loses the focus and a screen reader says every answer once.
    const said = parts.map(part => part.outerHTML ?? part).join('');
    if (this.line.dataset.said === said) return;
    this.line.dataset.said = said;
    this.line.replaceChildren(...parts);
    this.line.classList.toggle('answered', Boolean(isDone && takesKeys));
    this.line.hidden = !parts.length;
    if (isDone) this.line.role = 'status'; else this.line.removeAttribute('role');
  }
}

// ---------------------------------------------------------------- the code

const Words = new RegExp("CODE", 'gs');

/** Code with the colors that all code of this website has. */
function colored(code) {
  const pre = make('code');
  let at = 0;
  for (const match of code.matchAll(Words)) {
    pre.append(code.slice(at, match.index), make('b', { className: Object.entries(match.groups).find(([, text]) => text !== undefined)[0], textContent: match[0] }));
    at = match.index + match[0].length;
  }
  pre.append(code.slice(at));
  return pre;
}

// ---------------------------------------------------------------- the knobs

/** One knob as a control of the page. "change" gets its new value, "move" goes to another one of a list and returns it. */
function control(knob, change, move) {
  const id = 'knob-' + knob.name.toLowerCase().replace(/[^a-z0-9]+/g, '-');
  const label = make('label', { htmlFor: id, textContent: knob.name });
  if (knob.kind === 'toggle') {
    const box = make('input', { type: 'checkbox', id, checked: knob.value === 'on', onchange: () => change(box.checked ? 'on' : 'off') });
    return make('div', { className: 'switch' }, box, label);
  }

  if (knob.kind === 'text') {
    const field = make('input', { type: 'text', id, value: knob.value, maxLength: 400, autocomplete: 'off', spellcheck: false, oninput: () => change(field.value) });
    return make('div', { className: 'knob' }, label, field);
  }

  if (knob.kind === 'number') {
    // The left end of a number that the component can choose by itself is "auto".
    const least = knob.canBeAuto ? knob.smallest - knob.step : knob.smallest;
    const read = () => Number(line.value) < knob.smallest ? 'auto' : line.value;
    const line = make('input', { type: 'range', id, min: least, max: knob.largest, step: knob.step });
    line.value = knob.value === 'auto' ? least : knob.value;
    const shown = make('output', { htmlFor: id, textContent: read() });
    line.setAttribute('aria-valuetext', read());
    line.oninput = () => { shown.textContent = read(); line.setAttribute('aria-valuetext', read()); change(read()); };
    return make('div', { className: 'knob number' }, label, line, shown);
  }

  const list = make('select', { id, onchange: () => change(list.value) }, ...knob.choices.map(name => make('option', { value: name, textContent: name })));
  list.value = knob.value;
  const step = by => { list.value = move(by); change(list.value); };
  return make('div', { className: 'knob choice' }, label, list,
    button('‹', () => step(-1), { ariaLabel: knob.name + ': one back' }), button('›', () => step(1), { ariaLabel: knob.name + ': next' }));
}

// ---------------------------------------------------------------- the whole view

/** The knobs, the terminal beside them and the code below. */
class View {
  #section; #site; #knobs = []; #terminal; #drawing = 0; #address;

  constructor(section, site) {
    this.#section = section;
    this.#site = site;
    this.isLarge = !section.dataset.component;
    this.controls = make('div', { className: 'knobs', role: 'group', ariaLabel: 'What can be changed' });
    this.code = make('pre', { className: 'source', tabIndex: 0 });
    this.title = make('h2', { tabIndex: -1 });
    this.about = make('p', { className: 'desc' });
    const screen = make('div', { className: 'screen' });
    this.#terminal = new Terminal(screen, site, innerWidth <= 860 ? 18 : this.isLarge ? 28 : 24);
    const tools = make('div', { className: 'tools' }, button('Reset', () => this.reset()),
      button('Copy link', ev => { navigator.clipboard.writeText(location.href).then(() => { ev.target.textContent = 'Copied'; setTimeout(() => { ev.target.textContent = 'Copy link'; }, 1400); }); }));
    if (!this.isLarge) tools.append(button('Close', () => this.close()));
    section.replaceChildren(
      make('div', { className: 'playhead' }, this.title, tools, this.about),
      make('div', { className: 'playgrid' },
        this.controls,
        make('div', { className: 'stage' }, screen, this.#terminal.line, this.#terminal.keys),
        make('div', { className: 'codebox' }, button('Copy', null, { className: 'copybtn' }), this.code)));
  }

  get #place() {
    return this.#terminal.place;
  }

  /** Opens a component with the values of an address. */
  open(component, values, about, page) {
    this.component = component;
    this.title.textContent = this.isLarge ? component : 'Try it';
    if (this.isLarge) document.title = `${component} · Playground · Consolette`;
    this.about.replaceChildren(about ?? '', ...page ? [' ', make('a', { href: page, textContent: 'All examples' })] : []);
    this.about.hidden = !about;
    app.Open(this.#place, component);
    for (const [knob, value] of values) if (knob === 'in') this.#site.setTheme(value, false); else app.Set(this.#place, knob, value);
    this.#build();
    this.#section.hidden = false;
    this.#terminal.begin();
    this.#write();
    this.#remember();
  }

  #build() {
    this.#knobs = JSON.parse(app.Knobs(this.#place));
    const controls = this.#knobs.map(knob => [knob.kind === 'toggle', control(knob, value => this.#change(knob, value), by => app.Move(this.#place, knob.name, by))]);
    const switches = controls.filter(([isSwitch]) => isSwitch).map(([, element]) => element);
    this.controls.replaceChildren(...controls.filter(([isSwitch]) => !isSwitch).map(([, element]) => element),
      ...switches.length ? [make('div', { className: 'switches' }, ...switches)] : []);
    this.controls.hidden = !controls.length;
  }

  /** A slider sends more values than the screen shows: one picture for every frame of the browser is enough. */
  #change(knob, value) {
    knob.value = app.Set(this.#place, knob.name, value) ?? knob.value;
    this.#drawing ||= requestAnimationFrame(() => {
      this.#drawing = 0;
      this.#terminal.begin();
      this.#write();
      this.#remember();
    });
  }

  #write() {
    this.code.replaceChildren(colored(app.Code(this.#place)));
  }

  /** The address keeps the values, so people can share it. Values of the start are not in it. */
  #remember() {
    const values = new URLSearchParams(this.#knobs.filter(knob => knob.value !== knob.start).map(knob => [knob.name, knob.value]));
    if (this.#site.theme() !== this.#site.first) values.set('in', this.#site.theme());
    history.replaceState(null, '', '#' + (this.isLarge ? this.#site.slug(this.component) : 'try') + (values.size ? '?' + values : ''));
    this.#address = location.hash; // the browser may write some signs in another way
  }

  /** True when the page itself has written this address. */
  isAt(address) {
    return !this.#section.hidden && this.#address === address;
  }

  themeChanged() {
    if (!this.#section.hidden && this.component) this.#remember();
  }

  reset() {
    app.Reset(this.#place);
    this.#build();
    this.#terminal.begin();
    this.#write();
    this.#remember();
  }

  close() {
    cancelAnimationFrame(this.#drawing); // a picture that is still to come would write the address again
    this.#drawing = 0;
    this.#section.hidden = true;
    history.replaceState(null, '', location.pathname + location.search);
    this.#site.closed();
  }

  focus() {
    if (this.#terminal.screen.tabIndex === 0) this.#terminal.screen.focus({ preventScroll: true }); else this.title.focus({ preventScroll: true });
  }
}

let view;

/** What the address says: the part in front of the question mark and the values behind it. */
function address() {
  const [place, values] = location.hash.slice(1).split(/\?(.*)/s);
  return [place, new URLSearchParams(values ?? '')];
}

/** Shows the component of the page, or in the playground the one of the address. */
export async function open(section, site, byHand) {
  if (view?.isAt(location.hash)) return;
  if (!view) await waiting(section, site);
  const [place, values] = address(), first = section.dataset.first;
  const chosen = first && all('[data-play]').find(link => site.slug(link.dataset.play) === (place === 'try' ? site.slug(first) : place));
  const component = section.dataset.component ?? chosen?.dataset.play;
  if (!component) return;
  if (!view) {
    view = new View(section, site);
    document.addEventListener('themechange', () => view.themeChanged());
  }
  if (chosen) mark(chosen);
  view.open(component, values, chosen?.dataset.blurb, chosen?.dataset.page);
  if (byHand) view.focus();
  const { top } = section.getBoundingClientRect();
  if (top < 0 || top > innerHeight / 2) section.scrollIntoView();
}

/** The list of the playground shows where one is. */
function mark(chosen) {
  all('[data-play]').forEach(link => { if (link === chosen) link.setAttribute('aria-current', 'page'); else link.removeAttribute('aria-current'); });
  const list = chosen.closest('.menu'), place = chosen.getBoundingClientRect(), room = list.getBoundingClientRect();
  if (place.top < room.top + 90 || place.bottom > room.bottom) list.scrollTop += place.top - room.top - room.height / 2;
}

/** A quiet line that grows while the files come. */
async function waiting(section) {
  await styles();
  const line = make('span'), sign = make('p', { className: 'waiting', role: 'status' }, 'Loading the library', line);
  section.replaceChildren(sign);
  section.hidden = false;
  try {
    await load(part => line.style.setProperty('--part', part));
  } catch (error) {
    sign.replaceChildren('This could not be loaded. ', button('Try again', () => location.reload()));
    throw error;
  }
}

/** An example of the start page: its picture becomes a real one. "keys" are the keys that were pressed while it came. */
export async function wake(screen, site, keys) {
  await Promise.all([styles(), load()]);
  screen.style.setProperty('--size', getComputedStyle(screen.querySelector('pre')).fontSize); // the letters stay as they are
  const terminal = new Terminal(screen, site, 18);
  app.Open(terminal.place, screen.dataset.living);
  screen.closest('.example').querySelector('.said').replaceWith(terminal.line);
  screen.after(terminal.keys);
  terminal.begin();
  terminal.press(...keys.map(nameOf).filter(name => name && name !== 'Escape'));
}

// ---------------------------------------------------------------- the dashboards

/** A dashboard that was a film. The window around it has the name, the width and the button that stops it, see site.js. */
class Dashboard extends Terminal {
  constructor(screen, site, rows, columns) {
    super(screen, site, rows);
    Object.assign(this, { rows, columns });
  }

  /** Begins with the picture that the film shows, so that nobody sees a cut. */
  open(name, picture) {
    app.Open(this.place, name);
    app.GoTo(this.place, picture, this.columns(), this.rows);
    this.begin();
  }

  /** The picture is as wide as its window. */
  letter() {
    return this.screen.firstElementChild.getBoundingClientRect().width / this.columns();
  }

  /** The window has its own line. */
  say() { }
}

/**
 * Runs a dashboard in the place of its film. "film" has its name, the number of its picture, the rows and the columns of the window. "before"
 * are the keys and the clicks that came while the program was on its way: a click is a column, a row and the columns of the film.
 */
export async function run(screen, site, film, before) {
  await Promise.all([styles(), load()]);
  const dashboard = new Dashboard(screen, site, film.rows, film.columns);
  dashboard.isPaused = film.isPaused();
  dashboard.open(film.name(), film.picture());
  screen.after(dashboard.keys);
  for (const one of before) {
    const name = one.key && nameOf(one);
    if (Array.isArray(one)) dashboard.click(...one); else if (name && name !== 'Escape') dashboard.press(name);
  }
  return dashboard;
}
