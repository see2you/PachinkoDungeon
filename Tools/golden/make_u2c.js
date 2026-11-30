#!/usr/bin/env node
/* U2-c(핀볼 판정)의 기준 결과 파일 둘을 만든다. HTML 빌드의 코드를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u2c.js "<HTML 빌드의 Build 폴더>"

   만드는 것 (Assets/_Project/Tests/Golden/):
     u2c_math.json      node(V8)의 Math.sin, cos, asin, acos, hypot이 낸 값. 입력과 결과를 double의 64비트(16진수)로 적는다.
                        핀볼 판정은 이 함수들을 매 걸음 부르고 구슬의 길은 한 비트만 달라도 갈라진다. C#은 PD.Core.JsMath로 같은 비트를 내야 한다.
     u2c_pinball.json   핀볼 판들. 판마다 입력(씨앗, 판 설정, 시작 구슬, 발사 배수, 배속, 화면의 시간, 누르고 뗀 때)과
                        그 판에서 일어난 일, 60걸음(1/240초 걸음)마다의 상태를 한 줄씩 적은 trace.

   무엇을 돌리나:
     js/sim_core.js의 createSim (판의 물리)은 require로 그대로.
     js/game.js의 핀볼 규칙(발사, 관, 범퍼에 튕겨 넣기, 보상 grant, 구슬 쓰기 resolve, 범퍼·고리·바닥 칸의 hooks, 추첨 startSpin/finishSpin/updateLed,
     피버, 발사 배수, 묶음 잠금, 오래 머문 구슬 치우기, 판에 들어오기 goPinball, 판 끝내기 updateLeave/toResult, 화면 한 장 frame)은
     game.js의 글에서 함수를 그대로 잘라 와서 화면 쪽(그리기, 소리, DOM)만 빈 함수로 바꿔 돌린다. 규칙의 글은 고치지 않는다.
     달리 한 것은 둘이다:
       1) 난수. 게임은 모든 곳에서 Math.random을 쓴다. 규칙이 쓰는 곳(sim, 발사 방향, 물음표 칸, 추첨, 상자 종류)은 씨앗이 있는
          tools/sim_dungeon.js의 makeRand 하나를 차례대로 쓰고, 화면만 쓰는 곳(소리의 높이, 파편)은 다른 makeRand를 쓴다.
          그래서 글에서 규칙 쪽 Math.random만 RULE_RAND로 바꾸고, 상자 종류(Rules.addBoxes)에도 RULE_RAND를 넘긴다.
       2) 잭팟 타임의 시각(nowTs)은 판에 정한 시각, performance.now는 판에 정한 화면 시각이다.
   수는 모두 JS의 String(수)로 적는다. C#은 PD.Core.JsNum.ToString으로 같은 글을 만들어 견준다. */
'use strict';
process.env.TZ = 'Asia/Seoul';   // 잭팟 타임은 기기 시각(지역 시간)으로 정해진다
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

function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };
const B = function (x) { return x ? '1' : '0'; };
function hex(x) { const d = new DataView(new ArrayBuffer(8)); d.setFloat64(0, x); return d.getUint32(0).toString(16).padStart(8, '0') + d.getUint32(4).toString(16).padStart(8, '0'); }
function fromHex(h) { const d = new DataView(new ArrayBuffer(8)); d.setUint32(0, parseInt(h.slice(0, 8), 16)); d.setUint32(4, parseInt(h.slice(8), 16)); return d.getFloat64(0); }

/* ───────────────────────── 1. 수학 함수 ───────────────────────── */

function mathVectors() {
  const r = makeRand(20261130);
  const one = [], unit = [], two = [];
  const sp = [0, -0, 5e-324, -5e-324, 1e-300, 2.2250738585072014e-308, 1e-20, 7.450580596923828e-9, 7.450580596923829e-9, 3.725290298461914e-9,
    0.3, 0.299999, 0.78125, 0.7812501, 0.785398163397448, 0.7853981633974483, 0.7853981633974484, 2.356194490192345, 2.3561944901923453, 1, -1, 2, 3, 10, 100,
    Math.PI, -Math.PI, Math.PI / 2, -Math.PI / 2, Math.PI / 4, 2 * Math.PI, 1e5, 823549.6, 823550.6, 1647099.3, 1e6, 1e7, 1e9, 1e10, 1e15, 1e16, 1e22, 1e100, 1e200, 1e300,
    1.7976931348623157e308, -1.7976931348623157e308, Infinity, -Infinity, NaN];
  for (const x of sp) one.push(x);
  // n·π/2 근처 (나머지 줄이기의 지워짐 확인), 이웃 비트까지
  for (let n = 1; n <= 64; n++) {
    const c = n * Math.PI / 2, h = hex(c), base = BigInt('0x' + h);
    for (let d = -3; d <= 3; d++) { const v = fromHex((base + BigInt(d)).toString(16).padStart(16, '0')); one.push(v); one.push(-v); }
  }
  for (let i = 0; i < 1200; i++) one.push((r() < 0.5 ? -1 : 1) * Math.pow(10, r() * 34 - 14));   // 넓게
  for (let i = 0; i < 1200; i++) one.push((r() * 2 - 1) * 50);                                    // 판의 각도 크기
  for (let i = 0; i < 800; i++) one.push(2 * Math.PI * (r() * 3600) / 1.7);                       // 날개 각도 (판이 한 시간 돈 만큼)
  for (let i = 0; i < 300; i++) one.push((r() < 0.5 ? -1 : 1) * Math.pow(2, 19 + r() * 1000));   // 아주 큰 수 (__kernel_rem_pio2)
  const usp = [0, -0, 1, -1, 0.5, -0.5, 0.49999999999999994, -0.49999999999999994, 0.975, -0.975, 0.9749999999999999, 0.9750000000000001, 0.97499, 0.97501,
    1 - Math.pow(2, -53), -(1 - Math.pow(2, -53)), 1e-20, -1e-20, 7.450580596923828e-9, 6.938893903907228e-18, 6.938893903907229e-18, 1e-17, 1.0000000000000002, -1.0000000000000002, 2, NaN, Infinity, -Infinity];
  for (const x of usp) unit.push(x);
  for (let i = 0; i < 1500; i++) unit.push(r() * 2 - 1);
  for (let i = 0; i < 300; i++) unit.push((r() < 0.5 ? -1 : 1) * (1 - Math.pow(10, -r() * 16)));
  for (let i = 0; i < 200; i++) unit.push((r() < 0.5 ? -1 : 1) * Math.pow(10, -r() * 20));
  const tsp = [[0, 0], [-0, 0], [0, -0], [3, 4], [-3, 4], [Infinity, NaN], [NaN, -Infinity], [NaN, 1], [1, NaN], [1e300, 1e300], [1e-300, 1e-300], [5e-324, 5e-324],
    [1.7976931348623157e308, 1.7976931348623157e308], [1, 1e-20], [0, 7], [-0, -7], [12, 0]];
  for (const p of tsp) two.push(p);
  for (let i = 0; i < 1000; i++) two.push([(r() * 2 - 1) * 400, (r() * 2 - 1) * 640]);              // 판 안의 거리
  for (let i = 0; i < 500; i++) two.push([(r() * 2 - 1) * 1600, (r() * 2 - 1) * 1600]);             // 빠르기
  for (let i = 0; i < 300; i++) two.push([(r() < 0.5 ? -1 : 1) * Math.pow(10, r() * 40 - 20), (r() < 0.5 ? -1 : 1) * Math.pow(10, r() * 40 - 20)]);
  return {
    note: 'Tools/golden/make_u2c.js가 node ' + process.version + ' (V8 ' + process.versions.v8 + ')로 낸 값. 손으로 고치지 않는다. 한 줄: 입력 결과... (double의 64비트, 16진수)',
    trig: one.map(function (x) { return hex(x) + ' ' + hex(Math.sin(x)) + ' ' + hex(Math.cos(x)); }),
    arc: unit.map(function (x) { return hex(x) + ' ' + hex(Math.asin(x)) + ' ' + hex(Math.acos(x)); }),
    hypot: two.map(function (p) { return hex(p[0]) + ' ' + hex(p[1]) + ' ' + hex(Math.hypot(p[0], p[1])); })
  };
}

/* ───────────────────────── 2. game.js에서 핀볼 규칙을 잘라 오기 ───────────────────────── */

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

// 규칙의 글. 화면을 그리는 함수(draw 등)는 아래에서 빈 함수로 둔다.
let hooksText = stmtText('const sim = createSim(CFG, Math.random, {');
hooksText = swap(hooksText, 'createSim(CFG, Math.random, {', 'createSim(CFG, RULE_RAND, WRAP_HOOKS({', 1);
hooksText = hooksText.replace(/\}\);$/, '}));');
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
if (cut < 0) throw new Error('toResult의 모양이 바뀌었다');
resultText = resultText.slice(0, cut) + '\n    __onResult();\n  }';   // 뒤는 정산 화면(DOM)이라 자른다
const ruleSrc = [
  lineText('const SYMBOLS = '), lineText('const BURSTS = '),
  fnText('freshStats'), stateText,
  lineText('let shots = [], shotSeq = 0'), lineText('let feverLeft = 0, dirty = true'), lineText('let inFlight = 0;'), lineText('let quietAt = -9, pinInfo = null'),
  lineText('const led = { ks: []'), lineText('const fx = { slotHit:'),
  fnText('ballMult'), fnText('grant'), fnText('shotOf'), fnText('resolve'),
  hooksText,
  lineText('const HOLD_LIMIT = '), lineText('let batchN = 0, holdKey = null'),
  fnText('boardBusy'), fnText('fireLocked'), fnText('onBoard'), lineText('let lockTotal = 0, lockRingShown = -1;'),
  fnText('targetBoxes'), fnText('shotK'), fnText('shotPlan'), fireText, fnText('launchPos'), fnText('launchInto'), fnText('holdStart'), fnText('holdEnd'),
  spinText, fnText('finishSpin'), lineText("let ledShown = ['', '', '']"), fnText('updateLed'),
  fnText('mtxt'),
  lineText('let settleAt = 0;'), fnText('goPinball'), fnText('pinBusy'), fnText('pinEmpty'), lineText('let leaveShown = null;'), fnText('updateLeave'),
  lineText('let feverShown = null, shotLockShown = null;'), fnText('sweepStuck'), resultText,
  lineText('const DT = 1 / 240;'), lineText('let lastFrame = 0, acc = 0, fightWas = false;'), fnText('frame')
].join('\n');

// 화면 쪽은 빈 것. $()는 무엇을 물어도 빈 것을 돌려주는 객체다.
const DUMMY = new Proxy(function () {}, {
  get: function (t, k) { if (k === Symbol.toPrimitive) return function () { return ''; }; if (k === 'textContent' || k === 'className') return '\u0000'; return DUMMY; },
  set: function () { return true; }, apply: function () { return DUMMY; }
});

function harness(env) {
  const prelude = `'use strict';
  const { Rules, DB, Content, createSim, RULE_RAND, WRAP_HOOKS, nowTs, performance, __onResult, __env } = deps;
  const CFG = DB.pinball, RCFG = DB.runCfg, W = CFG.W, H = CFG.H, R = CFG.domeR, CX = W / 2, TAU = Math.PI * 2;
  const COL = { ink: '', cave: '', cave2: '', stone: '', shade: '', torch: '', ember: '', aqua: '', rose: '', cream: '', dim: '' };
  const fmtS = Rules.fmtNum, reduceMotion = false;
  const $ = function () { return __env.dummy; }, document = { querySelectorAll: function () { return []; } };
  let save = __env.save, stageNow = null, popOpen = false, phase = 'lobby', run = null, chain = null, mainShown = '', lastQueuedAt = -9;
  function blip() {} function chord() {} function wakeAudio() {} function addFloater() {} function burst() {} function showBanner() {}
  function touchSave() {} function flushSave() {} function toast(t) { __env.log('toast', t); } function draw() {} function ccTick() {}
  function renderMain() {} function renderHud() {} function renderPanel() {} function requestAnimationFrame() {} function jpFx() {}
  function setPhase(p) { phase = p; holdKey = null; leaveShown = null; }
  let saveDirty = false, lastSaveAt = 0;
  `;
  const tail = `
  return {
    sim: sim, led: led, state: state, get save() { return save; },
    frame: frame, holdStart: holdStart, holdEnd: holdEnd, goPinball: goPinball,
    setPop: function (v) { popOpen = v; },
    wrap: function (w) { fire = w.fire(fire); launchInto = w.launchInto(launchInto); grant = w.grant(grant); startSpin = w.startSpin(startSpin); finishSpin = w.finishSpin(finishSpin); sweepStuck = w.sweepStuck(sweepStuck); },
    peek: function () { return { queue: queue, feverLeft: feverLeft, inFlight: inFlight, batchN: batchN, holdKey: holdKey, holdNext: holdNext, lockTotal: lockTotal, quietAt: quietAt, settleAt: settleAt, acc: acc, phase: phase, lastFrame: lastFrame }; }
  };`;
  return new Function('deps', prelude + ruleSrc + tail)(env);
}

/* ───────────────────────── 3. 판 ───────────────────────── */

const db0 = Rules.createDb(tables);
const SNAP_EVERY = 240;   // 상태를 적는 간격 (걸음. 1/240초 걸음이면 1초)

// 판 하나: 입력을 정하고, 화면 시각을 흘리며 frame()을 부르고, 일어난 일과 상태를 적는다.
function runScenario(sc) {
  const t = JSON.parse(JSON.stringify(tables));
  if (sc.cfg) Object.assign(t.cfg_pinball.value, sc.cfg);          // 일부러 바꾼 판 설정 (게임 값이 아니다)
  const DB = Rules.createDb(t);
  const RULE_RAND = makeRand(sc.seed), UI_RAND = makeRand(sc.seed ^ 0x5bd1e995);
  const realRandom = Math.random;
  Math.random = UI_RAND;                                            // 화면만 쓰는 곳 (소리, 파편)
  const trace = [], jps = [];
  let stepNo = -1, frameNo = -1, nowMs = sc.t0 || 100000, done = false;
  const L = function () { trace.push(stepNo + ' ' + Array.prototype.map.call(arguments, S).join(' ')); };
  const save = Rules.newSave(DB);
  Content.norm(DB, save, sc.ts);
  save.cur.ball = sc.balls; save.ball_mult = sc.ballMult || 1; save.set.shot_mult = sc.mult || 1; save.set.speed = sc.speed || 1;
  save.fever_left = sc.feverSaved || 0;
  const start = { gold: save.cur.gold, exp: save.cur.exp, box: save.cur.box, ticket: save.cur.ticket, boxes: Rules.BOX_IDS.map(function (b) { return save.inv.boxes[b]; }) };
  const RulesW = Object.assign({}, Rules, {
    addBoxes: function (db, sv, n, rand) { const got = Rules.addBoxes(db, sv, n, rand); L('box', n, Rules.BOX_IDS.map(function (b) { return got[b]; }).join(':')); return got; },
    ballUse: function (db, sv, n) { const u = Rules.ballUse(db, sv, n); L('use', n, u); return u; }
  });
  const ContentW = Object.assign({}, Content, {
    achAdd: function (db, sv, id, n) { L('ach', id, n); return Content.achAdd(db, sv, id, n); },
    bump: function (db, sv, type, n, period) { L('bump', type, n); return Content.bump(db, sv, type, n, period); },
    jackpotShot: function (db, sv, now, k) { const jp = Content.jackpotShot(db, sv, now, k); jps.push(jp); return jp; }
  });
  const WRAP_HOOKS = function (h) {
    return {
      onPin: function (p, imp) { return h.onPin(p, imp); },
      onSwing: function (imp, b) { h.onSwing(imp, b); L('swing', imp, b.id); },
      onBumper: function (k, imp, broke, b) { h.onBumper(k, imp, broke, b); L('bumper', k, imp, B(broke), b.id); },
      onRing: function (b) { h.onRing(b); L('ring', b.id); },
      onSlot: function (idx, b) { h.onSlot(idx, b); L('slot', idx, b.id); }
    };
  };
  const env = {
    Rules: RulesW, DB: DB, Content: ContentW, createSim: Sim.createSim, RULE_RAND: RULE_RAND, WRAP_HOOKS: WRAP_HOOKS,
    nowTs: function () { return sc.ts; }, performance: { now: function () { return nowMs; } },
    __onResult: function () { L('settle', save.fever_left); done = true; },
    __env: { save: save, dummy: DUMMY, log: L }
  };
  const G = harness(env);
  const sim = G.sim, led = G.led;
  G.wrap({
    fire: function (f) { return function () { const ok = f(); if (ok) { const q = G.peek().queue, e = q[q.length - 1]; L('fire', G.peek().batchN, e.k, e.jp, e.nx, e.ny, e.at); } return ok; }; },
    launchInto: function (f) { return function (b, q) { f(b, q); L('launch', b.id, b.x, b.y, b.vx, b.vy); }; },
    grant: function (f) { return function (kind, amount, k, jp) { const got = f(kind, amount, k, jp); L('grant', kind, amount, k, jp, got); return got; }; },
    startSpin: function (f) { return function () { f(); L('spin', led.result, led.final.join(''), led.k, led.jp, led.pending); }; },
    finishSpin: function (f) { return function () { f(); L('spinEnd', led.result, G.peek().feverLeft); }; },
    sweepStuck: function (f) { return function () { const before = sim.balls.map(function (b) { return b.id; }); f(); const after = sim.balls.map(function (b) { return b.id; }); for (const id of before.slice().reverse()) if (after.indexOf(id) < 0) L('sweep', id); }; }   // 치우는 차례(뒤에서부터)대로
  });
  const step0 = sim.step;
  sim.step = function (dt) { step0(dt); stepNo++; if (stepNo % SNAP_EVERY === 0) trace.push(stepNo + ' snap ' + snap()); };

  function snap() {
    const p = G.peek(), c = save.cur, st = G.state.stats;
    const head = [sim.t, p.acc, p.feverLeft, p.inFlight, p.batchN, p.holdKey === null ? '-' : p.holdKey, p.holdNext, p.lockTotal, p.quietAt, p.settleAt,
      c.ball, c.gold, c.exp, c.box, c.ticket, Rules.BOX_IDS.map(function (b) { return save.inv.boxes[b]; }).join(':'),
      [st.fired, st.resolved, st.slot.join(':'), st.ring, st.gold, st.exp, st.box, st.ticket, st.bumperHits].map(S).join(','),
      [led.pending, led.ks.map(function (x) { return x.k + ':' + x.jp; }).join('/') || '-', B(led.spinning), led.start, led.stops.join(':'), led.final.join(''), led.result || '-', led.doneAt, B(led.win), led.k, led.jp === undefined ? 'u' : led.jp].map(S).join(',')].map(S).join(' ');
    const q = p.queue.map(function (e) { return [e.at, e.k, e.jp, e.nx, e.ny].map(S).join(','); }).join(';') || '-';
    const bs = sim.bumpers.map(function (b) { return [b.hp, b.downUntil, b.hit].map(S).join(','); }).join(';');
    const sw = [sim.swing.angle, sim.swing.x1, sim.swing.y1, sim.swing.x2, sim.swing.y2, sim.swing.hit].map(S).join(',');
    let ph = 0, pn = 0; for (const pin of sim.pins) if (pin.hit > -9) { pn++; ph += pin.hit; }
    const balls = sim.balls.map(function (b) {
      return [b.id, b.x, b.y, b.vx, b.vy, b.at, b.nudges, b.k === undefined ? 'u' : b.k, b.jp === undefined ? 'u' : b.jp].map(S).join(',');
    }).join(';') || '-';
    return head + ' | ' + q + ' | ' + bs + ' | ' + sw + ' | ' + pn + ',' + ph + ' | ' + balls;
  }

  // 들어오기
  const frameRand = sc.frames ? makeRand(sc.frames) : null;
  trace.push('-1 snap ' + snap());
  const acts = {};
  for (const a of sc.acts) (acts[a[0]] = acts[a[0]] || []).push(a);
  let guard = 0;
  const lastAct = Math.max.apply(null, sc.acts.map(function (a) { return a[0]; }));
  // 정산되거나, 마지막 행동 뒤에 판이 비면(구슬, 줄 선 구슬, 추첨이 없고 쏠 구슬이 남았으면) 끝낸다. C# 테스트는 같은 수(frameCount)의 화면을 돌린다.
  const idle = function () { const p = G.peek(); return sim.balls.length === 0 && p.queue.length === 0 && !led.spinning && led.pending === 0 && save.cur.ball - p.inFlight > 0; };
  for (frameNo = 0; !done && frameNo < sc.maxFrames && !(frameNo > lastAct + 1 && idle()) && guard++ < 1e6; frameNo++) {
    const dms = frameRand ? 4 + frameRand() * 60 : 1000 / 60;      // 화면 한 장의 시간 (frameRand면 4 ~ 64ms, 0.05초 넘는 것은 frame()이 자른다)
    nowMs += dms;
    for (const a of acts[frameNo] || []) {
      L('act', frameNo, a[1], a[2] === undefined ? '' : a[2]);
      if (a[1] === 'enter') G.goPinball();
      else if (a[1] === 'down') G.holdStart(a[2]);
      else if (a[1] === 'up') G.holdEnd(a[2]);
      else if (a[1] === 'mult') save.set.shot_mult = a[2];
      else if (a[1] === 'speed') save.set.speed = a[2];
      else if (a[1] === 'pop') G.setPop(!!a[2]);
      else throw new Error('모르는 행동 ' + a[1]);
    }
    G.frame(nowMs);
  }
  trace.push(stepNo + ' final ' + frameNo + ' ' + B(done) + ' ' + G.peek().phase + ' ' + snap());
  Math.random = realRandom;
  return {
    name: sc.name, seed: sc.seed, cfg: sc.cfg || null, balls: sc.balls, ballMult: sc.ballMult || 1, mult: sc.mult || 1, speed: sc.speed || 1,
    feverSaved: sc.feverSaved || 0, start: start, t0: sc.t0 || 100000, frames: sc.frames || 0, maxFrames: sc.maxFrames, acts: sc.acts, ts: sc.ts, jp: jps,
    boxPartRate: DB.boxPartRate, frameCount: frameNo, steps: stepNo + 1, settled: done,
    traceSha256: sha256(Buffer.from(trace.join('\n'), 'utf8')), trace: trace
  };
}

// 물리만 (sim_core.js의 spawn과 관(레일)로 넣기). 게임은 관 대신 범퍼로 넣지만 sim_core의 발사도 같아야 한다.
function runSimOnly(sc) {
  const t = JSON.parse(JSON.stringify(tables));
  if (sc.cfg) Object.assign(t.cfg_pinball.value, sc.cfg);
  const CFG = Rules.createDb(t).pinball;
  const trace = [];
  let stepNo = -1;
  const L = function () { trace.push(stepNo + ' ' + Array.prototype.map.call(arguments, S).join(' ')); };
  let pinHits = 0;
  const sim = Sim.createSim(CFG, makeRand(sc.seed), {
    onPin: function (p, imp) { pinHits++; },
    onSwing: function (imp, b) { L('swing', imp, b.id); },
    onBumper: function (k, imp, broke, b) { L('bumper', k, imp, B(broke), b.id); },
    onRing: function (b) { L('ring', b.id); },
    onSlot: function (idx, b) { L('slot', idx, b.id); }
  });
  const geo = [sim.pins.length, sim.segs.length].concat(sim.pins.map(function (p) { return p.x + ',' + p.y; }), sim.segs.map(function (s) { return [s.x1, s.y1, s.x2, s.y2, s.r, s.rest].map(S).join(','); }),
    sim.roofPts.concat(sim.bowlPts).map(function (p) { return p.x + ',' + p.y; }));
  trace.push('geo ' + geo.map(S).join(' '));
  function snap() {
    return [sim.t, pinHits, sim.bumpers.map(function (b) { return [b.hp, b.downUntil, b.hit].map(S).join(','); }).join(';'),
      [sim.swing.angle, sim.swing.x1, sim.swing.y1, sim.swing.x2, sim.swing.y2, sim.swing.hit].map(S).join(','),
      sim.balls.map(function (b) { return [b.id, b.x, b.y, b.vx, b.vy, b.at, b.nudges, b.shot, b.rail ? b.rail.th + ':' + b.rail.end : '-'].map(S).join(','); }).join(';') || '-'].map(S).join(' | ');
  }
  trace.push('-1 snap ' + snap());
  let shot = 0;
  for (let i = 0; i < sc.steps; i++) {
    if (i % sc.every === 0 && shot < sc.shots) { const b = sim.spawn(++shot); L('spawn', b.id, b.x, b.y, b.rail.end); }
    sim.step(sc.dt); stepNo++;
    if (stepNo % SNAP_EVERY === 0) trace.push(stepNo + ' snap ' + snap());
  }
  trace.push(stepNo + ' final ' + snap());
  return { name: sc.name, seed: sc.seed, cfg: sc.cfg || null, simOnly: true, dt: sc.dt, steps: sc.steps, every: sc.every, shots: sc.shots,
    traceSha256: sha256(Buffer.from(trace.join('\n'), 'utf8')), trace: trace };
}

// 화면 시각: 판마다 frame 번호에 하는 일. down/up의 셋째 값은 누른 손가락(포인터)의 번호다.
function hold(from, to, key) { return [[from, 'down', key === undefined ? 1 : key], [to, 'up', key === undefined ? 1 : key]]; }
const TS_OFF = new Date(2026, 10, 30, 15, 0, 0).getTime();       // 잭팟 타임이 아닌 때 (지역 시간 15시)
const TS_JP = new Date(2026, 10, 30, 12, 30, 0).getTime();       // 잭팟 타임 (cfg_daily.jackpot_hours의 12 ~ 13시)
const jh = (tables.cfg_daily.value.jackpot_hours || []).map(function (h) { return h.join('~'); }).join(',');

const SC = [
  { name: '두 번 눌러 다 쓰기 ×1', seed: 12345, balls: 45, ts: TS_OFF, maxFrames: 9000, acts: [[0, 'enter']].concat(hold(2, 400), hold(700, 1100)) },
  { name: '두 묶음 ×2 2배속 프레임', seed: 777, balls: 300, mult: 2, speed: 2, frames: 31, ts: TS_OFF, maxFrames: 12000,
    acts: [[0, 'enter']].concat(hold(1, 300), hold(900, 1100)) },
  { name: '구슬 모자람 ×10', seed: 4242, balls: 37, mult: 10, ts: TS_OFF, ballMult: 1.37, maxFrames: 9000, acts: [[0, 'enter']].concat(hold(3, 200)) },
  { name: '잭팟 ×5 3배속', seed: 99, balls: 400, mult: 5, speed: 3, ts: TS_JP, ballMult: 2.25, maxFrames: 12000, acts: [[0, 'enter']].concat(hold(1, 600)) },
  { name: '톡톡 누르기와 팝업', seed: 2024, balls: 60, ts: TS_OFF, frames: 5, maxFrames: 15000,
    acts: [[0, 'enter'], [1, 'down', 7], [2, 'up', 7], [5, 'down', 7], [6, 'up', 7], [9, 'down', 8], [9, 'down', 9], [40, 'up', 9], [44, 'up', 8],
      [120, 'pop', 1], [260, 'pop', 0], [300, 'down', 3], [302, 'up', 3], [303, 'mult', 2], [320, 'down', 4], [700, 'up', 4], [701, 'pop', 1], [705, 'pop', 0]] },
  { name: '피버 이어 받기', seed: 31337, balls: 120, ts: TS_OFF, feverSaved: 9, cfg: { fever_keep: 1 }, maxFrames: 12000, acts: [[0, 'enter']].concat(hold(2, 500)) },
  { name: '추첨이 잦은 판', seed: 55, balls: 150, ts: TS_OFF, cfg: { ring: { x: 200, y: 488, r: 15, catchR: 70, entryGold: 20, overflowGold: 30 }, led: { ticket: 0.2, fever: 0.3, gold: 0.25, goldAmount: 300, maxPending: 2 } },
    maxFrames: 15000, acts: [[0, 'enter']].concat(hold(1, 900), hold(1500, 2400)) },
  { name: '추첨 잭팟 ×2', seed: 1, balls: 100, mult: 2, ts: TS_JP, frames: 77, cfg: { ring: { x: 200, y: 488, r: 15, catchR: 90, entryGold: 20, overflowGold: 30 } },
    maxFrames: 15000, acts: [[0, 'enter']].concat(hold(1, 900)) },
  { name: '끼는 구슬 치우기', seed: 8, balls: 50, ts: TS_OFF, cfg: { ball_stuck_sec: 2.5, bumperHP: 2, bumperRespawn: 1.2, mystery: { boxChance: 0.5, min: 40, max: 200, step: 10 } },
    frames: 17, speed: 2, maxFrames: 9000, acts: [[0, 'enter']].concat(hold(2, 300)) },
  { name: '한 화면에 여러 손가락', seed: 271828, balls: 24, ts: TS_OFF, frames: 3, maxFrames: 9000,
    acts: [[0, 'enter'], [3, 'down', 1], [3, 'up', 1], [3, 'down', 2], [3, 'up', 2], [3, 'down', 3], [3, 'up', 3], [90, 'mult', 5], [91, 'down', 4], [91, 'up', 4], [91, 'down', 5], [91, 'up', 5]] },
  { name: '잠금 없음 긴 누르기', seed: 606, balls: 90, ts: TS_JP, cfg: { fire_lock: 0, hold_limit: 12, hold_gap_sec: 0.05 }, mult: 2, maxFrames: 12000,
    acts: [[0, 'enter']].concat(hold(1, 2000)) }
];
const SIM_ONLY = [
  { name: '물리만: 관으로 넣기', seed: 2026, dt: 1 / 240, steps: 14400, every: 40, shots: 60 },
  { name: '물리만: 큰 걸음', seed: 3, dt: 1 / 120, steps: 6000, every: 15, shots: 80, cfg: { drag: 0, bumperKick: 320 } }
];

const math = mathVectors();
fs.writeFileSync(path.join(outDir, 'u2c_math.json'), JSON.stringify(math, null, 0).replace(/","/g, '",\n"').replace(/":\["/g, '":[\n"') + '\n');

const scenarios = SC.map(runScenario).concat(SIM_ONLY.map(runSimOnly));
const out = {
  note: 'Tools/golden/make_u2c.js가 HTML 빌드의 sim_core.js와 game.js의 핀볼 규칙으로 만든 기준 결과. 손으로 고치지 않는다. node ' + process.version + ' (V8 ' + process.versions.v8 + '), 잭팟 시간대 ' + jh,
  made: new Date().toISOString(),
  source: [srcInfo('js/sim_core.js'), srcInfo('js/game.js'), srcInfo('js/rules.js'), srcInfo('js/content.js'), srcInfo('tools/sim_dungeon.js'), srcInfo('data/cfg_pinball.json'), srcInfo('data/cfg_reward.json')],
  cfg: db0.pinball,
  reward: db0.rewardCfg,
  scenarios: scenarios
};
const parts = [];
for (const k of Object.keys(out)) {
  if (k !== 'scenarios') { parts.push(JSON.stringify(k) + ': ' + JSON.stringify(out[k])); continue; }
  parts.push('"scenarios": [\n' + out.scenarios.map(function (s) {
    const head = Object.keys(s).filter(function (x) { return x !== 'trace'; }).map(function (x) { return JSON.stringify(x) + ': ' + JSON.stringify(s[x]); }).join(',\n  ');
    return ' {\n  ' + head + ',\n  "trace": [\n' + s.trace.map(function (l) { return '   ' + JSON.stringify(l); }).join(',\n') + '\n  ]\n }';
  }).join(',\n') + '\n]');
}
fs.writeFileSync(path.join(outDir, 'u2c_pinball.json'), '{\n' + parts.join(',\n') + '\n}\n');
for (const s of scenarios) {
  const ev = {}; for (const l of s.trace) { const w = l.split(' ')[1]; ev[w] = (ev[w] || 0) + 1; }
  console.log(s.name.padEnd(20) + ' 걸음 ' + String(s.steps).padStart(6) + '  줄 ' + String(s.trace.length).padStart(5) + (s.simOnly ? '' : '  정산 ' + B(s.settled)) + '  ' +
    Object.keys(ev).filter(function (k) { return k !== 'snap'; }).map(function (k) { return k + ' ' + ev[k]; }).join(', '));
}
