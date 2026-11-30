#!/usr/bin/env node
/* U4-e(핀볼 화면)의 기준 결과를 만든다. HTML 빌드의 game.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4e.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u4e_pinball_view.json

   무엇을 돌리나:
     U2-c(make_u2c.js)와 같은 핀볼 규칙(발사, 관, 보상, 추첨, 피버, 잠금, 정산, frame)에 더해 화면의 함수를 글 그대로 붙인다:
     addFloater, burst, showBanner, 판 그리기 draw()와 그 도우미(rr, star, drawIcon, partGlyph, shade, inked, strokePts, archPath, 아치의 등, pinFrameLight, lampOn, pinBgFrame),
     전광판 updateLed(릴의 글, 알림, 반짝임, 대기 점), updateLeave(로비로 버튼, 판 머리의 배수, 피버 띠, 잠금 고리, 발사 배수 버튼), renderMain(발사 버튼), renderHud(재화 줄).
     캔버스는 부른 것을 차례로 적는 가짜(이름|인자…, 속성은 set|이름|값, 그라데이션은 grad:번호), DOM은 바꾼 것을 적는 가짜다.
     난수: 규칙은 RULE_RAND(씨앗), 화면만 쓰는 곳(소리의 높이, 불티)은 Math.random을 UI_RAND(씨앗 ^ 0x5bd1e995)로 바꾼다 (U2-c와 같다).
     캔버스의 크기는 HTML 빌드를 390 × 760으로 켰을 때의 판(352 × 447, 기기 픽셀 비 1)이다. 사제 배경은 45컷이 다 풀린 것으로 둔다(496 × 640).
     reduceMotion은 false. 글꼴은 FONT = 'body', FONT_D = 'disp'.
   적는 것: 판마다 일(DOM에 쓴 것, 정산)과 화면마다의 그리기(30장 묶음의 해시, 300장마다 전체 글). 정산한 화면의 그리기는 적지 않는다
   (HTML은 그린 뒤 정산하고 유니티는 판 규칙이 먼저 정산한다. 그 화면은 곧 정산 화면으로 바뀐다). */
'use strict';
process.env.TZ = 'Asia/Seoul';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'sim_core.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/sim_core.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const Rules = require(path.join(build, 'js', 'rules.js'));
const Content = require(path.join(build, 'js', 'content.js'));
const Sim = require(path.join(build, 'js', 'sim_core.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const gameSrc = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
const indexHtml = fs.readFileSync(path.join(build, 'index.html'), 'utf8');
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function sha16(s) { return sha256(s).slice(0, 16); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };
function fail(msg) { console.error(msg); process.exit(1); }


// 글자열, 주석, 정규식 안의 괄호는 세지 않고 짝이 맞는 '}'까지 자른다.
function matchBrace(src, open) {
  let depth = 0, i = open, prevSig = '';
  while (i < src.length) {
    const ch = src[i], nx = src[i + 1];
    if (ch === '/' && nx === '/') { i = src.indexOf('\n', i); if (i < 0) i = src.length; continue; }
    if (ch === '/' && nx === '*') { i = src.indexOf('*/', i + 2) + 2; continue; }
    if (ch === "'" || ch === '"' || ch === '`') {
      let j = i + 1;
      while (j < src.length && src[j] !== ch) { if (src[j] === '\\') j++; j++; }
      i = j + 1; prevSig = 'a'; continue;
    }
    if (ch === '/' && /[(,=:[!&|?{};]/.test(prevSig)) {          // 정규식
      let j = i + 1, cls = false;
      while (j < src.length) { const c = src[j]; if (c === '\\') { j += 2; continue; } if (c === '[') cls = true; else if (c === ']') cls = false; else if (c === '/' && !cls) break; j++; }
      i = j + 1; prevSig = 'a'; continue;
    }
    if (ch === '{') depth++;
    else if (ch === '}') { depth--; if (depth === 0) return i; }
    if (!/\s/.test(ch)) prevSig = ch;
    i++;
  }
  throw new Error('괄호가 닫히지 않는다');
}
function fnText(name) {
  const re = new RegExp('\\n  function ' + name + '\\(');
  const m = re.exec(gameSrc);
  if (!m) throw new Error('game.js에 function ' + name + '이 없다');
  const start = m.index + 1, open = gameSrc.indexOf('{', start);
  return gameSrc.slice(start, matchBrace(gameSrc, open) + 1);
}
function stmtText(head) {   // 'const state = {' 처럼 시작하는 문장을 그 끝의 ');' 또는 '};'까지
  const at = gameSrc.indexOf('\n  ' + head);
  if (at < 0) throw new Error('game.js에 ' + head + '가 없다');
  const start = at + 1, open = gameSrc.indexOf('{', start);
  let end = matchBrace(gameSrc, open) + 1;
  while (gameSrc[end] !== ';') end++;
  return gameSrc.slice(start, end + 1);
}
function lineText(head) {
  const at = gameSrc.indexOf('\n  ' + head);
  if (at < 0) throw new Error('game.js에 ' + head + '가 없다');
  return gameSrc.slice(at + 1, gameSrc.indexOf('\n', at + 1));
}
function swap(text, from, to, count) {
  const n = text.split(from).length - 1;
  if (n !== count) throw new Error('바꿀 글 "' + from + '"이 ' + count + '번이 아니라 ' + n + '번 있다 (game.js가 바뀌었다)');
  return text.split(from).join(to);
}


/* ───── 규칙 (make_u2c.js와 같은 자르기) ───── */
let hooksText = stmtText('const sim = createSim(CFG, Math.random, {');
hooksText = swap(hooksText, 'createSim(CFG, Math.random, {', 'createSim(CFG, RULE_RAND, {', 1);
hooksText = swap(hooksText, 'Math.random() < m.boxChance', 'RULE_RAND() < m.boxChance', 1);
hooksText = swap(hooksText, "Math.random() < 0.5 ? 'gold' : 'exp'", "RULE_RAND() < 0.5 ? 'gold' : 'exp'", 1);
hooksText = swap(hooksText, 'Math.floor(Math.random() * ((m.max - m.min)', 'Math.floor(RULE_RAND() * ((m.max - m.min)', 1);
let stateText = stmtText('const state = {');
stateText = swap(stateText, 'Rules.addBoxes(DB, save, v - save.cur.box)', 'Rules.addBoxes(DB, save, v - save.cur.box, RULE_RAND)', 1);
let fireText = fnText('fire');
fireText = swap(fireText, 'D.angle_min + Math.random() *', 'D.angle_min + RULE_RAND() *', 1);
let spinText = fnText('startSpin');
spinText = swap(spinText, 'Math.random()', 'RULE_RAND()', 5);
let resultText = fnText('toResult');
const cut = resultText.indexOf('\n    const rec = ');
if (cut < 0) fail('toResult의 모양이 바뀌었다');
resultText = resultText.slice(0, cut) + '\n    __onResult();\n  }';
let lampText = gameSrc.slice(gameSrc.indexOf('\n  const lamps = [];') + 1, gameSrc.indexOf('\n  const PIN_FEVER_COLORS'));
if (lampText.indexOf('})();') < 0) fail('아치의 등의 모양이 바뀌었다');
const src = [
  lineText('const FP = 16, TOP = FP + 6, BASE = 12;'), lineText('const VW = W + FP * 2, VH = H + TOP + BASE;'), lineText('const ARCH_N = 13, WALL_N = 8;'),
  lineText('const SYMBOLS = '), lineText('const BURSTS = '),
  fnText('freshStats'), stateText,
  lineText('let shots = [], shotSeq = 0'), lineText('let feverLeft = 0, dirty = true'), lineText('let inFlight = 0;'), lineText('let quietAt = -9, pinInfo = null'),
  lineText('const led = { ks: []'), lineText('const fx = { slotHit:'),
  fnText('addFloater'), fnText('burst'), fnText('showBanner'),
  fnText('ballMult'), fnText('grant'), fnText('shotOf'), fnText('resolve'),
  hooksText,
  lineText('const HOLD_LIMIT = '), lineText('let batchN = 0, holdKey = null'),
  fnText('boardBusy'), fnText('fireLocked'), fnText('onBoard'), lineText('let lockTotal = 0, lockRingShown = -1;'),
  fnText('targetBoxes'), fnText('shotK'), fnText('shotPlan'), fireText, fnText('launchPos'), fnText('launchInto'), fnText('holdStart'), fnText('holdEnd'),
  spinText, fnText('finishSpin'), lineText("let ledShown = ['', '', '']"), fnText('updateLed'),
  fnText('rr'), fnText('star'), fnText('drawIcon'), fnText('partGlyph'), fnText('shade'), fnText('inked'), fnText('strokePts'), fnText('archPath'),
  lampText, lineText('const PIN_FEVER_COLORS'), lineText('const PIN_SPIN_COLORS'), fnText('pinFrameLight'), fnText('lampOn'),
  fnText('pinBgFrame'), fnText('draw'),
  lineText('const fmt = function (v)'), lineText('const shown = { gold: -1'), lineText('const HUD = ['), fnText('renderHud'),
  fnText('mtxt'),
  lineText('let settleAt = 0;'), fnText('goPinball'), fnText('pinBusy'), fnText('pinEmpty'), lineText('let leaveShown = null;'), fnText('updateLeave'),
  lineText('let feverShown = null, shotLockShown = null;'), fnText('sweepStuck'), resultText,
  lineText('let mainShown = \'\', sideShown = \'\';'), fnText('renderMain'),
  lineText('const DT = 1 / 240;'), lineText('let lastFrame = 0, acc = 0, fightWas = false;'), fnText('frame')
].join('\n');

/* ───── 색과 가짜 캔버스, 가짜 DOM ───── */
const rootVars = {};
indexHtml.replace(/:root\s*\{([^}]*)\}/g, function (m, b) { b.replace(/--([a-z0-9-]+):\s*([^;]+);/g, function (mm, k, v) { rootVars[k] = v.trim(); return mm; }); return m; });
const COL = { ink: rootVars.ink, cave: rootVars.cave, cave2: rootVars['cave-2'], stone: rootVars.stone, shade: rootVars['stone-shade'], torch: rootVars.torch, ember: rootVars.ember, aqua: rootVars.aqua, rose: rootVars.rose, cream: rootVars.cream, dim: rootVars.dim };
for (const k in COL) if (!COL[k]) fail('색이 없다: ' + k);
const CANVAS = { width: 352, height: 447 };       // HTML을 390 × 760, 기기 픽셀 비 1로 켰을 때의 #board
const BG = { n: 45, w: 496, h: 640 };             // Art/UI/핀볼_사제_45컷_좌우확장/frames (HTML은 같은 그림의 webp)

function makeCtx(out) {
  const props = {};
  let gradN = 0;
  const val = function (v) { return v && v.__grad ? 'grad:' + v.__grad : Array.isArray(v) ? v.map(S).join(',') : v && v.__img !== undefined ? 'bg:' + v.__img : S(v); };
  const target = {
    createLinearGradient: function () { const g = { __grad: ++gradN }; out.push(['createLinearGradient', g.__grad].concat([].slice.call(arguments).map(S)).join('|')); g.addColorStop = function (o, c) { out.push('addColorStop|' + g.__grad + '|' + S(o) + '|' + S(c)); }; return g; },
    createRadialGradient: function () { const g = { __grad: ++gradN }; out.push(['createRadialGradient', g.__grad].concat([].slice.call(arguments).map(S)).join('|')); g.addColorStop = function (o, c) { out.push('addColorStop|' + g.__grad + '|' + S(o) + '|' + S(c)); }; return g; },
    measureText: function () { throw new Error('measureText는 쓰지 않는다'); },
    resetGrad: function () { gradN = 0; }
  };
  return new Proxy(target, {
    get: function (t, k) {
      if (k in t) return t[k];
      if (k in props) return props[k];
      return function () { out.push([k].concat([].slice.call(arguments).map(val)).join('|')); };
    },
    set: function (t, k, v) { props[k] = v; out.push('set|' + k + '|' + val(v)); return true; }
  });
}
function makeDom(log) {
  const els = {};
  return function (id) {
    if (els[id]) return els[id];
    const cls = {};
    const set = function (c, on) { if (!!cls[c] === on) return; cls[c] = on; log('cls', id, c, on ? 1 : 0); };   // 이미 그런 것은 바뀐 것이 아니다 (DOM과 같다)
    const el = {
      classList: { toggle: function (c, on) { set(c, !!on); }, add: function (c) { set(c, true); }, remove: function (c) { set(c, false); } },
      style: { setProperty: function (k, v) { log('style', id, k, v); } },
      dataset: {}, setAttribute: function (k, v) { log('attr', id, k, v); },
      set textContent(v) { log('text', id, v); }, get textContent() { return el._t; },
      set className(v) { log('class', id, v); },
      set disabled(v) { log('disabled', id, v ? 1 : 0); },
      animate: function () { log('pop', id); }
    };
    Object.defineProperty(el, 'textContent', { set: function (v) { el._t = v; log('text', id, v); }, get: function () { return el._t; } });
    els[id] = el;
    return el;
  };
}

function harness(env) {
  const prelude = `'use strict';
  const { Rules, DB, Content, createSim, RULE_RAND, nowTs, performance, __onResult, __env } = deps;
  const CFG = DB.pinball, RCFG = DB.runCfg, W = CFG.W, H = CFG.H, R = CFG.domeR, CX = W / 2, TAU = Math.PI * 2;
  const COL = __env.COL, FONT = 'body', FONT_D = 'disp';
  const fmtS = Rules.fmtNum, reduceMotion = false;
  const canvas = __env.canvas, ctx = __env.ctx, $ = __env.$;
  const document = { querySelectorAll: function (s) { return s === '#burstBtn button' ? [__env.$('multCycle')] : []; } };
  const pinBg = __env.pinBg;
  let save = __env.save, stageNow = null, popOpen = false, phase = 'lobby', run = null, chain = null, lastQueuedAt = -9;
  function blip() {} function chord() {} function wakeAudio() {}
  function touchSave() {} function flushSave() {} function toast(t) { __env.log('toast', t); } function ccTick() {}
  function renderPanel() {} function requestAnimationFrame() {} function jpFx() {}
  function setPhase(p) { phase = p; holdKey = null; leaveShown = null; }
  let saveDirty = false, lastSaveAt = 0;
  `;
  const tail = `
  return {
    sim: sim, led: led, state: state, get save() { return save; },
    frame: frame, holdStart: holdStart, holdEnd: holdEnd, goPinball: goPinball,
    setPop: function (v) { popOpen = v; },
    peek: function () { return { phase: phase, queue: queue, feverLeft: feverLeft }; }
  };`;
  return new Function('deps', prelude + src + tail)(env);
}

/* ───── 판 ───── */
const db0 = Rules.createDb(tables);
const BLOCK = 30, FULL_EVERY = 300;
function runScenario(sc) {
  const t = JSON.parse(JSON.stringify(tables));
  if (sc.cfg) Object.assign(t.cfg_pinball.value, sc.cfg);
  const DB = Rules.createDb(t);
  const RULE_RAND = makeRand(sc.seed), UI_RAND = makeRand(sc.seed ^ 0x5bd1e995);
  const realRandom = Math.random;
  Math.random = UI_RAND;
  const log = [];
  let frameNo = -1, nowMs = sc.t0 || 100000, done = false;
  const L = function () { log.push([frameNo].concat([].slice.call(arguments))); };
  const save = Rules.newSave(DB);
  Content.norm(DB, save, sc.ts);
  save.cur.ball = sc.balls; save.ball_mult = sc.ballMult || 1; save.set.shot_mult = sc.mult || 1; save.set.speed = sc.speed || 1;
  save.fever_left = sc.feverSaved || 0;
  if (sc.gold) save.cur.gold = sc.gold;
  const out = [];
  const ctx = makeCtx(out);
  const pinBg = [];
  for (let i = 0; i < BG.n; i++) pinBg.push({ __img: i, complete: true, naturalWidth: BG.w, naturalHeight: BG.h });
  const jps = [];
  const ContentW = Object.assign({}, Content, { jackpotShot: function (db, sv, now, k) { const jp = Content.jackpotShot(db, sv, now, k); jps.push(jp); return jp; } });   // 잭팟 타임은 U5. C#은 이 수를 차례로 쓴다
  const env = {
    Rules: Rules, DB: DB, Content: ContentW, createSim: Sim.createSim, RULE_RAND: RULE_RAND,
    nowTs: function () { return sc.ts; }, performance: { now: function () { return nowMs; } },
    __onResult: function () { L('settle', save.fever_left); done = true; },
    __env: { save: save, COL: COL, canvas: CANVAS, ctx: ctx, $: makeDom(function () { L.apply(null, arguments); }), pinBg: pinBg, log: L }
  };
  const G = harness(env);
  const draws = [], full = [];
  let block = [];
  const acts = {};
  for (const a of sc.acts) (acts[a[0]] = acts[a[0]] || []).push(a);
  const frameRand = sc.frames ? makeRand(sc.frames) : null;
  const lastAct = Math.max.apply(null, sc.acts.map(function (a) { return a[0]; }));
  const idle = function () { const p = G.peek(); return G.sim.balls.length === 0 && p.queue.length === 0 && !G.led.spinning && G.led.pending === 0 && p.feverLeft === 0; };
  for (frameNo = 0; !done && frameNo < sc.maxFrames && !(frameNo > lastAct + 30 && idle()); frameNo++) {
    const dms = frameRand ? 4 + frameRand() * 60 : 1000 / 60;
    nowMs += dms;
    for (const a of acts[frameNo] || []) {
      L('act', a[1], a[2] === undefined ? '' : a[2]);
      if (a[1] === 'enter') G.goPinball();
      else if (a[1] === 'down') G.holdStart(a[2]);
      else if (a[1] === 'up') G.holdEnd(a[2]);
      else if (a[1] === 'mult') save.set.shot_mult = a[2];
      else if (a[1] === 'speed') save.set.speed = a[2];
      else if (a[1] === 'pop') G.setPop(!!a[2]);
      else throw new Error('모르는 행동 ' + a[1]);
    }
    out.length = 0; ctx.resetGrad();
    G.frame(nowMs);
    if (done) break;                                  // 정산한 화면의 그리기는 적지 않는다
    const text = out.join('\n');
    block.push(sha16(text));
    if (frameNo % FULL_EVERY === 0) full.push([frameNo, text]);
    if (block.length === BLOCK) { draws.push(sha16(block.join(','))); block = []; }
  }
  if (block.length) draws.push(sha16(block.join(',')));
  Math.random = realRandom;
  return {
    name: sc.name, seed: sc.seed, cfg: sc.cfg || null, balls: sc.balls, gold: sc.gold || 0, ballMult: sc.ballMult || 1, mult: sc.mult || 1, speed: sc.speed || 1,
    feverSaved: sc.feverSaved || 0, t0: sc.t0 || 100000, frames: sc.frames || 0, maxFrames: sc.maxFrames, acts: sc.acts, ts: sc.ts, jp: jps,
    out: { framesRun: frameNo, settled: done, log: log, draws: draws, full: full, end: { ball: save.cur.ball, gold: save.cur.gold, exp: save.cur.exp, box: save.cur.box, ticket: save.cur.ticket } }
  };
}
function hold(from, to, key) { return [[from, 'down', key === undefined ? 1 : key], [to, 'up', key === undefined ? 1 : key]]; }
const TS_OFF = new Date(2026, 10, 30, 15, 0, 0).getTime();
const TS_JP = new Date(2026, 10, 30, 12, 30, 0).getTime();
const SC = [
  { name: '들어와서 바로 쉬기', seed: 5, balls: 30, ts: TS_OFF, maxFrames: 400, acts: [[0, 'enter'], [200, 'pop', 1], [260, 'pop', 0]] },
  { name: '두 번 눌러 다 쓰기 ×1', seed: 12345, balls: 45, ts: TS_OFF, maxFrames: 9000, acts: [[0, 'enter']].concat(hold(2, 400), hold(700, 1100)) },
  { name: '두 묶음 ×2 2배속 프레임', seed: 777, balls: 300, mult: 2, speed: 2, frames: 31, ts: TS_OFF, maxFrames: 4000, acts: [[0, 'enter']].concat(hold(1, 300), hold(900, 1100)) },
  { name: '구슬 모자람 ×10 큰 골드', seed: 4242, balls: 37, mult: 10, ts: TS_OFF, ballMult: 1.37, gold: 123456789, maxFrames: 9000, acts: [[0, 'enter']].concat(hold(3, 200)) },
  { name: '잭팟 ×5 3배속', seed: 99, balls: 400, mult: 5, speed: 3, ts: TS_JP, ballMult: 2.25, maxFrames: 3000, acts: [[0, 'enter']].concat(hold(1, 600)) },
  { name: '피버 이어 받기', seed: 31337, balls: 120, ts: TS_OFF, feverSaved: 9, cfg: { fever_keep: 1 }, maxFrames: 3000, acts: [[0, 'enter']].concat(hold(2, 500)) },
  { name: '추첨이 잦은 판', seed: 55, balls: 150, ts: TS_OFF, cfg: { ring: { x: 200, y: 488, r: 15, catchR: 70, entryGold: 20, overflowGold: 30 }, led: { ticket: 0.2, fever: 0.3, gold: 0.25, goldAmount: 300, maxPending: 2 } },
    maxFrames: 4000, acts: [[0, 'enter']].concat(hold(1, 900), [[1000, 'pop', 1], [1040, 'pop', 0]], hold(1500, 2400)) },
  { name: '상자 깨기와 물음표', seed: 8, balls: 80, ts: TS_OFF, cfg: { ball_stuck_sec: 2.5, bumperHP: 2, bumperRespawn: 1.2, mystery: { boxChance: 0.5, min: 40, max: 200, step: 10 } },
    frames: 17, speed: 2, maxFrames: 4000, acts: [[0, 'enter']].concat(hold(2, 300)) },
  { name: '잠금 없음 긴 누르기', seed: 606, balls: 90, ts: TS_JP, cfg: { fire_lock: 0, hold_limit: 12, hold_gap_sec: 0.05 }, mult: 2, maxFrames: 3000, acts: [[0, 'enter']].concat(hold(1, 2000)) }
];
const runs = SC.map(runScenario);
const golden = {
  note: 'Tools/golden/make_u4e.js가 HTML 빌드의 game.js(핀볼 화면)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
  node: process.version, src: [srcInfo('js/game.js'), srcInfo('js/sim_core.js'), srcInfo('js/rules.js'), srcInfo('js/content.js'), srcInfo('index.html')],
  col: COL, canvas: CANVAS, bg: BG, block: BLOCK, fullEvery: FULL_EVERY, runs: runs
};
const file = path.join(outDir, 'u4e_pinball_view.json');
fs.writeFileSync(file, JSON.stringify(golden) + '\n');
let ev = 0, fr = 0; for (const r of runs) { ev += r.out.log.length; fr += r.out.framesRun; }
console.log(path.relative(repo, file) + ': 판 ' + runs.length + ', 화면 ' + fr + ', 일 ' + ev + ', ' + fs.statSync(file).size + '바이트');
for (const r of runs) {
  const kinds = {}; for (const e of r.out.log) kinds[e[1]] = (kinds[e[1]] || 0) + 1;
  console.log('  ' + r.name + ': 화면 ' + r.out.framesRun + ', 정산 ' + r.out.settled + ', ' + JSON.stringify(kinds));
}
