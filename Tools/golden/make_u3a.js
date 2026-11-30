#!/usr/bin/env node
/* U3-a(저장 읽기와 쓰기)의 기준 결과 파일을 만든다. HTML 빌드의 js/rules.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u3a.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u3a_save.json
     tables   표를 일부러 바꾼 판(v1, v2, v3)의 바꾼 표 JSON 글 (갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다)
     fresh    판마다 newSave(db)를 JSON.stringify한 글 (씨앗별)
     bases    규칙을 무작위로 부른 저장의 JSON 글 (아래 raw의 바탕)
     cases    저장 글(raw) 하나마다 loadSave(db, raw)의 결과. 파일을 작게 하려고 글은 조각으로 적는다 (patch(): [앞에서 같은 길이, 뒤에서 같은 길이, 가운데]):
                rawP   [바탕 번호, 조각] (raw가 null이면 raw: null)
                jsonP  JSON.stringify(결과)를 raw에 견준 조각 (읽지 못하면 json: null). C#은 GameRules.LoadSave → PD.Save.SaveJson.Stringify가 같은 글을 내야 한다
                dump   결과를 make_u2d.js의 dump()로 쓴 글의 SHA-256 앞 16자리 (수는 String(수): JSON이 null로 쓰는 NaN과 무한, -0을 가린다)
                draws  loadSave가 Math.random을 부른 수 (newSave의 시작 지급 상자, 예전 저장의 모자란 상자)
                again  결과의 글을 다시 loadSave한 결과가 다르면 그 글을 결과의 글에 견준 조각 (같으면 없음)
              raw는 (1) 규칙을 무작위로 부른 저장, (2) 그것을 일부러 망가뜨린 것(칸을 지우거나 엉뚱한 값), (3) 틀린 JSON과 경계의 JSON 글이다.
     json     JSON 글 하나마다 JSON.stringify(JSON.parse(글)) (틀린 글이면 null, 글과 같으면 same). C#의 PD.Core.JsJson과 견준다
   난수는 tools/sim_dungeon.js의 makeRand(씨앗)다 (U2-a에서 C#의 Lcg와 같음을 확인). Math.random을 이것으로 바꿔 둔다.

   C#이 HTML과 일부러 다르게 두는 것(U3 기록의 가정)은 만들지 않는다. 만들면 멈춘다:
     - 열쇠가 JS 프로토타입의 이름(constructor, toString, __proto__ …)인 저장
     - 덱이나 장착(eq)의 값이 글이 아닌데 String(값)이 열쇠로 맞는 저장 (HTML은 그 값을, C#은 글을 둔다)
     - cur.box가 너무 커서 모자란 상자를 오래 나눠 넣는 저장 */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'rules.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/rules.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');

const R = require(path.join(build, 'js', 'rules.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const loadTables = require(path.join(build, 'tools', 'build_data.js')).loadTables;

function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };
const B = function (x) { return x ? '1' : '0'; };
const freshTables = function () { return JSON.parse(JSON.stringify(loadTables())); };
const clone = function (x) { return JSON.parse(JSON.stringify(x)); };

/* 저장 전체를 글로 (make_u2d.js의 dump와 같다) */
function fBoxes(b) { return Object.keys(b).map(function (k) { return k + '=' + S(b[k]); }).join(','); }
function dump(s) {
  const L = [];
  L.push('v=' + S(s.v));
  L.push('cur=' + Object.keys(s.cur).map(function (k) { return k + ':' + S(s.cur[k]); }).join(','));
  L.push('bm=' + S(s.ball_mult) + ' fl=' + S(s.fever_left));
  L.push('chars=' + Object.keys(s.chars).map(function (id) { const o = s.chars[id]; return id + ':' + S(o.enh) + ':' + S(o.dupe) + ':' + Object.keys(o.eq || {}).map(function (p) { return p + '=' + o.eq[p]; }).join('/'); }).join(','));
  L.push('new=' + Object.keys(s.new_chars).join(','));
  L.push('deck=' + s.deck.join(',') + ' manual=' + B(s.deck_manual));
  L.push('stage=' + S(s.stage.clear_id) + ':' + S(s.stage.fail_cnt));
  L.push('gacha=' + S(s.gacha.draw_cnt) + ':' + Object.keys(s.gacha.xconv).map(function (g) { return g + '=' + S(s.gacha.xconv[g]); }).join('/'));
  L.push('flag=' + Object.keys(s.flag).join(','));
  L.push('set=' + [B(s.set.sound), S(s.set.speed), S(s.set.burst), S(s.set.auto_advance), S(s.set.shot_mult)].join(','));
  const inv = s.inv;
  L.push('boxes=' + fBoxes(inv.boxes));
  L.push('stacks=' + Object.keys(inv.stacks).map(function (id) { const t = inv.stacks[id]; return [id, S(t.n), S(t.g), S(t.lock), S(t.fresh), S(t.got)].join(':'); }).join(','));
  L.push('items=' + Object.keys(inv.items).map(function (u) { const t = inv.items[u]; return [u, t.id, t.part, S(t.g), S(t.enh), t.by, S(t.lock), S(t.got)].join(':'); }).join(','));
  L.push('inv=' + [S(inv.useq), S(inv.seq), S(inv.auto_sell), inv.sort].join(','));
  return L.join('\n');
}

/* ───── 표 ───── */

function variantTables(kind) {
  const t = freshTables(), changed = [], removed = [];
  const mark = function (name) { if (changed.indexOf(name) < 0) changed.push(name); };
  if (kind === 'v1') {
    // 시작 지급에 상자·캐릭터·표에 없는 재화(번호 꼴 '7'은 JS 객체에서 맨 앞에 온다), 구슬 한도, 발사 배수 목록 없음, 강화 최대 5
    t.grant_start.rows.push({ kind: 'cur', id: 'box', amount: 3 }, { kind: 'char', id: 'rian', amount: 1 }, { kind: 'cur', id: 'gem', amount: 7 }, { kind: 'cur', id: '7', amount: 2 }); mark('grant_start');
    t.cfg_run.value.ball_cap = 300; mark('cfg_run');
    delete t.cfg_pinball.value.shot_mults; mark('cfg_pinball');
    t.enh.enh_max = 5; mark('enh');
  } else if (kind === 'v2') {
    // 스테이지 한 줄, 배속 목록이 다름, 덱 2명, 몇 장비가 표에 없음, 연발 목록이 빔(burst가 undefined)
    t.stage.rows = t.stage.rows.slice(0, 1); mark('stage');
    t.cfg_dungeon.value.speeds = [1, 2, 0.5]; mark('cfg_dungeon');
    t.deck.value.max_cnt = 2; mark('deck');
    t.equip.rows = t.equip.rows.filter(function (e) { return !(e.part === 'boots' || (e.part === 'weapon' && e.grade >= 3)); }); mark('equip');
    t.cfg_pinball.value.bursts = []; mark('cfg_pinball');
  } else if (kind === 'v3') {
    // 덱 3명, 스테이지 세 줄, 시작 지급에 상자 1, 상자 종류 확률을 치우침
    t.deck.value.max_cnt = 3; mark('deck');
    t.stage.rows = t.stage.rows.slice(0, 3); mark('stage');
    t.grant_start.rows.push({ kind: 'cur', id: 'box', amount: 1 }); mark('grant_start');
    t.rate_box.box_part_rate = [{ box: 'box_helm', rate: 0.4 }, { box: 'box_armor', rate: 0.1 }, { box: 'box_boots', rate: 0.2 }, { box: 'box_weapon', rate: 0.3 }]; mark('rate_box');
  }
  const over = {};
  for (const name of changed) over[name] = JSON.stringify(t[name]);
  return { tables: t, over: over, removed: removed };
}

/* ───── 저장 만들기: 규칙을 무작위로 부른다 ───── */

function playSave(db, seed, steps) {
  const pr = makeRand(seed * 7 + 1), rr = makeRand(seed);
  Math.random = rr;
  const save = R.newSave(db);
  const pick = function (a) { return a[Math.floor(pr() * a.length)]; };
  const snaps = [];
  for (let i = 0; i < steps; i++) {
    const x = pr();
    const owned = Object.keys(save.chars);
    if (x < 0.10) save.cur.gold += Math.floor(pr() * 4e6);
    else if (x < 0.14) save.cur.exp += Math.floor(pr() * 3e6);
    else if (x < 0.20) { save.cur.ticket += 1 + Math.floor(pr() * 10); R.gachaDraw(db, save, pick([1, 10]), rr); }
    else if (x < 0.30) R.addBoxes(db, save, 1 + Math.floor(pr() * 8), rr);
    else if (x < 0.40) R.openBoxes(db, save, pick(R.BOX_IDS.concat(['all'])), 1 + Math.floor(pr() * 6), rr);
    else if (x < 0.46) R.enhOnce(db, save, pick(owned));
    else if (x < 0.50) R.enhBulk(db, save, pick(owned));
    else if (x < 0.55) R.recommendDeckEquip(db, save);
    else if (x < 0.60) R.recommendEquip(db, save, pick(owned));
    else if (x < 0.66) {
      const list = R.invList(db, save, 'grade');
      if (list.length) R.equipEnhance(db, save, pick(list).key, pick([1, 1, 2, 'all']));
    } else if (x < 0.70) {
      const list = R.invList(db, save, 'grade');
      if (list.length) { const e = pick(list); if (e.uid) R.setItemLock(save, e.uid, pr() < 0.5); else R.setLock(save, e.id, pr() < 0.5); }
    } else if (x < 0.76) { if (!R.allCleared(db, save)) R.stageClear(db, save, R.nextStageId(db, save)); }
    else if (x < 0.78) R.stageFail(db, save);
    else if (x < 0.82) R.ballGain(db, save, Math.floor(pr() * 400), pick([1, 1.5, 2.25]));
    else if (x < 0.85) R.deckAdd(db, save, pick(owned));
    else if (x < 0.87) R.deckRemove(db, save, pick(save.deck));
    else if (x < 0.89) { save.flag[pick(['gacha_tip', 'inv_tip', 'auto_tip'])] = 1; }
    else if (x < 0.91) { save.set.speed = pick(db.dungeon.speeds); save.set.shot_mult = pick(db.pinball.shot_mults || [1]); save.set.auto_advance = pr() < 0.5 ? 1 : 0; save.set.sound = pr() < 0.8; }
    else if (x < 0.93) { save.inv.auto_sell = Math.floor(pr() * 4); save.inv.sort = pick(['grade', 'part', 'enh', 'got']); }
    else if (x < 0.95) { save.fever_left = Math.floor(pr() * 30); }
    else if (x < 0.97) { const list = R.invList(db, save, 'grade').filter(function (e) { return e.uid && !e.by; }); if (list.length) R.sellItem(db, save, pick(list).uid); }
    else R.clearFresh(save);
    if ((i + 1) % Math.floor(steps / 3) === 0) snaps.push(JSON.stringify(save));
  }
  return snaps;
}

/* 지속 콘텐츠의 기록처럼 생긴 것 (모양은 아무래도 된다: loadSave는 JSON으로 베끼기만 한다) */
function sampleCc(r) {
  return {
    last_seen_ts: 1764500000000 + Math.floor(r() * 1e9), ms: { day_key: 20, list_d: ['msd_run', 'msd_gacha'], prog: { msd_run: 3, '10': 1, '2': 2 } },
    ach_cnt: { run: 12, '7': 0.1 + 0.2, big: 1e21, tiny: 5e-7, neg: -0, x: 'é"\\\n\t\u0001\u2028' }, rd: { left: { gold: 2 }, best: {}, part: 'helm' }, arr: [1, [2, [3, null]], {}, '']
  };
}

/* ───── 망가뜨리기 ───── */

const PROTO = ['constructor', 'toString', 'valueOf', 'hasOwnProperty', 'isPrototypeOf', 'propertyIsEnumerable', 'toLocaleString', '__proto__',
  '__defineGetter__', '__defineSetter__', '__lookupGetter__', '__lookupSetter__'];
const JUNK = [null, true, false, 0, -0, 1, -1, 2.5, 1e21, -1e-7, '12', ' 7 ', 'abc', '', '0x1f', '1e3', 'Infinity', '-Infinity', [], [3], [1, 2], {}, { a: 1 }, 'NaN', 3.9999999999999996, 0.1];
const DELETE = { del: 1 };

function corrupt(db, base, r) {
  const s = clone(base);
  const pick = function (a) { return a[Math.floor(r() * a.length)]; };
  const junk = function () { return r() < 0.12 ? DELETE : pick(JUNK); };
  const put = function (o, k, v) { if (!o || typeof o !== 'object') return; if (v === DELETE) delete o[k]; else o[k] = clone(v === undefined ? null : v); };
  const n = 1 + Math.floor(r() * 4);
  const uids = function () { return s.inv && s.inv.items && typeof s.inv.items === 'object' ? Object.keys(s.inv.items) : []; };
  const charIds = function () { return s.chars && typeof s.chars === 'object' ? Object.keys(s.chars) : []; };
  for (let i = 0; i < n; i++) {
    const w = pick(['v', 'cur', 'curk', 'bm', 'fl', 'chars', 'char', 'charf', 'charnew', 'new', 'deck', 'decke', 'dm', 'stage', 'stagek', 'gacha', 'gachak', 'xconv', 'flag',
      'set', 'setk', 'inv', 'invk', 'boxes', 'boxk', 'stacks', 'stack', 'stackk', 'items', 'item', 'itemk', 'itemnew', 'eq', 'cc', 'cck', 'oldbox']);
    switch (w) {
      case 'v': put(s, 'v', pick([DELETE, 0, 2, 1.0000000000000002, '1', ' 1 ', true, [1], ['1'], [[1]], 'abc', null, 0.9999999999999999, '0x1', {}])); break;
      case 'cur': put(s, 'cur', pick([DELETE, null, 0, 'abc', [], [1], {}, { gold: 5 }, true])); break;
      case 'curk': put(s.cur, pick(R.CUR_IDS || ['gold', 'exp', 'box', 'ticket', 'xticket', 'ball']), junk()); break;
      case 'bm': put(s, 'ball_mult', junk()); break;
      case 'fl': put(s, 'fever_left', junk()); break;
      case 'chars': put(s, 'chars', pick([DELETE, null, {}, [], 'hero', ['hero'], 5, true, { nobody: { enh: 1 } }])); break;
      case 'char': { const ids = charIds(); if (ids.length) put(s.chars, pick(ids), pick([DELETE, null, 0, 1, 'x', [], {}, { enh: '3' }, true])); break; }
      case 'charf': { const ids = charIds(); if (ids.length) { const c = s.chars[pick(ids)]; put(c, pick(['enh', 'dupe']), junk()); } break; }
      case 'charnew': put(s.chars, pick(['nobody', 'Hero', 'hero ', '7', '__x', 'rian', 'sena', 'mira']), pick([{ enh: 2, dupe: 1, eq: {} }, { enh: 99, dupe: 99 }, { enh: -3 }, 1, null])); break;
      case 'new': put(s, 'new_chars', pick([DELETE, null, 'hero', ['x', 'y'], { hero: 1, nobody: 1, rian: 0 }, {}, true, 3])); break;
      case 'deck': put(s, 'deck', pick([DELETE, null, 'hero', {}, [], ['nobody'], ['hero', 'hero'], { 0: 'hero' }, 5])); break;
      case 'decke': if (Array.isArray(s.deck)) { const ids = charIds(); const v = pick([pick(ids.length ? ids : ['hero']), 'nobody', 5, null, true, {}, [1, 2], '', 'hero']); if (r() < 0.5 && s.deck.length) s.deck[Math.floor(r() * s.deck.length)] = v; else s.deck.push(v); } break;
      case 'dm': put(s, 'deck_manual', junk()); break;
      case 'stage': put(s, 'stage', pick([DELETE, null, 0, 'x', [], {}, true])); break;
      case 'stagek': {
        const last = db.stageRows[db.stageRows.length - 1][0];
        put(s.stage, pick(['clear_id', 'fail_cnt']), pick([DELETE, null, last, last + 1, last + 1000, db.stageRows[0][0], db.stageRows[0][0] + 0.5, -5, String(db.stageRows[0][0]), 1.5, 1e21, 0, '', [db.stageRows[0][0]], 'Infinity', 3.7, -0.5]));
        break;
      }
      case 'gacha': put(s, 'gacha', pick([DELETE, null, 0, 'x', [], {}, true, { draw_cnt: '7', xconv: { 3: 2, a: 'x' } }])); break;
      case 'gachak': put(s.gacha, 'draw_cnt', junk()); break;
      case 'xconv': put(s.gacha, 'xconv', pick([DELETE, null, 'ab', [5, '6', null], { 6: '2', 1: -3, 10: 1.5, x: [] }, {}, 7])); break;
      case 'flag': put(s, 'flag', pick([DELETE, null, 'ab', [1, 0, 'x'], { a: 1, b: 0, '3': 'y', '': 1, 'é': true }, {}, 7, true])); break;
      case 'set': put(s, 'set', pick([DELETE, null, 0, 'x', [], {}, true])); break;
      case 'setk': put(s.set, pick(['sound', 'speed', 'burst', 'shot_mult', 'auto_advance']), pick([DELETE, null, false, true, 0, 1, 2, 3, 0.5, -0, '1', 5, 10, 20, 30, 'x', [], [1], {}].concat(db.pinball.bursts || []))); break;
      case 'inv': put(s, 'inv', pick([DELETE, null, 0, 'x', [], {}, true])); break;
      case 'invk': put(s.inv, pick(['useq', 'seq', 'auto_sell', 'sort']), pick([DELETE, null, -1, 0, 3, 7, 2.5, '4', 'grade', 'part', 'enh', 'got', 'name', 1e21, [], {}])); break;
      case 'boxes': if (s.inv && typeof s.inv === 'object') put(s.inv, 'boxes', pick([DELETE, null, 0, 'x', [], {}, { box_helm: '2', box_armor: -1, box_boots: 2.9, box_weapon: [] }])); break;
      case 'boxk': if (s.inv && s.inv.boxes && typeof s.inv.boxes === 'object') put(s.inv.boxes, pick(R.BOX_IDS), pick([DELETE, null, 0, 3, -2, 1.5, '4', 'x', [], 1e21, true])); break;
      case 'stacks': if (s.inv && typeof s.inv === 'object') put(s.inv, 'stacks', pick([DELETE, null, 'ab', [], {}, { helm_001: { n: 2 } }])); break;
      case 'stack': if (s.inv && s.inv.stacks && typeof s.inv.stacks === 'object') put(s.inv.stacks, pick(['helm_001', 'helm_999', 'boots_002', 'weapon_005', 'ring_001', '12', 'x']),
        pick([DELETE, null, 0, 'x', { n: 3, g: 2 }, { n: '2', g: '9', lock: 'y', fresh: 0, got: 4.5 }, { n: 0.5 }, { n: 1e21, g: -1 }, { n: 2, g: 0.5, lock: [], fresh: {}, got: -2 }])); break;
      case 'stackk': if (s.inv && s.inv.stacks && typeof s.inv.stacks === 'object') { const ks = Object.keys(s.inv.stacks); if (ks.length) put(s.inv.stacks[pick(ks)], pick(['n', 'g', 'lock', 'fresh', 'got']), junk()); } break;
      case 'items': if (s.inv && typeof s.inv === 'object') put(s.inv, 'items', pick([DELETE, null, 'ab', [], {}, [{ id: 'helm_001', enh: 1 }]])); break;
      case 'item': { const us = uids(); if (us.length) put(s.inv.items, pick(us), pick([DELETE, null, 0, 'x', [], { id: 5 }, { id: 'helm_001' }])); break; }
      case 'itemk': { const us = uids(); if (us.length) { const it = s.inv.items[pick(us)]; if (it && typeof it === 'object') put(it, pick(['id', 'part', 'g', 'enh', 'by', 'lock', 'got']), pick([DELETE, null, 0, 2, -1, 2.5, 'helm', 'boots', 'ring', 'helm_999', 'ring_001', 'x_y', 'weapon', '3', [], {}, 1e21, true])); } break; }
      case 'itemnew': if (s.inv && s.inv.items && typeof s.inv.items === 'object') put(s.inv.items, pick(['x1', '7', 'e0012', 'e', 'e1e3', 'e٣', 'E5', ' e5', 'e5\n', 'e99999999999999999999', 'e4294967296', '0']),
        pick([{ id: 'helm_001', part: 'helm', g: 1, enh: 2, by: '', lock: 1, got: 3 }, { id: 'ring_001', part: 'ring', g: 3, enh: 0 }, { id: 'helm_999', part: 'x', g: 9, enh: 1 }, { id: 'boots_777', g: '4', enh: '2' },
          { id: 'weapon_005', enh: 0 }, { id: 'helm_002', enh: 5 }, { id: 'armor_001', enh: 0, lock: 1, got: 99 }])); break;
      case 'eq': {
        const ids = charIds();
        if (ids.length) {
          const c = s.chars[pick(ids)];
          if (c && typeof c === 'object') {
            if (r() < 0.25) put(c, 'eq', pick([DELETE, null, 'helm', [], {}, 5]));
            else { if (!c.eq || typeof c.eq !== 'object') c.eq = {}; const us = uids(); put(c.eq, pick(R.PARTS.concat(['ring'])), pick([pick(us.length ? us : ['e1']), 'e999', 5, null, {}, [1, 2], 'x1', '7', 'e0012'])); }
          }
        }
        break;
      }
      case 'cc': put(s, 'cc', pick([DELETE, null, 0, 'x', [], {}, true, [1, { a: -0 }], sampleCc(r)])); break;
      case 'cck': if (s.cc && typeof s.cc === 'object') put(s.cc, pick(['ms', 'zz', '5', 'last_seen_ts']), junk()); break;
      case 'oldbox': // 예전 저장: 상자가 cur.box 한 칸뿐 (종류마다의 수가 없다)
        if (s.cur && typeof s.cur === 'object') { s.cur.box = Math.floor(r() * 30); if (s.inv && typeof s.inv === 'object') { if (r() < 0.5) delete s.inv.boxes; else s.inv.boxes = { box_helm: 1 }; } }
        break;
    }
  }
  // 모자란 상자를 너무 많이 나눠 넣지 않게 (HTML도 cur.box만큼 돈다)
  if (s && s.cur && typeof s.cur === 'object' && !(Math.abs(Number(s.cur.box) || 0) < 1000)) s.cur.box = 7;
  return s;
}

/* 갈래 하나하나를 꼭 지나가게 짠 저장들 (무작위로는 드물게 나오는 것) */
function targeted(db, base) {
  const out = [];
  const b = JSON.parse(base);
  const ids = Object.keys(b.chars), uids = Object.keys(b.inv.items);
  const pool = db.pool.map(function (c) { return c.id; });
  const last = db.stageRows[db.stageRows.length - 1][0];
  const add = function (f) { const s = clone(b); f(s); out.push(s); };
  for (const v of [2.5, 299.7, 1e5, '12.9', -3.5, 300, 301]) add(function (s) { s.cur.ball = v; });
  for (const v of [1e21, 99, 2.9, '7', -1]) add(function (s) { s.chars[ids[0]].enh = v; s.chars[ids[0]].dupe = v; });
  add(function (s) { for (const id of pool.slice(0, 6)) s.chars[id] = { enh: 1, dupe: 0, eq: {} }; s.deck = pool.slice(0, 6).concat(pool.slice(0, 2)); });
  add(function (s) { for (const id of pool.slice(0, 6)) s.chars[id] = { enh: 0, dupe: 0, eq: {} }; s.deck = pool.slice(0, 6).reverse(); });
  add(function (s) { s.deck = []; for (const id of pool.slice(0, 5)) s.chars[id] = { enh: 2, dupe: 1 }; });
  if (uids.length) {
    const u = uids[0], part = b.inv.items[u].part;
    add(function (s) { for (const id of pool.slice(0, 3)) { s.chars[id] = s.chars[id] || { enh: 0, dupe: 0 }; s.chars[id].eq = {}; s.chars[id].eq[part] = u; } });
    add(function (s) { s.chars[ids[0]].eq = { helm: u, armor: u, boots: u, weapon: u }; });
    add(function (s) { for (const k of uids) { s.inv.items[k].by = ''; s.inv.items[k].enh = 0; } for (const id in s.chars) s.chars[id].eq = {}; });
    add(function (s) { s.inv.items['e' + '0'.repeat(3) + '777'] = clone(b.inv.items[u]); s.inv.items['e5\n'] = clone(b.inv.items[u]); s.inv.items.e18446744073709551617 = clone(b.inv.items[u]); });
  }
  for (const v of [last + 1, last + 0.5, last - 0.5, -1, String(last), [last], 1e21]) add(function (s) { s.stage.clear_id = v; });
  for (const v of ['1', [1], 2, 0.5, 3, -0, true]) add(function (s) { s.set.speed = v; s.set.shot_mult = v; s.set.burst = v; });
  add(function (s) { s.set = { sound: 0, speed: 2, burst: (db.pinball.bursts || [])[1], auto_advance: 'y', shot_mult: 5 }; });
  add(function (s) { s.flag = 'abc'; s.new_chars = 'hero'; s.gacha.xconv = 'xy'; });
  add(function (s) { s.flag = ['a', 0, 'b']; s.new_chars = ids; s.gacha.xconv = [1, '2', null]; });
  add(function (s) { s.inv.stacks = { helm_999: { n: 3 }, helm_998: { n: 2, g: 0.5 }, helm_997: { n: 1, g: '5.9' }, weapon_001: { n: 2.7, g: 6, lock: 'x', fresh: [], got: '3.3' } }; });
  add(function (s) { s.inv.sort = 'part'; s.inv.auto_sell = 6.9; s.inv.seq = '17.2'; s.inv.useq = -4; });
  add(function (s) { delete s.inv.boxes; s.cur.box = 9; });
  add(function (s) { s.inv.boxes = { box_helm: 2, box_armor: 1 }; s.cur.box = 40; });
  add(function (s) { s.chars = { nobody: 1 }; s.deck = ['nobody']; });
  add(function (s) { s.ball_mult = '1.5'; s.fever_left = '7.9'; s.deck_manual = 'yes'; });
  return out.map(function (s) { return JSON.stringify(s); });
}

/* C#이 일부러 다르게 두는 경우가 없는지 (있으면 이 파일을 고친다) */
function checkScope(raw, out) {
  let s;
  try { s = JSON.parse(raw); } catch (e) { return; }
  (function walk(x) {
    if (!x || typeof x !== 'object') return;
    for (const k of Object.keys(x)) { if (PROTO.indexOf(k) >= 0) throw new Error('프로토타입 이름의 열쇠: ' + k); walk(x[k]); }
  })(s);
  if (!out) return;
  for (const id of out.deck) if (typeof id !== 'string') throw new Error('글이 아닌 덱: ' + JSON.stringify(id) + ' ' + raw);
  for (const id in out.chars) for (const p in out.chars[id].eq) if (typeof out.chars[id].eq[p] !== 'string') throw new Error('글이 아닌 장착: ' + raw);
}

/* ───── 하나 돌리기 ───── */

/* 글 b를 a에 견준 조각: [앞에서 같은 길이, 뒤에서 같은 길이, 가운데]. 기준 파일을 작게 하려고 쓴다 (b = a의 앞 + 가운데 + a의 뒤) */
function patch(a, b) {
  let p = 0; const n = Math.min(a.length, b.length);
  while (p < n && a.charCodeAt(p) === b.charCodeAt(p)) p++;
  let q = 0;
  while (q < n - p && a.charCodeAt(a.length - 1 - q) === b.charCodeAt(b.length - 1 - q)) q++;
  const out = [p, q, b.slice(p, b.length - q)];
  if (a.slice(0, p) + out[2] + a.slice(a.length - q) !== b) throw new Error('조각이 틀렸다');
  return out;
}

function runCase(db, raw, seed) {
  let draws = 0;
  const rr = makeRand(seed);
  Math.random = function () { draws++; return rr(); };
  const out = R.loadSave(db, raw);
  checkScope(raw, out);
  const json = out ? JSON.stringify(out) : null;
  const c = { raw: raw, seed: seed, json: json, dump: out ? sha256(dump(out)).slice(0, 16) : null, draws: draws };
  if (out) {
    const out2 = R.loadSave(db, json);
    const j2 = out2 ? JSON.stringify(out2) : null;
    if (j2 !== json) c.again = j2;
  }
  return c;
}

/* 기준 파일에 적는 꼴: 저장 글은 바탕 글(bases)에 견준 조각, 결과는 저장 글에 견준 조각 */
function packCase(vk, c, baseIdx) {
  const o = { t: vk, seed: c.seed, draws: c.draws, dump: c.dump };
  if (c.raw === null) o.raw = null; else o.rawP = [baseIdx].concat(patch(golden.bases[baseIdx], c.raw));
  if (c.json === null) o.json = null; else o.jsonP = patch(c.raw === null ? '' : c.raw, c.json);
  if (c.again !== undefined) o.again = c.again === null ? null : patch(c.json, c.again);
  return o;
}

/* 틀린 JSON과 경계의 JSON 글 (저장 하나를 바탕으로) */
function textCases(base) {
  const b = JSON.parse(base);
  const t = [
    null, '', ' ', 'null', 'true', '0', '"x"', '[]', '{}', '[1]', '{"v":1}', '{"v":1,"chars":{},"cur":{}}', '{"v":1,"chars":[],"cur":[]}', '{"v":1,"chars":{"hero":{}},"cur":{"gold":5}}',
    '{"v":"1","chars":"x","cur":1}', '{"v":[1],"chars":{"hero":1},"cur":"5"}',
    base, ' \t\n\r' + base + '\r\n ', '﻿' + base, base + 'x', base + ',', base.slice(0, base.length - 1), base.slice(0, Math.floor(base.length / 2)),
    base.replace('{', '{/*x*/'), base.replace('"v":1', '"v":1,'), base.replace('"v":1', "'v':1"), base.replace('"v":1', '"v":1,"v":2'), base.replace('"v":1', '"v":2,"v":1'),
    base.replace('"cur":{', '"cur":{"gold":1e400,"exp":-0,"ticket":1E2,"xticket":0.1e1,"ball":123456789012345678901234567890,'),
    base.replace('"cur":{', '"cur":{"gold":01,'), base.replace('"cur":{', '"cur":{"gold":1.,'), base.replace('"cur":{', '"cur":{"gold":.5,'), base.replace('"cur":{', '"cur":{"gold":+1,'),
    base.replace('"cur":{', '"cur":{"gold":-,'), base.replace('"cur":{', '"cur":{"gold":1e,'), base.replace('"cur":{', '"cur":{"gold":NaN,'), base.replace('"cur":{', '"cur":{"gold":Infinity,'),
    base.replace('"flag":{', '"flag":{"\\ud800":1,"\\u0000":1,"\\u2028":1,"\\ud83d\\ude00":1,"a\\/b":1,"\\"":1,"10":1,"2":1,"01":1,"4294967294":1,"4294967295":1,"-1":1,"1.5":1,'),
    base.replace('"flag":{', '"flag":{"x":1,"x":0,'), base.replace('"flag":{', '"flag":{"x":0,"x":1,'),
    base.replace('"flag":{', '"flag":{"tab\tin":1,'), base.replace('"flag":{', '"flag":{"bad\\x":1,'), base.replace('"flag":{', '"flag":{"bad\\u12":1,'),
    base.replace('"deck":[', '"deck":[ "hero" , '), base.replace('"v":1', '"v" : 1'), base.replace('"v":1', '"v":1 '),
    base.replace('"v":1', '"v":tru'), base.replace('"v":1', '"v":nul'), base.replace('"v":1', '"v":True')
  ];
  const cc = clone(b); cc.cc = sampleCc(makeRand(99)); t.push(JSON.stringify(cc));
  const deep = clone(b); let d = {}; deep.cc = d; for (let i = 0; i < 300; i++) { d.n = { i: i }; d = d.n; } t.push(JSON.stringify(deep));
  return t;
}

/* ───── 만들기 ───── */

const VARIANTS = ['v0', 'v1', 'v2', 'v3'];
const golden = {
  note: 'Tools/golden/make_u3a.js가 HTML 빌드의 js/rules.js를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
  node: process.version,
  src: [srcInfo('js/rules.js'), srcInfo('tools/sim_dungeon.js'), srcInfo('tools/build_data.js')],
  tables: {}, fresh: [], bases: [], cases: [], json: []
};
const saveRandom = Math.random;
let caseSeed = 1000;
for (const vk of VARIANTS) {
  const v = variantTables(vk);
  golden.tables[vk] = { over: v.over, removed: v.removed };
  const db = R.createDb(v.tables);
  for (const seed of [1, 2, 3]) { Math.random = makeRand(seed); golden.fresh.push({ t: vk, seed: seed, json: JSON.stringify(R.newSave(db)) }); }
  const bases = [];
  for (const ps of (vk === 'v0' ? [11, 12] : [21 + VARIANTS.indexOf(vk)])) for (const snap of playSave(db, ps, vk === 'v0' ? 240 : 150)) bases.push(snap);
  const cr = makeRand(500 + VARIANTS.indexOf(vk));
  const firstBase = golden.bases.length;
  for (const base of bases) {
    const bi = golden.bases.length;
    golden.bases.push(base);
    golden.cases.push(packCase(vk, runCase(db, base, caseSeed++), bi));
    const withCc = JSON.parse(base); withCc.cc = sampleCc(cr); golden.cases.push(packCase(vk, runCase(db, JSON.stringify(withCc), caseSeed++), bi));
    if (bi === firstBase) for (const raw of targeted(db, base)) golden.cases.push(packCase(vk, runCase(db, raw, caseSeed++), bi));
    const k = vk === 'v0' ? 20 : 14;
    for (let i = 0; i < k; i++) golden.cases.push(packCase(vk, runCase(db, JSON.stringify(corrupt(db, JSON.parse(base), cr)), caseSeed++), bi));
  }
  if (vk === 'v0') {
    for (const raw of textCases(bases[0])) golden.cases.push(packCase(vk, runCase(db, raw, caseSeed++), firstBase));
    for (const raw of textCases(bases[0])) {
      if (raw === null) continue;
      let rt = null;
      try { rt = JSON.stringify(JSON.parse(raw)); } catch (e) { rt = null; }
      golden.json.push(rt === raw ? { text: raw, same: 1 } : { text: raw, out: rt });
    }
  }
}
Math.random = saveRandom;
// JSON만 따로: 수, 글, 열쇠의 차례
const extraJson = ['0', '-0', '1e400', '-1e400', '5e-324', '2e-324', '1.7976931348623157e308', '0.1', '100', '1e21', '1e-7', '123e-20', '-1.5e+300', '"\\u00e9\\uD834\\uDD1E\\uDFFF\\u001f\\u007f"', '"é€"',
  '[1,2,[3,{"b":1,"a":2,"1":3,"0":4}]]', '{"z":1,"y":{"9":0,"8":[]},"":null}', '{"__x":1,"a b":2}', '[]', '{}', '[,]', '[1 2]', '{"a"}', '{"a":}', '{1:2}', '"\\u00"', '"a', 'nan', '-', '--1', '1.e1', '.1', '1e+', '0x10', '00', '-01', '1_0',
  '"\\ud800\\u0041"', '"\\udc00\\ud800"', '  [ 1 , { "a" : [ ] } ]  ', ' []', '[] ', '"\u2028\u2029"'];
for (const text of extraJson) { let rt = null; try { rt = JSON.stringify(JSON.parse(text)); } catch (e) { rt = null; } golden.json.push(rt === text ? { text: text, same: 1 } : { text: text, out: rt }); }

const file = path.join(outDir, 'u3a_save.json');
fs.writeFileSync(file, JSON.stringify(golden) + '\n');
const ok = golden.cases.filter(function (c) { return c.jsonP !== undefined; }).length;
console.log(path.relative(repo, file) + ': 새 저장 ' + golden.fresh.length + ', 읽기 ' + golden.cases.length + '개(읽힘 ' + ok + ', 다시 읽으면 다름 ' +
  golden.cases.filter(function (c) { return c.again !== undefined; }).length + '), JSON ' + golden.json.length + '개, ' + fs.statSync(file).size + '바이트');
