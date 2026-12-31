// The parts of the page and its texts.

const page = Object.fromEntries([...document.querySelectorAll('[id]')].map(part => [part.id, part])), { view, keys } = page;
const isMac = /Mac|iPhone|iPad/.test(navigator.platform), isAndroid = /Android/.test(navigator.userAgent), isTouch = matchMedia('(pointer: coarse)').matches;

// The texts of the page, in the order in which the server writes them.
const said = {}, names = `ended failed full idle noKey closed gone strange lost silent again tooLarge ready copy desktop keys simple whole answer
  bar left up right down enter keyboard`.split(/\s+/);
function learn(words) {
  words.split('\n').forEach((word, i) => { said[names[i]] = word; });
  keys.setAttribute('aria-label', said.keys);
  page.line.firstChild.textContent = said.answer;
  page.bar.setAttribute('aria-label', said.bar);
  page.simpler.textContent = isSimple ? said.whole : said.simple;
}

// Simple text for a screen reader: nothing moves, and every answer is a line. The browser remembers it.
const isSimple = remembered() === 'yes';
function remembered(value) {
  try {
    return value ? localStorage.setItem('simple', value) : localStorage.getItem('simple');
  } catch {
    return null; // this browser keeps nothing
  }
}
