'use strict';
/* Follow My Line — 전시용 홍보영상 (1920x1080 · 30fps · 48초)
 * 모든 장면은 시간 t(초)의 순수 함수로 그려진다. 미리보기와 최종 출력이 같은 코드를 쓴다. */

const W = 1920, H = 1080, FPS = 30;
// 장면 시각은 모두 48초짜리 원래 타임라인 기준. CUT 은 그중 잘라 내는 구간 [영상 시각, 길이]:
// 문 장면 녹화(2.1초)가 자리(3.1초)보다 짧아서, 클립이 끝나는 38.6초부터 0.6초를 건너뛴다.
const TIMELINE = 48, CUT = [38.6, 0.6], DURATION = TIMELINE - CUT[1];
const tl = t => (t < CUT[0] ? t : t + CUT[1]);                                         // 영상 시각 → 타임라인 시각
const outT = t => (t <= CUT[0] ? t : t < CUT[0] + CUT[1] ? CUT[0] : t - CUT[1]);        // 타임라인 시각 → 영상 시각
const ART = '../Assets/Art/';
const DEG = Math.PI / 180;
const C = {
  cream: '#f6eedc', card: '#fffdf7', brown: '#4a3426', brownSoft: '#8a6a52',
  orange: '#ec8433', blue: '#3a8fd8', yellow: '#f7c548', yellowDeep: '#e3a520',
  purple: '#9b6b8e', white: '#ffffff',
};
const KEYCOL = { o: C.orange, b: C.blue, y: C.yellow, n: C.brown };
const FONT = { main: 'Nadeuri', hand: 'Gomsin' };

const params = new URLSearchParams(location.search);
const EXPORT = params.has('export');

/* ───────────────────────── 기본 유틸 ───────────────────────── */
const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
const lerp = (a, b, t) => a + (b - a) * t;
const prog = (t, t0, d) => clamp((t - t0) / d);
const ease = {
  outCubic: p => 1 - Math.pow(1 - p, 3),
  inCubic: p => p * p * p,
  inOutCubic: p => (p < 0.5 ? 4 * p * p * p : 1 - Math.pow(-2 * p + 2, 3) / 2),
  inOutSine: p => -(Math.cos(Math.PI * p) - 1) / 2,
  outBack: (p, s = 1.70158) => { const c3 = s + 1; return 1 + c3 * Math.pow(p - 1, 3) + s * Math.pow(p - 1, 2); },
};
function rng(seed) {
  let a = (seed * 2654435761) >>> 0 || 1;
  return () => {
    a |= 0; a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
function mk(w, h) { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; }
const memo = new Map();
function cached(key, fn) { if (!memo.has(key)) memo.set(key, fn()); return memo.get(key); }

/* ───────────────────────── 에셋 ───────────────────────── */
const IMG = {};
const IMG_SRC = {
  logo: 'titlelogo.png', haru: 'Ingame/ui_tuto_Haru.png', crayon: 'Ingame/Curser_Crayon.png',
  duduIdle: 'Characters/Dudu/dudu_idle.png', duduWalk: 'Characters/Dudu/dudu_walk.png',
  duduJump: 'Characters/Dudu/dudu_jump.png', duduDance: 'Characters/Dudu/dudu_dance.png',
  star: 'Collectibles/star.png', sketchbook: 'UI_makeroom/sketchbook_1.png', mottle: 'Environment/PaperMottle.png',
  eraser: 'Obstacle/eraserdash.png', windy: 'Obstacle/zone_windy.png', fog: 'Obstacle/fog_slow.png',
  block: 'Obstacle/block.png', locked: 'Obstacle/zone_locked.png',
};
function loadImgOnce(src) {
  return new Promise((res, rej) => { const i = new Image(); i.onload = () => res(i); i.onerror = () => rej(new Error('이미지 로드 실패: ' + src)); i.src = src; });
}
async function loadImg(src) {
  for (let k = 0; ; k++) {
    try { return await loadImgOnce(k ? `${src}?r=${k}` : src); }
    catch (e) { if (k >= 4) throw e; await new Promise(r => setTimeout(r, 300 * (k + 1))); }
  }
}
let RES = {};          // 녹화 클립 정보 (export.py 가 만든 /_cache/resolved.json)
async function loadAssets() {
  await Promise.all(Object.entries(IMG_SRC).map(async ([k, s]) => { IMG[k] = await loadImg(ART + s); }));
  const fonts = [
    new FontFace(FONT.main, `url("${encodeURI('../Assets/Resources/Fonts/HakgyoansimNadeuri-Bold.ttf')}")`),
    new FontFace(FONT.hand, `url("${encodeURI('../Assets/Resources/Fonts/나눔손글씨 곰신체.ttf')}")`),
  ];
  for (const f of fonts) { await f.load(); document.fonts.add(f); }
  await loadHaru3D();
  try { const r = await fetch('/_cache/resolved.json', { cache: 'no-store' }); if (r.ok) RES = await r.json(); } catch (e) { RES = {}; }
}

/* ───────────────────────── 캔버스 ───────────────────────── */
const canvas = document.getElementById('c');
const ctxMain = canvas.getContext('2d', { willReadFrequently: EXPORT });
const BUF_A = mk(W, H), BUF_B = mk(W, H), LAYER = mk(W, H), MASK = mk(W, H);
const LC = LAYER.getContext('2d');
const patCache = new WeakMap();
function pattern(ctx, name) {
  let m = patCache.get(ctx); if (!m) { m = {}; patCache.set(ctx, m); }
  if (!m[name]) m[name] = ctx.createPattern(name === 'grain' ? GRAIN : IMG.mottle, 'repeat');
  return m[name];
}

/* 크레파스 입자(종이 결) 텍스처 — 선에서 이 무늬만큼 구멍을 낸다 */
let GRAIN;
function makeGrain() {
  const S = 256, c = mk(S, S), g = c.getContext('2d'), d = g.createImageData(S, S), r = rng(7);
  const grid = (n) => { const a = []; for (let i = 0; i < n * n; i++) a.push(r()); return a; };
  const g1 = grid(32), g2 = grid(85);
  const sample = (a, n, x, y) => {
    const fx = x / S * n, fy = y / S * n, x0 = Math.floor(fx), y0 = Math.floor(fy), tx = fx - x0, ty = fy - y0;
    const v = (i, j) => a[((j % n) * n) + (i % n)];
    return lerp(lerp(v(x0, y0), v(x0 + 1, y0), tx), lerp(v(x0, y0 + 1), v(x0 + 1, y0 + 1), tx), ty);
  };
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const n = sample(g1, 32, x, y) * 0.55 + sample(g2, 85, x, y) * 0.45;
    let a = clamp((n - 0.5) * 3.4) * 235;
    if (r() < 0.07) a = Math.max(a, 150);
    d.data[(y * S + x) * 4 + 3] = a;
  }
  g.putImageData(d, 0, 0);
  GRAIN = c;
}

/* ───────────────────────── 경로(선) ───────────────────────── */
function mkPath(pts) {
  const len = [0];
  for (let i = 1; i < pts.length; i++) len.push(len[i - 1] + Math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]));
  return { pts, len, total: len[len.length - 1] || 1 };
}
function catmull(cps, seg = 14, closed = false) {
  const out = [], n = cps.length;
  const get = i => (closed ? cps[(i + n) % n] : cps[clamp(i, 0, n - 1)]);
  const last = closed ? n : n - 1;
  for (let i = 0; i < last; i++) {
    const p0 = get(i - 1), p1 = get(i), p2 = get(i + 1), p3 = get(i + 2);
    for (let s = 0; s < seg; s++) {
      const t = s / seg, t2 = t * t, t3 = t2 * t;
      const f = k => 0.5 * (2 * p1[k] + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t2 + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t3);
      out.push([f(0), f(1)]);
    }
  }
  out.push(closed ? cps[0] : cps[n - 1]);
  return out;
}
function ellipsePts(cx, cy, rx, ry, a0, a1, n = 140, wob = 0, seed = 1, shrink = 0) {
  const r = rng(seed), ph = r() * 6.28, out = [];
  for (let i = 0; i <= n; i++) {
    const u = i / n, a = lerp(a0, a1, u), k = (1 + wob * Math.sin(a * 3 + ph)) * (1 - shrink * u);
    out.push([cx + Math.cos(a) * rx * k, cy + Math.sin(a) * ry * k]);
  }
  return out;
}
function wobble(pts, amp, wl, seed) {
  const r = rng(seed), ph1 = r() * 6.28, ph2 = r() * 6.28, P = mkPath(pts);
  return pts.map((p, i) => {
    const a = pts[Math.max(0, i - 1)], b = pts[Math.min(pts.length - 1, i + 1)];
    const dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy) || 1, s = P.len[i];
    const o = amp * (Math.sin(s / wl * 6.283 + ph1) * 0.6 + Math.sin(s / (wl * 0.37) * 6.283 + ph2) * 0.4);
    return [p[0] - dy / l * o, p[1] + dx / l * o];
  });
}
function at(P, s) {
  let lo = 0, hi = P.len.length - 1;
  while (hi - lo > 1) { const m = (lo + hi) >> 1; if (P.len[m] <= s) lo = m; else hi = m; }
  const seg = P.len[hi] - P.len[lo] || 1, t = clamp((s - P.len[lo]) / seg);
  return { i: lo, p: [lerp(P.pts[lo][0], P.pts[hi][0], t), lerp(P.pts[lo][1], P.pts[hi][1], t)], a: Math.atan2(P.pts[hi][1] - P.pts[lo][1], P.pts[hi][0] - P.pts[lo][0]) };
}
function slicePath(P, a, b) {
  a = clamp(a); b = clamp(b); if (b - a < 1e-4) return [];
  const A = at(P, a * P.total), B = at(P, b * P.total), out = [A.p];
  for (let i = A.i + 1; i <= B.i; i++) out.push(P.pts[i]);
  out.push(B.p);
  return out;
}
const pointAt = (P, u) => at(P, clamp(u) * P.total);
// 0..1 좌표의 제어점을 사각형 안 좌표로
const inRect = (cps, x, y, w, h) => cps.map(([u, v]) => [x + u * w, y + v * h]);

/* 크레파스 선: 여러 겹 흔들린 선 + 종이 결 구멍. 현재 변환(회전/확대)을 그대로 따른다. */
function crayon(ctx, P, o) {
  const pts = slicePath(P, o.from ?? 0, o.to ?? 1);
  if (pts.length < 2) return;
  const m = ctx.getTransform(), sc = Math.hypot(m.a, m.b);
  let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
  for (const p of pts) {
    const X = m.a * p[0] + m.c * p[1] + m.e, Y = m.b * p[0] + m.d * p[1] + m.f;
    if (X < x0) x0 = X; if (X > x1) x1 = X; if (Y < y0) y0 = Y; if (Y > y1) y1 = Y;
  }
  const pad = o.width * sc * 0.8 + 6;
  const bx = Math.max(0, Math.floor(x0 - pad)), by = Math.max(0, Math.floor(y0 - pad));
  const bw = Math.min(W, Math.ceil(x1 + pad)) - bx, bh = Math.min(H, Math.ceil(y1 + pad)) - by;
  if (bw <= 0 || bh <= 0) return;
  const r = rng(o.seed ?? 1), passes = o.passes ?? 3;
  LC.save();
  LC.setTransform(1, 0, 0, 1, 0, 0); LC.clearRect(bx, by, bw, bh);
  LC.setTransform(m);
  LC.lineCap = 'round'; LC.lineJoin = 'round'; LC.strokeStyle = o.color;
  for (let k = 0; k < passes; k++) {
    LC.globalAlpha = passes === 1 ? 1 : (o.passAlpha ?? 0.55);
    LC.lineWidth = o.width * (passes === 1 ? 1 : 0.8 + 0.16 * r());
    const ox = (r() - 0.5) * o.width * 0.2, oy = (r() - 0.5) * o.width * 0.2;
    LC.beginPath(); LC.moveTo(pts[0][0] + ox, pts[0][1] + oy);
    for (let i = 1; i < pts.length; i++) LC.lineTo(pts[i][0] + ox, pts[i][1] + oy);
    LC.stroke();
  }
  LC.setTransform(1, 0, 0, 1, 0, 0);
  const grain = o.grain ?? 0.8;
  if (grain > 0) {
    const pat = pattern(LC, 'grain');
    pat.setTransform(new DOMMatrix([1, 0, 0, 1, Math.floor(r() * 256), Math.floor(r() * 256)]));
    LC.globalCompositeOperation = 'destination-out'; LC.globalAlpha = grain;
    LC.fillStyle = pat; LC.fillRect(bx, by, bw, bh);
  }
  LC.restore();
  ctx.save();
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.globalAlpha *= (o.alpha ?? 1);
  ctx.drawImage(LAYER, bx, by, bw, bh, bx, by, bw, bh);
  ctx.restore();
}
/* 크레파스 끝에 크레파스 그림 붙이기 */
function crayonTip(ctx, P, u, size = 150, rot = -32) {
  const { p } = pointAt(P, u);
  const img = IMG.crayon, s = size / img.width;
  ctx.save(); ctx.translate(p[0], p[1]); ctx.rotate(rot * DEG);
  ctx.shadowColor = 'rgba(60,40,20,0.25)'; ctx.shadowBlur = 10; ctx.shadowOffsetY = 6;
  ctx.drawImage(img, -6 * s, -78 * s, img.width * s, img.height * s);
  ctx.restore();
}

/* ───────────────────────── 종이 배경 ───────────────────────── */
function doodleShape(kind, x, y, s, r) {
  if (kind === 'spiral') { const o = []; for (let a = 0; a < 4 * Math.PI; a += 0.25) o.push([x + Math.cos(a) * a * s * 0.08, y + Math.sin(a) * a * s * 0.08]); return o; }
  if (kind === 'star') { const o = []; for (let i = 0; i <= 5; i++) { const a = -Math.PI / 2 + i * 4 * Math.PI / 5; o.push([x + Math.cos(a) * s * 0.5, y + Math.sin(a) * s * 0.5]); } return catmull(o, 4); }
  if (kind === 'circle') return ellipsePts(x, y, s * 0.4, s * 0.36, 0, Math.PI * 2.15, 40, 0.06, Math.floor(r() * 99));
  if (kind === 'squiggle') { const o = []; for (let i = 0; i < 6; i++) o.push([x - s * 0.6 + i * s * 0.24, y + (i % 2 ? -1 : 1) * s * 0.16]); return catmull(o, 8); }
  if (kind === 'heart') return catmull([[x, y + s * 0.35], [x - s * 0.45, y - s * 0.05], [x - s * 0.25, y - s * 0.35], [x, y - s * 0.12], [x + s * 0.25, y - s * 0.35], [x + s * 0.45, y - s * 0.05], [x, y + s * 0.35]], 6);
  return [[x - s * 0.4, y], [x + s * 0.4, y - s * 0.1]];
}
function makePaper(seed, variant) {
  const c = mk(W, H), g = c.getContext('2d');
  g.fillStyle = C.cream; g.fillRect(0, 0, W, H);
  g.save(); g.globalAlpha = 0.45; g.globalCompositeOperation = 'multiply'; g.fillStyle = pattern(g, 'mottle'); g.fillRect(0, 0, W, H); g.restore();
  const vg = g.createRadialGradient(W / 2, H / 2, H * 0.35, W / 2, H / 2, H * 1.05);
  vg.addColorStop(0, 'rgba(140,95,50,0)'); vg.addColorStop(1, 'rgba(140,95,50,0.16)');
  g.fillStyle = vg; g.fillRect(0, 0, W, H);
  const r = rng(seed * 31), kinds = ['spiral', 'star', 'circle', 'squiggle', 'heart', 'dash'];
  const cols = [C.blue, C.orange, C.yellowDeep, C.brownSoft];
  let placed = 0, tries = 0;
  while (placed < 16 && tries++ < 400) {
    const x = r() * W, y = r() * H;
    const dx = (x - W / 2) / 640, dy = (y - H / 2) / 330;
    if (dx * dx + dy * dy < 1) continue;
    const s = 40 + r() * 50, kind = kinds[Math.floor(r() * kinds.length)], col = cols[Math.floor(r() * cols.length)];
    const pts = wobble(doodleShape(kind, x, y, s, r), 1.6, 40, seed * 100 + placed * 7 + variant * 3);
    crayon(g, mkPath(pts), { color: col, width: 5 + r() * 2, alpha: 0.2 + r() * 0.08, seed: placed + variant * 50, grain: 0.6 });
    placed++;
  }
  return c;
}
function paper(ctx, seed, t) {
  const v = Math.floor(t * 5) % 2;
  ctx.drawImage(cached('paper' + seed + '_' + v, () => makePaper(seed, v)), 0, 0);
}

/* ───────────────────────── 글자 ───────────────────────── */
const MEASURE = mk(8, 8).getContext('2d');
function parseRich(s) {
  const out = [], re = /\{(\w)\|([^}]*)\}/g; let last = 0, m;
  while ((m = re.exec(s))) { if (m.index > last) out.push({ text: s.slice(last, m.index), key: null }); out.push({ text: m[2], key: m[1] }); last = re.lastIndex; }
  if (last < s.length) out.push({ text: s.slice(last), key: null });
  return out;
}
function layoutText(lines, size, font, align, lineH) {
  return cached(`L|${lines.join('\n')}|${size}|${font}|${align}|${lineH}`, () => {
    MEASURE.font = `${size}px "${font}"`;
    const chars = [], segs = []; let y = 0, maxW = 0, first = true;
    lines.forEach((ln, li) => {
      if (ln === '') { y += size * lineH * 0.5; return; }
      if (!first) y += size * lineH; first = false;
      const lineChars = []; let x = 0;
      for (const seg of parseRich(ln)) {
        const x0 = x;
        for (const ch of Array.from(seg.text)) { const w = MEASURE.measureText(ch).width; lineChars.push({ ch, x, y, w, key: seg.key }); x += w; }
        if (seg.key) segs.push({ key: seg.key, x0, x1: x, y, line: li });
      }
      const off = align === 'center' ? -x / 2 : align === 'right' ? -x : 0;
      lineChars.forEach(c => { c.x += off; chars.push(c); });
      segs.filter(s => s.line === li).forEach(s => { s.x0 += off; s.x1 += off; });
      maxW = Math.max(maxW, x);
    });
    return { chars, segs, width: maxW, height: y };
  });
}
/* 글자를 한 자씩 톡톡 튀어나오게 그린다 */
function text(ctx, t, o) {
  const size = o.size ?? 60, font = o.font ?? FONT.main, align = o.align ?? 'left', lineH = o.lineH ?? 1.32;
  const L = layoutText(o.lines, size, font, align, lineH);
  const t0 = o.t0 ?? 0, cd = o.cd ?? 0.035, pop = o.pop ?? 0.3;
  const outK = o.tOut != null ? clamp((t - o.tOut) / (o.outDur ?? 0.22)) : 0;
  if (outK >= 1 || t < t0) return L;
  ctx.save();
  ctx.translate(o.x, o.y); ctx.rotate((o.rot ?? 0) * DEG);
  if (o.scale) ctx.scale(o.scale, o.scale);
  ctx.font = `${size}px "${font}"`; ctx.textBaseline = 'alphabetic'; ctx.lineJoin = 'round';
  const r = rng(o.seed ?? 3);
  const items = [];
  L.chars.forEach((c, i) => {
    const jr = r() - 0.5, k = (t - t0 - i * cd) / pop;
    if (k <= 0 || c.ch === ' ') return;
    const kk = clamp(k), s = ease.outBack(kk, 2.4) * (1 - ease.inCubic(outK));
    if (s > 0.001) items.push({ c, s, rot: jr * 0.9 * (1 - kk) + jr * 0.07, a: clamp(kk * 4) * (1 - outK) });
  });
  const passes = o.sticker ? ['shadow', 'outline', 'fill'] : ['yline', 'fill'];
  for (const pass of passes) for (const it of items) {
    const c = it.c, col = c.key ? KEYCOL[c.key] : (o.color ?? C.brown);
    if (pass === 'yline' && c.key !== 'y') continue;
    ctx.save();
    ctx.translate(c.x + c.w / 2, c.y - size * 0.35); ctx.rotate(it.rot); ctx.scale(it.s, it.s);
    ctx.globalAlpha *= it.a;
    const bx = -c.w / 2, by = size * 0.35;
    if (pass === 'shadow') { ctx.lineWidth = size * (o.outlineW ?? 0.2); ctx.strokeStyle = o.shadow ?? 'rgba(74,52,38,0.95)'; ctx.strokeText(c.ch, bx, by + size * 0.07); }
    else if (pass === 'outline') { ctx.lineWidth = size * (o.outlineW ?? 0.2); ctx.strokeStyle = o.outline ?? '#fffaf0'; ctx.strokeText(c.ch, bx, by); }
    else if (pass === 'yline') { ctx.lineWidth = size * 0.1; ctx.strokeStyle = C.brown; ctx.strokeText(c.ch, bx, by); }
    else { ctx.fillStyle = col; ctx.fillText(c.ch, bx, by); }
    ctx.restore();
  }
  // 크레파스 밑줄
  if (o.ul && outK === 0) {
    let j = 0;
    L.segs.forEach((sg, si) => {
      if (!o.ul.keys.includes(sg.key)) return;
      const P = cached(`ul|${o.lines.join('|')}|${size}|${si}|${align}`, () => {
        const y = sg.y + size * 0.2, len = sg.x1 - sg.x0;
        return mkPath(catmull([[sg.x0 - 8, y + 3], [sg.x0 + len * 0.35, y - 2], [sg.x0 + len * 0.7, y + 2], [sg.x1 + 10, y - 4]], 10));
      });
      crayon(ctx, P, { color: o.ul.color ?? KEYCOL[sg.key], width: size * (o.ul.width ?? 0.1), to: ease.outCubic(prog(t, o.ul.t0 + j * 0.18, 0.3)), seed: si + 11, grain: 0.55 });
      j++;
    });
  }
  ctx.restore();
  return L;
}

/* ───────────────────────── 캐릭터 · 스프라이트 ───────────────────────── */
function sprite(ctx, img, idx, cx, cy, size, o = {}) {
  const n = Math.max(1, Math.round(img.width / img.height)), fw = img.width / n, f = ((idx % n) + n) % n;
  ctx.save(); ctx.translate(cx, cy);
  if (o.rot) ctx.rotate(o.rot * DEG);
  if (o.flip) ctx.scale(-1, 1);
  if (o.alpha != null) ctx.globalAlpha *= o.alpha;
  ctx.drawImage(img, f * fw, 0, fw, img.height, -size / 2, -size / 2, size, size);
  ctx.restore();
}
// 두두: 몸 높이 bodyH, 발바닥이 (x, footY)
function dudu(ctx, sheet, t, x, footY, bodyH, o = {}) {
  const fs = bodyH / 0.8, idx = Math.floor(t * (o.fps ?? 8));
  sprite(ctx, IMG[sheet], idx, x, footY - fs * 0.94 + fs / 2, fs, o);
}
/* 하루 — Unity 에서 뽑은 3D 모델 프레임 (assets/haru3d, 메뉴: Tools > Draw And Go > 홍보영상: 하루 3D 프레임 뽑기)
 * 등장할 때마다 어떤 동작을 언제부터 재생하는지 여기 적는다. 프레임을 미리 불러오는 데도 쓰인다. */
const HARU_USES = {
  opening: { clip: 'idle', t0: 1.9, t1: 4.9 },
  intro: { clip: 'idle', t0: 4.55, t1: 11.0 },
  ending: { clip: 'dance', t0: 43.3, t1: 48 },
  clearMock: { clip: 'dance', slot: 'clear_dance' },
};
let HARU3D = null;   // { fps, clips:{idle:n,dance:n}, top, bottom, cx }
async function loadHaru3D() {
  try {
    const r = await fetch('assets/haru3d/manifest.json', { cache: 'no-store' });
    if (!r.ok) return;
    const m = await r.json();
    // 첫 프레임의 불투명한 영역으로 몸의 위·아래·가운데를 잰다
    const img = await loadImg('assets/haru3d/idle/0001.png');
    const c = mk(img.width, img.height), g = c.getContext('2d', { willReadFrequently: true });
    g.drawImage(img, 0, 0);
    const d = g.getImageData(0, 0, img.width, img.height).data;
    let top = img.height, bottom = 0, x0 = img.width, x1 = 0;
    for (let y = 0; y < img.height; y++) for (let x = 0; x < img.width; x++) {
      if (d[(y * img.width + x) * 4 + 3] > 40) { if (y < top) top = y; if (y > bottom) bottom = y; if (x < x0) x0 = x; if (x > x1) x1 = x; }
    }
    HARU3D = { fps: m.fps, clips: m.clips, top, bottom, cx: (x0 + x1) / 2 };
  } catch (e) { HARU3D = null; }
}
function haruLocalT(use, t) { return use.slot ? shotT(use.slot, t) : t - use.t0; }
function haruIdx(use, t) {
  const n = HARU3D.clips[use.clip], f = Math.max(0, Math.floor(haruLocalT(use, t) * HARU3D.fps)), p = f % (2 * n - 2);
  return p < n ? p : 2 * n - 2 - p;   // 끝까지 가면 거꾸로 돌아와서 끊기지 않게
}
const haruCache = new Map();
function haruFrame(clip, idx) {
  const key = clip + ':' + idx;
  let ent = haruCache.get(key);
  if (!ent) {
    const img = new Image(); ent = { img, ok: false };
    ent.p = new Promise(res => { img.onload = () => { ent.ok = true; res(); }; img.onerror = () => res(); });
    img.src = `assets/haru3d/${clip}/${String(idx + 1).padStart(4, '0')}.png`;
    haruCache.set(key, ent);
    if (haruCache.size > 120) haruCache.delete(haruCache.keys().next().value);
  }
  return ent;
}
function prepareHaru(t) {
  if (!HARU3D) return [];
  const ps = [];
  for (const k in HARU_USES) {
    const u = HARU_USES[k];
    if (u.slot ? (RES[u.slot] || t < SHOTS[u.slot][0] - 0.8 || t > SHOTS[u.slot][1] + 1) : (t < u.t0 - 0.5 || t > u.t1 + 1)) continue;
    ps.push(haruFrame(u.clip, haruIdx(u, t)).p);
  }
  return ps;
}
const SIL = mk(800, 800), SILC = SIL.getContext('2d');
// 하루: 몸 높이 h(머리 끝~발), 발 가운데가 (x, bottomY). 흰 스티커 테두리를 둘러 종이 위에 붙인 느낌으로.
function haru(ctx, t, x, bottomY, h, o = {}) {
  const use = HARU_USES[o.use ?? 'intro'];
  const ent = HARU3D && haruFrame(use.clip, haruIdx(use, t));
  if (!ent || !ent.ok) return haru2D(ctx, t, x, bottomY, h, o);
  const img = ent.img, s = h / (HARU3D.bottom - HARU3D.top);
  ctx.save();
  ctx.translate(x, bottomY); ctx.rotate((o.rot ?? 0) * DEG);
  if (o.alpha != null) ctx.globalAlpha *= o.alpha;
  ctx.scale(s, s); ctx.translate(-HARU3D.cx, -HARU3D.bottom);
  if (SIL.width !== img.width) { SIL.width = img.width; SIL.height = img.height; }
  SILC.globalCompositeOperation = 'copy'; SILC.drawImage(img, 0, 0);
  SILC.globalCompositeOperation = 'source-in'; SILC.fillStyle = '#4a3426'; SILC.fillRect(0, 0, SIL.width, SIL.height);
  const r = 7 / s;
  ctx.save(); ctx.globalAlpha *= 0.22; ctx.drawImage(SIL, 4 / s, 10 / s); ctx.restore();   // 종이 그림자
  SILC.fillStyle = '#fffaf0'; SILC.fillRect(0, 0, SIL.width, SIL.height);
  for (let i = 0; i < 12; i++) { const a = i / 12 * Math.PI * 2; ctx.drawImage(SIL, Math.cos(a) * r, Math.sin(a) * r); }
  ctx.drawImage(img, 0, 0);
  ctx.restore();
}
// 3D 프레임이 없을 때만 쓰는 예전 2D 일러스트
function haru2D(ctx, t, x, bottomY, h, o = {}) {
  const img = IMG.haru, hh = h * 0.75, w = hh * img.width / img.height;
  const bob = Math.sin(t * 3.2) * hh * 0.012, sw = Math.sin(t * 2.1) * 2.2 + (o.rot ?? 0);
  ctx.save(); ctx.translate(x, bottomY + bob); ctx.rotate(sw * DEG);
  if (o.alpha != null) ctx.globalAlpha *= o.alpha;
  ctx.drawImage(img, -w / 2, -hh, w, hh);
  ctx.restore();
}
function popIn(t, t0, d = 0.45) { const p = prog(t, t0, d); return p <= 0 ? 0 : ease.outBack(p, 2.0); }

/* ───────────────────────── 효과 ───────────────────────── */
function burst(ctx, x, y, age, o = {}) {
  const life = o.life ?? 0.55; if (age < 0 || age > life) return;
  const r = rng(o.seed ?? 5), k = age / life, n = o.n ?? 10, cols = o.colors ?? [C.yellow];
  ctx.save(); ctx.lineCap = 'round';
  for (let i = 0; i < n; i++) {
    const a = (o.a0 ?? 0) + (o.spread ?? Math.PI * 2) * (i + r() * 0.6) / n, d0 = (o.r0 ?? 20) + (o.dist ?? 90) * (0.6 + 0.4 * r()) * ease.outCubic(k);
    const len = (o.len ?? 22) * (1 - k * 0.7);
    ctx.globalAlpha = 1 - k * k; ctx.strokeStyle = cols[i % cols.length]; ctx.lineWidth = o.width ?? 7;
    ctx.beginPath(); ctx.moveTo(x + Math.cos(a) * d0, y + Math.sin(a) * d0); ctx.lineTo(x + Math.cos(a) * (d0 + len), y + Math.sin(a) * (d0 + len)); ctx.stroke();
  }
  ctx.restore();
}
function confetti(ctx, age, o = {}) {
  if (age < 0) return;
  const r = rng(o.seed ?? 9), n = o.n ?? 90, cols = [C.orange, C.blue, C.yellow, '#ffffff', C.purple];
  ctx.save();
  for (let i = 0; i < n; i++) {
    const x0 = r() * W, delay = r() * 0.7, vy = 260 + r() * 320, sw = 2 + r() * 3, ph = r() * 6, spin = 3 + r() * 7, w = 12 + r() * 12, h = 7 + r() * 7, col = cols[i % cols.length];
    const a = age - delay; if (a < 0) continue;
    const y = -40 + vy * a, x = x0 + Math.sin(a * sw + ph) * 45;
    if (y > H + 40) continue;
    ctx.save(); ctx.translate(x, y); ctx.rotate(a * spin + ph); ctx.scale(1, Math.cos(a * spin * 0.7 + ph));
    ctx.fillStyle = col; ctx.globalAlpha = 0.95; ctx.fillRect(-w / 2, -h / 2, w, h);
    ctx.restore();
  }
  ctx.restore();
}
function tape(ctx, x, y, w, h, rot) {
  ctx.save(); ctx.translate(x, y); ctx.rotate(rot * DEG);
  ctx.beginPath();
  const zz = 6, step = h / zz;
  ctx.moveTo(-w / 2, -h / 2); ctx.lineTo(w / 2, -h / 2);
  for (let i = 0; i < zz; i++) ctx.lineTo(w / 2 + (i % 2 ? 0 : 5), -h / 2 + step * (i + 1));
  ctx.lineTo(-w / 2, h / 2);
  for (let i = zz - 1; i >= 0; i--) ctx.lineTo(-w / 2 - (i % 2 ? 0 : 5), -h / 2 + step * i);
  ctx.closePath();
  ctx.shadowColor = 'rgba(80,60,30,0.15)'; ctx.shadowBlur = 4; ctx.shadowOffsetY = 2;
  ctx.fillStyle = 'rgba(240,228,192,0.82)'; ctx.fill();
  ctx.restore();
}

/* ───────────────────────── 사진 프레임 ───────────────────────── */
function dropAnim(t, t0, dur = 0.45) {
  const p = prog(t, t0, dur); if (t < t0) return null;
  if (p < 0.62) { const q = p / 0.62; return { dy: -950 * (1 - q * q), sc: lerp(1.1, 1, q), spin: 1 - q, lift: 1 - q }; }
  const q = (p - 0.62) / 0.38;
  return { dy: -16 * Math.sin(Math.PI * q) * (1 - q), sc: 1, spin: 0, lift: 0 };
}
function polaroid(ctx, t, o) {
  const d = o.t0 == null ? { dy: 0, sc: 1, spin: 0, lift: 0 } : dropAnim(t, o.t0, o.dropDur);
  if (!d) return;
  const w = o.w, h = o.h, pad = Math.round(w * 0.034), bot = Math.round(w * 0.105);
  const extraRot = o.settle ? o.settle(t) : 0;
  ctx.save();
  ctx.translate(o.cx, o.cy + d.dy);
  ctx.rotate(((o.rot ?? 0) + extraRot + d.spin * 14 * (o.spinDir ?? 1)) * DEG);
  const sc = d.sc * (o.scale ? o.scale(t) : 1); ctx.scale(sc, sc);
  const x = -w / 2 - pad, y = -h / 2 - pad, cw = w + pad * 2, ch = h + pad + bot;
  ctx.save();
  ctx.shadowColor = 'rgba(80,52,25,0.30)'; ctx.shadowBlur = 22 + d.lift * 40; ctx.shadowOffsetY = 12 + d.lift * 60; ctx.shadowOffsetX = 5;
  ctx.fillStyle = C.card; ctx.fillRect(x, y, cw, ch);
  ctx.restore();
  ctx.save(); ctx.globalAlpha = 0.22; ctx.globalCompositeOperation = 'multiply'; ctx.fillStyle = pattern(ctx, 'mottle'); ctx.fillRect(x, y, cw, ch); ctx.restore();
  ctx.save(); ctx.beginPath(); ctx.rect(-w / 2, -h / 2, w, h); ctx.clip();
  drawSlot(ctx, o.slot, t, -w / 2, -h / 2, w, h);
  if (o.flash) { const f = o.flash(t); if (f > 0) { ctx.fillStyle = `rgba(255,253,245,${f})`; ctx.fillRect(-w / 2, -h / 2, w, h); } }
  ctx.restore();
  ctx.strokeStyle = 'rgba(60,40,20,0.14)'; ctx.lineWidth = 2; ctx.strokeRect(-w / 2, -h / 2, w, h);
  if (o.caption) text(ctx, t, { lines: [o.caption], x: 0, y: h / 2 + bot * 0.68, size: bot * 0.5, font: FONT.hand, align: 'center', color: o.capColor ?? C.brown, t0: (o.t0 ?? 0) + 0.3, cd: 0.03 });
  if (o.tape !== false) tape(ctx, o.tapeX ?? 0, y + 2, w * 0.2, pad * 1.7, o.tapeRot ?? -4);
  ctx.restore();
}
// 스케치북 (sketchbook_1.png) 안에 화면을 넣는다
function sketchbook(ctx, t, o) {
  const d = dropAnim(t, o.t0, o.dropDur ?? 0.5); if (!d) return;
  const img = IMG.sketchbook, w = o.w, h = w * img.height / img.width;
  ctx.save();
  ctx.translate(o.cx, o.cy + d.dy); ctx.rotate(((o.rot ?? 0) + d.spin * 12 * (o.spinDir ?? 1)) * DEG); ctx.scale(d.sc, d.sc);
  ctx.save(); ctx.shadowColor = 'rgba(80,52,25,0.30)'; ctx.shadowBlur = 24 + d.lift * 40; ctx.shadowOffsetY = 12 + d.lift * 60;
  ctx.drawImage(img, -w / 2, -h / 2, w, h); ctx.restore();
  const cx0 = -w / 2 + w * 0.055, cy0 = -h / 2 + h * 0.135, cw = w * 0.86, ch = h * 0.74;
  ctx.save(); ctx.translate(cx0 + cw / 2, cy0 + ch / 2); ctx.rotate(-0.8 * DEG);
  ctx.fillStyle = C.card; ctx.fillRect(-cw / 2 - 10, -ch / 2 - 10, cw + 20, ch + 20);
  ctx.beginPath(); ctx.rect(-cw / 2, -ch / 2, cw, ch); ctx.clip();
  drawSlot(ctx, o.slot, t, -cw / 2, -ch / 2, cw, ch);
  ctx.restore();
  tape(ctx, -w * 0.36, -h * 0.30, w * 0.13, 34, -38);
  tape(ctx, w * 0.36, h * 0.36, w * 0.13, 34, -38);
  ctx.restore();
}

/* ───────────────────────── 게임 화면(녹화 클립 / 임시 화면) ───────────────────────── */
const SHOTS = {
  haru_draw: [6.3, 10.7],
  dudu_walk: [11.7, 13.3], dudu_jump: [13.3, 14.9], dudu_star: [14.9, 16.9],
  core_haru: [16.9, 25.5], core_dudu: [16.9, 25.5],
  ob_missile: [25.9, 27.2], ob_wind: [27.2, 28.4], ob_eraser: [28.4, 29.7], ob_nodraw: [29.7, 30.9], ob_fog: [30.9, 32.1], ob_box: [32.1, 34.4],
  goal_star: [34.2, 36.5], goal_door: [36.5, 39.6],
  clear_dance: [39.45, 41.5],
};
const shotT = (slot, t) => clamp(t - SHOTS[slot][0], 0, SHOTS[slot][1] - SHOTS[slot][0]);
const frameCache = new Map(), lastGood = {};
function frameKey(slot, idx) { return slot + ':' + idx; }
function loadFrame(slot, idx) {
  const key = frameKey(slot, idx);
  if (frameCache.has(key)) return frameCache.get(key).p;
  const img = new Image(), ent = { img, ok: false };
  ent.p = new Promise(res => { img.onload = () => { ent.ok = true; lastGood[slot] = img; res(); }; img.onerror = () => res(); });
  img.src = `${RES[slot].dir}${String(idx + 1).padStart(4, '0')}.jpg`;
  frameCache.set(key, ent);
  if (frameCache.size > 500) frameCache.delete(frameCache.keys().next().value);
  return ent.p;
}
const frameIdx = (slot, t) => clamp(Math.round(shotT(slot, t) * FPS * (RES[slot].speed || 1)), 0, RES[slot].frames - 1);
async function prepareFrame(t, wait) {
  const ps = [];
  for (const slot in SHOTS) {
    if (!RES[slot]) continue;
    const [a, b] = SHOTS[slot];
    if (t < a - 0.8 || t > b + 5.5) continue;
    ps.push(loadFrame(slot, frameIdx(slot, t)));
  }
  ps.push(...prepareHaru(t));
  if (wait) await Promise.all(ps);
}
function drawSlot(ctx, slot, t, x, y, w, h) {
  if (RES[slot]) {
    const ent = frameCache.get(frameKey(slot, frameIdx(slot, t)));
    const img = ent && ent.ok ? ent.img : lastGood[slot];
    if (img) {
      const s = Math.max(w / img.width, h / img.height), iw = img.width * s, ih = img.height * s;
      ctx.drawImage(img, x + (w - iw) / 2, y + (h - ih) / 2, iw, ih);
    } else { ctx.fillStyle = '#ddd2bf'; ctx.fillRect(x, y, w, h); }
    return;
  }
  ctx.save();
  (MOCK[slot] || mockPaperBg)(ctx, shotT(slot, t), x, y, w, h);
  // 임시 화면 표시
  ctx.font = `${Math.round(h * 0.055)}px "${FONT.main}"`;
  const label = '임시 화면 · ' + slot, tw = ctx.measureText(label).width;
  ctx.fillStyle = 'rgba(74,52,38,0.55)'; ctx.fillRect(x + w - tw - h * 0.06, y + h * 0.03, tw + h * 0.04, h * 0.08);
  ctx.fillStyle = '#fffaf0'; ctx.fillText(label, x + w - tw - h * 0.04, y + h * 0.09);
  ctx.restore();
}

/* 임시 화면 — 녹화가 오기 전까지 장면 의도를 보여 주는 간단한 그림 */
function mockPaperBg(ctx, lt, x, y, w, h) {
  ctx.fillStyle = '#fbf5e8'; ctx.fillRect(x, y, w, h);
  ctx.save(); ctx.globalAlpha = 0.25; ctx.globalCompositeOperation = 'multiply'; ctx.fillStyle = pattern(ctx, 'mottle'); ctx.fillRect(x, y, w, h); ctx.restore();
  ctx.strokeStyle = 'rgba(58,143,216,0.10)'; ctx.lineWidth = 2;
  const st = w / 16;
  ctx.beginPath();
  for (let gx = x + st; gx < x + w; gx += st) { ctx.moveTo(gx, y); ctx.lineTo(gx, y + h); }
  for (let gy = y + st; gy < y + h; gy += st) { ctx.moveTo(x, gy); ctx.lineTo(x + w, gy); }
  ctx.stroke();
}
function mockWallBg(ctx, lt, x, y, w, h) {
  const g = ctx.createLinearGradient(x, y, x + w, y);
  g.addColorStop(0, '#e7dccb'); g.addColorStop(0.55, '#f6eedf'); g.addColorStop(1, '#ecdcc2');
  ctx.fillStyle = g; ctx.fillRect(x, y, w, h);
  const fy = y + h * 0.8;
  ctx.fillStyle = '#c8955f'; ctx.fillRect(x, fy, w, h * 0.2);
  ctx.strokeStyle = 'rgba(110,70,35,0.35)'; ctx.lineWidth = 2; ctx.beginPath();
  for (let i = -6; i <= 14; i++) { ctx.moveTo(x + w * 0.5 + i * w * 0.02, fy); ctx.lineTo(x + w * 0.5 + i * w * 0.12, y + h); }
  ctx.stroke();
  const P = cached(`hatch${w}`, () => mkPath(catmull([[0.06, 0.12], [0.11, 0.06], [0.06, 0.2], [0.17, 0.06], [0.06, 0.29], [0.21, 0.09], [0.08, 0.34], [0.21, 0.18], [0.13, 0.34], [0.21, 0.27]].map(([u, v]) => [u * w, v * h]), 6)));
  ctx.save(); ctx.translate(x, y); crayon(ctx, P, { color: '#5a4a44', width: w * 0.012, alpha: 0.55, seed: 4 }); ctx.restore();
}
const LINE_CPS = [[0.04, 0.72], [0.25, 0.66], [0.5, 0.63], [0.75, 0.53], [0.97, 0.47]];
const linePath = (x, y, w, h, cps = LINE_CPS, seed = 2) => cached(`line${x}|${y}|${w}|${h}|${cps}|${seed}`, () => mkPath(wobble(catmull(inRect(cps, x, y, w, h), 14), h * 0.006, w * 0.1, seed)));
function blueLine(ctx, P, w, from = 0, to = 1, seed = 3) { crayon(ctx, P, { color: C.blue, width: w * 0.016, from, to, seed }); }
function duduOn(ctx, P, u, lt, w, h, sheet = 'duduWalk', lift = 0, o = {}) {
  const { p } = pointAt(P, u);
  dudu(ctx, sheet, lt, p[0], p[1] - w * 0.006 - lift, h * 0.24, { fps: 10, ...o });
}
function starHud(ctx, x, y, w, h, n) {
  sprite(ctx, IMG.star, 0, x + h * 0.08, y + h * 0.1, h * 0.14);
  ctx.font = `${Math.round(h * 0.07)}px "${FONT.main}"`; ctx.fillStyle = C.brown;
  ctx.fillText(`${n} / 3`, x + h * 0.15, y + h * 0.125);
}
function mockHaru(strokes) {
  return (ctx, lt, x, y, w, h) => {
    mockWallBg(ctx, lt, x, y, w, h);
    strokes.forEach((s, i) => {
      const P = linePath(x, y, w, h, s.cps, 10 + i);
      const u = ease.inOutSine(prog(lt, s.t0, s.t1 - s.t0));
      if (u > 0) blueLine(ctx, P, w, 0, u, 20 + i);
      if (u > 0 && u < 1) crayonTip(ctx, P, u, w * 0.13);
    });
  };
}
function mockDudu(mode, dur) {
  return (ctx, lt, x, y, w, h) => {
    mockPaperBg(ctx, lt, x, y, w, h);
    const P = linePath(x, y, w, h);
    if (mode === 'jump') {
      blueLine(ctx, P, w, 0, 0.42); blueLine(ctx, P, w, 0.58, 1, 4);
      const u = lerp(0.1, 0.85, lt / dur), q = clamp((u - 0.38) / 0.24);
      const lift = Math.sin(Math.PI * q) * h * 0.3;
      duduOn(ctx, P, u, lt, w, h, q > 0 && q < 1 ? 'duduJump' : 'duduWalk', lift, q > 0 && q < 1 ? { fps: 0.001 } : {});
      return;
    }
    blueLine(ctx, P, w);
    if (mode === 'star' || mode === 'goal') {
      const su = 0.66, u = lerp(0.12, 0.8, lt / dur), got = u >= su, sp = pointAt(P, su).p;
      if (!got) sprite(ctx, IMG.star, Math.floor(lt * 6), sp[0], sp[1] - h * 0.2 + Math.sin(lt * 5) * h * 0.015, h * 0.22);
      else {
        const age = (u - su) / (0.68 / dur);
        sprite(ctx, IMG.star, 0, sp[0], sp[1] - h * 0.2 - age * h * 0.2, h * 0.22 * (1 + age), { alpha: clamp(1 - age * 2.5) });
        burst(ctx, sp[0], sp[1] - h * 0.2, age, { colors: [C.yellow, C.yellowDeep], n: 10, dist: h * 0.18, len: h * 0.05, width: h * 0.012 });
      }
      const base = mode === 'goal' ? 2 : 0;
      starHud(ctx, x, y, w, h, base + (got ? 1 : 0));
      duduOn(ctx, P, u, lt, w, h);
      return;
    }
    duduOn(ctx, P, lerp(0.1, 0.85, lt / dur), lt, w, h);
  };
}
function mockCore(ctx, lt, x, y, w, h, haruSide) {
  const strokes = [{ cps: LINE_CPS, t0: 1.6, t1: 4.2 }, { cps: [[0.05, 0.4], [0.3, 0.35], [0.55, 0.42], [0.78, 0.3], [0.96, 0.25]], t0: 5.4, t1: 7.6 }];
  if (haruSide) { mockHaru(strokes)(ctx, lt, x, y, w, h); return; }
  mockPaperBg(ctx, lt, x, y, w, h);
  let follow = null;
  strokes.forEach((s, i) => {
    const P = linePath(x, y, w, h, s.cps, 10 + i), u = ease.inOutSine(prog(lt, s.t0, s.t1 - s.t0));
    if (u > 0) blueLine(ctx, P, w, 0, u, 20 + i);
    if (u > 0.15) follow = { P, u: Math.min(u - 0.12, 0.88 - 0.12 * i) };
  });
  if (follow) duduOn(ctx, follow.P, follow.u, lt, w, h);
  else dudu(ctx, 'duduIdle', lt, x + w * 0.08, y + h * 0.72, h * 0.24, { fps: 6 });
}
function mockObstacle(kind, dur) {
  return (ctx, lt, x, y, w, h) => {
    const wall = kind === 'nodraw' || kind === 'box';
    (wall ? mockWallBg : mockPaperBg)(ctx, lt, x, y, w, h);
    const P = linePath(x, y, w, h);
    const k = lt / dur;
    if (kind === 'missile') {
      blueLine(ctx, P, w);
      const u = 0.25 + k * 0.4, jump = clamp((k - 0.45) / 0.35), lift = Math.sin(Math.PI * jump) * h * 0.28;
      duduOn(ctx, P, u, lt, w, h, jump > 0 && jump < 1 ? 'duduJump' : 'duduWalk', lift, jump > 0 && jump < 1 ? { fps: 0.001 } : {});
      const dp = pointAt(P, u).p, tgt = [dp[0], dp[1] - h * 0.12];
      const pos = q => { const s = [x + w * 1.05, y + h * 0.05], c = [x + w * 0.85, y + h * 0.75]; const a = 1 - q; return [a * a * s[0] + 2 * a * q * c[0] + q * q * tgt[0], a * a * s[1] + 2 * a * q * c[1] + q * q * tgt[1] + (q > 0.75 ? (q - 0.75) * h * 0.6 : 0)]; };
      const q = clamp(k * 1.05);
      for (let i = 1; i <= 6; i++) { const pp = pos(Math.max(0, q - i * 0.04)); ctx.fillStyle = `rgba(155,107,142,${0.35 - i * 0.05})`; ctx.beginPath(); ctx.arc(pp[0], pp[1], h * 0.02 * (1 - i * 0.1), 0, 7); ctx.fill(); }
      const p = pos(q), p2 = pos(Math.max(0, q - 0.02)), ang = Math.atan2(p[1] - p2[1], p[0] - p2[0]);
      ctx.save(); ctx.translate(p[0], p[1]); ctx.rotate(ang);
      ctx.fillStyle = C.purple; ctx.beginPath(); ctx.ellipse(0, 0, h * 0.075, h * 0.035, 0, 0, 7); ctx.fill();
      ctx.beginPath(); ctx.moveTo(-h * 0.06, 0); ctx.lineTo(-h * 0.1, -h * 0.045); ctx.lineTo(-h * 0.1, h * 0.045); ctx.fill();
      ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(h * 0.03, -h * 0.005, h * 0.012, 0, 7); ctx.fill();
      ctx.restore();
    } else if (kind === 'wind') {
      blueLine(ctx, P, w);
      sprite(ctx, IMG.windy, Math.floor(lt * 8), x + w * 0.6, y + h * 0.42, w * 0.6, { alpha: 0.85 });
      ctx.strokeStyle = 'rgba(255,255,255,0.9)'; ctx.lineWidth = h * 0.012; ctx.lineCap = 'round';
      for (let i = 0; i < 7; i++) { const yy = y + h * (0.2 + i * 0.07), xx = x + w * (1 - ((lt * 1.2 + i * 0.37) % 1)); ctx.beginPath(); ctx.moveTo(xx, yy); ctx.lineTo(xx + w * 0.08, yy); ctx.stroke(); }
      duduOn(ctx, P, 0.55 - k * 0.12, lt, w, h, 'duduWalk', 0, { rot: -8 });
    } else if (kind === 'eraser') {
      const e = 0.95 - k * 0.65;
      blueLine(ctx, P, w, 0, e);
      const ep = pointAt(P, e).p;
      for (let i = 0; i < 8; i++) { const r = rng(i + Math.floor(lt * 12)); ctx.fillStyle = 'rgba(155,107,142,0.5)'; ctx.beginPath(); ctx.arc(ep[0] + w * 0.03 + r() * w * 0.08, ep[1] + (r() - 0.5) * h * 0.1, h * 0.008, 0, 7); ctx.fill(); }
      sprite(ctx, IMG.eraser, Math.floor(lt * 8), ep[0], ep[1] - h * 0.05, h * 0.4);
      duduOn(ctx, P, 0.2, lt, w, h, 'duduIdle', 0, { fps: 6 });
    } else if (kind === 'nodraw') {
      sprite(ctx, IMG.locked, Math.floor(lt * 6), x + w * 0.58, y + h * 0.48, h * 0.75, { alpha: 0.9 });
      const u = Math.min(ease.outCubic(clamp(k * 1.6)) * 0.42, 0.42);
      blueLine(ctx, P, w, 0, u);
      const shake = k > 0.45 ? Math.sin(lt * 60) * 3 : 0;
      ctx.save(); ctx.translate(shake, 0); crayonTip(ctx, P, Math.max(u, 0.01), w * 0.13); ctx.restore();
      if (k > 0.5) {
        const tp = pointAt(P, 0.43).p, s = h * 0.06 * ease.outBack(clamp((k - 0.5) * 5));
        ctx.strokeStyle = '#d9534f'; ctx.lineWidth = h * 0.016; ctx.lineCap = 'round';
        ctx.beginPath(); ctx.moveTo(tp[0] - s, tp[1] - h * 0.12 - s); ctx.lineTo(tp[0] + s, tp[1] - h * 0.12 + s); ctx.moveTo(tp[0] + s, tp[1] - h * 0.12 - s); ctx.lineTo(tp[0] - s, tp[1] - h * 0.12 + s); ctx.stroke();
      }
    } else if (kind === 'fog') {
      blueLine(ctx, P, w);
      const u = 0.3 + k * 0.12;
      duduOn(ctx, P, u, lt * 0.5, w, h);
      const dp = pointAt(P, u).p;
      sprite(ctx, IMG.fog, Math.floor(lt * 6), dp[0], dp[1] - h * 0.15, h * 0.75, { alpha: 0.9 });
    } else if (kind === 'box') {
      const bs = h * 0.26, bx = x + w * 0.35, by = y + h * 0.8;
      const blocks = [[bx, by], [bx + bs * 0.9, by], [bx + bs * 0.9, by - bs * 0.8], [bx + bs * 1.8, by], [bx + bs * 1.8, by - bs * 0.8], [bx + bs * 1.8, by - bs * 1.6]];
      blocks.forEach(([px, py], i) => sprite(ctx, IMG.block, i, px, py - bs / 2, bs));
      const steps = [[bx - bs * 1.2, by], [bx, by - bs * 0.8], [bx + bs * 0.9, by - bs * 1.6], [bx + bs * 1.8, by - bs * 2.4]];
      const q = k * 3.2, si = Math.min(Math.floor(q), 2), f = clamp(q - si), a = steps[si], b = steps[si + 1];
      const px = lerp(a[0], b[0], f), py = lerp(a[1], b[1], f) - Math.sin(Math.PI * f) * h * 0.12;
      dudu(ctx, f > 0.05 && f < 0.95 && q < 3 ? 'duduJump' : 'duduIdle', lt, px, py, h * 0.22, { fps: 0.001 });
    }
  };
}
function mockDoor(ctx, lt, x, y, w, h) {
  mockPaperBg(ctx, lt, x, y, w, h);
  const P = linePath(x, y, w, h, [[0.03, 0.75], [0.3, 0.74], [0.6, 0.75], [0.82, 0.75]], 7);
  blueLine(ctx, P, w);
  const dx = x + w * 0.84, dy = y + h * 0.75, dw = h * 0.3, dh = h * 0.5, open = ease.inOutCubic(prog(lt, 0.4, 0.6));
  ctx.fillStyle = '#5b3d28'; ctx.fillRect(dx - dw / 2, dy - dh, dw, dh);
  ctx.fillStyle = 'rgba(255,230,150,0.9)'; ctx.fillRect(dx - dw / 2 + 6, dy - dh + 6, (dw - 12) * open, dh - 6);
  ctx.save(); ctx.translate(dx - dw / 2, 0); ctx.scale(1 - open * 0.85, 1);
  ctx.fillStyle = '#b07a4a'; ctx.fillRect(0, dy - dh, dw, dh); ctx.fillStyle = C.yellowDeep; ctx.beginPath(); ctx.arc(dw * 0.78, dy - dh * 0.48, h * 0.015, 0, 7); ctx.fill();
  ctx.restore();
  const u = lerp(0.1, 1, clamp(lt / 2.3)), gone = clamp((lt - 2.3) / 0.4);
  if (gone < 1) { const { p } = pointAt(P, u); dudu(ctx, 'duduWalk', lt, p[0] + gone * w * 0.02, p[1], h * 0.24 * (1 - gone * 0.6), { fps: 10, alpha: 1 - gone }); }
  starHud(ctx, x, y, w, h, 3);
}
function mockClear(ctx, lt, x, y, w, h) {
  mockPaperBg(ctx, lt, x, y, w, h);
  haru(ctx, SHOTS.clear_dance[0] + lt, x + w * 0.32, y + h * 0.94, h * 0.72, { use: 'clearMock' });
  dudu(ctx, 'duduDance', lt, x + w * 0.68, y + h * 0.92, h * 0.45, { fps: 4.4 });
}
const MOCK = {
  haru_draw: mockHaru([{ cps: LINE_CPS, t0: 0.6, t1: 3.6 }]),
  dudu_walk: mockDudu('walk', 1.6), dudu_jump: mockDudu('jump', 1.6), dudu_star: mockDudu('star', 2.0),
  core_haru: (ctx, lt, x, y, w, h) => mockCore(ctx, lt, x, y, w, h, true),
  core_dudu: (ctx, lt, x, y, w, h) => mockCore(ctx, lt, x, y, w, h, false),
  ob_missile: mockObstacle('missile', 1.3), ob_wind: mockObstacle('wind', 1.2), ob_eraser: mockObstacle('eraser', 1.3),
  ob_nodraw: mockObstacle('nodraw', 1.2), ob_fog: mockObstacle('fog', 1.2), ob_box: mockObstacle('box', 2.3),
  goal_star: mockDudu('goal', 1.64), goal_door: mockDoor, clear_dance: mockClear,
};

/* ───────────────────────── 장면 ───────────────────────── */
// 01 오프닝 0:00–0:04
const openingPath = () => cached('openP', () => {
  const lead = catmull([[-140, 800], [110, 850], [330, 730], [430, 585]], 18);
  const loop = ellipsePts(960, 450, 575, 335, 160 * DEG, 505 * DEG, 160, 0.03, 4);
  return mkPath(wobble(lead.concat(loop), 3, 140, 5));
});
function sceneOpening(ctx, t) {
  paper(ctx, 1, t);
  const P = openingPath(), u = ease.inOutSine(prog(t, 0.15, 1.45));
  if (u > 0) crayon(ctx, P, { color: C.blue, width: 24, to: u, seed: 1 });
  if (u > 0 && u < 1) crayonTip(ctx, P, u, 170);
  // 별 낙서
  [[455, 205, 1.55], [1490, 235, 1.7], [1440, 735, 1.85], [500, 760, 2.0]].forEach(([x, y, t0], i) => {
    const s = popIn(t, t0, 0.4); if (s <= 0) return;
    sprite(ctx, IMG.star, i, x, y + Math.sin(t * 3 + i) * 5, 120 * s, { rot: Math.sin(t * 2 + i) * 10 });
  });
  // 로고
  const lp = prog(t, 1.25, 0.65);
  if (lp > 0) {
    const s = lerp(0.9, 1, ease.outBack(lp, 2.6)), w = 860, h = w * IMG.logo.height / IMG.logo.width;
    ctx.save(); ctx.translate(960, 450 + Math.sin(t * 1.6) * 4); ctx.rotate((1 - ease.outCubic(lp)) * -4 * DEG); ctx.scale(s, s); ctx.globalAlpha = clamp(lp * 4);
    ctx.shadowColor = 'rgba(80,52,25,0.22)'; ctx.shadowBlur = 18; ctx.shadowOffsetY = 10;
    ctx.drawImage(IMG.logo, -w / 2, -h / 2, w, h); ctx.restore();
    burst(ctx, 960, 450, t - 1.35, { colors: [C.blue, C.orange, C.yellow], n: 14, r0: 380, dist: 120, len: 30, width: 8, life: 0.6 });
  }
  // 하루 · 두두가 아래에서 빼꼼
  const hp = popIn(t, 1.9, 0.6), dp = popIn(t, 2.1, 0.6);
  if (hp > 0) haru(ctx, t, 230, H + 90 + (1 - hp) * 560, 600, { rot: 6, use: 'opening' });
  if (dp > 0) dudu(ctx, 'duduIdle', t, 1720, H + 70 + (1 - dp) * 420, 360, { fps: 6, rot: -7 });
  text(ctx, t, { lines: ['{o|2인} 온라인 {b|협동} 플랫포머 게임'], x: 960, y: 910, size: 84, align: 'center', t0: 2.4, cd: 0.03, ul: { keys: ['o', 'b'], t0: 3.1 } });
}

// 02 하루 소개 0:04–0:10
function sceneHaru(ctx, t) {
  paper(ctx, 2, t);
  const kh = ease.inOutCubic(prog(t, 5.85, 0.45));      // 하루가 먼저 왼쪽 아래로 비켜 주고
  const k = ease.inOutCubic(prog(t, 6.2, 0.5));          // 글자는 그다음 왼쪽 위로
  const hs = popIn(t, 4.55, 0.5);
  if (hs > 0) {
    const k = kh, hx = lerp(560, 320, k), hb = lerp(1060, 1110, k), hh = lerp(780, 560, k);
    ctx.save(); ctx.translate(hx, hb); ctx.scale(hs, hs); ctx.translate(-hx, -hb);
    haru(ctx, t, hx, hb, hh, { use: 'intro' });
    ctx.restore();
    text(ctx, t, { lines: ['HARU'], x: hx - hh * 0.36, y: hb - hh * 0.9, size: lerp(80, 64, k), rot: -9, align: 'center', sticker: true, color: C.orange, t0: 4.85, cd: 0.05 });
  }
  text(ctx, t, {
    lines: ["안녕! 나는 '{o|하루}'라고 해.", '', '내가 그린 {o|선}은', '{b|두두}의 길이 돼!'],
    x: lerp(930, 100, k), y: lerp(380, 200, k), size: lerp(104, 88, k), t0: 4.8, cd: 0.04, ul: { keys: ['o'], t0: 5.65 },
  });
  polaroid(ctx, t, { slot: 'haru_draw', t0: 6.3, cx: 1395, cy: 500, w: 900, h: 506, rot: 3, caption: '하루 시점 · 3D', capColor: C.orange });
  [6.9, 8.1, 9.3].forEach((t0, i) => burst(ctx, [960, 1830, 1000][i], [260, 300, 760][i], t - t0, { colors: [C.blue, C.orange], n: 9, dist: 60, len: 18, width: 6, seed: i + 3 }));
}

// 03 두두 소개 0:10–0:16
function sceneDudu(ctx, t) {
  paper(ctx, 3, t);
  const k = ease.inOutCubic(prog(t, 11.15, 0.6));
  const ds = popIn(t, 10.7, 0.5);
  if (ds > 0) {
    const dx = lerp(1380, 1650, k), db = lerp(1000, 1090, k), dh = lerp(470, 390, k);
    ctx.save(); ctx.translate(dx, db); ctx.scale(ds, ds); ctx.translate(-dx, -db);
    dudu(ctx, 'duduIdle', t, dx, db, dh, { fps: 6 });
    ctx.restore();
    text(ctx, t, { lines: ['DUDU'], x: dx - dh * 0.55, y: db - dh * 0.95, size: lerp(78, 62, k), rot: -8, sticker: true, color: C.blue, t0: 11.0, cd: 0.05, align: 'center' });
  }
  text(ctx, t, {
    lines: ["반가워! 나는 '{b|두두}'야.", '', '{o|하루}가 만들어준 길을 따라', '{y|별}을 모아야 해!'],
    x: lerp(150, 1080, k), y: lerp(380, 200, k), size: lerp(104, 92, k), t0: 10.95, cd: 0.04, ul: { keys: ['b'], t0: 11.9 },
  });
  polaroid(ctx, t, { slot: 'dudu_walk', t0: 11.7, cx: 530, cy: 500, w: 880, h: 495, rot: -3, caption: '두두 시점 · 2D', capColor: C.blue });
  polaroid(ctx, t, { slot: 'dudu_jump', t0: 13.3, cx: 555, cy: 490, w: 880, h: 495, rot: 2, spinDir: -1, caption: '점프!', capColor: C.blue, tapeX: 120 });
  polaroid(ctx, t, { slot: 'dudu_star', t0: 14.9, cx: 520, cy: 510, w: 880, h: 495, rot: -1.5, caption: '별 획득!', capColor: C.yellowDeep, tapeX: -100 });
}

// 04 핵심 협동 0:16–0:25
const corePaths = () => cached('coreP', () => [
  mkPath(wobble(catmull([[800, 470], [880, 360], [960, 330], [1045, 360], [1110, 450]], 16), 2, 80, 3)),
  mkPath(wobble(catmull([[805, 650], [890, 735], [960, 755], [1035, 735], [1110, 650]], 16), 2, 80, 6)),
]);
function arrowHead(ctx, P, t, t0, seed) {
  const { p, a } = pointAt(P, 0.985), s = 26;
  const make = sgn => mkPath([[p[0] + Math.cos(a + sgn * 2.5) * s, p[1] + Math.sin(a + sgn * 2.5) * s], p]);
  const pp = prog(t, t0, 0.15);
  if (pp > 0) { crayon(ctx, cached('ah1' + seed, () => make(1)), { color: C.blue, width: 18, to: pp, seed }); crayon(ctx, cached('ah2' + seed, () => make(-1)), { color: C.blue, width: 18, to: pp, seed: seed + 1 }); }
}
function sceneCore(ctx, t) {
  paper(ctx, 4, t);
  sketchbook(ctx, t, { slot: 'core_haru', t0: 16.9, cx: 500, cy: 525, w: 820, rot: -2.5 });
  sketchbook(ctx, t, { slot: 'core_dudu', t0: 17.15, cx: 1420, cy: 525, w: 820, rot: 2.2, spinDir: -1 });
  text(ctx, t, { lines: ['HARU'], x: 120, y: 170, size: 64, sticker: true, color: C.orange, rot: -4, t0: 17.5, cd: 0.05 });
  text(ctx, t, { lines: ['선을 그려요!'], x: 345, y: 165, size: 58, rot: -2, t0: 17.7 });
  text(ctx, t, { lines: ['DUDU'], x: 1050, y: 170, size: 64, sticker: true, color: C.blue, rot: 3, t0: 17.85, cd: 0.05 });
  text(ctx, t, { lines: ['그 길을 따라가요!'], x: 1280, y: 168, size: 58, rot: 2, t0: 18.05 });
  const [P1, P2] = corePaths();
  [[P1, 18.7], [P2, 22.4]].forEach(([P, t0], i) => {
    const u = ease.inOutSine(prog(t, t0, 0.8));
    if (u > 0) crayon(ctx, P, { color: C.blue, width: 20, to: u, seed: 30 + i });
    if (u > 0 && u < 1) crayonTip(ctx, P, u, 140);
    if (u >= 1) arrowHead(ctx, P, t, t0 + 0.8, 40 + i * 2);
  });
  text(ctx, t, { lines: ['서로 다른 두 세계에서, {b|하나의 길}을 만들어가세요.'], x: 960, y: 990, size: 68, align: 'center', t0: 19.9, cd: 0.03, ul: { keys: ['b'], t0: 20.9 } });
}

// 05 장애물 · 퍼즐 0:25–0:34
const OB = [
  ['ob_missile', -3, 0, 0, '번개 구름!'], ['ob_wind', 2.5, 25, -10, '바람!'], ['ob_eraser', -2, -20, 8, '지우개!'],
  ['ob_nodraw', 3, 15, 12, '그리기 금지!'], ['ob_fog', -1.5, -25, -5, '안개!'], ['ob_box', 2, 10, 5, '상자 퍼즐!'],
];
function bigWord(ctx, t, o) {
  if (t < o.t0) return;
  burst(ctx, o.x, o.y - o.size * 0.35, t - o.t0 - 0.1, { colors: [o.burst ?? C.yellow, C.yellowDeep], n: 12, r0: o.size * 1.2, dist: 90, len: 32, width: 9, life: 0.5, seed: Math.floor(o.t0 * 10) });
  text(ctx, t, { ...o, sticker: true, align: 'center', cd: 0.06, pop: 0.28, outlineW: 0.22, ul: { keys: ['o', 'b', 'y'], t0: o.t0 + 0.35, width: 0.09 } });
}
function sceneObstacles(ctx, t) {
  paper(ctx, 2, t + 0.5);
  let cur = 0;
  OB.forEach(([slot], i) => { if (t >= SHOTS[slot][0]) cur = i; });
  OB.forEach(([slot, rot, ox, oy, cap], i) => {
    if (i < cur - 1 || i > cur) return;
    polaroid(ctx, t, { slot, t0: SHOTS[slot][0], dropDur: 0.32, cx: 1000 + ox, cy: 500 + oy, w: 1180, h: 664, rot, spinDir: i % 2 ? -1 : 1, caption: cap, tapeX: (i % 3 - 1) * 200, tapeRot: rot * 2 });
  });
  bigWord(ctx, t, { lines: ['{o|피하고!}'], x: 330, y: 250, size: 150, rot: -8, t0: 26.3, tOut: 28.6 });
  bigWord(ctx, t, { lines: ['{b|그리고!}'], x: 1610, y: 930, size: 150, rot: 6, t0: 28.8, tOut: 31.1, burst: C.blue });
  bigWord(ctx, t, { lines: ['{o|협}{b|력}{o|하}{b|고}{y|!}'], x: 360, y: 920, size: 150, rot: -5, t0: 31.3, burst: C.orange });
}

// 06 별 → 문 0:34–0:39
function sceneGoal(ctx, t) {
  paper(ctx, 3, t + 0.5);
  polaroid(ctx, t, { slot: 'goal_star', t0: 34.2, cx: 690, cy: 500, w: 980, h: 551, rot: -2.5, caption: '마지막 별!', capColor: C.yellowDeep });
  polaroid(ctx, t, { slot: 'goal_door', t0: 36.5, cx: 710, cy: 490, w: 980, h: 551, rot: 2, spinDir: -1, caption: '출구로!', capColor: C.orange, tapeX: 150 });
  const sx = 1555, sy = 270, gap = 175;
  const np = popIn(t, 34.35, 0.45);
  if (np > 0) {
    ctx.save(); ctx.translate(sx, 330); ctx.rotate(2 * DEG); ctx.scale(np, np);
    ctx.shadowColor = 'rgba(80,52,25,0.25)'; ctx.shadowBlur = 20; ctx.shadowOffsetY = 10;
    ctx.fillStyle = C.card; ctx.fillRect(-300, -150, 600, 300); ctx.shadowColor = 'transparent';
    ctx.globalAlpha = 0.2; ctx.globalCompositeOperation = 'multiply'; ctx.fillStyle = pattern(ctx, 'mottle'); ctx.fillRect(-300, -150, 600, 300);
    ctx.globalAlpha = 1; ctx.globalCompositeOperation = 'source-over';
    tape(ctx, 0, -150, 130, 40, 3);
    ctx.restore();
  }
  [0, 1, 2].forEach(i => {
    const x = sx + (i - 1) * gap;
    if (i < 2) { const s = popIn(t, 34.5 + i * 0.15, 0.4); if (s > 0) sprite(ctx, IMG.star, i, x, sy, 200 * s); return; }
    const s = popIn(t, 35.5, 0.55);
    if (t >= 34.5) sprite(ctx, IMG.star, 2, x, sy, 200, { alpha: 0.18 });
    if (s > 0) { sprite(ctx, IMG.star, 0, x, sy - (1 - s) * 30, 200 * (s + 0.25 * Math.max(0, Math.sin(prog(t, 35.5, 0.5) * Math.PI)))); }
    burst(ctx, x, sy, t - 35.55, { colors: [C.yellow, C.yellowDeep, '#fff2b8'], n: 14, r0: 70, dist: 130, len: 34, width: 10, life: 0.7 });
  });
  if (t >= 34.6) {
    const after = t >= 35.5, b = after ? 1 + 0.25 * Math.sin(prog(t, 35.5, 0.4) * Math.PI) : 1;
    ctx.save(); ctx.translate(sx, sy + 175); ctx.scale(b, b);
    ctx.font = `76px "${FONT.main}"`; ctx.textAlign = 'center'; ctx.lineJoin = 'round';
    ctx.lineWidth = 14; ctx.strokeStyle = '#fffaf0'; ctx.strokeText(after ? '9 / 9' : '8 / 9', 0, 0);
    ctx.fillStyle = after ? C.yellowDeep : C.brown; ctx.fillText(after ? '9 / 9' : '8 / 9', 0, 0);
    ctx.restore();
  }
  text(ctx, t, { lines: ['{y|별}을 모아', '출구까지 {o|함}{b|께}!'], x: sx, y: 650, size: 92, align: 'center', lineH: 1.3, t0: 36.75, cd: 0.05, ul: { keys: ['o', 'b'], t0: 37.5 } });
}

// 07 클리어 0:39–0:42
function sceneClear(ctx, t) {
  paper(ctx, 4, t);
  confetti(ctx, t - 39.8, { n: 170 });
  const frz = prog(t, 41.5, 0.35);
  polaroid(ctx, t, {
    slot: 'clear_dance', t0: 39.45, dropDur: 0.4, cx: 960, cy: 545, w: 1360, h: 765, rot: -1,
    settle: () => -2.5 * ease.outBack(frz, 2), scale: () => 1 - 0.04 * ease.outCubic(frz),
    flash: tt => (tt >= 41.5 ? 0.75 * (1 - prog(tt, 41.5, 0.3)) : 0), caption: '', tapeX: -300, tapeRot: -12,
  });
  text(ctx, t, { lines: ['{o|모든 스테이지} {b|클리어!}'], x: 960, y: 150, size: 108, align: 'center', sticker: true, t0: 39.75, cd: 0.045, rot: -2 });
  burst(ctx, 960, 110, t - 40.3, { colors: [C.orange, C.blue, C.yellow], n: 18, r0: 520, dist: 120, len: 36, width: 10, life: 0.6 });
}

// 08 엔딩 0:42–0:48
const endingPath = () => cached('endP', () => mkPath(wobble(ellipsePts(960, 420, 640, 330, 25 * DEG, 25 * DEG + Math.PI * 2.18, 180, 0.025, 8, 0.05), 3, 150, 9)));
function sceneEnding(ctx, t) {
  paper(ctx, 1, t + 0.5);
  const P = endingPath(), u = ease.inOutSine(prog(t, 42.6, 1.4));
  if (u > 0) crayon(ctx, P, { color: C.blue, width: 24, to: u, seed: 51 });
  if (u > 0 && u < 1) crayonTip(ctx, P, u, 170);
  [[330, 170, 43.3], [1600, 190, 43.45], [1580, 690, 43.6], [350, 690, 43.75]].forEach(([x, y, t0], i) => {
    const s = popIn(t, t0, 0.4); if (s > 0) sprite(ctx, IMG.star, i, x, y + Math.sin(t * 3 + i) * 5, 110 * s, { rot: Math.sin(t * 2 + i) * 10 });
  });
  const lp = prog(t, 42.9, 0.65);
  if (lp > 0) {
    const s = lerp(0.9, 1, ease.outBack(lp, 2.6)), w = 800, h = w * IMG.logo.height / IMG.logo.width;
    ctx.save(); ctx.translate(960, 420 + Math.sin(t * 1.6) * 4); ctx.scale(s, s); ctx.globalAlpha = clamp(lp * 4);
    ctx.shadowColor = 'rgba(80,52,25,0.22)'; ctx.shadowBlur = 18; ctx.shadowOffsetY = 10;
    ctx.drawImage(IMG.logo, -w / 2, -h / 2, w, h); ctx.restore();
  }
  const hp = popIn(t, 43.3, 0.55), dp = popIn(t, 43.5, 0.55);
  if (hp > 0) { ctx.save(); ctx.translate(230, 1090); ctx.scale(hp, hp); ctx.translate(-230, -1090); haru(ctx, t, 240, 1080, 500, { use: 'ending' }); ctx.restore(); }
  if (dp > 0) { ctx.save(); ctx.translate(1690, 1090); ctx.scale(dp, dp); ctx.translate(-1690, -1090); dudu(ctx, 'duduDance', t, 1690, 1075, 330, { fps: 4 }); ctx.restore(); }
  text(ctx, t, { lines: ['{o|친구}와 함께', '{b|길}을 만들어보세요!'], x: 960, y: 845, size: 76, align: 'center', lineH: 1.22, t0: 44.2, cd: 0.04 });
  const bp = popIn(t, 45.1, 0.45);
  if (bp > 0) {
    ctx.save(); ctx.translate(960, 1028); ctx.scale(bp, bp);
    const pill = cached('pill', () => mkPath(wobble(catmull([[-170, -32], [170, -32], [190, 0], [170, 32], [-170, 32], [-190, 0]], 8, true), 1.5, 60, 4)));
    ctx.fillStyle = 'rgba(255,250,240,0.9)'; ctx.beginPath(); ctx.roundRect(-188, -32, 376, 64, 32); ctx.fill();
    crayon(ctx, pill, { color: C.orange, width: 7, seed: 77 });
    ctx.font = `36px "${FONT.main}"`; ctx.textAlign = 'center'; ctx.fillStyle = C.brown; ctx.fillText('2인 협동 플레이', 0, 13);
    ctx.restore();
  }
}

const SCENES = [sceneOpening, sceneHaru, sceneDudu, sceneCore, sceneObstacles, sceneGoal, sceneClear, sceneEnding];
const SCENE_NAMES = ['01 오프닝', '02 하루', '03 두두', '04 협동', '05 장애물', '06 별·문', '07 클리어', '08 엔딩'];
const TRANS = [
  { t: 4.15, d: 0.7, type: 'wipe', color: C.blue },
  { t: 10.25, d: 0.75, type: 'page' },
  { t: 16.45, d: 0.65, type: 'slide', dir: 1 },
  { t: 25.45, d: 0.6, type: 'scribble', color: C.orange },
  { t: 33.75, d: 0.6, type: 'slide', dir: -1 },
  { t: 39.2, d: 0.5, type: 'wipe', color: C.yellow },
  { t: 42.15, d: 0.65, type: 'page' },
];

/* ───────────────────────── 장면 전환 ───────────────────────── */
const zigzag = () => cached('zig', () => {
  const pts = []; let i = 0;
  for (let x = -200; x <= W + 700; x += 150, i++) pts.push([x - (i % 2 ? 220 : 0), i % 2 ? H + 200 : -200]);
  return mkPath(pts);
});
function drawScene(ctx, i, t) { ctx.save(); SCENES[i](ctx, t); ctx.restore(); }
function transition(ctx, tr, i, t) {
  const p = clamp((t - tr.t) / tr.d), a = BUF_A.getContext('2d'), b = BUF_B.getContext('2d');
  if (tr.type === 'wipe') {
    const e = ease.inOutSine(p), Z = zigzag();
    drawScene(ctx, e < 0.5 ? i : i + 1, t);
    const from = e < 0.5 ? 0 : (e - 0.5) * 2, to = e < 0.5 ? e * 2 : 1;
    crayon(ctx, Z, { color: tr.color, width: 330, from, to, seed: 99, grain: 0.16, passAlpha: 0.85 });
    if (e < 0.5) crayonTip(ctx, Z, to, 380, -20);
    return;
  }
  drawScene(a, i, t); drawScene(b, i + 1, t);
  if (tr.type === 'page') {
    const e = ease.inOutCubic(p), sy = Math.cos(e * Math.PI / 2);
    ctx.drawImage(BUF_B, 0, 0);
    const sh = ctx.createLinearGradient(0, H * sy, 0, H * sy + 90);
    sh.addColorStop(0, `rgba(70,45,20,${0.3 * sy})`); sh.addColorStop(1, 'rgba(70,45,20,0)');
    ctx.fillStyle = sh; ctx.fillRect(0, H * sy, W, 90);
    if (sy > 0.002) {
      ctx.drawImage(BUF_A, 0, 0, W, H, 0, 0, W, H * sy);
      const g = ctx.createLinearGradient(0, 0, 0, H * sy);
      g.addColorStop(0, `rgba(255,250,235,${0.15 * (1 - sy)})`); g.addColorStop(1, `rgba(60,40,20,${0.35 * (1 - sy)})`);
      ctx.fillStyle = g; ctx.fillRect(0, 0, W, H * sy);
    }
  } else if (tr.type === 'slide') {
    const e = ease.inOutCubic(p), d = tr.dir;
    ctx.drawImage(BUF_A, -d * 160 * e, 0);
    ctx.fillStyle = `rgba(60,40,20,${0.12 * e})`; ctx.fillRect(0, 0, W, H);
    ctx.save();
    const x0 = d * W * (1 - e);
    ctx.translate(x0 + W / 2, H / 2); ctx.rotate(d * (1 - e) * 3 * DEG); ctx.translate(-W / 2, -H / 2);
    ctx.shadowColor = 'rgba(60,40,20,0.35)'; ctx.shadowBlur = 40; ctx.shadowOffsetX = -d * 10;
    ctx.drawImage(BUF_B, 0, 0);
    ctx.restore();
  } else if (tr.type === 'scribble') {
    const e = ease.inOutSine(p), Z = zigzag(), m = MASK.getContext('2d');
    ctx.drawImage(BUF_A, 0, 0);
    m.setTransform(1, 0, 0, 1, 0, 0); m.clearRect(0, 0, W, H);
    crayon(m, Z, { color: '#000', width: 430, to: e, passes: 1, grain: 0 });
    if (e > 0.9) { m.globalAlpha = (e - 0.9) * 10; m.fillRect(0, 0, W, H); m.globalAlpha = 1; }
    b.save(); b.globalCompositeOperation = 'destination-in'; b.drawImage(MASK, 0, 0); b.restore();
    ctx.drawImage(BUF_B, 0, 0);
    if (e < 1) crayon(ctx, Z, { color: tr.color, width: 70, from: Math.max(0, e - 0.12), to: e, seed: 5 });
  }
}
function drawFrame(ctx, t) {
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.globalAlpha = 1; ctx.globalCompositeOperation = 'source-over';
  const ti = TRANS.findIndex(x => t >= x.t && t < x.t + x.d);
  if (ti >= 0) transition(ctx, TRANS[ti], ti, t);
  else drawScene(ctx, TRANS.filter(x => t >= x.t + x.d).length, t);
}

/* ───────────────────────── 소리 큐 ───────────────────────── */
const SND = {
  crayon1: '../Assets/Resources/Audio/CrayonDraw/crayon_scratch_1.wav', crayon2: '../Assets/Resources/Audio/CrayonDraw/crayon_scratch_2.wav',
  crayon3: '../Assets/Resources/Audio/CrayonDraw/crayon_scratch_3.wav', crayon4: '../Assets/Resources/Audio/CrayonDraw/crayon_scratch_4.wav',
  crayon5: '../Assets/Resources/Audio/CrayonDraw/crayon_scratch_5.wav', eraser: '../Assets/Resources/Audio/EraserRub/eraser_rub_1.wav',
  door: '../Assets/Free Wood Door Pack/Audio/Door_Open.wav',
  pop: 'sfx/pop.wav', chime: 'sfx/chime.wav', slap: 'sfx/slap.wav', swoosh: 'sfx/swoosh.wav', jump: 'sfx/jump.wav', click: 'sfx/click.wav',
};
const AUDIO = {
  bgm: [
    { src: '../Assets/Sound/BGM/BGM_Title.mp3', t0: 0, t1: 17.3, in: 0, vol: 0.5, fadeIn: 0.2, fadeOut: 1.0 },
    { src: '../Assets/Sound/BGM/BGM_InGame.mp3', t0: 16.5, t1: 39.6, in: 0, vol: 0.45, fadeIn: 0.8, fadeOut: 0.5 },
    { src: '../Assets/Sound/BGM/BGM_Clear.mp3', t0: 39.3, t1: 48, in: 0, vol: 0.55, fadeIn: 0.05, fadeOut: 2.0 },
  ],
  sfx: [
    [0.15, 'crayon1', 0.6], [0.85, 'crayon2', 0.5], [1.3, 'pop', 0.7], [1.6, 'chime', 0.2], [1.95, 'pop', 0.35], [2.15, 'pop', 0.35],
    [4.15, 'swoosh', 0.5], [4.25, 'crayon3', 0.5], [4.6, 'pop', 0.6], [6.3, 'slap', 0.7], [6.9, 'crayon1', 0.55, 'haru_draw'], [7.6, 'crayon4', 0.55, 'haru_draw'],
    [10.25, 'swoosh', 0.55], [10.75, 'pop', 0.6], [11.7, 'slap', 0.65], [13.3, 'slap', 0.6], [13.42, 'jump', 0.5, 'dudu_jump'], [14.9, 'slap', 0.6], [16.1, 'chime', 0.6, 'dudu_star'],
    [16.45, 'swoosh', 0.55], [16.9, 'slap', 0.6], [17.15, 'slap', 0.55], [17.5, 'pop', 0.45], [17.85, 'pop', 0.45],
    [18.5, 'crayon2', 0.5, 'core_haru'], [18.7, 'crayon5', 0.6], [19.1, 'crayon4', 0.5], [22.4, 'crayon1', 0.6], [22.8, 'crayon3', 0.5],
    [25.45, 'crayon2', 0.55], [25.6, 'swoosh', 0.45],
    [25.9, 'slap', 0.55], [27.2, 'slap', 0.55], [28.4, 'slap', 0.55], [29.7, 'slap', 0.55], [30.9, 'slap', 0.55], [32.1, 'slap', 0.55],
    [26.3, 'pop', 0.85], [28.8, 'pop', 0.85], [31.3, 'pop', 0.85], [28.95, 'eraser', 0.6, 'ob_eraser'],
    [33.75, 'swoosh', 0.55], [34.2, 'slap', 0.6], [34.5, 'pop', 0.4], [34.65, 'pop', 0.4], [35.5, 'chime', 0.95], [36.5, 'slap', 0.6], [36.8, 'pop', 0.5], [37.0, 'door', 0.7, 'goal_door'],
    [39.2, 'swoosh', 0.5], [39.25, 'crayon5', 0.45], [39.45, 'slap', 0.6], [39.8, 'pop', 0.7], [41.5, 'click', 0.8],
    [42.15, 'swoosh', 0.5], [42.6, 'crayon1', 0.55], [43.2, 'crayon3', 0.45], [42.95, 'pop', 0.7], [43.35, 'pop', 0.45], [43.55, 'pop', 0.45], [44.2, 'pop', 0.35], [45.1, 'pop', 0.45],
  ],
};
// 게임 녹화가 있으면 그 슬롯의 '임시 효과음'은 빼고 게임 소리를 쓴다
function audioPlan() {
  return {
    bgm: AUDIO.bgm.map(b => ({ ...b, t0: outT(b.t0), t1: outT(b.t1) })),
    sfx: AUDIO.sfx.filter(c => !(c[3] && RES[c[3]] && RES[c[3]].audio && RES[c[3]].volume > 0))
      .filter(([t]) => !(t > CUT[0] && t < CUT[0] + CUT[1])).map(([t, k, v]) => ({ t: outT(t), src: SND[k], vol: v })),
    clips: Object.entries(SHOTS).filter(([s]) => RES[s]).map(([slot, [t0, t1]]) => ({ slot, t0: outT(t0), t1: outT(t1) })),
  };
}

/* ───────────────────────── 실행 ───────────────────────── */
async function renderAt(t, wait = true) {
  await prepareFrame(tl(t), wait);
  drawFrame(ctxMain, tl(t));
}
window.renderAt = renderAt;
// 확인용: 여러 시각을 한 장에 모아 _cache/snaps/<name>.png 로 저장
window.sheet = async (name, times, cols = 3, cw = 640) => {
  const ch = cw * 9 / 16, s = mk(cols * cw, Math.ceil(times.length / cols) * ch), g = s.getContext('2d');
  g.font = '22px sans-serif';
  for (let i = 0; i < times.length; i++) {
    await renderAt(times[i], true);
    const x = (i % cols) * cw, y = Math.floor(i / cols) * ch;
    g.drawImage(canvas, x, y, cw, ch); g.fillStyle = '#000a'; g.fillRect(x, y, 80, 28); g.fillStyle = '#fff'; g.fillText(times[i].toFixed(2), x + 6, y + 21);
  }
  const blob = await new Promise(r => s.toBlob(r, 'image/png'));
  return (await fetch('/__snap?name=' + name, { method: 'POST', body: blob })).status;
};

async function runExport() {
  const from = parseFloat(params.get('from') ?? '0'), to = parseFloat(params.get('to') ?? String(DURATION));
  const f0 = Math.round(from * FPS), f1 = Math.round(to * FPS);
  const post = async (u, body) => {
    for (let k = 0; ; k++) {
      try { const r = await fetch(u, { method: 'POST', body }); if (r.ok) return r; throw new Error('HTTP ' + r.status); }
      catch (e) { if (k >= 5) throw e; await new Promise(r => setTimeout(r, 400 * (k + 1))); }
    }
  };
  await post('/__audio', JSON.stringify(audioPlan()));
  for (let f = f0; f < f1; f++) {
    await renderAt(f / FPS, true);
    const data = ctxMain.getImageData(0, 0, W, H).data;
    await post('/__frame?i=' + f, data);
  }
  await post('/__done', 'ok');
}

/* 미리보기 플레이어 */
let playing = false, playT0 = 0, wall0 = 0, curT = 0, actx = null, sources = [];
const bufs = {};
async function decode(src) {
  if (!bufs[src]) bufs[src] = fetch(src).then(r => r.arrayBuffer()).then(b => actx.decodeAudioData(b));
  return bufs[src];
}
async function startAudio(t) {
  if (!document.getElementById('snd').checked) return;
  actx = actx || new AudioContext();
  const plan = audioPlan(), now = actx.currentTime + 0.05;
  const all = plan.bgm.map(b => ({ ...b, kind: 'bgm' })).concat(plan.sfx.map(s => ({ t0: s.t, src: s.src, vol: s.vol, kind: 'sfx' })));
  await Promise.all(all.map(a => decode(a.src)));
  for (const a of all) {
    const buf = await decode(a.src), t1 = a.t1 ?? a.t0 + buf.duration;
    if (t1 <= t) continue;
    const src = actx.createBufferSource(), g = actx.createGain();
    src.buffer = buf; src.connect(g); g.connect(actx.destination);
    const startAt = now + Math.max(0, a.t0 - t), off = (a.in ?? 0) + Math.max(0, t - a.t0), dur = t1 - Math.max(a.t0, t);
    g.gain.setValueAtTime(a.vol, now);
    if (a.kind === 'bgm') {
      const fi = a.fadeIn ?? 0, fo = a.fadeOut ?? 0;
      if (t < a.t0 + fi) { g.gain.setValueAtTime(0.0001, startAt); g.gain.linearRampToValueAtTime(a.vol, now + (a.t0 + fi - t)); }
      g.gain.setValueAtTime(a.vol, now + Math.max(0, t1 - fo - t)); g.gain.linearRampToValueAtTime(0.0001, now + (t1 - t));
    }
    src.start(startAt, off, dur); sources.push(src);
  }
}
function stopAudio() { sources.forEach(s => { try { s.stop(); } catch (e) { } }); sources = []; }

function setupUI() {
  const btn = document.getElementById('play'), seek = document.getElementById('seek'), timeLabel = document.getElementById('time'), jump = document.getElementById('jump');
  SCENE_NAMES.forEach((n, i) => { const o = document.createElement('option'); o.value = i === 0 ? 0 : outT(TRANS[i - 1].t + TRANS[i - 1].d); o.textContent = n; jump.appendChild(o); });
  const show = t => { curT = t; seek.value = t; timeLabel.textContent = t.toFixed(2) + 's'; };
  const loop = () => {
    if (!playing) return;
    let t = playT0 + (performance.now() - wall0) / 1000;
    if (t >= DURATION) { t = DURATION - 1 / FPS; pause(); }
    renderAt(t, false); show(t);
    requestAnimationFrame(loop);
  };
  const play = () => { if (curT >= DURATION - 0.05) curT = 0; playing = true; playT0 = curT; wall0 = performance.now(); btn.textContent = '❚❚ 정지'; startAudio(curT); loop(); };
  const pause = () => { playing = false; btn.textContent = '▶ 재생'; stopAudio(); };
  btn.onclick = () => (playing ? pause() : play());
  seek.oninput = () => { if (playing) pause(); const t = parseFloat(seek.value); show(t); renderAt(t, true); };
  jump.onchange = () => { if (playing) pause(); const t = parseFloat(jump.value) + 0.01; show(t); renderAt(t, true); };
  document.addEventListener('keydown', e => { if (e.code === 'Space') { e.preventDefault(); btn.click(); } });
  const t0 = parseFloat(params.get('t') ?? '0');
  show(t0); renderAt(t0, true);
}

(async () => {
  try {
    await loadAssets();
    makeGrain();
    if (EXPORT) { document.body.classList.add('export'); await runExport(); }
    else setupUI();
  } catch (e) {
    console.error(e);
    if (EXPORT) fetch('/__log', { method: 'POST', body: 'ERROR ' + (e.stack || e) });
    document.getElementById('msg').textContent = '오류: ' + e.message;
  }
})();
window.addEventListener('error', e => { if (EXPORT) fetch('/__log', { method: 'POST', body: 'ERROR ' + e.message + ' @' + e.lineno }); });
