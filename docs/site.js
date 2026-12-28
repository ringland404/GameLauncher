{
const $ = (s, el = document) => el.querySelector(s), $$ = (s, el = document) => [...el.querySelectorAll(s)];
const still = matchMedia('(prefers-reduced-motion: reduce)');
const root = document.documentElement, tiles = $('#tiles'), glow = $('#glow'), over = $('#over'), status = $('#status');

// Card and Play colors, from UI/Theming.cs and UI/MoreThemes.cs.
const looks = {
  sunset: { play: ['#F0207F', '#B818C9', '#7A2BE8'], sky: ['#1B0A2B', '#5A1478', '#C2267C', '#FF8A4C'], light: '#FFD9A0' },
  nova: { play: ['#3F7DFF', '#7A4DFF', '#D8489F'], sky: ['#070B26', '#2A2384', '#7A3BC4', '#3DA9E8'], light: '#E4F4FF' },
  toxic: { play: ['#8FBF0A', '#2E9E1C', '#0B6B3A'], sky: ['#050F04', '#0F4A18', '#2E9E1C', '#B4DC1E'], light: '#F0FFC0' },
  inferno: { play: ['#C55214', '#E9160B', '#93702A'], sky: ['#190201', '#660A04', '#BF4F13', '#FFC24A'], light: '#FFE6B6' },
  tempest: { play: ['#1E8092', '#1C70EC', '#6B787B'], sky: ['#030C19', '#0C3066', '#27A8BF', '#DDF8FF'], light: '#F1FCFF' },
  zone: { play: ['#B3600E', '#5C7D67', '#7D7819'], sky: ['#121914', '#4B6653', '#BF670F', '#E8E030'], light: '#FFFBAD' },
  frost: { play: ['#567A8E', '#4079B1', '#72767B'], sky: ['#091119', '#254666', '#74A5BF', '#E4EDF5'], light: '#F7FBFF' },
  abyss: { play: ['#178476', '#09837E', '#437E8B'], sky: ['#011918', '#076661', '#22BFAB', '#7BE8FF'], light: '#CAF5FF' },
  glitch: { play: ['#E22544', '#0C8193', '#16828B'], sky: ['#021619', '#085A66', '#BF1F39', '#29F0FF'], light: '#A9F9FF' },
  terminal: { play: ['#00882D', '#00882E', '#617C69'], sky: ['#001908', '#006622', '#00BF3F', '#C8FFD8'], light: '#E9FFEF' },
  bloodmoon: { play: ['#E7182F', '#E71838', '#7B756B'], sky: ['#190206', '#660A18', '#BF1427', '#F0E6D2'], light: '#FFFAF2' },
  goldrush: { play: ['#917121', '#9D6C0E', '#7B7565'], sky: ['#191102', '#664609', '#BF962B', '#FFF3D0'], light: '#FFFAEC' },
};
let look = 'sunset';

// ---------- Made-up games, each with a small pixel cover drawn in the theme's colors ----------
const W = 40, H = 60;
const hash = (i, n = 0) => Math.abs(Math.sin(i * 127.1 + n * 311.7 + 3.7) * 43758.5453) % 1;
const disc = (p, x, y, r, c) => { for (let j = -r; j <= r; j++) { const w = Math.round(Math.sqrt(r * r - j * j)); p(x - w, y + j, w * 2, 1, c); } };
const ridge = (p, base, tall, seed, c) => { for (let x = 0; x < W; x++) { const y = Math.round(base - tall * Math.abs(Math.sin(x / 7 + seed) * .7 + Math.sin(x / 3.1 + seed * 2) * .3)); p(x, y, 1, H - y, c); } };
const water = (p, y, s) => { p(0, y, W, H - y, s[0]); for (let i = 0; i < 26; i++) p(hash(i) * W, y + 1 + hash(i, 1) * (H - y), 3 + hash(i, 2) * 8, 1, s[1 + i % 3]); };
const games = [
  ['Amber Tides', 31, 0, (p, s, l) => { disc(p, 20, 34, 11, l); water(p, 38, s); }],
  ['Ashfall Courier', 4, 0, (p, s, l) => { ridge(p, 44, 18, 1, s[1]); ridge(p, 54, 12, 4, s[0]); for (let i = 0; i < 40; i++) p(hash(i) * W, hash(i, 1) * H, 1, 1, l); }],
  ['Copper Moon', 58, 1, (p, s, l) => { disc(p, 20, 30, 14, l); disc(p, 15, 26, 3, s[3]); disc(p, 25, 33, 4, s[3]); disc(p, 18, 38, 2, s[3]); ridge(p, 58, 10, 2, s[0]); }],
  ['Echo Harbor', 20, 0, (p, s, l) => { for (let i = 0; i < 20; i++) p(20 + i, 25 - i / 3, 1, 3 + i * .6, s[3]); p(16, 28, 6, 20, l); p(16, 33, 6, 4, s[2]); p(16, 41, 6, 4, s[2]); p(15, 23, 8, 5, s[0]); p(17, 24, 4, 3, l); water(p, 47, s); }],
  ['Far Lantern', 12, 0, (p, s, l) => { ridge(p, 52, 9, 3, s[1]); p(10, 24, 2, 36, s[0]); p(10, 24, 14, 2, s[0]); disc(p, 23, 33, 7, s[3]); p(20, 28, 7, 10, s[0]); p(21, 30, 5, 6, l); p(0, 55, W, 5, s[0]); }],
  ['Glass Orchard', 9, 1, (p, s, l) => { for (const [x, y, r] of [[9, 34, 7], [30, 30, 8], [20, 40, 7]]) { p(x - 1, y, 2, 30, s[0]); disc(p, x, y, r, s[1]); disc(p, x - 2, y - 2, r - 3, s[2]); for (let i = 0; i < 4; i++) p(x - 4 + hash(i, x) * 8, y - 3 + hash(i, y) * 7, 2, 2, l); } p(0, 54, W, 6, s[0]); }],
  ['Hollow Circuit', 47, 0, (p, s, l) => { p(0, 18, W, H, s[0]); for (let i = 0; i < 9; i++) { const x = 2 + i * 4, y = 22 + hash(i) * 22; p(x, 18, 1, y - 18, s[1 + i % 3]); p(x - 1, y, 3, 3, i % 2 ? l : s[3]); p(x, y + 8, 1, H, s[1 + i % 3]); } }],
  ['Iron Petals', 6, 0, (p, s, l) => { p(19, 34, 2, 26, s[0]); for (let a = 0; a < 6; a++) disc(p, Math.round(20 + 8 * Math.cos(a * 1.047)), Math.round(31 + 8 * Math.sin(a * 1.047)), 5, a % 2 ? s[0] : s[1]); disc(p, 20, 31, 4, l); p(14, 49, 5, 2, s[0]); p(21, 45, 6, 2, s[0]); }],
  ['Juniper Road', 15, 0, (p, s, l) => { disc(p, 20, 30, 7, l); ridge(p, 37, 6, 5, s[1]); p(0, 36, W, 24, s[0]); for (let y = 36; y < H; y++) { const w = 1 + (y - 36) * .7; p(20 - w, y, w * 2, 1, s[1]); if (y % 6 < 3) p(20, y, 1, 1, l); } }],
  ['Neon Drifters', 83, 0, (p, s, l) => { disc(p, 28, 26, 8, s[3]); for (let i = 0; i < 8; i++) { const y = 26 + hash(i) * 18; p(i * 5, y, 5, H, i % 2 ? s[0] : s[1]); for (let k = 0; k < 7; k++) if (hash(i, k) > .4) p(i * 5 + 1 + (k % 2) * 2, y + 3 + k * 4, 1, 2, k % 3 ? s[3] : l); } }],
];
const recent = [4, 9, 3, 6, 2];

games.forEach(([name, hours, fav], i) => {
  const b = document.createElement('button');
  b.type = 'button'; b.className = 'tile'; b.dataset.i = i; b.setAttribute('aria-label', `Play ${name}, ${hours} hours played`);
  b.innerHTML = `<canvas width="${W}" height="${H}"></canvas><b>${name}</b>${fav ? '<svg viewBox="0 0 16 15" width="16" height="15"><path d="M8 14C3 10 0 7.4 0 4.2 0 1.8 1.8 0 4.1 0 5.6 0 7.1.8 8 2 8.9.8 10.4 0 11.9 0 14.2 0 16 1.8 16 4.2 16 7.4 13 10 8 14Z"/></svg>' : ''}<span class="more">${hours} h played<i>Play</i></span>`;
  tiles.append(b);
});
const all = $$('.tile');

function paintCovers() {
  const { sky, light } = looks[look];
  all.forEach((tile, i) => {
    const c = $('canvas', tile).getContext('2d');
    const p = (x, y, w, h, color) => { c.fillStyle = color; c.fillRect(Math.round(x), Math.round(y), Math.max(1, Math.round(w)), Math.max(1, Math.round(h))); };
    // A dithered sky, like the logo's pixel art.
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const t = Math.min(2.99, y / 46 * 3), dither = ((x % 2) * 2 + (y % 2) * (x % 2 ? -1 : 3)) / 4 + .12;
      p(x, y, 1, 1, sky[Math.floor(t) + (t % 1 > dither ? 1 : 0)]);
    }
    for (let k = 0; k < 9; k++) p(hash(k, i + 5) * W, hash(k, i + 9) * 20, 1, 1, light);
    games[i][3](p, sky, light);
  });
}

// ---------- The light around the chosen tile, after UI/Effects ----------
const PAD = 60, g = glow.getContext('2d'), o = over.getContext('2d');
const starColors = ['#FF5CB8', '#9A6BFF', '#4A9BFF', '#3DEBE0', '#FFD05C', '#FF7E57'];
const rgba = (hex, a) => { const n = parseInt(hex.slice(1), 16); return `rgba(${n >> 16},${n >> 8 & 255},${n & 255},${a})`; };
let active = null, gw = 0, gh = 0;

// A place on the tile's edge and the way out from it, for a share of the way around.
function edge(share) {
  let d = share % 1 * 2 * (gw + gh);
  if (d < gw) return [d, 0, 0, -1];
  if ((d -= gw) < gh) return [gw, d, 1, 0];
  if ((d -= gh) < gw) return [gw - d, gh, 0, 1];
  return [0, gh - (d - gw), -1, 0];
}
function spot(x, y, r, stops) {
  const f = g.createRadialGradient(x, y, 0, x, y, r);
  stops.forEach(([at, c]) => f.addColorStop(at, c));
  return f;
}
function outline(style, width) {
  g.beginPath(); g.roundRect(-.75, -.75, gw + 1.5, gh + 1.5, 12); g.lineWidth = width; g.strokeStyle = style; g.stroke();
}
function turning(colors, angle) {
  const wide = g.createConicGradient(angle, gw / 2, gh / 2);
  [...colors, colors[0]].forEach((c, i) => wide.addColorStop(i / colors.length, c));
  g.globalAlpha = .28; outline(wide, 9); g.globalAlpha = 1; outline(wide, 2.5);
}
function star(x, y, size, color, shine) {
  if (size < .4 || shine < .05) return;
  g.globalAlpha = shine; g.fillStyle = color;
  g.beginPath(); g.ellipse(x, y, size * 2.3, size * .3, 0, 0, 7); g.ellipse(x, y, size * .3, size * 2.3, 0, 0, 7); g.fill();
  g.globalAlpha = shine * .3; g.beginPath(); g.arc(x, y, size * 1.3, 0, 7); g.fill();
  g.globalAlpha = shine; g.fillStyle = '#fff'; g.beginPath(); g.arc(x, y, size * .4, 0, 7); g.fill(); g.globalAlpha = 1;
}
const puffsOf = colors => colors.map((color, n) => {
  const c = document.createElement('canvas'); c.width = c.height = 96;
  const x = c.getContext('2d');
  for (let i = 0; i < 22; i++) {
    const a = hash(i, n) * 6.28, d = hash(i, n + 4) * 26, r = 9 + hash(i, n + 8) * 13, px = 48 + Math.cos(a) * d, py = 48 + Math.sin(a) * d;
    const f = x.createRadialGradient(px, py, 0, px, py, r); f.addColorStop(0, rgba(color, .3)); f.addColorStop(1, rgba(color, 0));
    x.fillStyle = f; x.fillRect(0, 0, 96, 96);
  }
  return c;
});
const puffs = puffsOf(['#4CFF2E', '#A8E812', '#12A83C', '#2F6B12']), mist = puffsOf(['#E01830', '#A00C20', '#680816', '#C03028']);
const cycle = (i, t, len) => { const k = t / len + hash(i, 77); return [Math.floor(k), k % 1]; };

function smoke(t, count, puffs) {
  for (let i = 0; i < count; i++) {
    const [life, age] = cycle(i, t, 2.6 + 2.2 * hash(i)), [x, y, ax, ay] = edge(hash(i, life + 1)), under = ay > 0;
    const push = 56 * (under ? .1 + .3 * age : .02 + .25 * age), r = 56 * (.32 + .4 * age) * (.7 + .5 * hash(i, life + 2));
    g.globalAlpha = Math.sin(Math.PI * age ** .7) * .8;
    g.save(); g.translate(x + ax * push + Math.sin(age * 4 + i) * 8, y + ay * push - (under ? 0 : 34 * age)); g.rotate(hash(i, life + 3) * 6.28 + age);
    g.drawImage(puffs[i % 4], -r, -r, r * 2, r * 2); g.restore();
  }
  g.globalAlpha = 1;
}
// Soft light, a small bright dot, and a line through points.
function blob(x, y, rx, ry, color, a) {
  if (a < .03 || rx < .5) return;
  g.save(); g.globalAlpha = Math.min(1, a); g.translate(x, y); g.scale(1, ry / rx); g.fillStyle = spot(0, 0, rx, [[0, color], [.4, rgba(color, .45)], [1, rgba(color, 0)]]); g.fillRect(-rx, -rx, rx * 2, rx * 2); g.restore();
}
function dot(x, y, r, color, a) { blob(x, y, r * 3, r * 3, color, a * .5); g.globalAlpha = Math.max(0, Math.min(1, a)); g.fillStyle = color; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); g.globalAlpha = 1; }
function line(points, color, width, a) { g.globalAlpha = Math.max(0, a); g.strokeStyle = color; g.lineWidth = width; g.lineJoin = 'round'; g.beginPath(); points.forEach(p => g.lineTo(...p)); g.stroke(); g.globalAlpha = 1; }
function bat(x, y, size, beat, a) {
  const l = Math.sin(beat) * .75, half = [[.04, -.24], [.14, -.4], [.16, -.12], [.35, -.16], [.95, -.3 - l * .8], [1.25, .22 - l], [.85, .08 - l * .7], [.6, .3 - l * .4], [.3, .12], [0, .35]];
  g.globalAlpha = Math.max(0, a); g.fillStyle = '#F0E2CC'; g.beginPath();
  for (const [px, py] of [...half, ...half.slice(0, -1).reverse().map(([px, py]) => [-px, py])]) g.lineTo(x + px * size, y + py * size);
  g.fill(); g.globalAlpha = 1;
}
// Calm most of the time, with short bursts.
const trouble = t => { const part = t / 1.7 % 1; return part < .3 ? Math.sin(Math.PI * part / .3) : 0; };

const effects = {
  sunset(t) {
    [['#FF2D95', '#FF2D95', 0], ['#8B3DFF', '#E01CFF', .5]].forEach(([halo, line, off]) => {
      const [x, y] = edge(t / 7 + off + .15);
      g.fillStyle = spot(x, y, 58, [[0, rgba(halo, .85)], [.25, rgba(halo, .48)], [.55, rgba(halo, .17)], [1, rgba(halo, 0)]]);
      g.fillRect(-PAD, -PAD, gw + 2 * PAD, gh + 2 * PAD);
      outline(spot(x, y, 170, [[0, '#fff'], [.2, line], [.6, rgba(line, .5)], [1, rgba(line, 0)]]), 2.5);
    });
  },
  nova(t) {
    turning(starColors, t / 7 * 6.28);
    for (let i = 0; i < 3; i++) {
      const [life, age] = cycle(i + 500, t, 2.7), [x, y, ax, ay] = edge(hash(i + 9, life)), color = starColors[(i + life) % 6], fade = (1 - age) ** 2;
      g.globalAlpha = fade * .8; g.strokeStyle = color; g.lineWidth = .6 + 1.8 * fade;
      g.beginPath(); g.arc(x + ax * 7, y + ay * 7, 44 * (1 - (1 - age) ** 3), 0, 7); g.stroke(); g.globalAlpha = 1;
    }
    for (let i = 0; i < 30; i++) {
      const [life, age] = cycle(i, t, 1.5 + 1.9 * hash(i)), [x, y, ax, ay] = edge(hash(i, life + 1)), shine = Math.sin(Math.PI * age);
      const out = 56 * (.04 + (.25 + .5 * hash(i, life + 3)) * age);
      star(x + ax * out, y + ay * out, 56 * (.05 + .11 * hash(i, life + 4)) * shine, starColors[(i + life) % 6], shine);
    }
  },
  toxic(t) {
    smoke(t, 46, puffs);
    turning(['#0D5A1E', '#5CFF3A', '#C6F51E', '#147A2C'], t / 9 * 6.28);
  },
  inferno(t) {
    turning(['#B01406', '#FF7A1A', '#FFC850', '#C01C08'], t / 3 * 6.28);
    for (let i = 0; i < 70; i++) {
      const [life, age] = cycle(i, t, .65 + .6 * hash(i)), [x, y, , ay] = i % 2 ? edge(hash(i, life + 1)) : [gw * hash(i, life + 1), 0, 0, -1], under = ay > 0;
      const size = 56 * (under ? .4 : .66) * (.7 + .5 * hash(i, life + 3)) * (1 - .7 * age), rise = 48 * (under ? .08 : 1) * age * (.6 + .7 * hash(i, life + 2));
      blob(x + Math.sin(t * 5 + i * 1.7) * 6 * age, y - rise, size * .55, size * 1.2, ['#FFF0B8', '#FFB030', '#FF6A14', '#D82208'][Math.min(3, Math.floor(age * 3 + .4 + hash(i, life + 4) * 1.2))], Math.min(1, age * 7) * (1 - age * .75) * .7);
    }
    for (let i = 0; i < 14; i++) {
      const [life, age] = cycle(i + 300, t, 1.5 + 1.3 * hash(i, 1));
      dot(gw * hash(i, life + 11) + Math.sin(age * 6 + i) * 12, -58 * age - 4, 1.8 * (1 - .5 * age), '#FFB030', 1 - age);
    }
  },
  tempest(t) {
    turning(['#1A58B8', '#35E0FF', '#E8FBFF', '#143C90'], t / 5 * 6.28);
    for (let i = 0; i < 8; i++) {
      const [life, age] = cycle(i, t, .55 + .7 * hash(i));
      if (age > .72) continue; // A short rest before it strikes elsewhere.
      const shape = life * 16 + Math.floor(age * 7), strength = (1 - age / .72) ** .6, start = hash(i, life + 1), leaps = hash(i, life + 2) < .4, points = [];
      for (let b = 0; b < 9; b++) {
        const part = b / 8, [x, y, ax, ay] = edge(start + (leaps ? .015 : .05 + .1 * hash(i, life + 3)) * part), jag = (hash(i * 31 + b, shape) - .5) * 19;
        const out = leaps ? 53 * part : 24 * Math.sin(Math.PI * part) + Math.abs(jag) * .6;
        points.push([x + ax * out - (leaps ? ay * jag : 0), y + ay * out + (leaps ? ax * jag : 0)]);
      }
      line(points, '#35E0FF', 5, strength * .3); line(points, '#F2FDFF', 1.5, strength);
      blob(...points[0], 20, 20, '#35E0FF', strength * .7);
    }
  },
  zone(t) {
    for (let i = 0; i < 3; i++) {
      const [, age] = cycle(i, t + i * .9, 2.8), points = [];
      for (let b = 0; b <= 60; b++) {
        const turn = b % 60 / 60, [x, y, ax, ay] = edge(turn), wave = Math.sin(turn * 69.1 + t * 6 + i * 2) * 3 + Math.sin(turn * 31.4 - t * 4) * 4, out = 45 * age + wave * (.4 + age);
        points.push([x + ax * out, y + ay * out]);
      }
      const strength = Math.sin(Math.PI * Math.min(1, age * 1.1 + .08)), color = i % 2 ? '#74B09C' : '#F07A12';
      line(points, color, 5, strength * .15); line(points, color, 1.4, strength * .7);
    }
    turning(['#8E3408', '#F08214', '#ECE034', '#4E8070'], t / 6 * 6.28);
    for (let i = 0; i < 26; i++) {
      const [x, y, ax, ay] = edge(hash(i, 1) + t * (.05 + .07 * hash(i, 2))), out = 56 * (.15 + .55 * hash(i, 3) + .12 * Math.sin(t * 2 + i));
      dot(x + ax * out, y + ay * out, 1 + hash(i, 4), ['#ECE034', '#F07A12', '#74B09C'][i % 3], .55 + .35 * Math.sin(t * 5 + i * 2));
    }
  },
  frost(t) {
    turning(['#4C8FD0', '#E8F6FF', '#9BDCFF', '#3C6EA8'], t / 9 * 6.28);
    for (let i = 0; i < 30; i++) {
      const [life, age] = cycle(i, t, 2.2 + 2 * hash(i)), [x, y, ax, ay] = edge(hash(i, life + 1)), out = 50 * (.08 + .7 * age * hash(i, life + 2));
      star(x + ax * out + 6 * Math.sin(age * 4 + i), y + ay * out + 17 * age * age, 1.2 + 2 * hash(i, life + 3), i % 3 ? '#9BDCFF' : '#F4FAFF', Math.sin(Math.PI * age) * (.65 + .35 * Math.sin(t * 8 + i)));
    }
  },
  abyss(t) {
    turning(['#064A56', '#2CF0D8', '#189AB0', '#063A4A'], t / 8 * 6.28);
    for (let i = 0; i < 42; i++) {
      const [x, y, ax, ay] = edge(hash(i, 1) + t * (.04 + .06 * hash(i, 2))), out = 54 * (.38 + .3 * Math.sin(t * (.7 + hash(i, 3)) + i * 2)), r = 54 * (.07 + .11 * hash(i, 5));
      blob(x + ax * out, y + ay * out, r, r, i % 6 ? '#2CF0D8' : '#7A8CFF', .35 + .65 * (.55 + .45 * Math.sin(t * (1.5 + 2 * hash(i, 4)) + i)));
    }
    for (let i = 0; i < 16; i++) {
      const [life, age] = cycle(i + 60, t, 1.8 + 1.6 * hash(i, 1)), [x, y, ax, ay] = edge(hash(i, life + 6)), out = 54 * (.12 + .3 * age);
      g.globalAlpha = Math.min(1, age * 6) * Math.min(1, (1 - age) * 5) * .8; g.strokeStyle = '#DCFFFA'; g.lineWidth = 1;
      g.beginPath(); g.arc(x + ax * out + Math.sin(age * 9 + i) * 4, y + ay * out - 56 * age, 54 * (.035 + .07 * hash(i, life + 7)) * (.6 + .6 * age), 0, 7); g.stroke();
    }
    g.globalAlpha = 1;
  },
  glitch(t) {
    const bad = trouble(t), step = Math.floor(t * 11);
    ['#FF2048', '#18E8FF'].forEach((color, i) => {
      const side = i ? 1 : -1;
      g.save(); g.translate(side * (3 + 1.5 * Math.sin(t * 2.3) + bad * 14 * hash(i, step)), bad * (hash(i, step + 1) - .5) * 10);
      g.globalAlpha = .2; outline(color, 9); g.globalAlpha = .85; outline(color, 2); g.restore();
    });
    for (let i = 0; i < 26; i++) {
      if (hash(i, step + 3) > .22 + .6 * bad) continue;
      const half = Math.floor(step / 2), [x, y, ax, ay] = edge(hash(i, half + 4)), out = 39 * hash(i, half + 5);
      g.globalAlpha = .35 + .5 * hash(i, step + 6); g.fillStyle = i % 5 ? ['#FF2048', '#18E8FF'][i % 2] : '#fff';
      g.fillRect(x + ax * out - 8, y + ay * out, 52 * (.1 + .45 * hash(i, half + 7)), 1.5 + 4 * hash(i, half + 8));
    }
    g.globalAlpha = 1;
  },
  terminal(t) {
    const wide = 11, tall = 14.3, reach = 54, columns = Math.floor((gw + 2 * reach) / wide), rows = Math.floor((gh + 2 * reach) / tall);
    g.font = '600 13px "Cascadia Mono",Consolas,"Courier New",monospace';
    for (let c = 0; c < columns; c++) {
      const x = c * wide - reach, long = rows * (.35 + .4 * hash(c, 2)), head = (t * (9 + 12 * hash(c, 1)) + hash(c, 3) * 100) % (rows + long);
      for (let r = Math.max(0, Math.floor(head - long)); r <= Math.min(rows - 1, head); r++) {
        const y = (r + 1) * tall - reach;
        if (x > 2 && x + wide < gw - 2 && y - tall > 2 && y < gh - 2) continue; // Out of sight behind the tile.
        const rim = Math.min(1, Math.min(x + reach, gw + reach - x, y + reach, gh + reach - y) / 24), first = r === Math.floor(head);
        g.globalAlpha = Math.max(0, first ? rim : (1 - (head - r) / long) * rim); g.fillStyle = first ? '#D8FFE4' : '#00F050';
        g.fillText(hash(c * 97 + r, Math.floor(t * 3 + hash(c, r) * 3)) < .5 ? 0 : 1, x, y);
      }
    }
    g.globalAlpha = 1;
    turning(['#004818', '#00F050', '#B0FFC8', '#004818'], t / 6 * 6.28);
  },
  bloodmoon(t) {
    smoke(t, 40, mist);
    turning(['#5A0612', '#E81C34', '#F0C8B0', '#7A0A1C'], t / 9 * 6.28);
    for (let i = 0; i < 9; i++) {
      const [life, age] = cycle(i + 700, t, 1.7 + 1.3 * hash(i, 20)), [x, y, ax, ay] = edge(hash(i, life + 21)), out = 50 * (.1 + 1.1 * age), along = (hash(i, life + 22) - .5) * 80 * age;
      bat(x + ax * out - ay * along, y + ay * out + ax * along - 25 * age * age + Math.sin(t * 5 + i) * 3, 58 * (.1 + .1 * age), t * 17 + i, Math.min(1, age * 5) * Math.min(1, (1 - age) * 3) * .85);
    }
  },
  goldrush(t) {
    turning(['#8A5408', '#FFC42E', '#FFF6D8', '#B87810'], t / 5 * 6.28);
    for (let i = 0; i < 26; i++) {
      const [life, age] = cycle(i, t, 1.1 + .8 * hash(i)), [x, y, ax, ay] = edge(.62 + .76 * hash(i, life + 1)), push = 50 * (.5 + .7 * hash(i, life + 2)) * age, size = 58 * (.09 + .05 * hash(i, life + 4));
      const cx = x + ax * push + (hash(i, life + 3) - .5) * 50 * age, cy = y + ay * push + 50 * (2.3 * age * age - 1.5 * age), w = size * Math.max(.16, Math.abs(Math.cos(t * (7 + 5 * hash(i, life + 5)) + i)));
      g.globalAlpha = Math.min(1, age * 8) * Math.min(1, (1 - age) * 4);
      [['#A8680C', 1], ['#FFC42E', .8], ['#FFF6D8', .3]].forEach(([color, k]) => { g.fillStyle = color; g.beginPath(); g.ellipse(cx, cy, w * k, size * k, 0, 0, 7); g.fill(); });
    }
    g.globalAlpha = 1;
    for (let i = 0; i < 18; i++) {
      const [life, age] = cycle(i + 400, t, .7 + .8 * hash(i, 1)), [x, y, ax, ay] = edge(hash(i, life + 6)), out = 40 * hash(i, life + 7), shine = Math.sin(Math.PI * age);
      star(x + ax * out, y + ay * out, 4 * shine, i % 2 ? '#FFC42E' : '#FFF6D8', shine);
    }
  },
};

// Some themes also draw on top of the cover.
const branches = [];
(function grow(x, y, angle, long, deep) {
  const ex = x + Math.cos(angle) * long, ey = y + Math.sin(angle) * long;
  branches.push([x, y, ex, ey]);
  if (deep) for (let k = 1; k < 6; k++) for (const s of [-1, 1]) grow(x + (ex - x) * k / 6, y + (ey - y) * k / 6, angle + s * 1.05, long * .32 * (1.1 - k / 7), deep - 1);
  return grow;
})(0, 0, .3, 1, 2)(0, 0, .8, .85, 2)(0, 0, 1.28, 1, 2);
let born = 0;
const covers = {
  frost(t) {
    const grown = still.matches ? 1 : 1 - (1 - Math.min(1, Math.max(0, t - born) / 1.5)) ** 3;
    for (let corner = 0; corner < 4; corner++) {
      const size = gw * (corner < 2 ? .56 : .38) * grown;
      o.save(); o.translate(corner % 2 * gw, corner >> 1 && gh); o.scale(corner % 2 ? -1 : 1, corner > 1 ? -1 : 1);
      o.globalAlpha = .4 + .2 * Math.sin(t * .9 + corner * 1.6); o.strokeStyle = '#E4F4FF'; o.lineWidth = 1;
      o.beginPath(); for (const [a, b, c, d] of branches) { o.moveTo(a * size, b * size); o.lineTo(c * size, d * size); } o.stroke(); o.restore();
    }
  },
  glitch(t) {
    const bad = trouble(t), step = Math.floor(t * 11), art = $('canvas', active);
    o.fillStyle = '#0003'; for (let y = t * 12 % 4; y < gh; y += 4) o.fillRect(0, y, gw, 1.4);
    if (bad) for (let i = 0; i < 6; i++) {
      const at = hash(i, step) * .88, tall = .02 + .1 * hash(i, step + 1), shift = (hash(i, step + 2) - .5) * 40 * bad;
      o.imageSmoothingEnabled = false; o.drawImage(art, 0, at * H, W, tall * H, shift, at * gh, gw, tall * gh);
      o.globalAlpha = .7; o.fillStyle = i % 2 ? '#18E8FF' : '#FF2048'; o.fillRect(shift > 0 ? 0 : gw + shift, at * gh, Math.abs(shift), tall * gh); o.globalAlpha = 1;
    }
  },
};
function drawGlow(t) {
  g.clearRect(-PAD, -PAD, gw + 2 * PAD, gh + 2 * PAD);
  o.clearRect(0, 0, gw, gh);
  if (!active) return;
  effects[look](t);
  covers[look]?.(t);
}
function placeGlow() {
  glow.hidden = over.hidden = !active;
  if (!active) return;
  const w = active.offsetWidth, h = active.offsetHeight, dpr = Math.min(2, devicePixelRatio || 1);
  gw = w * 1.05; gh = h * 1.05;
  const cw = gw + 2 * PAD, ch = gh + 2 * PAD;
  glow.width = cw * dpr; glow.height = ch * dpr;
  glow.style.cssText = `width:${cw}px;height:${ch}px;left:${active.offsetLeft - (gw - w) / 2 - PAD}px;top:${active.offsetTop - (gh - h) / 2 - PAD}px`;
  g.setTransform(dpr, 0, 0, dpr, PAD * dpr, PAD * dpr);
  over.width = gw * dpr; over.height = gh * dpr;
  over.style.cssText = `width:${gw}px;height:${gh}px;left:${active.offsetLeft - (gw - w) / 2}px;top:${active.offsetTop - (gh - h) / 2}px`;
  o.setTransform(dpr, 0, 0, dpr, 0, 0);
  drawGlow(still.matches ? 1 : performance.now() / 1000);
}
function choose(tile) {
  if (tile === active) return;
  active?.classList.remove('on');
  active = tile;
  tile?.classList.add('on');
  born = performance.now() / 1000;
  placeGlow();
}

// Runs only while the launcher is on screen, 30 times a second like the real one.
let seen = false, frame = 0, last = 0;
function tick(now) {
  frame = 0;
  if (!seen || still.matches) return;
  if (now - last > 30) { last = now; drawGlow(now / 1000); }
  frame = requestAnimationFrame(tick);
}
const wake = () => { if (!frame) frame = requestAnimationFrame(tick); };
const watcher = new IntersectionObserver(([e]) => { seen = e.isIntersecting; wake(); });
watcher.observe(tiles);
still.addEventListener('change', () => { placeGlow(); wake(); });
const sizer = new ResizeObserver(() => { if (active && !active.offsetWidth) choose(shown()[0] ?? null); else placeGlow(); });
sizer.observe(tiles);

// ---------- Tabs, search and the random pick ----------
let tab = 'all';
const shown = () => all.filter(t => t.offsetWidth);
function filter() {
  const q = $('#search').value.trim().toLowerCase();
  all.forEach((t, i) => { t.hidden = !(games[i][0].toLowerCase().includes(q) && (tab === 'all' || (tab === 'fav' ? games[i][2] : recent.includes(i)))); });
  all.forEach(t => { t.style.display = t.hidden ? 'none' : ''; });
  tiles.classList.toggle('found', !!q || tab !== 'all');
  const left = shown();
  $('#none').hidden = left.length > 0;
  if (!left.includes(active)) choose(left[0] ?? null); else placeGlow();
}
$('#search').addEventListener('input', filter);
$$('[data-tab]').forEach(b => b.addEventListener('click', () => {
  tab = b.dataset.tab;
  $$('[data-tab]').forEach(o => o.setAttribute('aria-pressed', o === b));
  filter();
}));
$('#random').addEventListener('click', () => {
  const others = shown().filter(t => t !== active);
  if (!others.length) return;
  choose(others[Math.floor(Math.random() * others.length)]);
  status.textContent = `How about ${games[active.dataset.i][0]}?`;
});
all.forEach(t => {
  t.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse') choose(t); });
  t.addEventListener('focus', () => { if (t.matches(':focus-visible')) choose(t); });
  t.addEventListener('click', () => { if (t === active) launch(games[t.dataset.i][0]); else choose(t); }); // On touch, the first tap only selects.
});

// ---------- The rocket truck, from UI/RocketLaunch.cs ----------
const truck = [
  '..............RRR...........', '...........RRRRRR...........', '........RRRRRRRRR...........', '.....RRRRRRRRR....MMMMMMM...',
  '...RRRRRRRRR......MWWMWWMM..', '...RRRRRR.........MWWMWWMM..', '....RRR.DD........MMMMMMMMM.', '...MMMMMMMMMMMMMMMMMMMMMMMM.',
  '...MMMMMMMMMMMMMMMMMMMMMMMLL', '...DKKKDDKKKDDDDDDDDKKKDDDD.', '....KDK..KDK........KDK.....', '....KKK..KKK........KKK.....'];
const rocket = ['FF............', '.FFBBBBBBNN...', '.BBBBBBBBNNNN.', '.FFBBBBBBNN...', 'FF............'];
const shade = (hex, k) => { const n = parseInt(hex.slice(1), 16); return `rgb(${(n >> 16) * k},${(n >> 8 & 255) * k},${(n & 255) * k})`; };
let flying = false;

function launch(name) {
  status.textContent = `${name} would be running now, with the launcher hidden in your tray.`;
  if (flying || still.matches) return;
  flying = true;
  const c = document.createElement('canvas'), x = c.getContext('2d'), w = innerWidth, h = innerHeight, dpr = Math.min(2, devicePixelRatio || 1);
  c.id = 'launch'; c.width = w * dpr; c.height = h * dpr; c.setAttribute('aria-hidden', 'true');
  document.body.append(c);
  const colors = looks[look].play, [first, body, tip] = colors, size = Math.min(2.4, Math.max(w < 600 ? .6 : 1, w / 900)), cell = 6 * size;
  const paint = { R: shade(first, .75), M: shade(body, .62), D: shade(body, .34), K: '#3A3642', W: tip, L: '#fff', B: tip, N: first, F: body };
  const sprite = rows => rows.forEach((row, j) => [...row].forEach((k, i) => { if (paint[k]) { x.fillStyle = paint[k]; x.fillRect(i * cell, j * cell, cell + .4, cell + .4); } }));
  const FIRE = .5, GONE = 1.3, END = 1.6, clamp = v => Math.min(1, Math.max(0, v));
  const start = performance.now();

  requestAnimationFrame(function step(now) {
    const t = Math.max(0, (now - start) / 1000);
    if (t >= END) { c.remove(); flying = false; return; }
    x.setTransform(dpr, 0, 0, dpr, 0, 0); x.clearRect(0, 0, w, h);
    const fade = clamp((END - t) / .25);
    x.globalAlpha = fade; x.fillStyle = `rgba(0,0,0,${.59 * clamp(t / .25)})`; x.fillRect(0, 0, w, h);
    const long = 28 * cell, kick = t < FIRE ? 0 : Math.exp(-(t - FIRE) * 7) * 16 * size;
    const ax = -long + (long + w * .06) * (1 - (1 - clamp(t / .42)) ** 3) - kick, ay = h - 12 * cell - 34;
    const fx = ax + 15 * cell + kick, fy = ay + cell;
    const path = p => [(1 - p) ** 2 * fx + 2 * (1 - p) * p * (fx + w * .42) + p * p * w * 1.04, (1 - p) ** 2 * fy + 2 * (1 - p) * p * (fy - h * .24) - p * p * h * .05];
    const ball = (px, py, r, color, a) => { const f = x.createRadialGradient(px, py, 0, px, py, r); f.addColorStop(0, rgba(color, a)); f.addColorStop(1, rgba(color, 0)); x.fillStyle = f; x.fillRect(px - r, py - r, r * 2, r * 2); };
    const flight = t < FIRE ? 0 : ((t - FIRE) / (GONE - FIRE)) ** 1.7;
    if (t >= FIRE) for (let i = 0; i < 70; i++) {
      const at = i / 70 * 1.15;
      if (at > flight) break;
      const age = (t - FIRE - (GONE - FIRE) * at ** (1 / 1.7)) / .65;
      if (age > 1 || age < 0) continue;
      const [px, py] = path(at);
      ball(px + (hash(i + 99) - .5) * 30 * age * size, py + ((hash(i) - .5) * 70 + 26) * age * size, (9 + 34 * age) * (.6 + .7 * hash(i + 200)) * size,
        age < .12 ? '#FFFFFF' : colors[Math.min(2, Math.floor(age * 3))], .8 * (1 - age) ** 1.4);
    }
    if (t >= FIRE && t < FIRE + .3) ball(fx, fy, 150, first, 1 - (t - FIRE) / .3);
    x.save(); x.translate(ax, ay); sprite(truck); x.restore();
    if (t >= FIRE && flight < 1.15) {
      const [px, py] = path(flight), [qx, qy] = path(flight + .01);
      x.save(); x.translate(px, py); x.rotate(Math.atan2(qy - py, qx - px)); x.translate(-7 * cell, -2.5 * cell); sprite(rocket); x.restore();
    }
    requestAnimationFrame(step);
  });
}

// ---------- Themes ----------
function wear(name) {
  look = name;
  born = performance.now() / 1000;
  root.dataset.look = name;
  $$('[data-logo]').forEach(i => { i.src = `img/logo-${name}.png`; });
  $$('[data-set]').forEach(b => b.setAttribute('aria-pressed', b.dataset.set === name));
  paintCovers();
  placeGlow();
}
$$('[data-set]').forEach(b => b.addEventListener('click', () => wear(b.dataset.set)));
$('#oled').addEventListener('click', e => {
  const on = e.currentTarget.getAttribute('aria-pressed') !== 'true';
  e.currentTarget.setAttribute('aria-pressed', on);
  $('#demo').classList.toggle('open', !on);
});
wear('sunset');
choose(all[1]);
}
