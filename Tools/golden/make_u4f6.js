#!/usr/bin/env node
/* U4-f6(끊긴 버튼 잇기)의 기준 결과를 만든다. HTML 빌드의 game.js에서 정산의 "상자 열기"에 쓰는 함수를 글 그대로 잘라 node로 돌린다.

   쓰는 법 (저장소 맨 위에서. make_u3a.js를 먼저 돌려 u3a_save.json이 있어야 한다. node에서 require('playwright')가 되어야 한다):
     node Tools/golden/make_u4f6.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u4f6_links.json
     lines  옮긴 줄 (game.js·index.html에 그대로 있어야 한다. 바뀌면 멈춘다): 정산의 [상자 열기]·[뽑기], 던전 종료의 "덱을 키워 보자", 미션의 "가기"
     msGo   미션의 종류마다 "가기"가 가는 화면 (game.js MS_GO)
     runs   판마다 { label, start(불러온 저장 글), steps: [{ a: 누른 것, ...인자, out: 누른 뒤 보이는 것 }], end(끝 저장에서 cc를 null로 둔 것) }
            누름: resOpen(정산의 [상자 열기] → openBoxPicker), row(팝업의 줄 버튼 bx·n: closePop(); openBox(bx, n). 꺼진 버튼은 아무 일도 없다),
                  popBtn(팝업 아래 버튼 label: 닫기, 모두 열기 → openBox('all', 'all'), 확인)
            상자를 열 때 Math.random을 씨앗 있는 난수(sim_dungeon.js makeRand = 유니티 Lcg)로 바꾸고 그 씨앗(seed)을 적는다.
            out: pop(제목, 몸의 줄마다 글(textContent), 아이콘 수(canvas.ico), 버튼 [글, 큰 버튼, 꺼짐]), rows(상자 열기 팝업의 줄: class, 이름, 수, 버튼 'bx|n|글|꺼짐'),
                 toast(한 줄 알림), dom(정산의 resOpen에 쓴 것: hidden, text), save(저장 글에서 cc를 null로 둔 것의 sha256 앞 16자),
                 cc(미션의 진행 cc.ms.prog와 업적의 수: 연 상자 ach_box_open, 영웅 이상 ach_equip_epic)
   playBoxFx(연출)는 바로 끝나는 가짜, openPop·closePop·toast는 적는 가짜. 팝업의 몸은 Chromium에 넣어 줄마다 글을 읽는다. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js가 있는 곳).'); process.exit(1); }
const { chromium } = require('playwright');
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const Rules = require(path.join(build, 'js', 'rules.js'));
const Content = require(path.join(build, 'js', 'content.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const gameSrc = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
const indexHtml = fs.readFileSync(path.join(build, 'index.html'), 'utf8');
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }

// make_u4f.js와 같다: 글자열, 주석, 정규식 안의 괄호는 세지 않고 짝이 맞는 '}'까지 자른다.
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
    if (ch === '/' && /[(,=:[!&|?{};]/.test(prevSig)) {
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
  const m = new RegExp('\\n  function ' + name + '\\(').exec(gameSrc);
  if (!m) throw new Error('game.js에 function ' + name + '이 없다');
  const start = m.index + 1, open = gameSrc.indexOf('{', start);
  return gameSrc.slice(start, matchBrace(gameSrc, open) + 1);
}
function lineText(head) {
  const at = gameSrc.indexOf('\n  ' + head);
  if (at < 0) throw new Error('game.js에 ' + head + '가 없다');
  return gameSrc.slice(at + 1, gameSrc.indexOf('\n', at + 1));
}

/* 옮긴 줄 (바뀌면 유니티 쪽을 다시 본다: PinballScreen·MetaSession.OpenBoxPicker·PickBox, DungeonScreen.OnPhase, LobbyContent.Go, LobbyActions.ToMeta) */
const LINES = [
  "$('resOpen').addEventListener('click', function () { tap(); openBoxPicker(); });",
  "$('popBody').querySelectorAll('[data-open]').forEach(function (b) { b.addEventListener('click', function () { closePop(); openBox(b.dataset.open, b.dataset.n); }); });",
  "openPop('상자 열기', html, [{ label: '닫기' }, { label: '모두 열기', main: save.cur.box > 0, fn: function () { openBox('all', 'all'); } }]);",
  "playBoxFx(r).then(function () { showBoxResult(r); if (phase === 'inv') renderInv(); else if (phase === 'result') $('resOpen').hidden = save.cur.box <= 0, $('resOpen').textContent = '상자 열기 (' + fmtS(save.cur.box) + ')'; });",
  "$('resGacha').hidden = !stuck && save.cur.ticket < 1;",
  "tap(); if (b.dataset.go === 'codex') openCodex(); else setPhase(b.dataset.go);",
  "$('popBody').querySelectorAll('[data-grow]').forEach(function (el) { el.addEventListener('click', function () { closePop(); tap(); run = null; setPhase(el.dataset.grow); }); });",
  "body2.querySelectorAll('[data-go2]').forEach(function (b) { b.addEventListener('click', function () { closePop(); tap(); const g = b.dataset.go2; if (g === 'pinball') goPinball(); else setPhase(g); }); });",
  "if (p === 'inv' && phase !== 'inv') invBack = phase || 'lobby';",
];
for (const line of LINES) if (gameSrc.indexOf(line) < 0) { console.error('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + line); process.exit(1); }
const INDEX_LINES = ['<button class="btn main" id="resGacha" type="button" data-go="gacha" hidden>뽑기</button>', '<button class="btn" id="resOpen" type="button" hidden>상자 열기</button>'];
for (const line of INDEX_LINES) if (indexHtml.indexOf(line) < 0) { console.error('index.html에 이 줄이 없다 (HTML이 바뀌었다): ' + line); process.exit(1); }
const MS_GO = new Function('return (function () { ' + lineText('const MS_GO = ') + ' return MS_GO; })();')();

/* ───── 잘라 온 함수를 돌리는 틀 ───── */
const src = [lineText('const esc = '), fnText('boxName'), fnText('showBoxResult'), fnText('openBox'), lineText('let boxBusy = false;'), fnText('openBoxPicker')].join('\n');

function harness(env) {
  const prelude = `'use strict';
  const { Rules, Content, DB, __env } = deps;
  const fmtS = Rules.fmtNum, PART_NAME = __env.partName, $ = __env.$;
  let save = __env.save, phase = 'result';
  function icoHtml(kind) { return '<canvas class="ico" data-ico="' + kind + '" width="48" height="48" aria-hidden="true"></canvas>'; }
  function eqSvg(part, id) { return '<svg class="ico eqsvg" viewBox="0 0 48 48" aria-hidden="true"></svg>'; }
  function chord() {} function tap() {} function flushSave() {} function renderInv() {}
  function playBoxFx(r) { return Promise.resolve(); }
  function toast(m) { __env.toast(m); }
  function openPop(title, html, buttons) { __env.openPop(title, html, buttons); }
  function closePop() { __env.closePop(); }
  `;
  return new Function('deps', prelude + src + '\n  return { openBoxPicker: openBoxPicker };')(env);
}

function saveNoCc(save) { const c = JSON.parse(JSON.stringify(save)); if ('cc' in c) c.cc = null; return JSON.stringify(c); }
function ccCount(save) {
  const cc = save.cc, o = {};
  if (cc && cc.ms && cc.ms.prog) o.prog = cc.ms.prog;
  if (cc && cc.ach_cnt) { const a = {}; if (cc.ach_cnt.ach_box_open !== undefined) a.box = cc.ach_cnt.ach_box_open; if (cc.ach_cnt.ach_equip_epic !== undefined) a.epic = cc.ach_cnt.ach_equip_epic; o.ach = a; }
  return JSON.stringify(o);
}

// 팝업 몸 안의 [data-open] 버튼 (openBoxPicker가 querySelectorAll로 잇는다)
function openButtons(html) {
  const out = [], re = /<button type="button" class="mini" data-open="([a-z_]+)" data-n="([a-z0-9]+)"( disabled)?>([^<]*)<\/button>/g;
  let m;
  while ((m = re.exec(html))) out.push({ dataset: { open: m[1], n: m[2] }, disabled: !!m[3], label: m[4], fn: null, addEventListener: function (k, f) { this.fn = f; } });
  return out;
}

async function runCase(c, page) {
  const DB = Rules.createDb(JSON.parse(JSON.stringify(tables)));
  const save = Rules.loadSave(DB, JSON.stringify(c.save));
  if (!save) throw new Error(c.label + ': 저장을 읽지 못했다');
  if (c.mission) { Content.norm(DB, save, Date.UTC(2026, 10, 30, 3)); Object.assign(save.cc.ms, JSON.parse(JSON.stringify(c.mission))); }
  const start = JSON.stringify(save);
  let pop = null, toastMsg = null, dom = [], body = [];
  const els = {
    popBody: { querySelectorAll: function (sel) { if (sel !== '[data-open]') throw new Error(sel); return body; } },
    resOpen: {}
  };
  Object.defineProperty(els.resOpen, 'hidden', { set: function (v) { dom.push(['hidden', 'resOpen', v ? 1 : 0]); } });
  Object.defineProperty(els.resOpen, 'textContent', { set: function (v) { dom.push(['text', 'resOpen', String(v)]); } });
  const env = {
    Rules: Rules, Content: Content, DB: DB,
    __env: {
      save: save, partName: (tables.equip.value && tables.equip.value.part_name) || { helm: '투구', armor: '갑옷', boots: '신발', weapon: '무기' },
      $: function (id) { if (!els[id]) throw new Error('모르는 요소 ' + id); return els[id]; },
      toast: function (m) { toastMsg = m; },
      openPop: function (title, html, buttons) { pop = { title: title, html: html, buttons: buttons }; body = openButtons(html); },
      closePop: function () { pop = null; body = []; }
    }
  };
  const G = harness(env);
  const steps = [];
  const pick = makeRand(c.pickSeed);
  const realRandom = Math.random;
  let seedN = c.pickSeed * 1000;
  for (let k = 0; k < c.steps; k++) {
    let st;
    if (!pop) {
      if (!(save.cur.box > 0)) break;                         // [상자 열기]는 상자가 있을 때만 보인다
      st = { a: 'resOpen' };
    } else if (pop.title === '상자 열기') {
      const enabled = body.filter(function (b) { return !b.disabled; }), off = body.filter(function (b) { return b.disabled; });
      const r = pick();
      if (c.allAt !== undefined && k >= c.allAt) st = { a: 'popBtn', label: '모두 열기', seed: ++seedN };   // 판의 끝: 남은 상자를 모두
      else if (r < 0.06) st = { a: 'popBtn', label: '닫기' };
      else if (r < 0.1 && k > c.steps * 0.6) st = { a: 'popBtn', label: '모두 열기', seed: ++seedN };   // 모두 열기는 판의 끝 쪽에서
      else if (r < 0.2 && off.length) { const b = off[Math.floor(pick() * off.length)]; st = { a: 'row', bx: b.dataset.open, n: b.dataset.n }; }
      else {
        const r2 = pick(), want = r2 < 0.62 ? '1' : r2 < 0.95 ? String(DB.invCfg.box_open_bulk || 10) : 'all';   // 한 개를 자주, 전부는 가끔
        const same = enabled.filter(function (b) { return b.dataset.n === want; }), from = same.length ? same : enabled;
        const b = from[Math.floor(pick() * from.length)]; st = { a: 'row', bx: b.dataset.open, n: b.dataset.n, seed: ++seedN };
      }
    } else st = { a: 'popBtn', label: pop.buttons[0].label };   // 상자 결과: 확인
    toastMsg = null; dom = [];
    if (st.seed) Math.random = makeRand(st.seed);
    try {
      if (st.a === 'resOpen') G.openBoxPicker();
      else if (st.a === 'row') { const b = body.filter(function (x) { return x.dataset.open === st.bx && x.dataset.n === st.n; })[0]; if (!b) throw new Error('버튼이 없다'); if (!b.disabled) b.fn(); }
      else {
        const b = pop.buttons.filter(function (x) { return x.label === st.label; })[0];
        if (!b.disabled) { env.__env.closePop(); if (b.fn) b.fn(); }
      }
      await new Promise(function (res) { setImmediate(res); });   // playBoxFx(r).then(...)
    } finally { Math.random = realRandom; }
    st.out = { pop: pop ? { title: pop.title, html: pop.html, btns: pop.buttons.map(function (b) { return [b.label, !!b.main, !!b.disabled]; }) } : null,
      rows: pop && pop.title === '상자 열기' ? pop.html : null,
      toast: toastMsg, dom: dom, save: sha256(saveNoCc(save)).slice(0, 16), cc: ccCount(save) };
    steps.push(st);
  }
  // 팝업의 몸을 Chromium으로 읽는다 (줄마다 textContent, canvas.ico 수, 상자 열기의 줄)
  for (const st of steps) {
    const o = st.out;
    if (!o.pop) continue;
    const read = await page.evaluate(function (html) {
      const b = document.getElementById('b'); b.innerHTML = html;
      return { lines: Array.prototype.map.call(b.children, function (p) { return p.textContent; }), ico: b.querySelectorAll('canvas.ico').length,
        rows: Array.prototype.map.call(b.querySelectorAll('.boxrow'), function (r) {
          return { cls: r.className, name: r.querySelector('.bname b').textContent, n: r.querySelector('.bname small').textContent,
            btns: Array.prototype.map.call(r.querySelectorAll('[data-open]'), function (x) { return x.dataset.open + '|' + x.dataset.n + '|' + x.textContent + '|' + x.disabled; }) };
        }) };
    }, o.pop.html);
    o.pop = { title: o.pop.title, lines: read.lines, ico: read.ico, btns: o.pop.btns };
    o.rows = o.rows ? read.rows : null;
  }
  return { label: c.label, start: start, steps: steps, end: saveNoCc(save) };
}

/* ───── 판 ───── */
const u3a = JSON.parse(fs.readFileSync(path.join(outDir, 'u3a_save.json'), 'utf8'));
function base(i) { return JSON.parse(u3a.bases[i]); }
function boxes(s, h, a, b, w) { s.inv.boxes = { box_helm: h, box_armor: a, box_boots: b, box_weapon: w }; s.cur.box = h + a + b + w; return s; }
const cases = [
  { label: '바탕 1 (상자 43)', pickSeed: 11, steps: 60, allAt: 30, save: base(1) },
  { label: '바탕 2, 자동 판매 희귀 이하', pickSeed: 12, steps: 50, save: base(2) },
  { label: '바탕 5, 상자 둘 (꺼진 줄)', pickSeed: 13, steps: 30, save: base(5) },
  { label: '투구만 120', pickSeed: 14, steps: 60, allAt: 52, save: boxes(base(4), 120, 0, 0, 0) },
  { label: '바탕 3, 자동 판매 전설 이하', pickSeed: 15, steps: 50, save: (function () { const s = base(3); s.inv.auto_sell = 5; return s; })() },
  { label: '바탕 13 (장비 없음)', pickSeed: 16, steps: 40, allAt: 18, save: base(13) },
  { label: '바탕 0, 잠금', pickSeed: 17, steps: 40, save: (function () { const s = base(0); Object.keys(s.inv.stacks).forEach(function (id, i) { if (i % 2 === 0) s.inv.stacks[id].lock = 1; }); s.inv.auto_sell = 4; return s; })() },
  { label: '하나씩 넷', pickSeed: 18, steps: 30, save: boxes(base(6), 1, 1, 1, 1) },
  // 미션이 걸려 있다: 상자 열기(일일 3, 주간 100)를 센다. 일일 다섯이 다 차면 주간의 '일일 미션 모두'도 오른다 (Content.bump)
  { label: '바탕 9, 미션 진행 중', pickSeed: 19, steps: 40, mission: { list_d: ['msd_login', 'msd_dungeon_run', 'msd_ball_shot', 'msd_enh', 'msd_box_open'], list_w: ['msw_daily_all', 'msw_box_open', 'msw_gacha'],
    prog: { msd_login: 1, msd_dungeon_run: 5, msd_ball_shot: 200, msd_enh: 3, msd_box_open: 0, msw_daily_all: 2, msw_box_open: 97, msw_gacha: 4 } }, save: base(9) },
];

(async function main() {
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<!doctype html><meta charset="utf-8"><div id="b"></div>');
  const runs = [];
  for (const c of cases) runs.push(await runCase(c, page));
  await browser.close();
  const out = {
    note: 'U4-f6 끊긴 버튼 잇기: 정산의 [상자 열기](openBoxPicker → openBox → showBoxResult, resOpen 다시 쓰기)와 갈 곳 (Tools/golden/make_u4f6.js)',
    src: [srcInfo('js/game.js'), srcInfo('js/rules.js'), srcInfo('js/content.js'), srcInfo('index.html')],
    lines: LINES, indexLines: INDEX_LINES, msGo: MS_GO, runs: runs
  };
  fs.writeFileSync(path.join(outDir, 'u4f6_links.json'), JSON.stringify(out, null, 1) + '\n');
  let n = 0; for (const r of runs) n += r.steps.length;
  console.log('u4f6_links.json: ' + runs.length + '판, 누름 ' + n + '번');
  const acts = {}; for (const r of runs) for (const s of r.steps) { const k = s.a + (s.a === 'popBtn' ? ':' + s.label : s.a === 'row' && !s.seed ? ':꺼짐' : ''); acts[k] = (acts[k] || 0) + 1; }
  console.log(JSON.stringify(acts));
})().catch(function (e) { console.error(e); process.exit(1); });
