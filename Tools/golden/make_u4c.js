#!/usr/bin/env node
/* U4-c(인트로·로딩)의 기준 결과 파일을 만든다. HTML 빌드의 game.js 줄을 그대로 node로 돌리고, 샘플 html을 Chromium(Playwright)으로 켜서 잰다.

   쓰는 법 (저장소 맨 위에서. node에서 require('playwright')가 되어야 한다):
     node Tools/golden/make_u4c.js "<HTML 빌드의 Build 폴더>"
   글꼴: Chromium이 Jua, Black Han Sans, Noto Sans KR을 찾을 수 있어야 자리가 HTML과 같다 (샘플은 Google Fonts에서 받는다.
         받지 못하는 곳이면 Assets/_Project/Art/UI/Fonts/의 글꼴을 시스템에 깐다: ~/.fonts에 두고 fc-cache).

   만드는 것: Assets/_Project/Tests/Golden/u4c_intro.json
     flows   인트로 → 로딩 → 로비의 흐름 (game.js의 `let gate = 'intro';`부터 hideBoot 끝까지와 pinBgFrame을 글 그대로 잘라 와서,
             화면(DOM)과 타이머만 가짜로 두고 돌린다). 판마다 넣은 것(배경 컷 수와 불러오는 때, 그 밖의 그림, 누르는 때, Math.random,
             프레임의 때)과 일어난 일(그림 바꾸기, 누름, 장면 켜고 끄기, 팁, 막대, 로비 그리기, dailyCheck)을 때와 함께 적는다.
             타이머: 브라우저처럼 setTimeout·setInterval의 ms는 정수로 자른다 (WebIDL long: 1000 / 15 → 66).
             프레임마다 (1) 그때까지 다 불러온 그림 (2) 그때까지 누른 것 (3) 때가 된 타이머를 때의 차례로(같으면 먼저 만든 것) 돌린다.
             반복 타이머는 다음 때를 앞의 때 + 간격으로 두고, 이미 지난 때는 건너뛴다. performance.now()는 그 프레임의 때.
     pick    pinBgFrame: [때 ms, 컷 수, bg_fps, 불러온 컷(비트 글), 고른 컷(없으면 -1)]
     tips    TIPS (game.js 그대로)
     text    인트로와 로딩의 글 (샘플을 켜서 읽음)
     layout  390 × 760 틀 안의 자리 (샘플을 켜서 잼): 상자는 [left, top, width, height], 글이 든 상자는 글의 줄 상자(Range)의 top과 height
     anim    로딩의 점 셋(bob 1.1s, 늦춤 0 · 0.15 · 0.3s)의 opacity와 translateY, 막대 줄무늬(load-polish .8s)의 background-position-x.
             Web Animations로 때를 맞춰 getComputedStyle을 읽는다
     grad    index.html의 그라데이션 (인트로 베일, 로딩 베일, 시작 버튼, 막대의 금색과 줄무늬, 막대 끝의 빛): CSS 글과 크기, 검정과 흰 바탕에
             그린 화소 (Chromium 화면 찍기)
   샘플 html은 index.html과 js/*.js를 한 파일로 묶은 것이다 (tools/build_single.py). 옮긴 줄이 둘 다에 그대로 있는지 본다. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
const samplePath = path.join(build, '모여라_용자들_샘플.html');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js')) || !fs.existsSync(samplePath)) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js와 모여라_용자들_샘플.html이 있는 곳).');
  process.exit(1);
}
const { chromium } = require('playwright');
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
function fail(msg) { console.error(msg); process.exit(1); }

const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
const indexHtml = fs.readFileSync(path.join(build, 'index.html'), 'utf8');
const sample = fs.readFileSync(samplePath, 'utf8');
const cfgPinball = JSON.parse(fs.readFileSync(path.join(build, 'data', 'cfg_pinball.json'), 'utf8')).value;

/* ───── 옮긴 줄: game.js와 샘플 둘 다에 그대로 있어야 한다 ───── */
function cut(src, from, to) {
  const a = src.indexOf(from); if (a < 0) fail('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + from);
  const b = src.indexOf(to, a); if (b < 0) fail('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + to);
  return src.slice(a, b);
}
const hideSrc = cut(gameJs, "  let gate = 'intro';", '  /* 모바일 틀 안의 자리');
const pinSrc = cut(gameJs, '  function pinBgFrame(now) {', '  function draw() {');
const LINES = [
  "const LOADQ = { total: 1, done: 0 };",
  "for (let i = 1; i <= n; i++) { const im = new Image(); LOADQ.total++; im.onload = im.onerror = function () { LOADQ.done++; }; im.src = sprUrl('pinball/frame_' + String(i).padStart(3, '0') + '.webp'); pinBg.push(im); }",
  "const n = CFG.bg_frames || 0;",
  "buildStatic(); buildMobSprites(); paintIcons(); bind(); applyControls(); loadSprites(); loadPinBg(); setPhase('lobby');",
  "hideBoot();",
];
for (const s of [hideSrc, pinSrc].concat(LINES)) {
  if (gameJs.indexOf(s) < 0) fail('game.js에 이 줄이 없다: ' + s.slice(0, 120));
  if (sample.indexOf(s) < 0) fail('샘플 html에 이 줄이 없다 (샘플을 다시 만든다: python3 tools/build_single.py): ' + s.slice(0, 120));
}
const HTML_LINES = [
  '<section class="scene on" id="intro" aria-label="인트로">',
  '<div class="mid"><h1 class="title">모여라<br><span>용자들</span></h1><div class="sub">용자를 모아, 구슬을 굴려라</div></div>',
  '<button class="tap" type="button">화면을 누르면 시작</button>',
  '<div class="legal">ⓒ 2026 · 18세 이용가</div>',
  '<div class="mid"><div class="ltitle">불러오는 중</div><div class="lbar"><i id="loadBar"></i></div><div class="pct" id="loadPct">0%</div></div>',
];
for (const s of HTML_LINES) {
  if (indexHtml.indexOf(s) < 0) fail('index.html에 이 줄이 없다: ' + s);
  if (sample.indexOf(s) < 0) fail('샘플 html에 이 줄이 없다: ' + s);
}

/* ───── 그라데이션의 CSS 글 (index.html에서 읽는다. var()는 그 규칙의 값으로 푼다) ───── */
function rule(sel) {
  const a = indexHtml.indexOf('\n' + sel + ' {'); if (a < 0) fail('index.html에 이 규칙이 없다: ' + sel);
  const b = indexHtml.indexOf('}', a);
  return indexHtml.slice(a + sel.length + 3, b);
}
function prop(body, name) {
  const m = new RegExp('(?:^|[;{\\s])' + name + ':\\s*([^;]*?)\\s*(?:;|$)').exec(body);
  if (!m) fail('규칙에 ' + name + '이 없다: ' + body.slice(0, 80));
  return m[1].replace(/\s+/g, ' ');
}
const introVars = {}; rule('#intro').replace(/--([a-z-]+):\s*([^;]+);/g, function (m, k, v) { introVars[k] = v.trim(); return m; });
function unvar(s) { return s.replace(/var\(--([a-z-]+)\)/g, function (m, k) { if (!(k in introVars)) fail('모르는 변수: ' + k); return introVars[k]; }); }
const barBg = prop(rule('#load .lbar i'), 'background');
const barLayers = (function () {           // 'repeating-linear-gradient(...), linear-gradient(...)' 를 둘로
  let depth = 0;
  for (let i = 0; i < barBg.length; i++) { const c = barBg[i]; if (c === '(') depth++; else if (c === ')') depth--; else if (c === ',' && depth === 0) return [barBg.slice(0, i).trim(), barBg.slice(i + 1).trim()]; }
  fail('막대의 바탕이 두 겹이 아니다: ' + barBg);
})();
if (prop(rule('#load .lbar i'), 'background-size') !== '44px 100%, 100% 100%') fail('막대 줄무늬의 크기가 바뀌었다');
const GRADS = [
  { id: 'introVeil', css: unvar(prop(rule('#intro .veil'), 'background')), w: 390, h: 760 },
  { id: 'loadVeil', css: prop(rule('#load .veil'), 'background'), w: 390, h: 760 },
  { id: 'tap', css: prop(rule('#intro .tap'), 'background'), w: 262, h: 54 },
  { id: 'barGold', css: barLayers[1], w: 318, h: 10 },
  { id: 'barStripe', css: barLayers[0], w: 44, h: 10 },
  { id: 'barTip', css: prop(rule('#load .lbar i::after'), 'background'), w: 9, h: 10 },
];

/* ───── 흐름: game.js의 줄을 가짜 화면과 가짜 시계로 ───── */
const factory = new Function('env',
  "'use strict';\n" +
  'const $ = env.$, LOADQ = env.LOADQ, RENDER = env.RENDER, CFG = env.CFG, pinBg = env.pinBg, setTimeout = env.setTimeout, setInterval = env.setInterval,' +
  ' clearInterval = env.clearInterval, performance = env.performance, Math = env.Math, wakeAudio = env.wakeAudio, dailyCheck = env.dailyCheck;\n' +
  "let phase = 'lobby'; const reduceMotion = false;\n" + pinSrc + hideSrc +
  'return { hideBoot: hideBoot, gate: function () { return gate; }, TIPS: TIPS, pinBgFrame: pinBgFrame };');

function makeClock() {
  let now = 0, seq = 0;
  const timers = new Map();
  function add(fn, ms, every) { const id = ++seq, iv = Math.trunc(Number(ms)) || 0; timers.set(id, { id: id, due: now + iv, fn: fn, every: every ? iv : 0 }); return id; }
  return {
    now: function () { return now; },
    setNow: function (t) { now = t; },
    setTimeout: function (fn, ms) { return add(fn, ms, false); },
    setInterval: function (fn, ms) { return add(fn, ms, true); },
    clearInterval: function (id) { timers.delete(id); },
    advance: function (t, after) {
      now = t;
      for (;;) {
        let best = null;
        for (const x of timers.values()) if (x.due <= t && (!best || x.due < best.due || (x.due === best.due && x.id < best.id))) best = x;
        if (!best) return;
        if (best.every > 0) { do { best.due += best.every; } while (best.due <= t); } else timers.delete(best.id);
        best.fn(); after();
      }
    }
  };
}

function runFlow(sc) {
  const log = [], clock = makeClock();
  function L(kind, v) { log.push(v === undefined ? [clock.now(), kind] : [clock.now(), kind, v]); }
  const LOADQ = { total: 1, done: 0 };
  const pinBg = sc.frames.map(function (f, i) { return { k: i, src: '', complete: false, naturalWidth: 0, f: f }; });
  for (const im of pinBg) { LOADQ.total++; im.src = 'frame_' + im.k; }
  LOADQ.total += sc.others.length;
  const els = {}, tipEl = { set innerHTML(v) { L('tip', api.TIPS.indexOf(v)); } };
  function bgEl(slot) { let cur = ''; return { get src() { return cur; }, set src(v) { cur = v; L('bg' + slot, Number(v.slice(6))); } }; }
  els.introBg = bgEl(0); els.loadBg = bgEl(1);
  let clickFn = null;
  els.intro = { addEventListener: function (ev, fn) { if (ev !== 'click') throw new Error(ev); clickFn = fn; }, classList: { remove: function (c) { L('introOff'); } } };
  els.load = { classList: { add: function (c) { L('loadOn'); }, remove: function (c) { L('loadOff'); } } };
  els.loadTip = tipEl;
  els.loadBar = { style: { set width(v) { L('width', v); } } };
  els.loadPct = { set textContent(v) { L('pct', v); } };
  const rnd = sc.random.slice();
  const env = {
    $: function (id) { if (!els[id]) throw new Error('모르는 요소: ' + id); return els[id]; },
    LOADQ: LOADQ, RENDER: { lobby: function () { L('render'); } }, CFG: { bg_fps: sc.fps }, pinBg: pinBg,
    setTimeout: clock.setTimeout, setInterval: clock.setInterval, clearInterval: clock.clearInterval,
    performance: { now: clock.now },
    Math: Object.assign(Object.create(Math), { random: function () { if (!rnd.length) throw new Error('random이 모자라다'); return rnd.shift(); } }),
    wakeAudio: function () { L('audio'); }, dailyCheck: function () { L('daily'); }
  };
  const api = factory(env);
  let lastGate = api.gate();
  function after() { const g = api.gate(); if (g !== lastGate) { L('gate', g === null ? 'null' : g); lastGate = g; } }
  api.hideBoot(); after();
  const loads = [];
  sc.frames.forEach(function (f, i) { if (f[0] >= 0) loads.push({ t: f[0], k: i, ok: f[1] }); });
  sc.others.forEach(function (t) { if (t >= 0) loads.push({ t: t, k: -1 }); });
  loads.sort(function (a, b) { return a.t - b.t || a.k - b.k; });
  const taps = sc.taps.slice().sort(function (a, b) { return a - b; });
  for (const t of sc.times) {
    clock.setNow(t);
    while (loads.length && loads[0].t <= t) {
      const x = loads.shift();
      if (x.k >= 0) { const im = pinBg[x.k]; im.complete = true; im.naturalWidth = x.ok ? 496 : 0; }
      LOADQ.done++;
    }
    while (taps.length && taps[0] <= t) { taps.shift(); L('tap'); clickFn(); after(); }
    clock.advance(t, after);
  }
  return { log: log, gate: api.gate() === null ? 'null' : api.gate(), total: LOADQ.total, done: LOADQ.done };
}

const rnd = makeRand(20261130);
function ri(a, b) { return a + Math.floor(rnd() * (b - a + 1)); }
const flows = [];
for (let s = 0; s < 48; s++) {
  const n = [0, 1, 3, 45, 45, 45][s % 6], fps = s % 11 === 5 ? 0 : s % 13 === 7 ? 24 : 15;
  const frames = [];
  for (let i = 0; i < n; i++) {
    const never = s % 9 === 4 && i % 7 === 3;           // 끝내 오지 않는 그림 (막대가 97%에서 멈춘다)
    frames.push([never ? -1 : (s % 5 === 0 ? 0 : ri(0, s % 4 === 1 ? 300 : 2600)), rnd() < 0.08 ? 0 : 1]);
  }
  const others = [];
  for (let i = 0, m = ri(0, 8); i < m; i++) others.push(s % 9 === 4 && i === 0 ? -1 : ri(0, 2400));
  const taps = [];
  for (let i = 0, m = s % 7 === 2 ? 0 : ri(1, 3); i < m; i++) taps.push(s % 6 === 1 ? ri(0, 40) : ri(0, 3500));
  const random = []; for (let i = 0; i < 4; i++) random.push(rnd());
  if (s === 3) random[0] = 0.9999999999;
  const times = [];
  let t = 0;
  const step = s % 4 === 0 ? 16 : s % 4 === 1 ? 1 : 0;
  while (t < 7000) { t += step || ri(1, s % 8 === 3 ? 140 : 34); if (s % 10 === 6 && rnd() < 0.3) t += 0.5; times.push(t); }
  const sc = { fps: fps, frames: frames, others: others, taps: taps, random: random, times: times };
  sc.out = runFlow(sc);
  flows.push(sc);
}

/* ───── pinBgFrame ───── */
const pickApi = factory({ $: null, LOADQ: {}, RENDER: {}, CFG: { bg_fps: 15 }, pinBg: [], setTimeout: null, setInterval: null, clearInterval: null, performance: null, Math: Math, wakeAudio: null, dailyCheck: null });
const pick = [];
{
  const r2 = makeRand(77);
  for (let i = 0; i < 3000; i++) {
    const n = [0, 1, 2, 7, 45, 45, 45][i % 7], fps = [15, 15, 0, 24, 7.5, 1][i % 6];
    const bits = []; for (let k = 0; k < n; k++) bits.push(r2() < (i % 5 === 0 ? 0.1 : 0.85) ? 1 : 0);
    const now = i % 9 === 0 ? Math.floor(r2() * 1e6) : r2() * 20000;
    const env = { $: null, LOADQ: {}, RENDER: {}, CFG: { bg_fps: fps }, pinBg: bits.map(function (b, k) { return { k: k, complete: b === 1 || k % 3 === 0, naturalWidth: b }; }), setTimeout: null, setInterval: null, clearInterval: null, performance: null, Math: Math, wakeAudio: null, dailyCheck: null };
    const im = factory(env).pinBgFrame(now);
    pick.push([now, n, fps, bits.join(''), im ? im.k : -1]);
  }
}

/* ───── Chromium: 글, 자리, 움직임, 그라데이션 ───── */
async function measure(browser) {
  const ctx = await browser.newContext({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 1 });
  await ctx.addInitScript(function () { try { localStorage.clear(); } catch (e) { } });
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', function (e) { errors.push(String(e)); });
  await page.goto('file://' + samplePath);
  await page.waitForFunction(function () { return document.getElementById('introBg').naturalWidth > 0; }, null, { timeout: 30000 });
  const out = await page.evaluate(async function () {
    await document.fonts.ready;
    const q = function (s) { return document.querySelector(s); };
    const R3 = function (v) { return Math.round(v * 1000) / 1000; };
    const box = function (el) { const b = el.getBoundingClientRect(); return [R3(b.left), R3(b.top), R3(b.width), R3(b.height)]; };
    const textBox = function (el) {            // 상자의 left·width와 글 줄 상자(Range)의 top·height
      const b = el.getBoundingClientRect(), rg = document.createRange(); rg.selectNodeContents(el);
      const rs = [...rg.getClientRects()].filter(function (r) { return r.width > 0; });
      const top = Math.min.apply(null, rs.map(function (r) { return r.top; })), bot = Math.max.apply(null, rs.map(function (r) { return r.bottom; }));
      return [R3(b.left), R3(top), R3(b.width), R3(bot - top)];
    };
    const title = q('#intro .title'), tr = document.createRange();
    tr.setStart(title.firstChild, 0); tr.setEnd(title.firstChild, title.firstChild.length);
    const l1 = [...tr.getClientRects()][0], l2 = q('#intro .title span').getClientRects()[0], mid = q('#intro .mid').getBoundingClientRect();
    const sub = q('#intro .sub'), sr = document.createRange(); sr.selectNodeContents(sub); const st = sr.getBoundingClientRect();
    const fs = function (s) { const c = getComputedStyle(q(s)); return [c.fontFamily, c.fontSize, c.lineHeight, c.color]; };
    const cv = document.createElement('canvas').getContext('2d');
    const font = function (fam) {        // 글꼴이 없으면 Chromium은 기본 글꼴로 그린다: 없는 이름과 폭이 같다
      const s = '모여라 용자들 0123456789%'; cv.font = '40px "' + fam + '", monospace'; const a = cv.measureText(s).width;
      cv.font = '40px "NoSuchFont-PD", monospace'; return a !== cv.measureText(s).width;
    };
    return {
      fonts: { jua: font('Jua'), bhs: font('Black Han Sans'), noto: font('Noto Sans KR') },
      used: { title: fs('#intro .title'), sub: fs('#intro .sub'), tap: fs('#intro .tap'), legal: fs('#intro .legal'), ltitle: fs('#load .ltitle'), pct: fs('#load .pct'), ltip: fs('#load .ltip') },
      text: {
        title1: title.firstChild.textContent, title2: q('#intro .title span').textContent, sub: sub.textContent, tap: q('#intro .tap').textContent,
        legal: q('#intro .legal').textContent, ltitle: q('#load .ltitle').textContent, pct0: q('#loadPct').textContent
      },
      layout: {
        'intro-title-1': [R3(mid.left), R3(l1.top), R3(mid.width), R3(l1.height)],
        'intro-title-2': [R3(mid.left), R3(l2.top), R3(mid.width), R3(l2.height)],
        'intro-sub': box(sub),
        'intro-sub-text': [R3(st.left), R3(st.top), R3(st.width), R3(st.height)],
        'intro-tap': box(q('#intro .tap')),
        'intro-legal': textBox(q('#intro .legal')),
        'load-title': textBox(q('#load .ltitle')),
        'load-bar': box(q('#load .lbar')),
        'load-pct': textBox(q('#load .pct')),
        'load-tip': box(q('#load .ltip')),
        'load-dot-0': box(document.querySelectorAll('#load .dots i')[0]).slice(0, 1).concat([R3(q('#load .dots').getBoundingClientRect().top), 8, 8]),
        'load-dot-1': box(document.querySelectorAll('#load .dots i')[1]).slice(0, 1).concat([R3(q('#load .dots').getBoundingClientRect().top), 8, 8]),
        'load-dot-2': box(document.querySelectorAll('#load .dots i')[2]).slice(0, 1).concat([R3(q('#load .dots').getBoundingClientRect().top), 8, 8]),
      },
      rimInset: getComputedStyle(q('#intro .veil'), '::before').top,
      barInner: [q('#load .lbar').clientWidth, q('#load .lbar').clientHeight]
    };
  });
  // 움직임: Web Animations로 때를 맞춘다
  out.anim = await page.evaluate(function () {
    const dots = [...document.querySelectorAll('#load .dots i')], bar = document.getElementById('loadBar');
    const res = { dots: [], stripe: [] };
    for (let i = 0; i < 3; i++) {
      const a = dots[i].getAnimations().find(function (x) { return x.animationName === 'bob'; }); a.pause();
      for (let t = 0; t <= 2400; t += 12.5) {
        a.currentTime = t;
        const c = getComputedStyle(dots[i]), m = new DOMMatrixReadOnly(c.transform === 'none' ? undefined : c.transform);
        res.dots.push([i, t, Number(c.opacity), m.f]);
      }
    }
    const b = bar.getAnimations().find(function (x) { return x.animationName === 'load-polish'; }); b.pause();
    for (let t = 0; t <= 1700; t += 10) { b.currentTime = t; const v = getComputedStyle(bar).backgroundPositionX.split(',')[0], m = /(-?[\d.]+)px/.exec(v);   // '0%' 또는 'calc(0% + 11px)'
      if (!m && v.trim() !== '0%') throw new Error('줄무늬의 자리를 읽지 못했다: ' + v);
      res.stripe.push([t, m ? Number(m[1]) : 0]); }
    return res;
  });
  await ctx.close();
  if (errors.length) throw new Error('페이지 오류: ' + errors.join(' / '));
  return out;
}

async function rasterize(browser, g) {
  const W = g.w * 2 + 4, H = g.h;
  const ctx = await browser.newContext({ viewport: { width: W, height: H }, deviceScaleFactor: 1 });
  const page = await ctx.newPage();
  await page.setContent('<!doctype html><html><head><style>html,body{margin:0;padding:0;background:#808080}div{position:absolute;top:0;width:' + g.w + 'px;height:' + g.h + 'px}' +
    '#k{left:0;background:#000}#w{left:' + (g.w + 4) + 'px;background:#fff}i{position:absolute;inset:0}</style></head><body><div id="k"><i></i></div><div id="w"><i></i></div></body></html>');
  await page.evaluate(function (css) { for (const el of document.querySelectorAll('i')) el.style.background = css; if (getComputedStyle(document.querySelector('i')).backgroundImage === 'none') throw new Error('그라데이션을 읽지 못했다: ' + css); }, g.css);
  const png = await page.screenshot({ type: 'png' });
  const px = await page.evaluate(async function (a) {
    const img = new Image(); img.src = 'data:image/png;base64,' + a.b64; await img.decode();
    const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
    const x = c.getContext('2d'); x.drawImage(img, 0, 0); const d = x.getImageData(0, 0, c.width, c.height).data;
    const out = [];
    const xs = a.w <= 64 ? Array.from({ length: a.w }, function (_, i) { return i; }) : a.w === 390 ? [0, 30, 58, 97, 150, 195, 260, 331, 389] : [0, Math.floor(a.w / 2), a.w - 1];
    const ys = a.h <= 64 ? Array.from({ length: a.h }, function (_, i) { return i; }) : Array.from({ length: Math.ceil(a.h / 5) }, function (_, i) { return i * 5; }).concat([a.h - 1]);
    for (const yy of ys) for (const xx of xs) {
      const k = (yy * c.width + xx) * 4, w = (yy * c.width + xx + a.w + 4) * 4;
      out.push([xx, yy, d[k], d[k + 1], d[k + 2], d[w], d[w + 1], d[w + 2]]);
    }
    return out;
  }, { b64: png.toString('base64'), w: g.w, h: g.h });
  await ctx.close();
  return { id: g.id, css: g.css, w: g.w, h: g.h, px: px };
}

(async function () {
  const browser = await chromium.launch();
  const m = await measure(browser);
  if (!m.fonts.jua || !m.fonts.bhs || !m.fonts.noto) fail('Chromium이 글꼴을 찾지 못했다: ' + JSON.stringify(m.fonts));
  if (m.rimInset !== '13px') fail('인트로 안쪽 테두리의 자리가 바뀌었다: ' + m.rimInset);
  const grads = [];
  for (const g of GRADS) grads.push(await rasterize(browser, g));
  const golden = {
    note: 'Tools/golden/make_u4c.js가 HTML 빌드의 game.js 줄(인트로 → 로딩 → 로비)을 node로 돌리고, 모여라_용자들_샘플.html을 Chromium으로 켜서 잰 기준 결과. 손으로 고치지 않는다.',
    node: process.version, chromium: browser.version(),
    src: [srcInfo('js/game.js'), srcInfo('index.html'), srcInfo('모여라_용자들_샘플.html'), srcInfo('data/cfg_pinball.json')],
    cfg: { bg_frames: cfgPinball.bg_frames, bg_fps: cfgPinball.bg_fps },
    tips: factory({ $: null, LOADQ: {}, RENDER: {}, CFG: {}, pinBg: [], setTimeout: null, setInterval: null, clearInterval: null, performance: null, Math: Math, wakeAudio: null, dailyCheck: null }).TIPS,
    text: m.text, used: m.used, layout: m.layout, barInner: m.barInner, anim: m.anim, grad: grads,
    pick: pick, flows: flows
  };
  await browser.close();
  const file = path.join(outDir, 'u4c_intro.json');
  fs.writeFileSync(file, JSON.stringify(golden) + '\n');
  let events = 0; for (const f of flows) events += f.out.log.length;
  console.log(path.relative(repo, file) + ': 흐름 ' + flows.length + '판 (일 ' + events + '개), 배경 고르기 ' + pick.length + '개, 자리 ' + Object.keys(m.layout).length +
    '개, 점 ' + m.anim.dots.length + '·줄무늬 ' + m.anim.stripe.length + '개, 그라데이션 ' + grads.length + '개 (화소 ' + grads.reduce(function (a, g) { return a + g.px.length; }, 0) + '), ' + fs.statSync(file).size + '바이트');
})().catch(function (e) { console.error(e); process.exit(1); });
