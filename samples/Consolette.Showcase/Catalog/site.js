// One frame index per example, one theme for the whole page.
const THEME_KEY = 'consolette-theme';
let theme = 'Aurora';

function paint(example) {
  const frame = example.dataset.current || '0';
  example.querySelectorAll('.theme-combo').forEach(el => {
    el.classList.toggle('active', el.dataset.theme === theme && el.dataset.frame === frame);
  });
  const bar = example.querySelector('.playbar');
  if (bar) bar.querySelector('.frameno').textContent = (Number(frame) + 1) + '/' + bar.dataset.frames;
}
function setTheme(name) {
  theme = name;
  document.querySelectorAll('.example').forEach(paint);
  try { localStorage.setItem(THEME_KEY, name); } catch { }
}
function setPlaying(example, on) {
  clearInterval(example.timer);
  example.timer = null;
  const bar = example.querySelector('.playbar');
  const count = Number(bar.dataset.frames);
  if (on) {
    example.timer = setInterval(() => {
      example.dataset.current = String((Number(example.dataset.current || '0') + 1) % count);
      paint(example);
    }, Number(bar.dataset.interval || 120));
  }
  bar.querySelector('.playbtn').textContent = on ? '\u23f8 Pause' : '\u25b6 Play';
}
async function copyCode(btn) {
  const code = btn.closest('.example').querySelector('details.code pre');
  if (!code) return;
  await navigator.clipboard.writeText(code.textContent);
  btn.textContent = 'Copied';
  setTimeout(() => { btn.textContent = 'Copy'; }, 1200);
}
document.addEventListener('click', ev => {
  const play = ev.target.closest('.playbtn');
  if (play) { const ex = play.closest('.example'); setPlaying(ex, !ex.timer); return; }
  const copy = ev.target.closest('.copybtn');
  if (copy) copyCode(copy);
});
document.addEventListener('DOMContentLoaded', () => {
  const pick = document.getElementById('themepick');
  if (pick) {
    let saved = null;
    try { saved = localStorage.getItem(THEME_KEY); } catch { }
    if (saved && [...pick.options].some(o => o.value === saved)) pick.value = saved;
    pick.addEventListener('change', () => setTheme(pick.value));
    setTheme(pick.value);
  } else {
    // No picker (for example the themes page, one example per theme):
    // each example shows the theme named by its own combo.
    document.querySelectorAll('.example').forEach(example => {
      const combo = example.querySelector('.theme-combo');
      if (combo) example.querySelectorAll('.theme-combo').forEach(el =>
        el.classList.toggle('active', el === combo));
    });
  }
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  document.querySelectorAll('.example').forEach(ex => { if (!calm && ex.querySelector('.playbar')) setPlaying(ex, true); });
  const search = document.getElementById('search');
  if (search) search.addEventListener('input', () => {
    const q = search.value.trim().toLowerCase();
    document.querySelectorAll('.example[data-search]').forEach(el => { el.hidden = !el.dataset.search.includes(q); });
    document.querySelectorAll('h2[data-search]').forEach(h => {
      let next = h.nextElementSibling, any = false;
      while (next && next.tagName !== 'H2') { if (next.matches('.example') && !next.hidden) any = true; next = next.nextElementSibling; }
      h.hidden = !any;
    });
  });
});
