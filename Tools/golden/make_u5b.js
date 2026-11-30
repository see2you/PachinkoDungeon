#!/usr/bin/env node
/* U5-b(로비의 지속 콘텐츠: 방치 보상·미션·출석·업적 팝업, 받은 보상, 아이콘과 빨간 점, 날이 바뀜, 1초마다의 일)의 기준 결과를 만든다.
   HTML 빌드의 game.js에서 그 함수들을 글 그대로 잘라 node로 돌린다 (규칙은 js/content.js·rules.js 그대로).

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u5b.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u5b_content_lobby.json
     scenarios  판마다: tz, seed(Math.random), start, clear(처음 깬 스테이지), acts: [일, 인자…], out: 그 일이 남긴 것들(아래) + ' # ' + 저장의 지문
   남기는 것 (한 일마다 차례대로):
     pop|제목|본문 HTML|버튼(글:main:꺼짐, …)|sticky|claimList   openPop (버튼의 꺼짐은 그 일이 끝났을 때의 값)
     close · toast|글 · flush · touch · go|갈 곳 · 아이콘: text|ccIdleTxt|글, cls|ccIdle|full|0·1, dot|이름|숨김 0·1
     잭팟 띠(U5-d2): hidden|jpBand, cls|jpBand|on, text|jpTxt, html|jpSub, hidden|jpStrip, text|jpStrip · 시작 연출 fx|full·band
   잘라 쓰는 것: NOBATTLE, hms, CUR_NAME, gotRows, rewardRows, popReward, refreshCc, openIdle, openClaimPop, msTab·MS_GO, openMission, openAttend,
   ccChecked, dailyCheck, codexTab·achGroup, ACH_GROUPS, openCodex, bindCodex, ccTickAt·lastGold·lastXt, ccTick, mmss, mtxt, jpShown, renderJackpot, jackpotFxCheck, bindJackpot.
   openPop·closePop·toast·flushSave·jpFx(바로 끝남)·goPinball·setPhase는 남기기만 하는 가짜. 팝업의 data-* 단추는 본문 HTML에서 찾아 누른다. */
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
  lineText('const NOBATTLE = '), lineText('const hms = '), lineText('const CUR_NAME = '),
  fnText('gotRows'), fnText('rewardRows'), fnText('popReward'), fnText('refreshCc'), fnText('openIdle'), fnText('openClaimPop'),
  lineText('let msTab = '), lineText('const MS_GO = '), fnText('openMission'), fnText('openAttend'),
  lineText('let ccChecked = '), fnText('dailyCheck'),
  lineText('let codexTab = '), lineText('const ACH_GROUPS = '), fnText('openCodex'), fnText('bindCodex'),
  lineText('let ccTickAt = '), fnText('ccTick'),
  lineText('const mmss = '), fnText('mtxt'), lineText('let jpShown = '), fnText('renderJackpot'), fnText('jackpotFxCheck'), fnText('bindJackpot')
].join('\n');

/* ───── 가짜 DOM ───── */
function makeEnv(log) {
  const env = { pop: null, body: '', handlers: {}, delegated: [], cardClick: null, listeners: {} };
  const plain = function (id) {
    const el = {
      classList: { toggle: function (c, on) { log('cls|' + id + '|' + c + '|' + (on ? 1 : 0)); }, add: function () {}, remove: function () {} },
      querySelector: function (sel) {
        if (sel === '.dot') { const d = {}; Object.defineProperty(d, 'hidden', { set: function (v) { log('dot|' + id + '|' + (v ? 1 : 0)); } }); return d; }
        return null;
      },
      addEventListener: function (t, fn) { env.listeners[id] = fn; }
    };
    Object.defineProperty(el, 'textContent', { set: function (v) { log('text|' + id + '|' + S(v)); } });
    Object.defineProperty(el, 'innerHTML', { set: function (v) { log('html|' + id + '|' + S(v)); } });
    Object.defineProperty(el, 'hidden', { set: function (v) { log('hidden|' + id + '|' + (v ? 1 : 0)); } });
    return el;
  };
  const els = {};
  env.$ = function (id) {
    if (id === 'popBody') return {
      querySelectorAll: function (sel) {
        const m = /^\[data-([a-z0-9]+)\]$/.exec(sel); if (!m) return [];
        const key = m[1], re = new RegExp('data-' + key + '="([^"]*)"', 'g'), out = [];
        let x;
        while ((x = re.exec(env.body))) {
          const v = x[1], ds = {}; ds[key.replace(/-([a-z])/g, function (_, c) { return c.toUpperCase(); })] = v;
          out.push({ dataset: ds, addEventListener: function (t, fn) { env.handlers[key + ':' + v] = fn; } });
        }
        return out;
      },
      addEventListener: function (t, fn) { env.delegated.push(fn); }
    };
    if (id === 'popBtns') return {
      querySelectorAll: function () { return env.pop ? env.pop.btnEls : []; },
      querySelector: function () { return env.pop ? env.pop.btnEls[0] : null; }
    };
    if (id === 'pop') return { querySelector: function () { return { addEventListener: function (t, fn) { env.cardClick = fn; }, removeEventListener: function () { env.cardClick = null; } }; } };
    if (!els[id]) els[id] = plain(id);
    return els[id];
  };
  return env;
}

function harness(env, sc) {
  const prelude = `'use strict';
  const { Rules, Content, DB, __env } = deps;
  const fmtS = Rules.fmtNum, PART_NAME = (DB.tables.equip && DB.tables.equip.value && DB.tables.equip.value.part_name) || { helm: '투구', armor: '갑옷', boots: '신발', weapon: '무기' };
  const esc = function (s) { return String(s).replace(/[&<>"]/g, function (ch) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]; }); };
  const $ = __env.$, nowTs = function () { return __env.now; };
  let save = __env.save, phase = 'lobby', gate = null, popOpen = false, chain = null, run = null;
  const DCFG = { mult_sum_cap: 0 };
  function icoHtml(kind) { return '<canvas class="ico" data-ico="' + kind + '" width="48" height="48" aria-hidden="true"></canvas>'; }
  function openPop(title, bodyHtml, buttons, sticky, claimList) {
    popOpen = true; __env.body = bodyHtml; __env.handlers = {};
    const btnEls = buttons.map(function (b) {
      const el = { disabled: !!b.disabled, main: !!b.main, label: b.label, isConnected: true, fn: b.fn, addEventListener: function () {}, click: function () { __env.clickBtn(el); } };
      return el;
    });
    const p = { title: title, body: bodyHtml, btnEls: btnEls, sticky: !!sticky, claimList: !!claimList };
    __env.pop = p; __env.logPop(p);
  }
  function closePop() { popOpen = false; __env.log('close'); }
  function toast(t) { __env.log('toast|' + t); }
  function flushSave() { __env.log('flush'); }
  function touchSave() { __env.log('touch'); }
  function tap() {} function chord() {}
  const setTimeout = function () {};
  const sim = { balls: [] }; let queue = [];
  function jpFx(mode) { __env.log('fx|' + mode); return { then: function (f) { f(); } }; }
  function goPinball() { __env.log('go|pinball'); }
  function setPhase(p) { __env.log('go|' + p); }
  `;
  const tail = `
  return { bindJackpot: bindJackpot, openIdle: openIdle, openMission: openMission, openAttend: function () { openAttend(); }, openCodex: openCodex, dailyCheck: dailyCheck, refreshCc: refreshCc, bindCodex: bindCodex,
    ccTick: function (t, ph) { phase = ph; ccTick(t); phase = 'lobby'; },
    get popOpen() { return popOpen; }, closePop: closePop, get msTab() { return msTab; } };`;
  return new Function('deps', prelude + src + tail)({ Rules: Rules, Content: Content, DB: sc.db, __env: env });
}

/* 저장 가운데 지속 콘텐츠가 고치는 곳 (make_u5a.js와 같다) */
function dump(s) {
  return [s.cc === undefined ? 'undefined' : JSON.stringify(s.cc), JSON.stringify(s.cur), S(s.ball_mult), JSON.stringify(s.inv.boxes), S(s.stage.clear_id)].join('|');
}

const T0 = Date.UTC(2026, 10, 29, 15, 30, 0);   // 2026-11-30 00:30 KST
const SC = [
  { name: 'fresh', tz: 'Asia/Seoul', seed: 701, opSeed: 7701, start: T0, steps: 260 },
  { name: 'mid', tz: 'Asia/Seoul', seed: 702, opSeed: 7702, start: T0 + 2 * 86400000 + 4 * 3600000, steps: 320, clear: 215 },
  { name: 'late', tz: 'Asia/Seoul', seed: 703, opSeed: 7703, start: T0 + 6 * 86400000, steps: 320, clear: 905, attendLoop: true },
  { name: 'newyork', tz: 'America/New_York', seed: 704, opSeed: 7704, start: Date.UTC(2027, 2, 13, 8, 0, 0), steps: 220, clear: 110 }
];
const ACH_IDS = tables.achieve.rows.map(function (r) { return r.id; });
const DAILY_TYPES = ['login', 'dungeon_run', 'ball_shot', 'enh', 'rd_run', 'box_open'];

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
  env.clickBtn = function (el) { if (el.disabled) { log('disabled'); return; } env.pop = null; H.closePop(); if (el.fn) el.fn(); };
  const H = harness(env, { db: db });
  H.bindCodex(); H.bindJackpot();
  const acts = [], out = [];
  const pick = function (a) { return a[Math.floor(pr() * a.length)]; };
  const ri = function (a, b) { return a + Math.floor(pr() * (b - a + 1)); };
  let tick = 0;
  const flushEntries = function () {
    for (const x of pending) {
      const p = x.p;
      entries[x.at] = ['pop', p.title, p.body, p.btnEls.map(function (b) { return b.label + ':' + (b.main ? 1 : 0) + ':' + (b.disabled ? 1 : 0); }).join(','), p.sticky ? 1 : 0, p.claimList ? 1 : 0].join('|');
    }
    const e = entries; entries = []; pending = [];
    return e;
  };
  const exec = function (a) {
    switch (a[0]) {
      case 'boot': Content.norm(db, save, env.now); Content.touch(db, save, env.now, true); break;
      case 'at': env.now = a[1]; break;
      case 'dailyCheck': H.dailyCheck(); break;
      case 'refreshCc': H.refreshCc(); break;
      case 'openIdle': H.openIdle(); break;
      case 'openMission': H.openMission(); break;
      case 'openAttend': H.openAttend(); break;
      case 'openCodex': H.openCodex(); break;
      case 'btn': { const b = env.pop && env.pop.btnEls[a[1]]; if (b) env.clickBtn(b); else log('nobtn'); break; }
      case 'data': { const fn = env.handlers[a[1] + ':' + a[2]]; if (fn) fn(); else log('nodata'); break; }
      case 'cdx': {   // 도감 팝업의 위임 단추 (data-ctab, data-ag, data-ach)
        const want = '[data-' + a[1] + ']', ds = {}; ds[a[1]] = a[2];
        const target = { closest: function (sel) { return sel === want ? { dataset: ds } : null; } };
        for (const fn of env.delegated) fn({ target: target });
        break;
      }
      case 'tick': tick = a[1]; H.ccTick(a[1], a[2]); break;
      case 'band': env.listeners.jpBand(); break;
      case 'setClear': save.stage.clear_id = a[1]; break;
      case 'give': save.cur[a[1]] = save.cur[a[1]] + a[2]; break;
      case 'bumpDaily': for (const t of DAILY_TYPES) Content.bump(db, save, t, 1000, 'daily'); break;
      case 'bump': Content.bump(db, save, a[1], a[2]); break;
      case 'achAdd': Content.achAdd(db, save, a[1], a[2]); break;
      default: throw new Error('모르는 일: ' + a[0]);
    }
  };
  const step = function (a) {
    acts.push(a);
    exec(a);
    const e = flushEntries();
    out.push(e.join('\n') + ' # ' + sha256(dump(save)).slice(0, 16));
  };
  const choose = function () {
    const p = H.popOpen ? env.pop : null;
    const x = pr();
    if (p && x < 0.55) {   // 열린 팝업에서 누르기
      const datas = [];
      const re = /data-(tab|claim|tier|go2|ctab|ag|ach)="([^"]*)"/g; let m;
      while ((m = re.exec(p.body))) datas.push([m[1], m[2]]);
      if (datas.length && pr() < 0.6) {
        const d = pick(datas);
        return /^(ctab|ag|ach)$/.test(d[0]) ? ['cdx', d[0], d[1]] : ['data', d[0], d[1]];
      }
      return ['btn', ri(0, p.btnEls.length - 1)];
    }
    if (x < 0.7) return pick([['openIdle'], ['openMission'], ['openAttend'], ['openCodex'], ['openCodex'], ['refreshCc'], ['dailyCheck'], ['band'], ['refreshCc']]);
    if (x < 0.8) { tick += pick([400, 1000, 1500, 3000]); return ['tick', tick, pick(['lobby', 'lobby', 'chars', 'dungeon', 'pinball', 'result'])]; }
    if (x < 0.88) {
      const y = pr();
      if (y < 0.3) {   // 잭팟 시간대의 앞뒤 (지역 11:50 ~ 13:05, 19:55 ~ 21:00)
        const d = new Date(env.now), h = pick([11, 12, 12, 19, 20, 20]), m = h === 11 || h === 19 ? ri(48, 59) : ri(0, 64);
        let t = new Date(d.getFullYear(), d.getMonth(), d.getDate(), h, m, ri(0, 59)).getTime();
        if (t <= env.now) t += 86400000;
        return ['at', t];
      }
      return ['at', env.now + (y < 0.5 ? ri(1, 120) * 1000 : y < 0.7 ? ri(1, 120) * 60000 : y < 0.9 ? ri(4, 30) * 3600000 : -ri(1, 60) * 60000)];
    }
    const y = pr();
    if (y < 0.25) return ['bumpDaily'];
    if (y < 0.45) return ['bump', pick(['dungeon_run', 'ball_shot', 'gacha', 'box_open', 'tower_floor']), pick([1, 5, 50, 500])];
    if (y < 0.7) return ['achAdd', pick(ACH_IDS), pick([1, 10, 100, 1000, 100000])];
    if (y < 0.85) { const i = db.stageIdx[save.stage.clear_id]; return ['setClear', db.stageRows[Math.min(db.stageRows.length - 1, (i === undefined ? -1 : i) + ri(1, 20))][0]]; }
    return ['give', pick(['gold', 'xticket', 'ball']), pick([-50000, 1000, 250000, 3])];
  };
  step(['boot']); step(['dailyCheck']);
  if (sc.attendLoop) {   // 출석 한 바퀴(7일) 넘게: 날마다 받고, 같은 날 다시 열어 보기 (7일째 다음은 1일째)
    for (let d = 0; d < 9; d++) {
      step(['at', env.now + 86400000]); step(['dailyCheck']);
      while (H.popOpen) step(['btn', 0]);
      step(['openAttend']); step(['btn', 0]);
    }
  }
  for (let i = 0; i < sc.steps; i++) step(choose());
  Math.random = saveRandom;
  return { name: sc.name, tz: sc.tz, seed: sc.seed, start: sc.start, clear: sc.clear || 0, acts: acts, out: out };
}

const golden = { made_by: 'Tools/golden/make_u5b.js', sources: [srcInfo('js/game.js'), srcInfo('js/content.js'), srcInfo('js/rules.js')], node: process.version, scenarios: SC.map(runScenario) };
fs.mkdirSync(outDir, { recursive: true });
const file = path.join(outDir, 'u5b_content_lobby.json');
fs.writeFileSync(file, JSON.stringify(golden));
const n = golden.scenarios.reduce(function (a, s) { return a + s.acts.length; }, 0);
const pops = golden.scenarios.reduce(function (a, s) { return a + s.out.join('\n').split('\npop|').length - 1; }, 0);
console.log(path.relative(repo, file) + ': 판 ' + golden.scenarios.length + '개 ' + n + '번, 팝업 ' + pops + '번, ' + fs.statSync(file).size + '바이트');
