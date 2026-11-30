#!/usr/bin/env node
/* U4-f1(정산 화면)의 기준 결과를 만든다. HTML 빌드의 game.js에서 toResult()와 그 도우미를 글 그대로 잘라 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4f.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u4f_result.json

   무엇을 돌리나: toResult(정산: 쏜 구슬, 구슬의 값, 번 것 넷과 남은 구슬, 받은 상자의 종류, 상자 열기, 첫 클리어 줄(한 판·연속 진행), 계정 레벨과 막대의 움직임,
   덱을 키우는 길의 한 줄, 뽑기 버튼, 보일 것이 없으면 로비로)와 firstLine, chainFirstLine, mtxt, renderMain(정산의 큰 버튼과 왼쪽 버튼).
   판(sim, 줄 선 구슬)은 빈 것. 핀볼에 들어올 때의 재화(pinInfo)와 방금 끝난 던전(lastRun), 연속 진행(chain)은 판마다 정한다.
   DOM은 바꾼 것을 적는 가짜, requestAnimationFrame은 16ms 뒤, setTimeout은 그 시간 뒤에 부르는 가짜 시계. 아이콘은 {ico:이름}. */
'use strict';
const fs = require('fs');
const path = require('path');
const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const crypto = require('crypto');
const Rules = require(path.join(build, 'js', 'rules.js'));
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const gameSrc = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };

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


const src = [
  fnText('freshStats'), stmtText('const state = {'), lineText('const BURSTS = '),
  fnText('ballMult'), fnText('mtxt'), fnText('firstLine'), fnText('chainFirstLine'), fnText('toResult'),
  lineText('let mainShown = \'\', sideShown = \'\';'), fnText('renderMain')
].join('\n');

function makeDom(log) {
  const els = {};
  return function (id) {
    if (els[id]) return els[id];
    const cls = {};
    const el = {
      classList: { toggle: function (c, on) { on = on === undefined ? !cls[c] : !!on; if (!!cls[c] === on) return; cls[c] = on; log('cls', id, c, on ? 1 : 0); }, add: function (c) { el.classList.toggle(c, true); }, remove: function (c) { el.classList.toggle(c, false); } },
      setAttribute: function (k, v) { log('attr', id, k, v); },
      style: new Proxy({}, { set: function (t, k, v) { log('style', id, k, S(v)); t[k] = v; return true; } })
    };
    Object.defineProperty(el, 'textContent', { set: function (v) { log('text', id, S(v)); }, get: function () { return ''; } });
    Object.defineProperty(el, 'innerHTML', { set: function (v) { log('html', id, S(v)); }, get: function () { return ''; } });
    Object.defineProperty(el, 'className', { set: function (v) { log('class', id, S(v)); }, get: function () { return ''; } });
    Object.defineProperty(el, 'hidden', { set: function (v) { log('hidden', id, v ? 1 : 0); }, get: function () { return false; } });
    els[id] = el;
    return el;
  };
}

function harness(env) {
  const prelude = `'use strict';
  const { Rules, DB, __env } = deps;
  const CFG = DB.pinball, RCFG = DB.runCfg, fmtS = Rules.fmtNum, reduceMotion = false;
  const PART_NAME = __env.partName;
  const $ = __env.$, requestAnimationFrame = __env.raf, setTimeout = __env.timeout;
  let save = __env.save, lastRun = __env.lastRun, chain = __env.chain, pinInfo = __env.pinInfo, phase = 'pinball';
  let inFlight = 0, queue = [], batchN = 0, holdKey = null, settleAt = 0, feverLeft = __env.feverLeft;
  const sim = { clear: function () {} };
  function icoHtml(k) { return '{ico:' + k + '}'; }
  function chord() {} function flushSave() {} function touchSave() {} function paintIcons() {}
  function toLobby() { __env.log('lobby'); phase = 'lobby'; }
  function setPhase(p) { phase = p; mainShown = ''; sideShown = ''; __env.log('phase', p); }
  `;
  const tail = `
  return { toResult: toResult, renderMain: renderMain, get phase() { return phase; }, state: state };`;
  return new Function('deps', prelude + src + tail)(env);
}

function lvTotal(db, level) { return db.lvCum[level]; }
function runCase(c) {
  const t = JSON.parse(JSON.stringify(tables));
  const DB = Rules.createDb(t);
  const save = Rules.newSave(DB);
  const log = [];
  let now = 0;
  const L = function () { log.push([now].concat([].slice.call(arguments))); };
  // 핀볼에 들어올 때 (pinInfo)
  const b0 = c.before;
  save.cur.gold = b0.gold; save.cur.exp = b0.exp; save.cur.ticket = b0.ticket; save.cur.ball = b0.ball;
  for (const k of Rules.BOX_IDS) save.inv.boxes[k] = (b0.boxes && b0.boxes[k]) || 0;
  save.cur.box = Rules.BOX_IDS.reduce(function (a, k) { return a + save.inv.boxes[k]; }, 0);
  if (c.ballMult) save.ball_mult = c.ballMult;
  if (c.cleared !== undefined) save.stage.clear_id = c.cleared;
  if (c.fail) save.stage.fail_cnt = c.fail;
  if (c.auto) save.set.auto_advance = 1;
  if (c.boxFirst) save.flag.box_first = 1;
  const pinInfo = { before: { gold: save.cur.gold, exp: save.cur.exp, box: save.cur.box, ticket: save.cur.ticket, ball: save.cur.ball, boxes: Object.assign({}, save.inv.boxes) }, lv: Rules.levelInfo(DB, save.cur.exp) };
  // 핀볼에서 번 것 (판 규칙이 이미 넣은 것)
  const a = c.after;
  save.cur.gold += a.gold || 0; save.cur.exp += a.exp || 0; save.cur.ticket += a.ticket || 0; save.cur.ball = a.ball !== undefined ? a.ball : save.cur.ball;
  for (const k of Rules.BOX_IDS) { const n = (a.boxes && a.boxes[k]) || 0; save.inv.boxes[k] += n; save.cur.box += n; }
  const timers = [];
  const env = {
    Rules: Rules, DB: DB,
    __env: {
      save: save, lastRun: c.lastRun ? JSON.parse(JSON.stringify(c.lastRun)) : null, chain: c.chain ? JSON.parse(JSON.stringify(c.chain)) : null, pinInfo: pinInfo, feverLeft: c.feverLeft || 0,
      partName: (DB.equip && DB.equip.value && DB.equip.value.part_name) || (t.equip && t.equip.value && t.equip.value.part_name) || { helm: '투구', armor: '갑옷', boots: '신발', weapon: '무기' },
      $: makeDom(L), log: L,
      raf: function (f) { timers.push({ at: now + 16, f: f, seq: timers.length }); },
      timeout: function (f, ms) { timers.push({ at: now + (ms || 0), f: f, seq: timers.length }); }
    }
  };
  const G = harness(env);
  G.toResult();
  if (G.phase === 'result') G.renderMain();
  let guard = 0, seq = 0;
  while (timers.length && guard++ < 100) {
    timers.sort(function (x, y) { return x.at - y.at || x.seq - y.seq; });
    const tm = timers.shift();
    now = tm.at;
    tm.f();
  }
  return { name: c.name, case: c, out: { log: log, phase: G.phase, firstShown: env.__env.lastRun ? !!env.__env.lastRun.firstShown : null, settleShown: env.__env.chain ? !!env.__env.chain.settleShown : null,
    boxFirst: save.flag.box_first || 0, feverLeftSaved: save.fever_left } };
}
const db0 = Rules.createDb(JSON.parse(JSON.stringify(tables)));
const clearFirst = { first: true, rewards: { gold: 26160, box: 1, ticket: 0 } };
const CASES = [
  { name: '번 것 없음 → 로비', before: { gold: 100, exp: 0, ticket: 10, ball: 4 }, after: { ball: 0 } },
  { name: '골드와 경험치', before: { gold: 21930, exp: 40, ticket: 10, ball: 4 }, after: { gold: 250, exp: 30, ball: 0 } },
  { name: '골드만 (경험치 0)', before: { gold: 5, exp: 0, ticket: 0, ball: 12 }, after: { gold: 12345, ball: 3 }, ballMult: 1.37 },
  { name: '한 레벨 오름', before: { gold: 0, exp: lvTotal(db0, 2) - 5, ticket: 0, ball: 50 }, after: { gold: 900, exp: 40, ball: 0 } },
  { name: '여러 레벨 오름', before: { gold: 0, exp: 0, ticket: 1, ball: 500 }, after: { gold: 15000, exp: lvTotal(db0, 6) + 7, ball: 0 } },
  { name: '높은 레벨에서 오름 (10% 아래)', before: { gold: 0, exp: lvTotal(db0, 40) - 3, ticket: 0, ball: 9 }, after: { gold: 1, exp: 10, ball: 0 } },
  { name: '상자 처음 (빛남)', before: { gold: 0, exp: 0, ticket: 0, ball: 30 }, after: { gold: 300, ball: 0, boxes: { box_helm: 2, box_weapon: 1 } } },
  { name: '상자 두 번째', before: { gold: 0, exp: 0, ticket: 2, ball: 30, boxes: { box_armor: 3 } }, after: { gold: 300, ball: 0, boxes: { box_armor: 1, box_boots: 4 } }, boxFirst: 1 },
  { name: '첫 클리어 줄 (던전에서 못 봄)', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { ball: 0 }, cleared: 101,
    lastRun: { stage: '1-2', deck: ['hero'], cleared: 8, rooms: 8, clear: clearFirst, firstShown: false } },
  { name: '첫 클리어 줄 (이미 봄)', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 10, ball: 0 }, cleared: 101,
    lastRun: { stage: '1-2', deck: ['hero'], cleared: 8, rooms: 8, clear: clearFirst, firstShown: true } },
  { name: '연속 진행의 첫 클리어 합', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 10, ball: 0 }, cleared: 104, auto: 1,
    lastRun: { stage: '1-5', deck: ['hero', 'rian'], cleared: 8, rooms: 8, clear: clearFirst, firstShown: true }, chain: { runs: 4, firstN: 3, first: { gold: 81234, box: 3, ticket: 1 }, settleShown: false } },
  { name: '연속 진행 정산은 한 번', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 10, ball: 0 }, cleared: 104,
    lastRun: { stage: '1-5', deck: ['hero'], cleared: 8, rooms: 8, clear: clearFirst, firstShown: true }, chain: { runs: 4, firstN: 3, first: { gold: 81234, box: 3, ticket: 1 }, settleShown: true } },
  { name: '막힘: 덱을 키울 길, 뽑기권 0', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 10, ball: 0 }, cleared: 105, fail: 2 },
  { name: '뽑기권이 생김', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { ticket: 1, ball: 0 }, cleared: 3 },
  { name: '모두 깸', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 5, ball: 0 }, cleared: db0.stageRows[db0.stageRows.length - 1][0] },
  { name: '크게 오름 (10% 넘음)', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { exp: lvTotal(db0, 30) + 1, ball: 0 }, auto: 1 },
  { name: '10%를 조금 넘음', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { exp: lvTotal(db0, 11) + 3, ball: 0 } },
  { name: '연속 진행 한 판 (합이 아님)', before: { gold: 0, exp: 0, ticket: 0, ball: 5 }, after: { gold: 3, ball: 0 }, cleared: 101,
    lastRun: { stage: '1-2', deck: ['hero'], cleared: 8, rooms: 8, clear: clearFirst, firstShown: false }, chain: { runs: 1, firstN: 1, first: { gold: 26160, box: 1, ticket: 0 }, settleShown: false } },
  { name: '남은 구슬 (로비로)', before: { gold: 0, exp: 0, ticket: 0, ball: 120000 }, after: { gold: 1234567, exp: 2, ball: 118500 } }
];
const runs = CASES.map(runCase);
const golden = { note: 'Tools/golden/make_u4f.js가 HTML 빌드의 game.js(toResult, renderMain)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.', node: process.version,
  src: [srcInfo('js/game.js'), srcInfo('js/rules.js')], runs: runs };
const file = path.join(outDir, 'u4f_result.json');
fs.writeFileSync(file, JSON.stringify(golden, null, 1) + '\n');
console.log(path.relative(repo, file) + ': 판 ' + runs.length + ', ' + fs.statSync(file).size + '바이트');
for (const r of runs) console.log('  ' + r.name + ': ' + r.out.phase + ', 일 ' + r.out.log.length + ' ' + JSON.stringify(r.out.log.filter(function (e) { return e[1] === 'text' && (e[2] === 'resLvMsg' || e[2] === 'fireSub'); }).map(function (e) { return e[0] + ':' + e[3]; })));
