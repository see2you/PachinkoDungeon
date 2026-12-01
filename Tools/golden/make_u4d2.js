#!/usr/bin/env node
/* U4-d2(던전 장면의 바탕과 자리: 벽, 타일 판, 횃불, 배수 방의 기운, 슬롯 테두리, 흔들림, 캐릭터의 그림자와 등급 고리, 몬스터 그림의 크기와 칸,
   그림자, 체력 막대, 피해 글자)의 기준 결과 파일을 만든다. HTML 빌드의 game.js에서 함수들을 글 그대로 잘라 와 node로 돌린다.
   make_u4d.js(한 판의 흐름)와 같은 판을 돌리되, 캐릭터와 적의 자리는 가짜가 아니라 HTML의 것(heroX, heroY, heroTopY, mobGeo, mobUp, mobTopY, mobXs)이고
   drawScene 전체를 그린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d2.js "<HTML 빌드의 Build 폴더>"

   잘라 오는 것: make_u4d.js의 것 + heroStep, heroFront, seatOf, heroX, heroY, heroTopY, mobGeo, mobUp, mobTopY, mobXs, mobOrder, codexOf, resolveMobArt,
     zinfo, zk, blit, blitSpr, atkSpec, atkSince, drawHero, drawDunTiles, drawMobCodex, drawMob, drawScene. 상수 줄(TILE_D, HERO_H, HERO_SC, WALK_PX, SPR_WANT,
     C16, MOB_SLOT, MOB_STAGGER, SCENE, MOB_FADE 등)과 resize()의 스프라이트 배율 줄도 글 그대로인지 본다.
   이펙트(js/fx.js)는 진짜 (fx_loader.js): reset, tick, theme, startCut, endCut, drawCutin (U4-d3a: 큰 스킬의 컷인), attack, enemyAttack, sync, clearAttacks, releaseBattle,
     sceneTransform, drawBack, drawFront, casting, atkCfg (U4-d3b1: 기본 공격과 적의 공격의 이펙트, 파편), playSkill (U4-d3b2: 스킬과 큰 스킬의 이펙트), js/fx_status.js의 FxStatus (U4-d3b3: 보호막·회복의 상태 표시. 층 3). 등급의 빛 Art.light도 진짜 (art.js + kit.js).
     Art.tipOf(id)는 js/art/cast_img.js의 MARK.attack_right_end (Cast[ID].TIP: 공격 이펙트를 붙이는 자리).
   가짜로 두는 것: 화면(DOM), 소리, 캐릭터 그림(Art.draw는 부른 인자를 'art|…'로 적는다: 유니티는 스프라이트로 그린다),
     그림(몬스터 Codex 시트는 'codex:종', 그림자 'img:shadow'. 빛깔을 입히는 작은 캔버스 c16Cv와 키우는 캔버스 upCv는 그 위에 한 일을 이름에 붙인다),
     Codex 시트는 모두 불러와 있다 (유니티는 넷 모두 그림이 있다). 지속 콘텐츠(Content: U5).
   화면 배율(devicePixelRatio, 캔버스 폭)은 판마다 준다 (sprK와 blit의 정수 맞춤이 바뀐다).
   난수: 규칙은 Math.random 하나 = makeRand(씨앗). 화면만 쓰는 난수(onHit의 소리 높이, onKill의 날아가는 구슬, drawScene의 흔들림, fx.js의 startCut)는
     글의 Math.random()을 fxRandom()으로 바꿔 makeRand(씨앗 + 1) 하나를 같이 쓴다 (유니티도 따로 둔다).
   그리기는 가짜 캔버스가 부른 것을 한 줄씩 적는다 (make_u4d.js와 같다. 그라데이션은 'createLinearGradient|…', 'addColorStop|번호|자리|색', 'set|fillStyle|grad:번호').
   프레임마다 그 글의 SHA-256 앞 16자리를 30프레임씩 묶어 적고, 900프레임마다와 판의 첫 컷인의 4·30프레임 뒤에 글 전체를 적는다.

   바닥 층의 화소: 몇 프레임(싸움, 슬롯 테두리, 배수 방, 흔들림, 4배로 키운 그림자, 쓰러진 캐릭터)의 글을 Chromium의 캔버스에 바닥 층만 다시 그려
   8 × 8 화소의 평균 색을 적는다 (유니티가 메시로 그리는 SceneMesh와 견준다). 층의 표시는 잘라 온 글의 네 곳에 넣는다 (지문에서는 뺀다).

   만드는 것: Assets/_Project/Tests/Golden/u4d2_scene.json, u4d2_pixels.json */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const L = require('./fx_loader.js');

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
/* 상태 표시 (js/fx_status.js 그대로. 상태가 없어 판마다 새로 부르지 않는다) */
const FxStatusBox = { Math: Math };
FxStatusBox.window = FxStatusBox;
require('vm').runInNewContext(fs.readFileSync(path.join(build, 'js', 'fx_status.js'), 'utf8'), FxStatusBox, { filename: 'fx_status.js' });
if (!FxStatusBox.FxStatus) fail('fx_status.js에서 FxStatus를 찾지 못했다');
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
  'veil', 'drawRoulette', 'drawOverlays', 'drawFlies', 'firstLine', 'chainFirstLine', 'openDungeonEnd', 'tryAutoNote', 'endAutoNote', 'setAuto', 'openPause', 'traitShort', 'traitColor',
  'heroStep', 'heroFront', 'seatOf', 'heroX', 'heroY', 'heroTopY', 'mobGeo', 'mobUp', 'mobTopY', 'mobXs', 'mobOrder', 'codexOf', 'resolveMobArt', 'zinfo', 'zk', 'blit', 'blitSpr',
  'atkSpec', 'atkSince', 'drawHero', 'drawDunTiles', 'drawMobCodex', 'drawMob', 'drawScene'];
let body = FNS.map(fnText).join('');
// 화면만 쓰는 난수를 따로 (startRun의 onHit·onKill, drawScene의 흔들림)
const nRand = (body.match(/Math\.random\(\)/g) || []).length;
body = body.replace(/Math\.random\(\)/g, 'fxRandom()');
if (nRand !== 5) fail('Math.random()의 수가 바뀌었다: ' + nRand);
// 층의 표시 (유니티가 나누는 자리: DungeonSession.Scene.cs의 c.Layer). 지문과 글에서는 뺀다. 바닥 층의 화소 확인(u4d2_pixels.json)에만 쓴다
function inject(from, to) { const n = body.split(from).length - 1; if (n !== 1) fail('층을 넣을 자리가 ' + n + '개: ' + from); body = body.replace(from, to); }
inject('    Fx.sceneTransform(c);', '    Fx.sceneTransform(c); env.layer(1);');
inject('    // 피해와 획득 글자', '    env.layer(0);\n    // 피해와 획득 글자');
inject('    Fx.drawFront(c);\n', '    env.layer(3); Fx.drawFront(c);\n');
inject('    if (!dead && shadowImg) {                          // 그림자 폭', '    env.layer(1);\n    if (!dead && shadowImg) {                          // 그림자 폭');
inject('    if (m.alive) {                                     // 체력 막대', '    env.layer(0);\n    if (m.alive) {                                     // 체력 막대');
inject('    const FS = window.FxStatus;\n', '    env.layer(3); const FS = window.FxStatus;\n');   // 상태 표시는 캐릭터 그림 앞 (유니티: 층 3)
inject('FS.heal(c, x0, Y, HERO_H, { age: t - h.healed, reduce: reduceMotion });\n    }\n', 'FS.heal(c, x0, Y, HERO_H, { age: t - h.healed, reduce: reduceMotion });\n    }\n    env.layer(1);\n');
body += lineText("  const heroCol = function (id) { return (DB.charOf[id] && DB.charOf[id].color) || COL.stone; };");
body += lineText('  let fxHeroes = [];');
body += lineText('  let chain = null;');
body += lineText('  let autoNote = null;');
// 상수 (뒤의 주석은 빼고 글 그대로)
body += lineText('  const SC = DB.sprChar, SPEC = DB.sprCharOf;');
body += lineText('  const TILE_D = (VIEW.tile && VIEW.tile.dungeon) || null;');
body += lineText('  const HERO_MULT = VIEW.hero_h_mult || 1, HERO_H = TILE_D ? TILE_D.key : SC.base_h * HERO_MULT, HERO_SC = HERO_H / SC.unit_h;');
body += lineText('  const WALK_PX = VIEW.walk_design_sec > 0 ? VIEW.walk_design_sec * (HERO_H / SC.unit_h) : (VIEW.walk_px_sec || 110),').replace(/,\n$/, ',');
body += lineText('        WALK_STOP = VIEW.walk_stop_sec || 0.3;');
body += lineText('  const TIP_K = HERO_MULT / 1.4;');
body += lineText('  const SPR_WANT = 1.4;');
body += lineText('  let sprKd = 2, sprK = 1.4, sprUnit = 1.43, sprSmooth = false;');
body += lineText('  const mobImgs = {};');
body += lineText('  const C16 = DB.codex16Of || {}, C16V = DB.codexVarOf || {}, C16CFG = DB.codex16 || null, c16Imgs = {};');
body += lineText('  const MOB_SLOT = DB.sprMonOf, SPECIES = DB.sprSpeciesOf, MOB_SPRITE = {};');
body += lineText('  const MOB_PAD = { top: 7 }, MOB_FRAMES = { idle: [0, 1], walk: [2, 3, 4, 5] }, MOB_FPS = { idle: 2.2, combat: 4, walk: 7 };');
body += lineText('  const MOB_STAGGER = 14;');
body += lineText('  const LEG_MOVES = { trot: 1, crawl: 1, scuttle: 1, stomp: 1 };');
body += lineText('  const mobSheets = {};');
body += lineText('  const mobSpr = {};');
body += lineText('  const SCENE = { left: 20, right: DW - 20 };');
body += lineText('  const MOB_FADE = 0.25;');
lineText("  const c16Cv = document.createElement('canvas'), c16Ctx = c16Cv.getContext('2d');");
lineText("  const upCv = document.createElement('canvas'), upCtx = upCv.getContext('2d');");
lineText('  resolveMobArt(null);');
// resize()의 스프라이트 배율 (판 좌표 1의 기기 픽셀)
const resizeLines = [
  '    const perUnit = (wCss * dpr) / (dungeonVisible ? DW - 26 : VW);',
  '    const want = SPR_WANT;',
  '    sprKd = Math.max(1, Math.round(perUnit * want)); sprK = sprKd / perUnit; sprUnit = perUnit;',
  '    sprSmooth = sprK < want * 0.82 || sprK > want * 1.2;',
  '    if (sprSmooth) sprK = want;',
  '    const dw = Math.round(wCss * dpr), dh = Math.round(hCss * dpr);'];
for (const s of resizeLines) lineText(s);
body += '  function screen(wCss, dpr) {\n    const dungeonVisible = true, hCss = 0;\n' + resizeLines.join('\n') + '\n    dcanvas.width = dw;\n  }\n';
body += '  shadowImg = env.img("img:shadow");\n  for (const id in C16) c16Imgs[id] = env.img("codex:" + id);\n  resolveMobArt(null);\n';

const frameHead = '    const el = Math.min(0.05, (now - lastFrame) / 1000 || 0); lastFrame = now;\n';
lineText(frameHead.slice(0, -1));
const frameBody = between("    if (phase === 'dungeon' && run) {\n", "    } else if (phase === 'pinball') {");
if (frameBody.indexOf('drawDungeon(); renderSignDungeon();') < 0) fail('frame의 던전 갈래가 바뀌었다');
body += '  function frameDungeon(now) {\n' + frameHead + frameBody.replace('drawDungeon(); renderSignDungeon();', 'drawDungeon();') + '    }\n  }\n';
const shownLine = lineText("    if (fxD.shown !== run.balls) { const gap = run.balls - fxD.shown; fxD.shown += reduceMotion || Math.abs(gap) < 3 ? gap : Math.sign(gap) * Math.ceil(Math.abs(gap) * 0.14); }");
// drawDungeon: 바탕(그라데이션)은 빼고 같은 차례로 (컷인 Fx.drawCutin은 drawFlies와 drawOverlays 사이)
const drawSrc = fnText('drawDungeon');
for (const s of ["drawRoomStrip(); if (stageNow.noBalls) drawContentHead(); else { drawBallPanel(t); drawGauge(t); } drawScene(t); drawParty(); drawFlies(t);", 'Fx.drawCutin(c);', 'drawOverlays(t);'])
  if (drawSrc.indexOf(s) < 0) fail('drawDungeon의 차례가 바뀌었다: ' + s);
body += '  function drawDungeon() {\n    const t = dnow(), c = dctx;\n' + shownLine +
  '    c.save();\n    drawRoomStrip(); if (stageNow.noBalls) drawContentHead(); else { drawBallPanel(t); drawGauge(t); } drawScene(t); drawParty(); drawFlies(t);\n    Fx.drawCutin(c);\n    drawOverlays(t);\n    c.restore();\n  }\n';

/* 색과 글꼴 */
const rootVars = {};
indexHtml.replace(/:root\s*\{([^}]*)\}/g, function (m, b) { b.replace(/--([a-z0-9-]+):\s*([^;]+);/g, function (mm, k, v) { rootVars[k] = v.trim(); return mm; }); return m; });
const COL = { ink: rootVars.ink, cave: rootVars.cave, cave2: rootVars['cave-2'], stone: rootVars.stone, shade: rootVars['stone-shade'], torch: rootVars.torch, ember: rootVars.ember, aqua: rootVars.aqua, rose: rootVars.rose, cream: rootVars.cream, dim: rootVars.dim };
for (const k in COL) if (!COL[k]) fail('색이 없다: ' + k);
lineText("  const COL = { ink: tok('--ink'), cave: tok('--cave'), cave2: tok('--cave-2'), stone: tok('--stone'), shade: tok('--stone-shade'), torch: tok('--torch'), ember: tok('--ember'), aqua: tok('--aqua'), rose: tok('--rose'), cream: tok('--cream'), dim: tok('--dim') };");
lineText("  const FLOOR = 468, COUNTER = { x: 49, y: 122 }, BADGE = { x: 357, y: 122 };");
lineText("  const fmt = function (v) { return Math.round(v).toLocaleString('ko-KR'); };");
lineText("  const fxD = { popups: [], flies: [], banner: null, merge: null, shakeUntil: 0, bumpAt: -9, lastSeg: -1, shown: 0 };");
lineText("  let shadowImg = null;");
lineText("  const HEROES = {}; DB.chars.forEach(function (c) { HEROES[c.id] = { id: c.id, name: c.name, glyph: c.name.charAt(0) }; });");

const factory = new Function('env', "'use strict';\n" +
  'const DB = env.DB, Rules = env.Rules, createRun = env.createRun, Content = env.Content, Fx = env.Fx, Art = env.Art, $ = env.$, state = env.state, window = { FxStatus: env.FxStatus };\n' +
  'const RCFG = DB.runCfg, DCFG = DB.dungeon, VIEW = DB.view, fmtS = Rules.fmtNum, TAU = Math.PI * 2, reduceMotion = false;\n' +
  'const COL = env.COL, FONT = "body", FONT_D = "disp";\n' +
  "const FLOOR = 468, COUNTER = { x: 49, y: 122 }, BADGE = { x: 357, y: 122 };\n" +
  "const fmt = function (v) { return Math.round(v).toLocaleString('ko-KR'); };\n" +
  "const fxD = { popups: [], flies: [], banner: null, merge: null, shakeUntil: 0, bumpAt: -9, lastSeg: -1, shown: 0 };\n" +
  'const DW = 432, DH = 674, HEROES = {}; DB.chars.forEach(function (c) { HEROES[c.id] = { id: c.id, name: c.name, glyph: c.name.charAt(0) }; });\n' +
  'const dctx = env.dctx, dcanvas = { width: 0 }, performance = env.performance, fxRandom = env.fxRandom, icoHtml = env.icoHtml, faceCanvas = env.faceCanvas, drawIcon = env.drawIcon;\n' +
  'const c16Cv = env.c16Cv, c16Ctx = env.c16Ctx, upCv = env.upCv, upCtx = env.upCtx;\n' +
  'const blip = function () {}, chord = function () {}, applyControls = function () {};\n' +
  'let shadowImg = null;\n' +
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
  'screen(env.wCss, env.dpr);\n' +
  'return { sortie: sortie, frame: frameDungeon, setAuto: setAuto, openPause: openPause, endAutoNote: endAutoNote, closePop: closePop,\n' +
  '  get run() { return run; }, get phase() { return phase; }, get popOpen() { return popOpen; }, get autoNote() { return autoNote; }, get lastRun() { return lastRun; }, get chain() { return chain; },\n' +
  '  get wallScroll() { return wallScroll; }, get sprK() { return sprK; }, get sprKd() { return sprKd; }, get sprSmooth() { return sprSmooth; }, get canvasW() { return dcanvas.width; }, get walkPx() { return WALK_PX; },\n' +
  '  mobGeo: function (k) { return mobGeo(k); }, mobSprite: function (k) { const S = MOB_SPRITE[k]; return S ? { codex: S.codex ? String(S.codex.img) : "", tint: S.codex ? S.codex.tint : "", tintA: S.codex ? S.codex.tintA : 0, kk: S.kk, move: S.move } : null; },\n' +
  '  tapAutoNote: function () { if (autoNote) autoNote.left = 0; } };');

/* ───── 가짜 캔버스: 부른 것을 한 줄씩 ───── */
function S(v) { return typeof v === 'number' ? String(v) : typeof v === 'string' ? v : v && v.face ? 'face:' + v.face : String(v); }
let gradN = 0;
function makeCtx(out) {
  const props = {};
  const target = {
    measureText: function (s) { const w = env0.measure(s, props.font); out.push('measureText|' + s + '|' + props.font); return { width: w }; },
    createLinearGradient: function () { return grad('createLinearGradient', arguments); },
    createRadialGradient: function () { return grad('createRadialGradient', arguments); }
  };
  function grad(kind, args) {
    const id = ++gradN;
    out.push([kind].concat([].slice.call(args).map(S)).join('|'));
    return { toString: function () { return 'grad:' + id; }, addColorStop: function (o, c) { out.push('addColorStop|' + id + '|' + S(o) + '|' + c); } };
  }
  return new Proxy(target, {
    get: function (t, k) {
      if (k in t) return t[k];
      if (k in props) return props[k];
      return function () { out.push([k].concat([].slice.call(arguments).map(S)).join('|')); };
    },
    set: function (t, k, v) { props[k] = v; out.push('set|' + k + '|' + S(v)); return true; }
  });
}
/* 빛깔을 입히는 작은 캔버스 (drawMobCodex의 c16Cv): 그 위에 한 일을 이름에 붙인다. 'c16:그림@sx,sy+색*알파…' */
function makeSmallCanvas(prefix) {
  const cv = { name: '', width: 0, height: 0, toString: function () { return this.name; } };
  const st = { fillStyle: '', globalAlpha: 1, globalCompositeOperation: 'source-over' };
  const ctx = {
    set fillStyle(v) { st.fillStyle = v; }, get fillStyle() { return st.fillStyle; },
    set globalAlpha(v) { st.globalAlpha = v; }, get globalAlpha() { return st.globalAlpha; },
    set globalCompositeOperation(v) { st.globalCompositeOperation = v; }, get globalCompositeOperation() { return st.globalCompositeOperation; },
    set imageSmoothingEnabled(v) {}, set imageSmoothingQuality(v) {},
    drawImage: function (img, sx, sy) { cv.name = prefix + String(img) + '@' + S(sx) + ',' + S(sy) + '/' + S(cv.width) + 'x' + S(cv.height); },
    fillRect: function () { cv.name += '+' + st.fillStyle + '*' + S(st.globalAlpha) + ':' + st.globalCompositeOperation; }
  };
  return { cv: cv, ctx: ctx };
}
const env0 = { measure: null };
/* Cast[ID].TIP (js/art/cast_img.js의 MARK.attack_right_end, 설계 단위): 공격 이펙트를 붙이는 자리. 표 fx_{id}_atk.sprite.tip과 같아야 한다 (유니티는 표의 것) */
const TIP = {};
{
  const castImg = fs.readFileSync(path.join(build, 'js', 'art', 'cast_img.js'), 'utf8'), mk = /\n  const MARK = (\{.*\});\n/.exec(castImg);
  if (!mk) fail('cast_img.js에 MARK가 없다');
  const MARK = JSON.parse(mk[1]);
  for (const id in MARK) if (MARK[id].attack_right_end) {
    TIP[id] = { x: MARK[id].attack_right_end[0], y: MARK[id].attack_right_end[1] };
    const t = tables['fx_' + id + '_atk'], st = t && t.sprite && t.sprite.tip;
    if (!st || st[0] !== TIP[id].x || st[1] !== TIP[id].y) fail('cast_img.js의 TIP과 표의 sprite.tip이 다르다: ' + id);
  }
}
const ArtReal = L.loadArt(build);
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
  const frameOut = [];
  const c16 = makeSmallCanvas('c16:'), up = makeSmallCanvas('up:');
  const fxRandom = makeRand(c.seed + 1), FxR = L.loadFx(build, tables, fxRandom), cutAt = [];   // 컷인이 시작한 프레임 (그 몇 프레임 뒤의 글 전체도 적는다)
  const env = {
    DB: DB, Rules: Rules, createRun: Dungeon.createRun, COL: COL, save: save, wCss: c.screen[0], dpr: c.screen[1],
    Content: { bump: function () { return false; }, achAdd: function () {} },
    FxStatus: FxStatusBox.FxStatus,
    Fx: { reset: FxR.reset, tick: FxR.tick, theme: FxR.theme, startCut: function (q) { cutAt.push(frameNo); FxR.startCut(q); }, endCut: FxR.endCut, drawCutin: FxR.drawCutin,
      sync: FxR.sync, clearAttacks: FxR.clearAttacks, attack: FxR.attack, enemyAttack: FxR.enemyAttack, playSkill: FxR.playSkill, releaseBattle: FxR.releaseBattle,
      atkCfg: FxR.atkCfg, sceneTransform: FxR.sceneTransform, drawBack: FxR.drawBack, drawFront: FxR.drawFront, casting: FxR.casting },
    Art: { has: function () { return true; }, tipOf: function (id) { return TIP[id] || null; }, boxOf: function () { return null; },
      draw: function () { frameOut.push(['art'].concat([].slice.call(arguments, 1).map(S)).join('|')); return true; },
      light: ArtReal.light },
    $: function (id) {
      return { classList: { toggle: function () {}, add: function () {}, remove: function () {} }, set hidden(v) { if (id === 'autoNote' || id === 'autoBtn') log.push([frameNo, 'hidden', id, v ? 1 : 0]); },
        set textContent(v) { log.push([frameNo, 'text', id, v]); }, querySelectorAll: function () { return []; } };
    },
    state: { get speed() { return save.set.speed; } },
    performance: { now: function () { return nowMs; } },
    fxRandom: fxRandom,
    icoHtml: function (k) { return '{ico:' + k + '}'; },
    faceCanvas: function (id) { return { face: id }; },
    drawIcon: function (cx, kind, x, y, s) { cx.icon(kind, x, y, s); },
    img: function (name) { return { toString: function () { return name; } }; },
    c16Cv: c16.cv, c16Ctx: c16.ctx, upCv: up.cv, upCtx: up.ctx,
    sha: function (s) { return sha256(s).slice(0, 16); },
    log: function () { log.push([frameNo].concat([].slice.call(arguments))); },
    layer: function (n) { frameOut.push('layer|' + n); },
    pop: null, dctx: null
  };
  env.dctx = makeCtx(frameOut);
  const g = factory(env);
  g.sortie();
  const acts = (c.acts || []).slice();
  let block = [];
  const geo = { sprK: g.sprK, sprKd: g.sprKd, sprSmooth: g.sprSmooth, canvasW: g.canvasW, walkPx: g.walkPx, mobs: {} };
  for (const k of ['A', 'B', 'E', 'X', 'G']) geo.mobs[k] = { art: g.mobSprite(k), geo: g.mobGeo(k) };
  const scroll = [];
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
    frameOut.length = 0; gradN = 0;
    g.frame(nowMs);
    const text = frameOut.filter(function (l) { return l.slice(0, 6) !== 'layer|'; }).join('\n');
    samplePix(c, frameNo, frameOut);
    block.push(sha256(text).slice(0, 16));
    if (frameNo % 900 === 0) { full.push([frameNo, text]); scroll.push([frameNo, g.wallScroll]); }
    else if (cutAt.length && (frameNo === cutAt[0] + 4 || frameNo === cutAt[0] + 30)) full.push([frameNo, text]);
    if (block.length === 30) { draws.push(sha256(block.join(',')).slice(0, 16)); block = []; }
  }
  if (block.length) draws.push(sha256(block.join(',')).slice(0, 16));
  Math.random = origRandom;
  return { name: c.name, seed: c.seed, start: start, screen: c.screen, fspec: c.fspec, acts: c.acts || [], geo: geo,
    out: { log: log, end: JSON.stringify(save), framesRun: frameNo, draws: draws, full: full, scroll: scroll, phase: g.phase } };
}

/* 바닥 층의 화소 확인에 쓸 프레임: 판마다 처음 보이는 것 (싸움, 슬롯 테두리, 배수 방, 흔들림, 4배로 키운 그림자, 쓰러진 캐릭터), 모두 14개까지 */
const PIX = [];
const pixSeen = {};
function samplePix(c, frameNo, lines) {
  if (PIX.length >= 18 || frameNo < 60) return;
  const t = lines.join('\n'), kinds = [];
  if (/^drawImage\|codex:/m.test(t)) kinds.push('fight');
  if (/^strokeRect\|13\|206/m.test(t)) kinds.push('slot');
  if (t.indexOf('set|fillStyle|rgba(255,111,181,') >= 0) kinds.push('mult');
  if (/^clip\ntranslate\|/m.test(t)) kinds.push('shake');
  if (t.indexOf('drawImage|up:img:shadow') >= 0) kinds.push('up');
  if (/^art\|[a-z]+\|[^|]+\|[^|]+\|[^|]+\|[^|]+\|-1\|false/m.test(t)) kinds.push('dead');
  if (/^createRadialGradient\|4\|0\|4\|4\|0\|70$/m.test(t)) kinds.push('light');
  for (const k of kinds) {
    const key = c.name + '|' + k;
    if (pixSeen[key] || pixSeen['k|' + k] >= (k === 'light' ? 2 : 3) || (k !== 'light' && PIX.length >= 16)) continue;
    pixSeen[key] = 1; pixSeen['k|' + k] = (pixSeen['k|' + k] || 0) + 1;
    PIX.push({ run: c.name, frame: frameNo, kind: k, log: sceneOnly(lines) });
    return;
  }
}
/* drawScene의 save부터 짝이 맞는 restore까지 (앞뒤의 위 정보와 덱 카드는 바닥 층에 없다) */
function sceneOnly(lines) {
  let a = -1;
  for (let i = 0; i + 3 < lines.length; i++) if (lines[i] === 'save' && lines[i + 1] === 'beginPath' && lines[i + 2] === 'rect|13|206|406|316' && lines[i + 3] === 'clip') { a = i; break; }
  if (a < 0) fail('drawScene의 시작을 찾지 못했다');
  let depth = 0;
  for (let i = a; i < lines.length; i++) {
    if (lines[i] === 'save') depth++;
    else if (lines[i] === 'restore' && --depth === 0) return ['layer|0'].concat(lines.slice(a, i + 1)).join('\n');
  }
  fail('drawScene의 끝을 찾지 못했다');
}
/* Chromium의 캔버스에 바닥 층만 다시 그린다 (상태는 모든 층에서 따른다): 판 좌표 2배, 검은 바탕, 장면(13, 206, 406 × 316)과 둘레 10. 8 × 8 화소마다의 평균 RGB */
async function renderPix() {
  const { chromium } = require('playwright');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<html><body></body></html>');
  const png = 'data:image/png;base64,' + fs.readFileSync(path.join(build, 'sprites', 'shadow.png')).toString('base64');
  // U4-d3b2: 바닥 층에 스킬의 이펙트(drawBack의 under, 어둡게)가 들어온다: 미리 그려 두는 그림 모두(fx_loader.js의 spriteSource 1 ~ 4), 베지어, transform, Path2D도 그린다
  const out = await page.evaluate(new Function('args', 'return (async function () {\n' + L.spriteSource(build) + L.spriteSource2(build) + L.spriteSource3(build) + L.spriteSource4(build) + `
    const img = new Image(); img.src = args.png; await img.decode();
    const up = document.createElement('canvas'); up.width = 112; up.height = 40;
    const uc = up.getContext('2d'); uc.imageSmoothingEnabled = false; uc.drawImage(img, 0, 0, 28, 10, 0, 0, 112, 40);
    const cols = function (s) { return s.split(';').map(function (x) { return x.split(',').map(Number); }); };
    const th4 = function (s) { const c = cols(s); return { deep: c[0], mid: c[1], hot: c[2], core: c[3] }; };
    const sprite = function (name) {
      if (name.slice(0, 5) === 'glow:') return glowSpr(name.slice(5).split(',').map(Number));
      if (name.slice(0, 6) === 'motif:') { const r = name.slice(6), i = r.indexOf(':'); return motifSprite(r.slice(0, i), th4(r.slice(i + 1))); }
      if (name.slice(0, 5) === 'frag:') { const r = name.slice(5), i = r.indexOf(':'); return fragmentSprite(r.slice(0, i), th4(r.slice(i + 1))); }
      if (name.slice(0, 6) === 'ember:') { const c = cols(name.slice(6)); return emberSprite({ mid: c[0], core: c[1] }); }
      if (name.slice(0, 5) === 'dome:') { const c = cols(name.slice(5)); return domeSprite({ mid: c[0], hot: c[1], core: c[2] }); }
      if (name.slice(0, 7) === 'pillar:') return pillarSpr(name.slice(7).split(',').map(Number));
      if (name.slice(0, 5) === 'seal:') { const r = name.slice(5), i = r.indexOf(':'); return sealSprite(th4(r.slice(i + 1)), Number(r.slice(0, i))); }
      if (name.slice(0, 6) === 'plate:') return shieldPlate(th4(name.slice(6)));
      if (name.slice(0, 6) === 'lance:') return lanceSprite(th4(name.slice(6)));
      if (name.slice(0, 5) === 'star:') return starSprite(th4(name.slice(5)));
      if (name.slice(0, 5) === 'lens:') return guardLens(th4(name.slice(5)));
      return null;                                         // 몬스터 그림(codex:, c16:)과 얼굴은 바닥 층에 없다
    };
    const S = 2, X0 = 3, Y0 = 196, W = 426 * S, H = 336 * S, B = 8, res = [];   // 장면(13, 206, 406 × 316)과 둘레 10 (잘라 내기가 맞는지도 본다)
    for (const sm of args.samples) {
      const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
      const c = cv.getContext('2d');
      c.fillStyle = '#000'; c.fillRect(0, 0, W, H);
      c.setTransform(S, 0, 0, S, -X0 * S, -Y0 * S);
      c.textAlign = 'center';
      const grads = {}; let gn = 0, layer = 0;
      for (const ln of sm.split('\\n')) {
        const p = ln.split('|'), op = p[0], n = p.slice(1).map(Number), on = layer === 1;
        if (op === 'layer') layer = n[0];
        else if (op === 'set') {
          const k = p[1], v = p.slice(2).join('|');
          if (k === 'fillStyle' || k === 'strokeStyle') c[k] = v.slice(0, 5) === 'grad:' ? grads[v.slice(5)] : v;
          else if (k === 'lineWidth' || k === 'globalAlpha' || k === 'shadowBlur') c[k] = Number(v);
          else if (k === 'imageSmoothingEnabled') c[k] = v === 'true';
          else c[k] = v;
        }
        else if (op === 'createLinearGradient') grads[++gn] = c.createLinearGradient(n[0], n[1], n[2], n[3]);
        else if (op === 'createRadialGradient') grads[++gn] = c.createRadialGradient(n[0], n[1], n[2], n[3], n[4], n[5]);
        else if (op === 'addColorStop') grads[p[1]].addColorStop(Number(p[2]), p.slice(3).join('|'));
        else if (['save', 'restore', 'beginPath', 'closePath', 'clip'].indexOf(op) >= 0) c[op]();
        else if (['moveTo', 'lineTo', 'rect', 'arc', 'ellipse', 'quadraticCurveTo', 'bezierCurveTo', 'translate', 'scale', 'rotate', 'transform'].indexOf(op) >= 0) c[op].apply(c, n);
        else if (['fill', 'stroke'].indexOf(op) >= 0) { if (on) { if (p.length > 1) c[op](new Path2D(p.slice(1).join('|').slice(7))); else c[op](); } }
        else if (['fillRect', 'strokeRect'].indexOf(op) >= 0) { if (on) c[op](n[0], n[1], n[2], n[3]); }
        else if (op === 'drawImage' && on) {
          const a = p.slice(2).map(Number);
          if (p[1] === 'img:shadow') c.drawImage(img, a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7]);
          else if (p[1].slice(0, 13) === 'up:img:shadow') c.drawImage(up, a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7]);
          else { const spr = sprite(p[1]); if (spr) c.drawImage.apply(c, [spr].concat(a)); }
        }
      }
      const d = c.getImageData(0, 0, W, H).data, bw = Math.ceil(W / B), bh = Math.ceil(H / B), o = new Uint8Array(bw * bh * 3);
      for (let by = 0; by < bh; by++) for (let bx = 0; bx < bw; bx++) {
        let r = 0, g = 0, b = 0, k = 0;
        for (let y = by * B; y < Math.min(H, by * B + B); y++) for (let x = bx * B; x < Math.min(W, bx * B + B); x++) { const i = (y * W + x) * 4; r += d[i]; g += d[i + 1]; b += d[i + 2]; k++; }
        const j = (by * bw + bx) * 3; o[j] = Math.round(r / k); o[j + 1] = Math.round(g / k); o[j + 2] = Math.round(b / k);
      }
      let s = ''; for (let i = 0; i < o.length; i++) s += String.fromCharCode(o[i]);
      res.push({ bw: bw, bh: bh, x0: X0, y0: Y0, w: W / S, h: H / S, rgb: btoa(s) });
    }
    return res;
  })();`), { png: png, samples: PIX.map(function (x) { return x.log; }) });
  await browser.close();
  for (let i = 0; i < PIX.length; i++) Object.assign(PIX[i], out[i], { scale: 2, block: 8 });
}

/* 그림자 그림 (sprites/shadow.png, 8비트 RGBA): 알파 0 → '.', 70 → 'a', 105 → 'b'. 색은 하나여야 한다 */
function shadowRows() {
  const zlib = require('zlib'), buf = fs.readFileSync(path.join(build, 'sprites', 'shadow.png'));
  let p = 8, w = 0, h = 0, idat = [];
  while (p < buf.length) {
    const len = buf.readUInt32BE(p), type = buf.toString('ascii', p + 4, p + 8), d = buf.slice(p + 8, p + 8 + len);
    if (type === 'IHDR') { w = d.readUInt32BE(0); h = d.readUInt32BE(4); if (d[8] !== 8 || d[9] !== 6 || d[12] !== 0) fail('shadow.png가 8비트 RGBA가 아니다'); }
    if (type === 'IDAT') idat.push(d);
    p += 12 + len;
  }
  const raw = zlib.inflateSync(Buffer.concat(idat)), stride = w * 4, px = Buffer.alloc(w * h * 4);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)];
    for (let x = 0; x < stride; x++) {
      const v = raw[y * (stride + 1) + 1 + x], a = x >= 4 ? px[y * stride + x - 4] : 0, b = y ? px[(y - 1) * stride + x] : 0, c = x >= 4 && y ? px[(y - 1) * stride + x - 4] : 0;
      let r;
      if (f === 0) r = v; else if (f === 1) r = v + a; else if (f === 2) r = v + b; else if (f === 3) r = v + ((a + b) >> 1);
      else { const pp = a + b - c, pa = Math.abs(pp - a), pb = Math.abs(pp - b), pc = Math.abs(pp - c); r = v + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c); }
      px[y * stride + x] = r & 255;
    }
  }
  const rows = [], rgb = {};
  for (let y = 0; y < h; y++) {
    let s = '';
    for (let x = 0; x < w; x++) {
      const i = (y * w + x) * 4, al = px[i + 3];
      if (al) rgb[px[i] + ',' + px[i + 1] + ',' + px[i + 2]] = 1;
      s += al === 0 ? '.' : al === 70 ? 'a' : al === 105 ? 'b' : '?';
    }
    rows.push(s);
  }
  if (Object.keys(rgb).length !== 1) fail('shadow.png의 색이 하나가 아니다');
  return { w: w, h: h, rows: rows, rgb: Object.keys(rgb)[0] };
}

/* 프레임의 때 (ms): make_u4d.js와 같다 */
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
/* 화면: [캔버스의 CSS 폭, devicePixelRatio × 틀의 배율]. 352 × 3 (sprKd 4), 352 × 2 (2), 352 × 1 (1), 300 × 1.5 (smooth: sprK 1.4), 352 × 2.625 (안드로이드) */
const CASES = [
  { name: '1-1 주인공 혼자', seed: 11, screen: [352, 3], fspec: [11, 4200, 'even'], acts: [] },
  { name: '1-3 넷 2배속', seed: 13, screen: [352, 2], chars: 'hero,rian:3,fin:2,orvin', deck: 'rian,hero,fin,orvin', cleared: 102, speed: 2, fspec: [13, 3600, 'jitter'], acts: [[3500, 'press:다음 단계']] },
  { name: '1-6 혼자 (전멸)', seed: 14, screen: [352, 1], cleared: 105, fspec: [14, 4800, 'even'], acts: [[4700, 'press:로비']] },
  { name: '3-1 호수 넷 (물방울슬라임)', seed: 31, screen: [300, 1.5], chars: 'hero:14,rian:14,fin:14,sena:14,orvin:14', deck: 'rian,hero,fin,sena', cleared: 210, level: 25, fspec: [31, 5400, 'even'], acts: [] },
  { name: '4-1 바위 (수정박쥐, 광석골렘, 보스)', seed: 41, screen: [352, 2.625], chars: 'hero:30,rian:30,fin:30,orvin:30,sena:30', deck: 'rian,hero,fin,orvin', cleared: 310, level: 45, fspec: [41, 7200, 'jitter'], acts: [] },
  { name: '4-1 바위 약한 덱 (흔들림, 쓰러짐)', seed: 42, screen: [352, 3], chars: 'hero:6,rian:6,fin:6,sena:6', deck: 'rian,hero,fin,sena', cleared: 310, level: 20, speed: 2, fspec: [42, 5400, 'even'], acts: [] },
  { name: '2-5 강한 덱 흔들림', seed: 23, screen: [352, 2], chars: 'hero:20,rian:20,fin:20,orvin:20,sena:20', deck: 'rian,hero,fin,orvin', cleared: 204, level: 30, fspec: [23, 6000, 'jitter'], acts: [] },
  { name: '연속 진행 3배속', seed: 17, screen: [352, 3], chars: 'hero:5,rian:5,fin:5,sena:5', deck: 'rian,hero,fin,sena', auto: 1, speed: 3, fspec: [17, 6000, 'even'], acts: [] },
  { name: '5-1 화산 (대신 그림)', seed: 51, screen: [352, 2], chars: 'hero:40,rian:40,fin:40,orvin:40,sena:40', deck: 'rian,hero,fin,orvin', cleared: 410, level: 60, speed: 3, fspec: [51, 4000, 'slow'], acts: [] },
  { name: '2-5 높은 등급 (컷인과 빛)', seed: 25, screen: [352, 2], chars: 'hero:20,kiki:20,mira:20,mora:20,aila:20', deck: 'kiki,mira,mora,aila', cleared: 204, level: 30, fspec: [25, 4800, 'even'], acts: [] },
  { name: '2-3 다른 공격 (쇠스랑·도끼·창·방울)', seed: 26, screen: [352, 2.625], chars: 'hero:12,teo:12,dor:12,karl:12,hana:12', deck: 'teo,dor,karl,hana', cleared: 202, level: 24, speed: 2, fspec: [26, 3600, 'jitter'], acts: [] },
];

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
  PIX.length = 0; for (const k in pixSeen) delete pixSeen[k];
  const runs = CASES.map(runCase);
  await renderPix();
  const pixFile = path.join(outDir, 'u4d2_pixels.json');
  fs.writeFileSync(pixFile, JSON.stringify({ note: 'Tools/golden/make_u4d2.js: 바닥 층만 Chromium의 캔버스에 다시 그린 것 (판 좌표 2배, 검은 바탕, (x0, y0)부터 w × h, 8 × 8 화소의 평균 RGB). 손으로 고치지 않는다.', samples: PIX }) + '\n');
  console.log(path.relative(repo, pixFile) + ': ' + PIX.map(function (x) { return x.kind; }).join(', ') + ', ' + fs.statSync(pixFile).size + '바이트');
  const golden = {
    shadow: shadowRows(),
    note: 'Tools/golden/make_u4d2.js가 HTML 빌드의 game.js(던전 장면의 함수들)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/game.js'), srcInfo('js/fx_status.js'), srcInfo('js/rules.js'), srcInfo('js/dungeon_core.js'), srcInfo('index.html')],
    col: COL, measure: measured, runs: runs
  };
  const file = path.join(outDir, 'u4d2_scene.json');
  fs.writeFileSync(file, JSON.stringify(golden) + '\n');
  let ev = 0, fr = 0; for (const r of runs) { ev += r.out.log.length; fr += r.out.framesRun; }
  console.log(path.relative(repo, file) + ': 판 ' + runs.length + ', 프레임 ' + fr + ', 일 ' + ev + ', ' + fs.statSync(file).size + '바이트');
  for (const r of runs) console.log('  ' + r.name + ': 프레임 ' + r.out.framesRun + ', 끝 ' + r.out.phase + ', sprK ' + r.geo.sprK + (r.geo.sprSmooth ? ' (smooth)' : '') + ', 캔버스 ' + r.geo.canvasW + ' ' + JSON.stringify(r.out.log.filter(function (e) { return e[1] === 'pop' || e[1] === 'phase'; }).map(function (e) { return e[0] + ':' + e[2] + (e[1] === 'pop' ? '/' + e[2] : ''); })));
})().catch(function (e) { console.error(e); process.exit(1); });
