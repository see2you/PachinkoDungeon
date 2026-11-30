#!/usr/bin/env node
/* U4-d(던전 화면: 한 판의 진행과 결과, 위아래 정보와 덮개)의 기준 결과 파일을 만든다.
   HTML 빌드의 game.js에서 던전의 함수들을 글 그대로 잘라 와 node로 돌린다 (규칙은 js/rules.js와 js/dungeon_core.js 그대로).

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d.js "<HTML 빌드의 Build 폴더>"

   잘라 오는 것: sortie, startRun(hooks), creditBalls, pop, checkMerge, mtxt, firstLine, chainFirstLine, openDungeonEnd, tryAutoNote, endAutoNote,
     setAuto, openPause, frame()의 던전 갈래, drawDungeon의 구슬 수 따라가기, 그리는 함수(drawRoomStrip, drawBallPanel, drawGauge, drawParty,
     veil, drawRoulette, drawOverlays, drawFlies, drawScene의 피해 글자, rr, dText, dot), traitShort·traitColor·heroCol.
   가짜로 두는 것: 화면(DOM), 소리, 연출(Fx), 그림(Art: 얼굴은 'face:ID'), 지속 콘텐츠(Content: U5. bump는 false), 캐릭터와 적의 자리
     (heroX(i) = 60 + 70i, heroY(i) = 468, heroTopY(i) = 300 - i, mobXs()[k] = 250 + 30k, mobTopY(m) = 320 - m.idx: 유니티는 그림의 자리를 쓴다),
     atkSpec(id)은 lead만 (판마다 준다), 글꼴은 FONT = 'body', FONT_D = 'disp', icoHtml(k) = '{ico:k}'.
   난수: 규칙(던전, 첫 클리어 상자)은 Math.random 하나 = makeRand(씨앗). 화면만 쓰는 난수(onHit의 소리 높이, onKill의 날아가는 구슬)는
     글의 Math.random()을 fxRandom()으로 바꿔 따로 둔 makeRand(씨앗 + 1) (유니티도 따로 둔다).
   그리기는 가짜 캔버스가 부른 것을 한 줄씩 적는다 (이름|인자…, 속성은 set|이름|값). 프레임마다 그 글의 SHA-256 앞 16자리를 30프레임씩 묶어 적고,
   120프레임마다 글 전체를 적는다.

   만드는 것: Assets/_Project/Tests/Golden/u4d_dungeon.json
     col, font   쓰는 색 (index.html :root), 글꼴의 이름
     runs        판마다: 저장 글(start), 씨앗, lead, 프레임의 때(ms), 누른 것(acts: 프레임 번호와 할 일), 그리고 일어난 일(log),
                 끝의 저장 글(end), 그린 것(draw: 묶음의 지문, full: 몇 프레임의 글 전체) */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const Rules = require(path.join(build, 'js', 'rules.js'));
const Dungeon = require(path.join(build, 'js', 'dungeon_core.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
function fail(msg) { console.error(msg); process.exit(1); }

const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
const indexHtml = fs.readFileSync(path.join(build, 'index.html'), 'utf8');

/* ───── game.js에서 잘라 오기 ───── */
function fnText(name) {                    // "  function name(" 부터 짝이 맞는 } 까지
  const head = '\n  function ' + name + '(';
  const a = gameJs.indexOf(head); if (a < 0) fail('game.js에 함수가 없다: ' + name);
  if (gameJs.indexOf(head, a + 1) >= 0) fail('game.js에 같은 이름의 함수가 둘: ' + name);
  let i = gameJs.indexOf('{', a), depth = 0, q = null;
  for (; i < gameJs.length; i++) {
    const c = gameJs[i];
    if (q) { if (c === '\\') { i++; continue; } if (c === q) q = null; continue; }
    if (c === "'" || c === '"' || c === '`') { q = c; continue; }
    if (c === '/' && gameJs[i + 1] === '/') { i = gameJs.indexOf('\n', i); continue; }
    if (c === '/' && gameJs[i + 1] === '*') { i = gameJs.indexOf('*/', i) + 1; continue; }
    if (c === '{') depth++;
    else if (c === '}') { depth--; if (depth === 0) return gameJs.slice(a + 1, i + 1) + '\n'; }
  }
  fail('함수의 끝을 찾지 못했다: ' + name);
}
function lineText(s) { if (gameJs.indexOf(s) < 0) fail('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + s); return s + '\n'; }
function between(from, to) {
  const a = gameJs.indexOf(from); if (a < 0) fail('game.js에 이 줄이 없다: ' + from);
  const b = gameJs.indexOf(to, a); if (b < 0) fail('game.js에 이 줄이 없다: ' + to);
  return gameJs.slice(a, b);
}
const FNS = ['dnow', 'mtxt', 'pop', 'checkMerge', 'creditBalls', 'sortie', 'startRun', 'dText', 'dot', 'rr', 'drawRoomStrip', 'drawBallPanel', 'drawGauge', 'drawParty',
  'veil', 'drawRoulette', 'drawOverlays', 'drawFlies', 'firstLine', 'chainFirstLine', 'openDungeonEnd', 'tryAutoNote', 'endAutoNote', 'setAuto', 'openPause', 'traitShort', 'traitColor'];
let body = FNS.map(fnText).join('');
// 화면만 쓰는 난수를 따로 (startRun의 onHit·onKill)
const nRand = (body.match(/Math\.random\(\)/g) || []).length;
body = body.replace(/Math\.random\(\)/g, 'fxRandom()');
if (nRand !== 3) fail('startRun 등의 Math.random() 수가 바뀌었다: ' + nRand);
body += lineText("  const heroCol = function (id) { return (DB.charOf[id] && DB.charOf[id].color) || COL.stone; };");
body += lineText('  let fxHeroes = [];');
body += lineText('  let chain = null;');
body += lineText('  let autoNote = null;');
const frameHead = '    const el = Math.min(0.05, (now - lastFrame) / 1000 || 0); lastFrame = now;\n';
lineText(frameHead.slice(0, -1));
const frameBody = between("    if (phase === 'dungeon' && run) {\n", "    } else if (phase === 'pinball') {");
if (frameBody.indexOf('drawDungeon(); renderSignDungeon();') < 0) fail('frame의 던전 갈래가 바뀌었다');
body += '  function frameDungeon(now) {\n' + frameHead + frameBody.replace('drawDungeon(); renderSignDungeon();', 'drawDungeon();') + '    }\n  }\n';
const shownLine = lineText("    if (fxD.shown !== run.balls) { const gap = run.balls - fxD.shown; fxD.shown += reduceMotion || Math.abs(gap) < 3 ? gap : Math.sign(gap) * Math.ceil(Math.abs(gap) * 0.14); }");
const popLoop = between('    for (let i = fxD.popups.length - 1; i >= 0; i--) {', '    c.restore();\n  }\n\n  function drawFlies');
if (popLoop.indexOf('c.globalAlpha = 1;') < 0) fail('drawScene의 피해 글자 줄이 바뀌었다');
// drawDungeon: 장면(drawScene)의 타일·벽·캐릭터·이펙트와 컷인은 유니티가 그린다. 피해 글자만 장면의 자리(잘라 내기)에서 같은 차례로
const drawSrc = fnText('drawDungeon');
for (const s of ["drawRoomStrip(); if (stageNow.noBalls) drawContentHead(); else { drawBallPanel(t); drawGauge(t); } drawScene(t); drawParty(); drawFlies(t);", 'Fx.drawCutin(c);', 'drawOverlays(t);'])
  if (drawSrc.indexOf(s) < 0) fail('drawDungeon의 차례가 바뀌었다: ' + s);
body += '  function drawDungeon() {\n    const t = dnow(), c = dctx;\n' + shownLine +
  '    c.save();\n    drawRoomStrip(); if (stageNow.noBalls) drawContentHead(); else { drawBallPanel(t); drawGauge(t); } drawScenePopups(t); drawParty(); drawFlies(t);\n    drawOverlays(t);\n    c.restore();\n  }\n' +
  '  function drawScenePopups(t) {\n    const c = dctx, top = 206, bottom = 522;\n    c.save(); c.beginPath(); c.rect(13, top, DW - 26, bottom - top); c.clip();\n' + popLoop + '    c.restore();\n  }\n';

/* 색과 글꼴 */
const rootVars = {};
indexHtml.replace(/:root\s*\{([^}]*)\}/g, function (m, b) { b.replace(/--([a-z0-9-]+):\s*([^;]+);/g, function (mm, k, v) { rootVars[k] = v.trim(); return mm; }); return m; });
const COL = { ink: rootVars.ink, cave: rootVars.cave, cave2: rootVars['cave-2'], stone: rootVars.stone, shade: rootVars['stone-shade'], torch: rootVars.torch, ember: rootVars.ember, aqua: rootVars.aqua, rose: rootVars.rose, cream: rootVars.cream, dim: rootVars.dim };
for (const k in COL) if (!COL[k]) fail('색이 없다: ' + k);
const colLine = lineText("  const COL = { ink: tok('--ink'), cave: tok('--cave'), cave2: tok('--cave-2'), stone: tok('--stone'), shade: tok('--stone-shade'), torch: tok('--torch'), ember: tok('--ember'), aqua: tok('--aqua'), rose: tok('--rose'), cream: tok('--cream'), dim: tok('--dim') };");
lineText("  const FLOOR = 468, COUNTER = { x: 49, y: 122 }, BADGE = { x: 357, y: 122 };");
lineText("  const fmt = function (v) { return Math.round(v).toLocaleString('ko-KR'); };");
lineText("  const fxD = { popups: [], flies: [], banner: null, merge: null, shakeUntil: 0, bumpAt: -9, lastSeg: -1, shown: 0 };");
lineText("  function dnow() { return run ? run.t + runExtra : 0; }");

const factory = new Function('env', "'use strict';\n" +
  'const DB = env.DB, Rules = env.Rules, createRun = env.createRun, Content = env.Content, Fx = env.Fx, Art = env.Art, $ = env.$, state = env.state;\n' +
  'const RCFG = DB.runCfg, DCFG = DB.dungeon, VIEW = DB.view, fmtS = Rules.fmtNum, TAU = Math.PI * 2, reduceMotion = false;\n' +
  'const COL = env.COL, FONT = "body", FONT_D = "disp";\n' +
  "const FLOOR = 468, COUNTER = { x: 49, y: 122 }, BADGE = { x: 357, y: 122 };\n" +
  "const fmt = function (v) { return Math.round(v).toLocaleString('ko-KR'); };\n" +
  "const fxD = { popups: [], flies: [], banner: null, merge: null, shakeUntil: 0, bumpAt: -9, lastSeg: -1, shown: 0 };\n" +
  'const DW = 432, DH = 674, WALK_PX = env.WALK_PX, HEROES = {}; DB.chars.forEach(function (c) { HEROES[c.id] = { id: c.id, name: c.name, glyph: c.name.charAt(0) }; });\n' +
  'const dctx = env.dctx, performance = env.performance, fxRandom = env.fxRandom, icoHtml = env.icoHtml, faceCanvas = env.faceCanvas, drawIcon = env.drawIcon;\n' +
  'const blip = function () {}, chord = function () {}, applyControls = function () {}, resolveMobArt = function () {};\n' +
  'const heroX = function (i) { return 60 + 70 * i; }, heroY = function (i) { return 468; }, heroTopY = function (i) { return 300 - (i || 0); };\n' +
  'const mobXs = function () { return run.mobs.map(function (m, k) { return 250 + 30 * k; }); }, mobTopY = function (m) { return 320 - m.idx; };\n' +
  'const atkSpec = function (id) { return { lead: env.lead[id] || 0 }; };\n' +
  'let phase = "lobby", run = null, runExtra = 0, lastBlipAt = 0, wallScroll = 0, save = env.save, stageNow = null, clearInfo = null, lastRun = null;\n' +
  'let popOpen = false, mainShown = "", lastFrame = 0, fightWas = false, dirty = false;\n' +
  'const toast = function (s) { env.log("toast", s); };\n' +
  'const flushSave = function () { env.log("save", env.sha(JSON.stringify(save))); }, touchSave = function () { env.log("touch"); };\n' +
  'const openPop = function (title, html, btns, sticky) { popOpen = true; env.pop = btns; env.log("pop", title, html, btns.map(function (b) { return (b.main ? "*" : "") + (b.disabled ? "-" : "") + b.label; }).join("|")); };\n' +
  'const closePop = function () { popOpen = false; env.pop = null; };\n' +
  'const setPhase = function (p) { phase = p; if (p !== "dungeon" && autoNote) { autoNote = null; } env.log("phase", p); };\n' +
  'const toLobby = function () { run = null; setPhase("lobby"); };\n' +
  'const goPinball = function () { if (save.cur.ball <= 0) { toast("던전에서 구슬을 벌어 오자"); return; } run = null; setPhase("pinball"); };\n' +
  'const drawContentHead = function () { throw new Error("반복 던전은 U5"); };\n' +
  body +
  'return { sortie: sortie, frame: frameDungeon, setAuto: setAuto, openPause: openPause, endAutoNote: endAutoNote, closePop: closePop,\n' +
  '  get run() { return run; }, get phase() { return phase; }, get popOpen() { return popOpen; }, get autoNote() { return autoNote; }, get lastRun() { return lastRun; }, get chain() { return chain; },\n' +
  '  tapAutoNote: function () { if (autoNote) autoNote.left = 0; } };');

/* ───── 가짜 캔버스: 부른 것을 한 줄씩 ───── */
function S(v) { return typeof v === 'number' ? String(v) : typeof v === 'string' ? v : v && v.face ? 'face:' + v.face : String(v); }
function makeCtx(out) {
  const props = {};
  const target = {
    measureText: function (s) { const w = env0.measure(s, props.font); out.push('measureText|' + s + '|' + props.font); return { width: w }; },
    createLinearGradient: function () { throw new Error('그라데이션은 쓰지 않는다'); },
    createRadialGradient: function () { throw new Error('그라데이션은 쓰지 않는다'); }
  };
  return new Proxy(target, {
    get: function (t, k) {
      if (k in t) return t[k];
      if (k in props) return props[k];
      return function () { out.push([k].concat([].slice.call(arguments).map(S)).join('|')); };
    },
    set: function (t, k, v) { props[k] = v; out.push('set|' + k + '|' + S(v)); return true; }
  });
}
const env0 = { measure: null };

/* 글 폭: Black Han Sans의 글자 폭 (hmtx) × 크기 / 1000. measureText는 구슬 수에만 쓴다 (drawBallPanel) */
const measured = {};
for (const s of ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ',', '1,000', '9,999', '10,000', '12,345', '100,000', '1,234,567', '88,888']) measured['30px disp|' + s] = null;
env0.measure = function (s, font) { const k = font + '|' + s; if (!(k in measured)) measured[k] = null; return measured[k] === null ? 50 : measured[k]; };

/* ───── 판 ───── */
function newSaveWith(opt) {
  const save = Rules.newSave(createDbFresh());
  if (opt.chars) { save.chars = {}; for (const p of opt.chars.split(',')) { const a = p.split(':'); save.chars[a[0]] = { enh: Number(a[1]) || 0, dupe: 0 }; } }
  if (opt.deck) save.deck = opt.deck.split(',');
  if (opt.cleared !== undefined) save.stage.clear_id = opt.cleared;
  if (opt.level) save.cur.exp = createDbFresh().lvCum[opt.level];
  if (opt.ball !== undefined) save.cur.ball = opt.ball;
  if (opt.auto) save.set.auto_advance = 1;
  if (opt.speed) save.set.speed = opt.speed;
  if (opt.fail) save.stage.fail_cnt = opt.fail;
  if (opt.ticket !== undefined) save.cur.ticket = opt.ticket;
  return save;
}
let dbCache = null;
function createDbFresh() { if (!dbCache) dbCache = Rules.createDb(JSON.parse(JSON.stringify(tables))); return dbCache; }

function runCase(c) {
  c.frames = framesOf(c.fspec[0], c.fspec[1], c.fspec[2]);
  const DB = createDbFresh();
  const saveRand = makeRand(c.seed + 7);
  const origRandom = Math.random;
  Math.random = saveRand;                        // newSave의 시작 지급 상자도 같은 난수
  const save = Rules.loadSave(DB, JSON.stringify(newSaveWith(c)));   // 게임처럼 저장을 읽어서 (readSave → loadSave)
  if (!save) fail('저장을 읽지 못했다: ' + c.name);
  const start = JSON.stringify(save);
  const rng = makeRand(c.seed);
  Math.random = rng;
  const log = [], draws = [], full = [];
  let frameNo = -1, nowMs = 0;
  const env = {
    DB: DB, Rules: Rules, createRun: Dungeon.createRun, COL: COL, save: save, lead: c.lead || {}, WALK_PX: 110,
    Content: { bump: function () { return false; }, achAdd: function () {} },
    Fx: { reset: function () {}, sync: function () {}, clearAttacks: function () {}, attack: function () {}, enemyAttack: function () {}, startCut: function () {}, endCut: function () {},
      playSkill: function () {}, releaseBattle: function () {}, tick: function () {}, theme: function () { return {}; } },
    Art: { has: function () { return true; } },
    $: function (id) {
      return { classList: { toggle: function () {}, add: function () {}, remove: function () {} }, set hidden(v) { if (id === 'autoNote' || id === 'autoBtn') log.push([frameNo, 'hidden', id, v ? 1 : 0]); },
        set textContent(v) { log.push([frameNo, 'text', id, v]); }, querySelectorAll: function () { return []; } };
    },
    state: { get speed() { return save.set.speed; } },
    performance: { now: function () { return nowMs; } },
    fxRandom: makeRand(c.seed + 1),
    icoHtml: function (k) { return '{ico:' + k + '}'; },
    faceCanvas: function (id) { return { face: id }; },
    drawIcon: function (cx, kind, x, y, s) { cx.icon(kind, x, y, s); },
    sha: function (s) { return sha256(s).slice(0, 16); },
    log: function () { log.push([frameNo].concat([].slice.call(arguments))); },
    pop: null, dctx: null
  };
  const frameOut = [];
  env.dctx = makeCtx(frameOut);
  const g = factory(env);
  g.sortie();
  const acts = (c.acts || []).slice();
  let block = [];
  for (frameNo = 0; frameNo < c.frames.length; frameNo++) {
    nowMs = c.frames[frameNo];
    while (acts.length && acts[0][0] <= frameNo) {
      const a = acts.shift(), what = a[1];
      log.push([frameNo, 'act', what]);
      if (what === 'auto') g.setAuto(!save.set.auto_advance);
      else if (what === 'pause') g.openPause();
      else if (what === 'note') g.tapAutoNote();
      else if (what.indexOf('press:') === 0) {
        const lb = what.slice(6), b = env.pop && env.pop.find(function (x) { return x.label === lb; });
        if (!b) { log.push([frameNo, 'nobutton', lb]); continue; }
        if (b.disabled) { log.push([frameNo, 'disabled', lb]); continue; }
        g.closePop(); if (b.fn) b.fn();
      } else fail('모르는 할 일: ' + what);
    }
    if (g.phase !== 'dungeon' || !g.run) break;
    if (g.popOpen && !acts.length) break;          // 팝업이 떠 있고 더 누를 것이 없으면 (판은 멈춰 있다)
    frameOut.length = 0;
    g.frame(nowMs);
    const text = frameOut.join('\n');
    block.push(sha256(text).slice(0, 16));
    if (frameNo % 600 === 0) full.push([frameNo, text]);
    if (block.length === 30) { draws.push(sha256(block.join(',')).slice(0, 16)); block = []; }
  }
  if (block.length) draws.push(sha256(block.join(',')).slice(0, 16));
  Math.random = origRandom;
  return { name: c.name, seed: c.seed, start: start, lead: c.lead || {}, fspec: c.fspec, acts: c.acts || [],
    out: { log: log, end: JSON.stringify(save), framesRun: frameNo, draws: draws, full: full, phase: g.phase } };
}

/* 프레임의 때 (ms): 1000에서 시작. even 1000/60, jitter 8 + r × 26, slow 33.4. 그 뒤 r < 0.004면 120 + r × 400 (0.05초로 잘린다). r = makeRand(씨앗 + 99) */
function framesOf(seed, n, kind) {
  const r = makeRand(seed + 99), out = [];
  let t = 1000;
  for (let i = 0; i < n; i++) {
    let dt = 1000 / 60;
    if (kind === 'jitter') dt = 8 + r() * 26;
    else if (kind === 'slow') dt = 33.4;
    if (r() < 0.004) dt = 120 + r() * 400;
    t += dt; out.push(t);
  }
  return out;
}
const LEAD = { hero: 0.24, rian: 0.24, fin: 0.16, orvin: 0.3, sena: 0.2, rumi: 0.22, teo: 0.25, aila: 0.24, bram: 0.24, dor: 0.24 };
const CASES = [
  { name: '1-1 주인공 혼자', seed: 11, fspec: [11, 4200, 'even'], lead: LEAD, acts: [] },
  { name: '1-1 혼자 뒤 핀볼', seed: 12, fspec: [12, 4200, 'even'], lead: LEAD, acts: [[3900, 'press:핀볼']] },
  { name: '1-3 넷 2배속', seed: 13, chars: 'hero,rian:3,fin:2,orvin', deck: 'rian,hero,fin,orvin', cleared: 102, speed: 2, fspec: [13, 3600, 'jitter'], lead: LEAD, acts: [[3500, 'press:다음 단계']] },
  { name: '1-6 혼자 (전멸)', seed: 14, cleared: 105, fspec: [14, 4800, 'even'], lead: LEAD, acts: [[4700, 'press:로비']] },
  { name: '1-6 전멸 이어서 (덱을 키워 보자)', seed: 15, cleared: 105, fail: 2, ticket: 3, fspec: [15, 4800, 'even'], lead: LEAD, acts: [] },
  { name: '1-6 전멸 뽑기권 없음', seed: 16, cleared: 105, fail: 3, ticket: 0, fspec: [16, 4800, 'even'], lead: LEAD, acts: [] },
  { name: '연속 진행 1-1부터', seed: 17, chars: 'hero:5,rian:5,fin:5,sena:5', deck: 'rian,hero,fin,sena', auto: 1, speed: 3, fspec: [17, 9000, 'even'], lead: LEAD, acts: [[8900, 'press:핀볼로']] },
  { name: '연속 진행 끄기', seed: 18, chars: 'hero:5,rian:5,fin:5,sena:5', deck: 'rian,hero,fin,sena', auto: 1, speed: 3, fspec: [18, 5000, 'even'], lead: LEAD, acts: [[400, 'auto'], [4900, 'press:로비']] },
  { name: '연속 진행 알림 누르기', seed: 19, chars: 'hero:5,rian:5,fin:5,sena:5', deck: 'rian,hero,fin,sena', auto: 1, speed: 3, fspec: [19, 5000, 'even'], lead: LEAD, acts: [[1690, 'note'], [1700, 'note'], [3300, 'auto']] },
  { name: '일시 정지 계속', seed: 20, fspec: [20, 3000, 'even'], lead: LEAD, acts: [[300, 'pause'], [360, 'press:계속'], [900, 'pause'], [960, 'press:계속']] },
  { name: '던전 끝내기', seed: 21, cleared: 103, fspec: [21, 2000, 'even'], lead: LEAD, acts: [[700, 'pause'], [760, 'press:던전 끝내기'], [1500, 'press:핀볼']] },
  { name: '던전 끝내기 구슬 0', seed: 22, ball: 0, fspec: [22, 2000, 'even'], lead: LEAD, acts: [[5, 'pause'], [8, 'press:던전 끝내기']] },
  { name: '2-5 강한 덱 흔들림', seed: 23, chars: 'hero:20,rian:20,fin:20,orvin:20,sena:20', deck: 'rian,hero,fin,orvin', cleared: 204, level: 30, fspec: [23, 6000, 'jitter'], lead: LEAD, acts: [] },
  { name: '1-9 느린 프레임', seed: 24, chars: 'hero:9,rian:9,fin:9', deck: 'rian,hero,fin', cleared: 108, fspec: [24, 3000, 'slow'], lead: LEAD, acts: [] },
  { name: '3배속 lead 0', seed: 25, chars: 'hero:4,teo:4', deck: 'teo,hero', cleared: 101, speed: 3, fspec: [25, 3000, 'even'], lead: {}, acts: [] },
  { name: '2-1 다음 단계 둘', seed: 26, chars: 'hero:12,rian:12,fin:12,sena:12', deck: 'rian,hero,fin,sena', cleared: 200, speed: 3, fspec: [26, 7000, 'even'], lead: LEAD, acts: [[2400, 'press:다음 단계'], [4800, 'press:다음 단계']] },
  { name: '룰렛 중 일시 정지', seed: 11, fspec: [11, 4200, 'even'], lead: LEAD, acts: [[2530, 'pause'], [2540, 'press:던전 끝내기'], [2550, 'press:계속']] },
  { name: '연속 진행 켠 채 1-6 전멸', seed: 27, cleared: 105, auto: 1, fspec: [27, 4800, 'even'], lead: LEAD, acts: [] },
  { name: '연속 진행 중 전멸', seed: 28, chars: 'hero:2,rian:2', deck: 'rian,hero', cleared: 103, auto: 1, speed: 3, fspec: [28, 9000, 'even'], lead: LEAD, acts: [] },
  { name: '연속 진행 중 던전 끝내기', seed: 29, chars: 'hero:5,rian:5,fin:5,sena:5', deck: 'rian,hero,fin,sena', auto: 1, speed: 3, fspec: [29, 5000, 'even'], lead: LEAD, acts: [[1400, 'pause'], [1410, 'press:던전 끝내기']] },
];

/* 두 번 돈다: 처음에는 잴 글을 모으고, Chromium으로 재어 넣은 뒤 다시 */
(async function () {
  for (const c of CASES) runCase(c);
  const keys = Object.keys(measured);
  if (keys.length) {
    const { chromium } = require('playwright');
    const browser = await chromium.launch();
    const page = await browser.newPage();
    await page.setContent('<html><body></body></html>');
    const widths = await page.evaluate(async function (ks) {
      const x = document.createElement('canvas').getContext('2d'), out = {};
      await document.fonts.ready;
      for (const k of ks) { const i = k.indexOf('|'), font = k.slice(0, i), s = k.slice(i + 1); x.font = font.replace(' disp', ' "Black Han Sans"').replace(' body', ' "Noto Sans KR"'); out[k] = x.measureText(s).width; }
      x.font = '30px "NoSuchFont-PD", monospace'; const fb = x.measureText('0123456789').width; x.font = '30px "Black Han Sans"'; out.__check = x.measureText('0123456789').width !== fb;
      return out;
    }, keys);
    await browser.close();
    if (!widths.__check) fail('Chromium이 Black Han Sans를 찾지 못했다 (~/.fonts에 깔고 fc-cache)');
    for (const k of keys) measured[k] = widths[k];
  }
  const runs = CASES.map(runCase);
  const golden = {
    note: 'Tools/golden/make_u4d.js가 HTML 빌드의 game.js(던전 화면의 함수들)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/game.js'), srcInfo('js/rules.js'), srcInfo('js/dungeon_core.js'), srcInfo('index.html')],
    col: COL, measure: measured, runs: runs
  };
  const file = path.join(outDir, 'u4d_dungeon.json');
  fs.writeFileSync(file, JSON.stringify(golden) + '\n');
  let ev = 0, fr = 0; for (const r of runs) { ev += r.out.log.length; fr += r.out.framesRun; }
  console.log(path.relative(repo, file) + ': 판 ' + runs.length + ', 프레임 ' + fr + ', 일 ' + ev + ', 잰 글 폭 ' + keys.length + ', ' + fs.statSync(file).size + '바이트');
  for (const r of runs) console.log('  ' + r.name + ': 프레임 ' + r.out.framesRun + ', 끝 ' + r.out.phase + ', 일 ' + r.out.log.length + ' ' + JSON.stringify(r.out.log.filter(function (e) { return e[1] === 'pop' || e[1] === 'phase'; }).map(function (e) { return e[0] + ':' + e[2] + (e[1] === 'pop' ? '/' + e[4] : ''); })));
})().catch(function (e) { console.error(e); process.exit(1); });
