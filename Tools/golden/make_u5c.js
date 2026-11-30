#!/usr/bin/env node
/* U5-c1(도전 화면, 반복 던전과 끝없는 탑의 고르기 화면, 소탕)의 기준 결과를 만든다.
   HTML 빌드의 game.js에서 그 함수들을 글 그대로 잘라 node로 돌린다 (규칙은 js/content.js·rules.js 그대로).

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u5c.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u5c_challenge.json
     scenarios  판마다: tz, seed(Math.random), start, clear, acts: [일, 인자…], out: 그 일이 남긴 것들 + ' # ' + 저장의 지문
   남기는 것: DOM에 쓴 것(html|id|글, text|id|글, hidden|id|0·1, disabled|id|0·1), phase|화면, start|cx(JSON, 던전에 들어감), toast|글, flush,
     pop|…(받은 보상, make_u5b.js와 같은 꼴), close, 아이콘(text|ccIdleTxt …), 잭팟 띠(hidden|jpBand …), disabled(꺼진 단추를 누름)
   잘라 쓰는 것: hms, CUR_NAME, gotRows, rewardRows, popReward, refreshCc, renderChallenge, rdNow, openRd, renderRd, rdStart, renderTower, towerStart,
     bindContent(도전 카드·뒤로·파츠·단계·출격·소탕·모두 소탕·탑 도전의 단추), mmss, mtxt, jpShown, renderJackpot. eqSvg는 {eq:파츠}, sprUrl은 sprites/…, startRun은 남기기만. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const Rules = require(path.join(build, 'js', 'rules.js'));
const Content = require(path.join(build, 'js', 'content.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const gameSrc = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };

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

const src = [
  lineText('const hms = '), lineText('const CUR_NAME = '), fnText('gotRows'), fnText('rewardRows'), fnText('popReward'), fnText('refreshCc'),
  fnText('renderChallenge'), lineText('let rdNow = '), fnText('openRd'), fnText('renderRd'), fnText('rdStart'), fnText('renderTower'), fnText('towerStart'), fnText('bindContent'),
  lineText('const mmss = '), fnText('mtxt'), lineText('let jpShown = '), fnText('renderJackpot')
].join('\n');

function makeEnv(log) {
  const env = { pop: null, listeners: {}, tiersHtml: '' };
  const els = {};
  env.$ = function (id) {
    if (els[id]) return els[id];
    let disabled = false;
    const el = {
      classList: { toggle: function (c, on) { log('cls|' + id + '|' + c + '|' + (on ? 1 : 0)); }, add: function () {}, remove: function () {} },
      querySelector: function (sel) {
        if (sel === '.dot') { const d = {}; Object.defineProperty(d, 'hidden', { set: function (v) { log('dot|' + id + '|' + (v ? 1 : 0)); } }); return d; }
        return null;
      },
      addEventListener: function (t, fn) { env.listeners[id] = fn; }
    };
    Object.defineProperty(el, 'textContent', { set: function (v) { log('text|' + id + '|' + S(v)); } });
    Object.defineProperty(el, 'innerHTML', { set: function (v) { if (id === 'rdTiers') env.tiersHtml = S(v); log('html|' + id + '|' + S(v)); } });
    Object.defineProperty(el, 'hidden', { set: function (v) { log('hidden|' + id + '|' + (v ? 1 : 0)); } });
    Object.defineProperty(el, 'disabled', { set: function (v) { disabled = !!v; log('disabled|' + id + '|' + (v ? 1 : 0)); }, get: function () { return disabled; } });
    els[id] = el;
    return el;
  };
  return env;
}

function harness(env, db) {
  const prelude = `'use strict';
  const { Rules, Content, DB, __env } = deps;
  const fmtS = Rules.fmtNum, PART_NAME = (DB.tables.equip && DB.tables.equip.value && DB.tables.equip.value.part_name) || { helm: '투구', armor: '갑옷', boots: '신발', weapon: '무기' };
  const $ = __env.$, nowTs = function () { return __env.now; };
  const esc = function (s) { return String(s).replace(/[&<>"]/g, function (ch) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]; }); };
  let save = __env.save, phase = 'lobby', popOpen = false, chain = null, run = null;
  function icoHtml(kind) { return '<canvas class="ico" data-ico="' + kind + '" width="48" height="48" aria-hidden="true"></canvas>'; }
  function eqSvg(p) { return '{eq:' + p + '}'; }
  function sprUrl(file) { return 'sprites/' + file; }
  function openPop(title, bodyHtml, buttons, sticky, claimList) {
    popOpen = true;
    const p = { title: title, body: bodyHtml, btnEls: buttons.map(function (b) { return { disabled: !!b.disabled, main: !!b.main, label: b.label, fn: b.fn }; }), sticky: !!sticky, claimList: !!claimList };
    __env.pop = p; __env.logPop(p);
  }
  function closePop() { popOpen = false; __env.log('close'); }
  function toast(t) { __env.log('toast|' + t); }
  function flushSave() { __env.log('flush'); }
  function tap() {} function chord() {}
  function bindJackpot() {} function bindCodex() {}
  function openIdle() {} function openMission() {} function openAttend() {}
  function startRun(cx) { __env.log('start|' + JSON.stringify(cx)); }
  function setPhase(p) { phase = p; __env.log('phase|' + p); if (p === 'challenge') renderChallenge(); else if (p === 'rd') renderRd(); else if (p === 'tower') renderTower(); }
  function toLobby() { run = null; setPhase('lobby'); }
  function mainAction() { if (phase === 'rd' || phase === 'tower') { tap(); setPhase('challenge'); } else toLobby(); }
  `;
  const tail = `
  return { setPhase: setPhase, mainAction: mainAction, bindContent: bindContent, get phase() { return phase; }, get popOpen() { return popOpen; }, closePop: closePop };`;
  return new Function('deps', prelude + src + tail)({ Rules: Rules, Content: Content, DB: db, __env: env });
}

function dump(s) {
  return [s.cc === undefined ? 'undefined' : JSON.stringify(s.cc), JSON.stringify(s.cur), S(s.ball_mult), JSON.stringify(s.inv.boxes), S(s.stage.clear_id)].join('|');
}

const T0 = Date.UTC(2026, 10, 29, 15, 30, 0);
const SC = [
  { name: 'early', tz: 'Asia/Seoul', seed: 801, opSeed: 8801, start: T0, steps: 160, clear: 105 },
  { name: 'rd', tz: 'Asia/Seoul', seed: 802, opSeed: 8802, start: T0 + 86400000, steps: 360, clear: 305 },
  { name: 'tower', tz: 'Asia/Seoul', seed: 803, opSeed: 8803, start: T0 + 3 * 86400000, steps: 300, clear: 1210 },
  { name: 'late', tz: 'Asia/Seoul', seed: 804, opSeed: 8804, start: T0, steps: 200, clear: 50009, towerAt: 499 }
];

function runScenario(sc) {
  process.env.TZ = sc.tz;
  const db = Rules.createDb(JSON.parse(JSON.stringify(tables)));
  const pr = makeRand(sc.opSeed), rr = makeRand(sc.seed);
  const saveRandom = Math.random;
  Math.random = rr;
  const save = Rules.newSave(db);
  if (sc.clear) save.stage.clear_id = sc.clear;
  let entries = [], pending = [];
  const log = function (s) { entries.push(s); };
  const env = makeEnv(log);
  env.now = sc.start; env.save = save; env.log = log;
  env.logPop = function (p) { const at = entries.length; entries.push(null); pending.push({ at: at, p: p }); };
  const H = harness(env, db);
  H.bindContent();
  Content.norm(db, save, env.now); Content.touch(db, save, env.now, true); Content.tick(db, save, env.now);
  if (sc.towerAt) save.cc.tower_floor = sc.towerAt;
  const acts = [], out = [];
  const pick = function (a) { return a[Math.floor(pr() * a.length)]; };
  const ri = function (a, b) { return a + Math.floor(pr() * (b - a + 1)); };
  const flushEntries = function () {
    for (const x of pending) { const p = x.p; entries[x.at] = ['pop', p.title, p.body, p.btnEls.map(function (b) { return b.label + ':' + (b.main ? 1 : 0) + ':' + (b.disabled ? 1 : 0); }).join(','), p.sticky ? 1 : 0, p.claimList ? 1 : 0].join('|'); }
    const e = entries; entries = []; pending = [];
    return e;
  };
  const click = function (id, target) {
    const el = env.$(id), fn = env.listeners[id];
    if (!target && el.disabled) { log('disabled'); return; }
    fn({ target: target || {} });
  };
  const exec = function (a) {
    switch (a[0]) {
      case 'at': env.now = a[1]; Content.touch(db, save, env.now, true); Content.tick(db, save, env.now); break;
      case 'phase': H.setPhase(a[1]); break;
      case 'main': H.mainAction(); break;
      case 'card': click('chCards', { closest: function (sel) { return sel === '[data-ch]' ? { dataset: { ch: a[1] } } : null; } }); break;
      case 'part': click('rdParts', { closest: function (sel) { return sel === '[data-part]' ? { dataset: { part: a[1] } } : null; } }); break;
      case 'tier': {
        const m = new RegExp('data-tier="' + a[1] + '" class="[^"]*"( disabled)?').exec(env.tiersHtml);
        click('rdTiers', { closest: function (sel) { return sel === '[data-tier]' && m ? { dataset: { tier: S(a[1]) }, disabled: !!m[1] } : null; } });
        break;
      }
      case 'btn': click(a[1]); break;
      case 'popBtn': { const b = env.pop && env.pop.btnEls[a[1]]; if (!b || b.disabled) { log('nobtn'); break; } env.pop = null; H.closePop(); if (b.fn) b.fn(); break; }
      case 'win': {   // 던전을 이긴 것처럼 (U5-c2 전까지): 반복 던전·탑의 규칙만
        if (a[1] === 'tower') Content.towerWin(db, save, save.cc.tower_floor + 1);
        else Content.rdWin(db, save, a[1], a[2], undefined);
        break;
      }
      case 'setClear': save.stage.clear_id = a[1]; break;
      default: throw new Error('모르는 일: ' + a[0]);
    }
  };
  const step = function (a) { acts.push(a); exec(a); out.push(flushEntries().join('\n') + ' # ' + sha256(dump(save)).slice(0, 16)); };
  const choose = function () {
    if (H.popOpen) return ['popBtn', 0];
    const ph = H.phase, x = pr();
    if (ph === 'lobby') return x < 0.8 ? ['phase', 'challenge'] : ['at', env.now + ri(1, 30) * 3600000];
    if (ph === 'challenge') return x < 0.75 ? ['card', pick(['gold', 'equip', 'tower', 'raid', 'gold', 'equip', 'tower'])] : x < 0.9 ? ['main'] : ['at', env.now + ri(2, 30) * 3600000];
    if (ph === 'rd') {
      const tiers = []; const re = /data-tier="([0-9]+)"/g; let m; while ((m = re.exec(env.tiersHtml))) tiers.push(Number(m[1]));
      if (x < 0.2 && tiers.length) return ['tier', pick(tiers)];
      if (x < 0.3) return ['part', pick(['helm', 'armor', 'boots', 'weapon'])];
      if (x < 0.42) return ['btn', 'rdGo'];
      if (x < 0.55) return ['btn', 'rdSweep'];
      if (x < 0.62) return ['btn', 'rdSweepAll'];
      if (x < 0.78) { const inf = Content.rdInfo(db, save, x < 0.7 ? 'gold' : 'equip'); return ['win', inf === null ? 'gold' : (x < 0.7 ? 'gold' : 'equip'), pick([inf.top, inf.top, 1, inf.top + 1])]; }
      if (x < 0.84) return ['phase', 'rd'];
      if (x < 0.9) return ['at', env.now + ri(2, 30) * 3600000];
      return pick([['btn', 'rdBack'], ['main']]);
    }
    if (ph === 'tower') {
      if (x < 0.35) return ['btn', 'towerGo'];
      if (x < 0.7) return ['win', 'tower'];
      if (x < 0.8) return ['phase', 'tower'];
      return pick([['btn', 'towerBack'], ['main']]);
    }
    return ['phase', 'challenge'];
  };
  step(['phase', 'challenge']);
  for (let i = 0; i < sc.steps; i++) step(choose());
  Math.random = saveRandom;
  return { name: sc.name, tz: sc.tz, seed: sc.seed, start: sc.start, clear: sc.clear || 0, towerAt: sc.towerAt || 0, acts: acts, out: out };
}

const golden = { made_by: 'Tools/golden/make_u5c.js', sources: [srcInfo('js/game.js'), srcInfo('js/content.js'), srcInfo('js/rules.js')], node: process.version, scenarios: SC.map(runScenario) };
fs.mkdirSync(outDir, { recursive: true });
const file = path.join(outDir, 'u5c_challenge.json');
fs.writeFileSync(file, JSON.stringify(golden));
const n = golden.scenarios.reduce(function (a, s) { return a + s.acts.length; }, 0);
console.log(path.relative(repo, file) + ': 판 ' + golden.scenarios.length + '개 ' + n + '번, ' + fs.statSync(file).size + '바이트');
