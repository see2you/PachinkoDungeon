#!/usr/bin/env node
/* U4-b(로비 뼈대)의 기준 결과 파일을 만든다. HTML 빌드를 브라우저(Chromium, Playwright)로 실제로 켜서 로비에 보이는 글을 읽는다.

   쓰는 법 (저장소 맨 위에서. make_u3a.js를 먼저 돌려 u3a_save.json이 있어야 한다. node에서 require('playwright')가 되어야 한다):
     node Tools/golden/make_u4b.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u4b_lobby.json
     fixed   JS의 (x).toFixed(1)과 toFixed(0) (로비의 레벨 막대 폭 (ratio * 100).toFixed(1)). [수의 비트, toFixed(1), toFixed(0)]
     tile    게임의 표(cfg_view.tile)와 로비 덱 무대의 셈 (game.js의 tileOf, drawLobbyStage의 k와 B): 칸 폭 cssW마다 아홉 타일의 x, y, cx, cy
     toasts  로비의 버튼이 띄우는 글 (game.js에 그대로 있는지 확인한 것)
     lobby   저장 글 하나마다 HTML 로비에 보이는 것 (모여라_용자들_샘플.html을 390 × 760으로 켜고 브라우저 저장소에 저장 글을 넣어 둠):
               재화 줄(골드, 경험치, 상자, 뽑기권의 글과 좁은 글자 'tight'), 계정 레벨(Lv, 막대 폭, 경험치 글), 덱 전투력 줄(전투력, 권장, 띠),
               메뉴의 표시(캐릭터, 뽑기, 인벤토리), 큰 버튼(글 둘과 class), 핀볼 버튼(글 둘과 흐림), 연속 진행(글, 표식, 켜짐), 소리, 배속, 기록 버튼, 덱(자리 차례)
             저장 글: u3a_save.json의 v0 판에서 읽히는 저장(바탕 글) + 그것을 고친 것(연속 진행, 소리, 배속, 구슬 0, 큰 수, 상자, 새로 얻음, 모두 깸 등) + 저장 없음.
             고친 것은 갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다.
   샘플 html은 index.html과 js/*.js를 한 파일로 묶은 것이다 (tools/build_single.py). 옮긴 game.js의 줄이 샘플에도 그대로 있는지 본다. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
const samplePath = path.join(build, '모여라_용자들_샘플.html');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'rules.js')) || !fs.existsSync(samplePath)) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/rules.js와 모여라_용자들_샘플.html이 있는 곳).');
  process.exit(1);
}
const { chromium } = require('playwright');
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const R = require(path.join(build, 'js', 'rules.js'));
const loadTables = require(path.join(build, 'tools', 'build_data.js')).loadTables;
function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }

/* 옮긴 줄 (game.js와 샘플 둘 다에 있어야 한다) */
const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8'), sample = fs.readFileSync(samplePath, 'utf8');
const LINES = [
  "$('acctBar').style.width = (lv.ratio * 100).toFixed(1) + '%';",
  "$('acctTxt').textContent = fmtS(lv.cur) + ' / ' + fmtS(lv.need);",
  "$('menuCharsBadge').textContent = newN ? '새로 얻음 ' + newN : enhN ? '강화 ' + enhN : '';",
  "$('menuGachaBadge').textContent = tk > 0 ? fmtS(tk) : ''; $('menuGachaBadge').classList.toggle('dot', tk > 0);",
  "$('menuInvBadge').textContent = save.cur.box > 0 ? '상자 ' + fmtS(save.cur.box) : '';",
  "if (phase === 'lobby') { label = auto && !done ? '연속 출격' : '출격'; sub = done ? '모두 깸' : nextLabel + (auto ? ' ▶▶' : ''); if (done) cls = 'wait'; else if (auto) cls = 'auto'; }",
  "$('fire').className = 'fire' + (cls ? ' ' + cls : '') + (label.length > 3 ? ' long' : '');",
  "if (phase === 'lobby') { $('sideSmall').textContent = '핀볼'; $('sideTxt').textContent = fmtS(save.cur.ball); b.classList.toggle('dim', save.cur.ball <= 0);",
  "$('autoTxt').textContent = on ? '연속 진행 중' : '연속 진행'; $('autoMark').textContent = on ? '✓' : '○';",
  "$('soundBtn').textContent = state.sound ? '소리' : '무음';",
  "$('speedBtn').textContent = state.speed + '배속';",
  "const txt = fmtS(cur), out = $(h[1]); out.textContent = txt; out.classList.toggle('tight', txt.length >= 6);",
  "function tileOf(B, r, c, rows) { const x = B.x0 + c * B.w + (rows - 1 - r) * B.sh, y = B.y0 + r * B.h; return { x: x, y: y, cx: x + B.w / 2 - B.sh / 2, cy: y + B.h / 2 }; }",
  "const cssH = Math.round(L.stage_h || L.H) + 54;",
  "const k = Math.min(cssW / L.W, cssH / L.H);",
  "const B = { x0: (cssW - L.W * k) / 2 / k + L.x0, y0: L.y0, w: L.w, h: L.h, sh: L.sh };",
  "const TILE = { lobby: (VIEW.tile && VIEW.tile.lobby) || { W: 366, H: 300, x0: 28, y0: 150, w: 95, h: 38, sh: 25, key: 142, stage_h: 176 }, seats: (VIEW.tile && VIEW.tile.seats) || [[2, 2], [0, 2], [2, 0], [0, 0]] };",
  "if (save.cur.ball <= 0) { toast('던전에서 구슬을 벌어 오자'); return; }",
  "if (!c.ok) { toast(c.reason === 'all_clear' ? '모든 스테이지를 깼습니다.' : '다음 스테이지가 아직 열리지 않았습니다.'); return; }",
  "toast(on ? '연속 진행을 켰습니다. 클리어하면 다음 스테이지로 이어 갑니다.' : (phase === 'dungeon' && run && run.phase !== 'done' ? '연속 진행을 껐습니다. 이 던전까지만 합니다.' : '연속 진행을 껐습니다.'));",
  "$('benchBtn').hidden = !TEST;",
];
for (const line of LINES) {
  if (gameJs.indexOf(line) < 0) { console.error('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + line); process.exit(1); }
  if (sample.indexOf(line) < 0) { console.error('샘플 html에 이 줄이 없다 (샘플을 다시 만든다: python3 tools/build_single.py): ' + line); process.exit(1); }
}
if (sample.indexOf(fs.readFileSync(path.join(build, 'js', 'rules.js'), 'utf8').slice(0, 2000)) < 0) { console.error('샘플 html의 rules.js가 js/rules.js와 다르다'); process.exit(1); }

/* ───── toFixed ───── */
const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u32 = new Uint32Array(buf);
function bits(x) { f64[0] = x; return ('00000000' + u32[1].toString(16)).slice(-8) + ('00000000' + u32[0].toString(16)).slice(-8); }
const fixedNums = [0, -0, 0.05, 0.15, 0.25, 0.35, 0.45, 0.95, 1.005, 1.05, 2.5, 99.95, 99.99, 100, 12.345, 0.04999999999999999, 1e-7, 123456.75, 1e20, 1e21, 5e-324, NaN, Infinity, -Infinity, -1.25, -0.05];
const fr = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand(777);
for (let i = 0; i < 3000; i++) { const r = fr(); fixedNums.push(r * 100); fixedNums.push(Math.round(r * 2000) / 20 + (fr() < 0.5 ? 0 : 1e-12)); }
const fixed = fixedNums.map(function (x) { return [bits(x), x.toFixed(1), x.toFixed(0)]; });

/* ───── 덱 무대의 셈 ───── */
const tables = loadTables(), db = R.createDb(JSON.parse(JSON.stringify(tables)));
const VIEW = db.view;
const TILE = { lobby: (VIEW.tile && VIEW.tile.lobby) || { W: 366, H: 300, x0: 28, y0: 150, w: 95, h: 38, sh: 25, key: 142, stage_h: 176 }, seats: (VIEW.tile && VIEW.tile.seats) || [[2, 2], [0, 2], [2, 0], [0, 0]] };
function tileOf(B, r, c, rows) { const x = B.x0 + c * B.w + (rows - 1 - r) * B.sh, y = B.y0 + r * B.h; return { x: x, y: y, cx: x + B.w / 2 - B.sh / 2, cy: y + B.h / 2 }; }
const tile = { lobby: TILE.lobby, seats: TILE.seats, cases: [] };
for (const boxW of [366, 328, 340, 320, 390, 200, 500, 333.5]) {
  const cssW = Math.max(200, Math.min(420, boxW - 12)), L = TILE.lobby;
  const cssH = Math.round(L.stage_h || L.H) + 54;
  const k = Math.min(cssW / L.W, cssH / L.H);
  const B = { x0: (cssW - L.W * k) / 2 / k + L.x0, y0: L.y0, w: L.w, h: L.h, sh: L.sh };
  const tiles = [];
  for (let r = 0; r < 3; r++) for (let c = 0; c < 3; c++) { const p = tileOf(B, r, c, 3); tiles.push([bits(p.x), bits(p.y), bits(p.cx), bits(p.cy)]); }
  tile.cases.push({ boxW: boxW, cssW: cssW, cssH: cssH, k: bits(k), x0: bits(B.x0), tiles: tiles });
}

/* ───── 저장 글 ───── */
function patchBack(a, p, from) { return a.slice(0, p[from]) + p[from + 2] + a.slice(a.length - p[from + 1]); }
const u3a = JSON.parse(fs.readFileSync(path.join(outDir, 'u3a_save.json'), 'utf8'));
const cases = [{ label: '저장 없음', raw: null }];
const baseIdx = [];
u3a.cases.forEach(function (c) { if (c.t === 'v0' && c.rawP && c.rawP[3] === '' && c.rawP[1] + c.rawP[2] === u3a.bases[c.rawP[0]].length && c.jsonP && baseIdx.indexOf(c.rawP[0]) < 0) baseIdx.push(c.rawP[0]); });
for (const bi of baseIdx) cases.push({ label: '바탕 ' + bi, raw: u3a.bases[bi] });
const lastStage = db.stageRows[db.stageRows.length - 1][0], midStage = db.stageRows[37][0];
function edit(bi, label, fn) { const s = JSON.parse(u3a.bases[bi]); fn(s); cases.push({ label: label, raw: JSON.stringify(s) }); }
const b0 = baseIdx[0], b1 = baseIdx[baseIdx.length - 1];
edit(b0, '연속 진행 켬', function (s) { s.set.auto_advance = 1; });
edit(b1, '연속 진행 켬, 소리 끔, 3배속', function (s) { s.set.auto_advance = 1; s.set.sound = false; s.set.speed = 3; });
edit(b0, '2배속, 구슬 0', function (s) { s.set.speed = 2; s.cur.ball = 0; });
edit(b1, '큰 수', function (s) { s.cur.gold = 12345678901; s.cur.exp = 98765432109876; s.cur.ticket = 123456.7; s.cur.ball = 99999.5; });
edit(b0, '뽑기권 0, 상자 0', function (s) { s.cur.ticket = 0.5; s.cur.box = 0; s.inv.boxes = {}; });
edit(b1, '새로 얻음', function (s) { s.new_chars = {}; Object.keys(s.chars).slice(0, 3).forEach(function (id) { s.new_chars[id] = 1; }); });
edit(b0, '모두 깸', function (s) { s.stage.clear_id = lastStage; });
edit(b1, '모두 깸, 연속 진행 켬', function (s) { s.stage.clear_id = lastStage; s.set.auto_advance = 1; });
edit(b0, '가운데 스테이지', function (s) { s.stage.clear_id = midStage; s.cur.ball = 1; });
edit(b1, '덱 한 명', function (s) { s.deck = s.deck.slice(0, 1); s.deck_manual = true; });
edit(b1, '덱 둘, 강화할 수 있음', function (s) { s.deck = s.deck.slice(0, 2); s.deck_manual = true; s.cur.gold = 1e9; Object.keys(s.chars).forEach(function (id) { s.chars[id].dupe = 5; }); });
edit(b0, '경험치 많음', function (s) { s.cur.exp = 3456789; });
edit(b1, '강화할 수 있음 (새로 얻음 없음)', function (s) { s.new_chars = {}; s.cur.gold = 1e9; Object.keys(s.chars).forEach(function (id) { s.chars[id].dupe = 5; }); });
edit(b0, '표시 없음', function (s) { s.new_chars = {}; s.cur.gold = 0; s.cur.ticket = 0; s.cur.box = 0; s.inv.boxes = {}; });

/* ───── 브라우저로 로비를 읽는다 ───── */
async function readLobby(browser, raw) {
  const ctx = await browser.newContext({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 1, reducedMotion: 'reduce' });
  await ctx.addInitScript(function (r) { try { localStorage.clear(); if (r !== null) localStorage.setItem('pd.save', r); } catch (e) { } }, raw);
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', function (e) { errors.push(e.message); });
  await page.goto('file://' + samplePath);
  await page.waitForFunction(function () { return window.PD_test && window.PD_test.peek().phase === 'lobby' && document.getElementById('wGold').textContent !== ''; }, null, { timeout: 30000 });
  await page.waitForTimeout(400);
  const out = await page.evaluate(function () {
    const $ = function (id) { return document.getElementById(id); }, T = function (id) { return $(id).textContent; }, C = function (id, c) { return $(id).classList.contains(c) ? 1 : 0; };
    const cp = $('lobbyCp'), cpb = cp.querySelectorAll('.cp b'), band = cp.querySelector('.band');
    return {
      gold: T('wGold'), exp: T('wExp'), box: T('wBox'), ticket: T('wTicket'),
      tight: [C('wGold', 'tight'), C('wExp', 'tight'), C('wBox', 'tight'), C('wTicket', 'tight')],
      lv: T('acctLv'), bar: $('acctBar').style.width, lvTxt: T('acctTxt'),
      cp: cpb[0] ? cpb[0].textContent : null, rec: cpb[1] ? cpb[1].textContent : null, bandId: band ? band.className.replace('band', '').trim() : null, bandName: band ? band.textContent : null,
      chars: T('menuCharsBadge'), gacha: T('menuGachaBadge'), gachaDot: C('menuGachaBadge', 'dot'), inv: T('menuInvBadge'),
      fireLabel: T('fireLabel'), fireSub: T('fireSub'), fireClass: $('fire').className,
      sideSmall: T('sideSmall'), sideTxt: T('sideTxt'), sideDim: C('sideBtn', 'dim'),
      autoTxt: T('autoTxt'), autoMark: T('autoMark'), autoOn: C('autoBtn', 'on'),
      sound: T('soundBtn'), speed: T('speedBtn'), bench: $('benchBtn').hidden ? 0 : 1,
      deck: window.PD_test.peek().save.deck.slice()
    };
  });
  await ctx.close();
  if (errors.length) throw new Error('페이지 오류: ' + errors.join(' / '));
  return out;
}

(async function () {
  const browser = await chromium.launch();
  const golden = {
    note: 'Tools/golden/make_u4b.js가 HTML 빌드(모여라_용자들_샘플.html)를 Chromium으로 켜고 로비에 보이는 글을 읽어 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, chromium: browser.version(),
    src: [srcInfo('js/rules.js'), srcInfo('js/game.js'), srcInfo('index.html'), srcInfo('모여라_용자들_샘플.html')],
    fixed: fixed, tile: tile,
    toasts: { noBall: '던전에서 구슬을 벌어 오자', allClear: '모든 스테이지를 깼습니다.', locked: '다음 스테이지가 아직 열리지 않았습니다.',
      autoOn: '연속 진행을 켰습니다. 클리어하면 다음 스테이지로 이어 갑니다.', autoOff: '연속 진행을 껐습니다.' },
    lobby: []
  };
  for (const c of cases) {
    const out = await readLobby(browser, c.raw);
    golden.lobby.push({ label: c.label, raw: c.raw, out: out });
    process.stdout.write('.');
  }
  await browser.close();
  const file = path.join(outDir, 'u4b_lobby.json');
  fs.writeFileSync(file, JSON.stringify(golden) + '\n');
  console.log('\n' + path.relative(repo, file) + ': toFixed ' + fixed.length + '개, 덱 무대 ' + tile.cases.length + '판, 로비 ' + golden.lobby.length + '판, ' + fs.statSync(file).size + '바이트');
})().catch(function (e) { console.error(e); process.exit(1); });
