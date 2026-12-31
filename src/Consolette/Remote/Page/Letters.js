// How large a column is, and the font for lines, blocks and dots, made for exactly this size.

// ---------------------------------------------------------------- one column
const Family = 'ui-monospace, Menlo, Monaco, "Cascadia Mono", "Cascadia Code", Consolas, "Roboto Mono", "DejaVu Sans Mono", "Liberation Mono", monospace';
let wide = 9, high = 18, dots = 1, fonts = 0, faces = [], isDrawn = false;

// The size of the letters follows from the width of a column, so every font gives the same number of columns. A column and a row have whole dots of
// the screen, or there would be thin gaps in lines and blocks.
async function measure() {
  dots = devicePixelRatio || 1;
  const style = page.text.style, across = sign => { page.probe.textContent = sign.repeat(64); return page.probe.getBoundingClientRect().width / 64; };
  const wanted = (isTouch && innerWidth < 700 ? 7.7 : 9) * parseFloat(getComputedStyle(document.documentElement).fontSize) / 16;
  wide = Math.max(1, Math.round(wanted * dots)) / dots;
  [view.style.margin, style.fontFamily, style.fontSize, style.letterSpacing] = ['', Family, '100px', '0px'];
  view.style.margin = `${Math.round(parseFloat(getComputedStyle(view).marginTop) * dots) / dots}px`;
  // A browser takes only hundredths for the size of a font, and it can ignore a very small letter spacing. In a long row that would add up.
  let size = 100;
  for (let i = 0; i < 3; i++) style.fontSize = `${size = Math.round(100 * size * wide / across('0')) / 100}px`;
  const natural = across('0');
  style.letterSpacing = `${wide - natural}px`;
  const spacing = across('0') - natural, step = dots % 1 ? 1 / dots : 1, pen = document.createElement('canvas').getContext('2d'); // some browsers round a third of a point
  pen.font = `${size}px ${Family}`;
  const { fontBoundingBoxAscent: above, fontBoundingBoxDescent: below } = pen.measureText('0');
  high = Math.round(Math.max(2 * wide, above + below) / step) * step;
  const base = Math.round(((high - above - below) / 2 + above) * dots), old = faces;
  try {
    // The second time only when the browser has made its own size out of ours.
    for (let i = 0, off = 1; i < 2 && Math.abs(off) > .0001; i++) {
      const font = makeFont(Math.round(wide * dots), Math.round(high * dots), base, (wide - spacing) * dots, size * dots), name = `Lines${++fonts}`;
      const both = ['normal', 'italic'].map(slant => new FontFace(name, font, { style: slant, weight: '1 1000', unicodeRange: 'U+20, U+2500-259F, U+2800-28FF' }));
      await Promise.all(both.map(face => face.load()));
      both.forEach(face => document.fonts.add(face));
      faces = [...faces, ...both];
      style.fontFamily = `${name}, ${Family}`;
      off = across('\u2588') / wide - 1;
      size *= 1 + off;
    }

    isDrawn = true;
    old.forEach(face => document.fonts.delete(face));
    faces = faces.slice(-2);
  } catch {
    isDrawn = false; // the signs of the other font are nearly as good
    style.fontFamily = Family;
  }

  page.probe.textContent = '';
  document.documentElement.style.setProperty('--high', `${high}px`);
  fits.clear();
  if (!isSimple) for (const row of [...main.rows, ...whole.rows]) fresh.add(row);
}

// ---------------------------------------------------------------- the font with lines, blocks and dots
// These signs have to touch their neighbors, and in most fonts they do not. So the page makes a font for them with exactly the dots of this screen.
// For every line from U+2500 on two digits, with two bits each for the arms to the left, up, to the right and down: 1 is light, 2 heavy, 3 double.
const Arms = '112244881122448811224488506090a041428182142418280506090a546458949868a4a845464985894a868a515261629192a1a215162526191a292a55566566'
  + '5995995a6996a56aa69aa9aa1122448833cc70d0f043c1c3341c3c070d0f74dcfc47cdcf73d1f3371d3f77ddff50410514000000010410400208208021841248';
const Dashes = { 0x2504: 3, 0x2505: 3, 0x2506: 3, 0x2507: 3, 0x2508: 4, 0x2509: 4, 0x250a: 4, 0x250b: 4, 0x254c: 2, 0x254d: 2, 0x254e: 2, 0x254f: 2 };

/** The outlines of a sign in dots of the screen: lists of points, clockwise. */
function shapeOf(code, across, down) {
  const field = new Uint8Array(across * down), shapes = [];
  const fill = (left, top, right, bottom, on = 1) => {
    for (let y = Math.max(0, top); y < Math.min(down, bottom); y++) field.fill(on, y * across + Math.max(0, left), y * across + Math.max(0, Math.min(across, right)));
  };
  const light = Math.max(1, Math.round(across / 9)), more = Math.max(1, light >> 1), x = (across - light) >> 1, y = (down - light) >> 1;

  if (code >= 0x2800) {
    const size = Math.max(1, Math.round(across / 4.5));
    for (let bit = 0; bit < 8; bit++) {
      if (!(code >> bit & 1)) continue;
      const column = bit < 6 ? Math.floor(bit / 3) : bit - 6, row = bit < 6 ? bit % 3 : 3;
      const left = Math.round((column + .5) * across / 2 - size / 2), top = Math.round((row + .5) * down / 4 - size / 2);
      fill(left, top, left + size, top + size);
    }
  } else if (code >= 0x2580) {
    const kind = code - 0x2580, part = (all, eighths) => Math.round(all * eighths / 8);
    if (kind === 0) fill(0, 0, across, part(down, 4));
    else if (kind <= 8) fill(0, part(down, 8 - kind), across, down);
    else if (kind <= 15) fill(0, 0, part(across, 16 - kind), down);
    else if (kind === 16) fill(part(across, 4), 0, across, down);
    else if (kind <= 19) fill(0, 0, across, down); // shades are a whole block with a weaker color
    else if (kind === 20) fill(0, 0, across, part(down, 1));
    else if (kind === 21) fill(part(across, 7), 0, across, down);
    else {
      // The quarters: 1 is the upper left one, 2 the upper right one, 4 and 8 the ones below.
      const quarters = [4, 8, 1, 13, 9, 7, 11, 2, 6, 14][kind - 22], half = [part(across, 4), part(down, 4)];
      for (let i = 0; i < 4; i++) {
        if (quarters >> i & 1) fill(i & 1 ? half[0] : 0, i & 2 ? half[1] : 0, i & 1 ? across : half[0], i & 2 ? down : half[1]);
      }
    }
  } else if (code >= 0x2571 && code <= 0x2573) {
    const reach = light / 2 * Math.hypot(across, down) / down;
    if (code !== 0x2572) shapes.push([[across - reach, 0], [across + reach, 0], [reach, down], [-reach, down]]);
    if (code !== 0x2571) shapes.push([[-reach, 0], [reach, 0], [across + reach, down], [across - reach, down]]);
  } else if (code >= 0x256d && code <= 0x2570) {
    // A quarter of a ring from the middle of one side to the middle of the next one.
    const right = code === 0x256d || code === 0x2570 ? 1 : -1, low = code === 0x256d || code === 0x256e ? 1 : -1;
    const [startX, startY] = [x + light / 2, y + light / 2], radius = right > 0 ? across - startX : startX, end = low > 0 ? down : 0, points = [];
    for (const edge of [light / 2, -light / 2]) {
      const arc = [[startX - right * edge, end]];
      for (let i = 0; i <= 8; i++) {
        const angle = i / 8 * Math.PI / 2;
        arc.push([startX + right * (radius - (radius + edge) * Math.cos(angle)), startY + low * (radius - (radius + edge) * Math.sin(angle))]);
      }

      points.push(...edge > 0 ? arc : arc.reverse());
    }

    shapes.push(points);
  } else if (code >= 0x2500) {
    const bits = parseInt(Arms.substr((code - 0x2500) * 2, 2), 16), arms = [0, 2, 4, 6].map(bit => bits >> bit & 3), half = [0, 0, more, light];
    // An arm before the middle and one behind it, first across and then, with x and y changed, down. "over" are the arms of the other direction.
    const draw = (before, behind, over, middle, side, length, put) => {
      const thick = Math.max(...over.map(arm => half[arm])), passes = over[0] === 3 && over[1] === 3 && !(before && behind);
      const inner = over.includes(3) ? light : over.includes(1) ? 0 : -light;
      return step => [before, behind].forEach((arm, second) => {
        if (!arm || (step === 'gap' ? arm !== 3 : step === 'light' && arm !== 1)) return;
        if (step === 'gap') {
          // The room between the two lines of a double one. It ends at a line that crosses.
          const [from, to] = second ? [middle + (inner === 0 ? light : inner < 0 ? 0 : light - inner), length] : [0, middle + (inner < 0 ? light : inner)];
          put(from, side, to, side + light, 0);
        } else {
          const reach = arm === 1 && passes ? -light : thick;
          const [from, to] = second ? [middle - reach, length] : [0, middle + light + reach];
          put(from, side - half[arm], to, side + light + half[arm], 1);
        }
      });
    };
    const flat = draw(arms[0], arms[2], [arms[1], arms[3]], x, y, across, fill);
    const steep = draw(arms[1], arms[3], [arms[0], arms[2]], y, x, down, (top, left, bottom, right, on) => fill(left, top, right, bottom, on));
    for (const step of ['all', 'gap', 'light']) [flat, steep].forEach(paint => paint(step));
    const dashes = Dashes[code] ?? 0;
    for (let i = 1; i <= dashes; i++) {
      const length = arms[0] ? across : down, gap = Math.max(1, Math.round(length / dashes / 3)), end = Math.round(i * length / dashes);
      if (arms[0]) fill(end - gap, 0, end, down, 0);
      else fill(0, end - gap, across, end, 0);
    }
  }

  // As few rectangles as possible instead of single dots.
  for (let top = 0; top < down; top++) {
    for (let left = 0; left < across; left++) {
      if (!field[top * across + left]) continue;
      let right = left, bottom = top + 1;
      while (right < across && field[top * across + right]) right++;
      while (bottom < down && field.subarray(bottom * across + left, bottom * across + right).every(Boolean)) bottom++;
      fill(left, top, right, bottom, 0);
      shapes.push([[left, top], [right, top], [right, bottom], [left, bottom]]);
    }
  }

  return shapes;
}

/** A font file in memory. All sizes are in dots: of a column, the line on which letters stand, the width that the browser gives a letter, and the size of the font. */
function makeFont(across, down, base, advance, size) {
  const Units = 16000, scale = Units / size, units = value => Math.round(value * scale), long = value => [value >>> 16, value & 65535];
  const codes = [0, 32, ...Array.from({ length: 160 }, (_, i) => 0x2500 + i), ...Array.from({ length: 256 }, (_, i) => 0x2800 + i)];
  const above = units(base), below = units(base - down), width = units(advance), glyphs = [], places = [0], lefts = [];
  let mostPoints = 0, mostShapes = 0;
  for (const code of codes) {
    const shapes = code > 32 ? shapeOf(code, across, down) : [], points = shapes.flat(), xs = points.map(point => units(point[0])), ys = points.map(point => units(base - point[1]));
    if (points.length) {
      const steps = values => values.map((value, i) => value - (i ? values[i - 1] : 0)), flags = [];
      for (let rest = points.length; rest > 0; rest -= 256) flags.push(0x0900 | Math.min(rest, 256) - 1);
      let last = -1;
      glyphs.push(shapes.length, Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys), ...shapes.map(shape => last += shape.length), 0, ...flags, ...steps(xs), ...steps(ys));
      if (glyphs.length % 2) glyphs.push(0);
    }

    [mostPoints, mostShapes] = [Math.max(mostPoints, points.length), Math.max(mostShapes, shapes.length)];
    places.push(glyphs.length * 2);
    lefts.push(points.length ? Math.min(...xs) : 0);
  }

  const name = [...'Lines'].map(letter => letter.charCodeAt(0));
  const tables = {
    'OS/2': [0, width, 400, 5, ...Array(25).fill(0), 0x6e6f, 0x6e65, 64, 32, 0x28ff, above, below, 0, above, -below],
    cmap: [0, 1, 3, 1, 0, 12, 4, 48, 0, 8, 8, 2, 0, 32, 0x259f, 0x28ff, 65535, 0, 32, 0x2500, 0x2800, 65535, 1 - 32, 2 - 0x2500, 162 - 0x2800, 1, 0, 0, 0, 0],
    glyf: glyphs,
    head: [1, 0, 1, 0, 0, 0, 0x5f0f, 0x3cf5, 3, Units, ...Array(8).fill(0), units(-across), below, units(2 * across), above, 0, 8, 2, 1, 0],
    hhea: [1, 0, above, below, 0, width, 0, 0, units(across), 1, ...Array(7).fill(0), 1],
    hmtx: [width, ...lefts],
    loca: places.flatMap(long),
    maxp: [1, 0, codes.length, mostPoints, mostShapes, 0, 0, 2, ...Array(8).fill(0)],
    name: [0, 4, 54, ...[1, 2, 4, 6].flatMap(kind => [3, 1, 0x409, kind, name.length * 2, 0]), ...name],
    post: [3, 0, 0, 0, 0, 0, 0, 1, ...Array(8).fill(0)],
  };
  const tags = Object.keys(tables), head = [1, 0, tags.length, 128, 3, tags.length * 16 - 128], body = [];
  for (const tag of tags) {
    const words = tables[tag], letters = [...tag].map(letter => letter.charCodeAt(0)), start = 12 + tags.length * 16 + body.length * 2;
    head.push(letters[0] << 8 | letters[1], letters[2] << 8 | letters[3], 0, 0, ...long(start), ...long(words.length * 2));
    for (const word of words) body.push(word);
    if (words.length % 2) body.push(0);
  }

  const file = new DataView(new ArrayBuffer((head.length + body.length) * 2));
  [...head, ...body].forEach((word, i) => file.setUint16(i * 2, word & 65535));
  return file.buffer;
}
