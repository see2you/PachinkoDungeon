#!/usr/bin/env node
/* U3-b(표 검사)의 기준 결과 파일을 만든다. HTML 빌드의 js/rules.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u3b.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u3b_validate.json
     cases  표를 일부러 바꾼 판마다: ops(바꾼 것, 아래), out: HTML의 Rules.validate(createDb(표))가 낸 글의 목록, 또는 throw(createDb나 validate가 멈춤)
            ops의 꼴 (C#의 U3bTableTests가 같은 일을 한다):
              ['set', 표, 길, 값]     길의 끝 칸에 값을 넣는다 (길: 열쇠나 번호의 목록)
              ['del', 표, 길]         끝 칸을 지운다 (배열이면 그 자리를 빼고 당긴다)
              ['push', 표, 길, 값]    길이 가리키는 배열 끝에 넣는다
              ['drop', 표]            표를 통째로 뺀다
            바꾼 값은 갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다.
   난수는 tools/sim_dungeon.js의 makeRand(씨앗)다.

   C#이 HTML과 일부러 다르게 두는 것(U3 기록의 가정)은 만들지 않는다:
     - 열쇠나 ID가 JS 프로토타입의 이름(constructor, toString, __proto__ …)인 표
     - equip의 part에 정규식의 특수 문자가 있는 표 (HTML은 part로 정규식을 만든다) */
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
const BASE = loadTables();
const clone = function (x) { return JSON.parse(JSON.stringify(x)); };

function applyOp(t, op) {
  const kind = op[0], table = op[1];
  if (kind === 'drop') { delete t[table]; return; }
  const p = op[2];
  let o = t[table];
  if (kind === 'push') { for (const k of p) o = o[k]; o.push(clone(op[3])); return; }
  for (let i = 0; i < p.length - 1; i++) o = o[p[i]];
  const k = p[p.length - 1];
  if (kind === 'set') o[k] = clone(op[3]);
  else if (kind === 'del') { if (Array.isArray(o)) o.splice(k, 1); else delete o[k]; }
  else throw new Error('모르는 일: ' + kind);
}

/* 앞의 일로 자리가 없어진 일(뺀 표, 지운 줄)은 빼고, 배열의 칸은 있는 자리만 고친다 (C#도 같은 차례로 고친다) */
function usable(ops) {
  const t = clone(BASE), out = [];
  for (const op of ops) {
    const kind = op[0], table = op[1];
    let ok = table in t;
    if (ok && kind !== 'drop') {
      let o = t[table];
      const p = op[2], n = kind === 'push' ? p.length : p.length - 1;
      for (let i = 0; i < n && ok; i++) { if (o === null || typeof o !== 'object' || !(p[i] in o)) ok = false; else o = o[p[i]]; }
      if (ok && kind === 'push') ok = Array.isArray(o);
      else if (ok) { ok = o !== null && typeof o === 'object'; if (ok && Array.isArray(o)) ok = typeof p[p.length - 1] === 'number' && p[p.length - 1] < o.length; }
    }
    if (!ok) continue;
    applyOp(t, op);
    out.push(op);
  }
  return out;
}

function run(ops) {
  const t = clone(BASE);
  for (const op of ops) applyOp(t, op);
  try {
    const db = R.createDb(t);
    return R.validate(db);
  } catch (e) {
    return 'throw';
  }
}

/* ───── 바꾸기 ───── */

const r = makeRand(31337);
const pick = function (a) { return a[Math.floor(r() * a.length)]; };
const idx = function (a) { return Math.floor(r() * a.length); };
const NUMS = [0, -1, null, '5', true, 1e-9, 2.5, 'x', [], {}, [3]];

function rowsOf(name) { return BASE[name].rows; }

const M = {
  grade: function () {
    const i = idx(rowsOf('grade'));
    return pick([
      [['set', 'grade', ['rows', i, 'grade'], pick([7, '1', null, 0, 2.5])]],
      [['del', 'grade', ['rows', i]]],
      [['push', 'grade', ['rows'], rowsOf('grade')[i]]],
      [['set', 'grade', ['rows', i], null]]
    ]);
  },
  rate: function () {
    const i = idx(rowsOf('rate_gacha_main'));
    return pick([
      [['set', 'rate_gacha_main', ['rows', i, 'rate_pct'], pick([0, 50, '10', null, -1, 1e-12, [5]])]],
      [['set', 'rate_gacha_main', ['rows', i, 'grade'], pick([9, '2', null])]],
      [['del', 'rate_gacha_main', ['rows', i]]],
      [['set', 'rate_gacha_main', ['draw_max_cnt'], pick([0, null, '10', 0.5])]],
      [['del', 'rate_gacha_main', ['draw_max_cnt']]]
    ]);
  },
  deck: function () {
    return [['set', 'deck', ['value', pick(['max_cnt', 'min_cnt'])], pick([0, null, '4', 0.5, -1])]];
  },
  char: function () {
    const rows = rowsOf('char'), i = idx(rows), f = pick(['id', 'use', 'grade', 'role', 'hp', 'atk', 'atk_interval_sec', 'guard_mult', 'start', 'start', 'row']);
    if (f === 'row') return pick([[['set', 'char', ['rows', i], null]], [['del', 'char', ['rows', i]]], [['push', 'char', ['rows'], rows[i]]]]);
    const V = {
      id: ['Hero', '1abc', '', null, 5, 'a-b', rows[(i + 1) % rows.length].id, 'abc_9', 'é', 'hero\n'],
      use: [0, '1', true, null, 2, 1],
      grade: [9, '3', null, 0, 1, 2],
      role: ['xx', null, 5, 'attack', 'heal'],
      start: [1, 0, '1', null]
    }[f] || NUMS;
    return [r() < 0.15 ? ['del', 'char', ['rows', i, f]] : ['set', 'char', ['rows', i, f], pick(V)]];
  },
  charAdd: function () {
    const rows = rowsOf('char_add'), i = idx(rows), f = pick(['id', 'atk_type', 'slot', 'slot', 'use']);
    const V = { id: ['nobody', 5, null, 'hero'], atk_type: ['magic', '', null, 5, 'melee', 'ranged'], slot: ['zz', '', null, 'C05', 5, ['C05'], 'C1'], use: [0, 1, '1', null] }[f];
    return pick([[['set', 'char_add', ['rows', i, f], pick(V)]], [['del', 'char_add', ['rows', i]]], [['del', 'char_add', ['rows', i, f]]]]);
  },
  charSlot: function () {
    const i = idx(rowsOf('char_slot'));
    return pick([[['del', 'char_slot', ['rows', i]]], [['set', 'char_slot', ['rows', i, 'slot'], pick(['C99', null, 5])]], [['drop', 'char_slot']],
      [['set', 'char_slot', ['rows', i, pick(['hp', 'atk', 'grade', 'role'])], pick([null, 0, '7', 'xx'])]]]);
  },
  enh: function () {
    const rows = rowsOf('enh'), i = idx(rows);
    return pick([
      [['set', 'enh', ['enh_max'], pick([0, 100, '99', null, 98, 1.5])]],
      [['set', 'enh', ['rows', i, 'stat_mult'], pick([0, null, -1, '1.1'])]],
      [['set', 'enh', ['rows', i, 'cost_gold_g' + (1 + idx([1, 2, 3, 4, 5, 6]))], pick([null, -1, 'x', 0, '3'])]],
      [['del', 'enh', ['rows', i, 'cost_gold_g' + (1 + idx([1, 2, 3, 4, 5, 6]))]]],
      [['del', 'enh', ['rows', i]]],
      [['set', 'enh', ['rows', i, 'enh'], pick([i + 2, '3', null])]]
    ]);
  },
  xticket: function () {
    const i = idx(rowsOf('xticket'));
    return pick([[['del', 'xticket', ['rows', i]]], [['set', 'xticket', ['rows', i, 'xticket_cnt'], pick([-1, null, '2', 0])]], [['set', 'xticket', ['rows', i, 'grade'], 9]]]);
  },
  level: function () {
    const n = rowsOf('account_level').length, i = pick([0, 1, 2, n - 3, n - 2, n - 1]);
    return pick([
      [['set', 'account_level', ['rows', i, 'level'], pick([i + 5, String(i + 1), null])]],
      [['set', 'account_level', ['rows', i, 'need_exp'], pick([0, null, '5', -1])]],
      [['set', 'account_level', ['rows', i, 'stat_mult'], pick([0.5, null, '2', 1, 'x'])]],
      [['del', 'account_level', ['rows', i, 'stat_mult']]],
      [['del', 'account_level', ['rows', pick([n - 1, n - 2])]]],
      [['set', 'account_level', ['value', 'need_exp_growth'], pick([0.9, null, '1.1', 1])]],
      [['del', 'account_level', ['value', 'acc_stat_step']]],
      [['set', 'account_level', ['value', 'acc_stat_step'], pick([-1, null, '0.01'])]],
      [['del', 'account_level', ['value']]],
      [['set', 'account_level', ['rows', i], null]]
    ]);
  },
  cp: function () {
    return pick([
      [['set', 'cp', ['value', pick(['k', 'aoe_mult', 'heal_sec', 'solo_mult'])], pick([0, null, '1', -2])]],
      [['del', 'cp', ['value', pick(['k', 'aoe_mult', 'heal_sec', 'solo_mult'])]]],
      [['set', 'cp', ['value', 'band'], pick([[], 'x', null, {}])]],
      [['del', 'cp', ['value', 'band']]]
    ]);
  },
  grant: function () {
    return pick([
      [['push', 'grant_start', ['rows'], pick([{ kind: 'gem', id: 'x', amount: 1 }, { kind: 'cur', id: 'gem', amount: 0 }, { kind: 'char', id: 'nobody', amount: 1 },
        { kind: 'char', id: 'rian', amount: '2' }, { kind: 'cur', id: 'box', amount: null }, { kind: 'char', id: 'lia', amount: 1 }, { kind: 'char', id: 'aila', amount: 1 }, { id: 'ticket', amount: 1 }])]],
      [['set', 'grant_start', ['rows', 0, 'amount'], pick([0, null, '10', -3])]],
      [['set', 'grant_start', ['rows', 0, 'id'], pick(['ticketx', 'xticket', null])]],
      [['drop', 'grant_start']]
    ]);
  },
  reward: function () {
    return pick([[['set', 'cfg_reward', ['value', pick(['gold', 'exp', 'box', 'ticket'])], pick([2, '1', true, null, 0, 1, -0])]],
      [['del', 'cfg_reward', ['value', pick(['gold', 'exp', 'box', 'ticket'])]]], [['drop', 'cfg_reward']]]);
  },
  run: function () {
    return pick([[['set', 'cfg_run', ['value', 'ball_cap'], pick([-1, null, '5', 0])]], [['set', 'cfg_run', ['value', 'ball_mult_mode'], pick(['x', null, 'now', 'avg'])]],
      [['del', 'cfg_run', ['value', 'ball_mult_mode']]], [['drop', 'cfg_run']]]);
  },
  pinball: function () {
    return [['set', 'cfg_pinball', ['value', pick(['fever_ball_cnt', 'fever_mult'])], pick([0, null, '5', 0.5, 1])]];
  },
  skillCfg: function () {
    const i = idx(rowsOf('cfg_skill'));
    return pick([[['set', 'cfg_skill', ['rows', i, 'cutin_sec'], pick([0, null, '1'])]], [['del', 'cfg_skill', ['rows', i]]], [['set', 'cfg_skill', ['rows', i, 'grade'], 9]],
      [['drop', 'cfg_skill']], [['del', 'cfg_skill', ['value']]]]);
  },
  stage: function () {
    const cols = BASE.stage.cols, n = BASE.stage.rows.length, i = pick([0, 1, 2, 3, n - 1]);
    return pick([
      [['set', 'stage', ['cols', idx(cols)], 'x_col']],
      [['set', 'stage', ['rows', i, cols.indexOf('unlock_id')], pick([99999, '101', 0, null, 101])]],
      [['set', 'stage', ['rows', i, cols.indexOf('template')], pick(['T9', null, 'T2', 5])]],
      [['set', 'stage', ['rows'], []]],
      [['set', 'stage', ['rows', i, 0], pick([101, 'x'])]]
    ]);
  },
  param: function () { return [['set', 'stage_param', ['value', 'base_cp'], pick([0, null, '100', -5])]]; },
  room: function () {
    const rows = BASE.room_template.rows, rooms = BASE.room_template.rooms, i = idx(rows);
    return pick([
      [['set', 'room_template', ['rows', i, 'room_cnt'], pick([0, '8', null, 9])]],
      [['set', 'room_template', ['rows', i, 'boss_slot'], pick(['Z', null, 'A'])]],
      [['del', 'room_template', ['rooms', idx(rooms)]]],
      [['del', 'room_template', ['rows', i]]],
      [['set', 'room_template', ['rooms', idx(rooms), 'template'], pick(['T9', null, 'T1'])]],
      [['set', 'room_template', ['rows', i, 'id'], 'T9']]
    ]);
  },
  slot: function () {
    const ms = rowsOf('mon_slot');
    return pick([
      [['del', 'mon_slot', ['rows', idx(ms)]]],
      [['push', 'mon_slot', ['rows'], { id: 'Q', name: 'q', hp: 1, atk: 1, atk_interval_sec: 1, ball_cnt: 1, heavy_pct: 0 }]],
      [['del', 'spr_mon', ['rows', idx(rowsOf('spr_mon'))]]],
      [['set', 'mon_slot', ['rows', idx(ms), 'id'], pick(['Z', null, 5])]]
    ]);
  },
  skill: function () {
    const i = idx(rowsOf('skill'));
    return pick([
      [['set', 'skill', ['rows', i, 'id'], pick(['nobody_s1', 'hero_s4', 'hero\n_s1', 'he\u2028ro_s1', '_s1', 'hero_s1', 5, null, 'x_y_s2', 'hero_s1\n', 'a_s1_s2'])]],
      [['set', 'skill', ['rows', i, 'trigger'], pick(['x', null, 'cooldown', 'on_room'])]],
      [['set', 'skill', ['rows', i, 'trigger_value'], pick([0, null, '3', -1])]],
      [['set', 'skill', ['rows', i, 'effect'], pick(['x', null, 'heal'])]],
      [['set', 'skill', ['rows', i, 'target'], pick(['x', null, 'self'])]],
      [['drop', 'skill']]
    ]);
  },
  rateBox: function () {
    const rows = rowsOf('rate_box'), i = idx(rows);
    const box = pick(['box_helm', 'box_armor', 'box_boots', 'box_weapon']);
    const all = []; rows.forEach(function (x, k) { if (x.box === box) all.push(k); });
    return pick([
      [['set', 'rate_box', ['rows', i, 'rate_pct'], pick([0, '10', null, 5.5, -1])]],
      all.reverse().map(function (k) { return ['del', 'rate_box', ['rows', k]]; }),
      [['set', 'rate_box', ['box_part_rate', idx(BASE.rate_box.box_part_rate), 'rate'], pick([0.5, '0.25', null, 0.2500001])]],
      [['del', 'rate_box', ['box_part_rate']]],
      [['set', 'rate_box', ['box_part_rate'], pick(['x', null, []])]],
      [['drop', 'rate_box']],
      [['set', 'rate_box', ['rows', i, 'box'], pick(['box_ring', null])]]
    ]);
  },
  equip: function () {
    const rows = rowsOf('equip'), i = idx(rows);
    return pick([
      [['set', 'equip', ['rows', i, 'part'], pick(['ring', null, 'Helm', '', 5])]],
      [['set', 'equip', ['rows', i, 'id'], pick(['helm_01', 'helm_0001', 'helm_00a', 'helm_٣٣٣', 'helm_001\n', 'xhelm_001', null, rows[i].part + '_999'])]],
      [['set', 'equip', ['rows', i, 'grade'], pick([7, null, '2'])]],
      [['drop', 'equip']]
    ]);
  },
  sell: function () {
    const i = idx(rowsOf('equip_sell'));
    return pick([[['del', 'equip_sell', ['rows', i]]], [['set', 'equip_sell', ['rows', i, 'sell_gold'], pick([-1, null, '100'])]], [['drop', 'equip_sell']]]);
  },
  eqStat: function () {
    const i = idx(rowsOf('equip_stat'));
    return pick([[['del', 'equip_stat', ['rows', i]]], [['set', 'equip_stat', ['rows', i, 'stat'], pick(['def', null, 'hp'])]], [['drop', 'equip_stat']],
      [['set', 'equip_stat', ['rows', i, 'grade'], pick([9, '1'])]]]);
  },
  eqEnh: function () {
    const rows = rowsOf('equip_enh'), i = idx(rows);
    return pick([
      [['set', 'equip_enh', ['value', 'equip_enh_max'], pick([3, 0, null, '5', 25])]],
      [['del', 'equip_enh', ['rows', i]]],
      [['set', 'equip_enh', ['rows', i, 'cost_gold'], pick([0, null, '100', -5])]],
      [['drop', 'equip_enh']],
      [['del', 'equip_enh', ['value']]]
    ]);
  },
  required: function () {
    return [['drop', pick(['theme', 'spr_char', 'chapter', 'cur', 'role', 'cfg_dungeon', 'cfg_pinball', 'xticket', 'mon_slot', 'stage', 'enh', 'grade', 'char', 'account_level', 'cp', 'deck', 'room_template', 'spr_mon', 'stage_param', 'rate_gacha_main'])]];
  }
};
const KEYS = Object.keys(M);

/* 칸 하나에 값을 하나씩 (무작위로는 드물게 나오는 값까지 모두 지나가게) */
const V = [0, -1, 1, null, '5', '', true, false, 2.5, 'x', [], {}, [3]];
const lastLv = BASE.account_level.rows.length - 1;
const SWEEP = [
  ['rate_gacha_main', ['rows', 0, 'rate_pct'], V.concat([50, 1e-12, '100', -0, BASE.rate_gacha_main.rows[0].rate_pct + 1e-7, BASE.rate_gacha_main.rows[0].rate_pct + 1e-11])], ['rate_gacha_main', ['rows', 1, 'grade'], [1, 9, '2', null, 2.0]],
  ['rate_gacha_main', ['draw_max_cnt'], V.concat([0.5, 10])], ['deck', ['value', 'max_cnt'], V.concat([0.5, 4])], ['deck', ['value', 'min_cnt'], V],
  ['char', ['rows', 0, 'id'], ['Hero', '1abc', '', null, 5, 'a-b', 'rian', 'abc_9', '\u00e9', 'hero\n', '_x', 'a', [], ['hero']]],
  ['char', ['rows', 0, 'use'], V.concat(['1'])], ['char', ['rows', 1, 'grade'], V.concat([9, 6, '3'])], ['char', ['rows', 1, 'role'], V.concat(['xx', 'attack', 'heal'])],
  ['char', ['rows', 1, 'hp'], V], ['char', ['rows', 1, 'atk'], V], ['char', ['rows', 1, 'atk_interval_sec'], V], ['char', ['rows', 1, 'guard_mult'], V],
  ['char', ['rows', 0, 'start'], V], ['char', ['rows', 1, 'start'], V], ['char', ['rows', 0, 'grade'], V.concat([2, '1', 1.0])],
  ['char', ['rows', 8, 'hp'], V], ['char', ['rows', 8, 'use'], V],
  ['char_add', ['rows', 8, 'slot'], ['zz', '', null, 'C05', 5, ['C04'], 'C1', 'C04', true, [], {}]], ['char_add', ['rows', 0, 'atk_type'], V.concat(['magic', 'melee', 'ranged'])],
  ['char_add', ['rows', 0, 'id'], ['nobody', 5, null, 'rian', '']],
  ['enh', ['enh_max'], V.concat([98, 100, '99'])], ['enh', ['rows', 0, 'stat_mult'], V], ['enh', ['rows', 0, 'cost_gold_g1'], V], ['enh', ['rows', 0, 'enh'], V.concat([2])],
  ['xticket', ['rows', 0, 'xticket_cnt'], V], ['xticket', ['rows', 0, 'grade'], V.concat([2, 9])],
  ['account_level', ['rows', 0, 'level'], V.concat([2, '1'])], ['account_level', ['rows', 0, 'need_exp'], V], ['account_level', ['rows', 0, 'stat_mult'], V.concat([0.5, '2'])],
  ['account_level', ['rows', lastLv, 'level'], V.concat([lastLv, lastLv + 1, lastLv + 2])], ['account_level', ['value', 'need_exp_growth'], V.concat([0.9, '1.1'])],
  ['account_level', ['value', 'acc_stat_step'], V], ['account_level', ['value'], V],
  ['cp', ['value', 'k'], V], ['cp', ['value', 'aoe_mult'], V], ['cp', ['value', 'heal_sec'], V], ['cp', ['value', 'solo_mult'], V], ['cp', ['value', 'band'], V.concat([[{ id: 'x' }], 'abc'])],
  ['grant_start', ['rows', 0, 'kind'], V.concat(['cur', 'char', 'gem'])], ['grant_start', ['rows', 0, 'id'], V.concat(['gem', 'ticket', 'box', 'ball', 'hero', 'rian'])],
  ['grant_start', ['rows', 0, 'amount'], V],
  ['cfg_reward', ['value', 'gold'], V.concat([-0, '1', 2])], ['cfg_reward', ['value', 'ticket'], V], ['cfg_reward', ['value'], [null, {}, []]],
  ['cfg_run', ['value', 'ball_cap'], V], ['cfg_run', ['value', 'ball_mult_mode'], V.concat(['avg', 'now', 'AVG'])],
  ['cfg_pinball', ['value', 'fever_ball_cnt'], V], ['cfg_pinball', ['value', 'fever_mult'], V],
  ['cfg_skill', ['rows', 0, 'cutin_sec'], V], ['cfg_skill', ['rows', 0, 'grade'], V.concat([2, 9])], ['cfg_skill', ['value'], [{}, { slot_hold_sec: 1 }]],
  ['stage_param', ['value', 'base_cp'], V],
  ['stage', ['rows', 0, BASE.stage.cols.indexOf('unlock_id')], V.concat([99999, '101', 101, 102])], ['stage', ['rows', 1, BASE.stage.cols.indexOf('template')], V.concat(['T9', 'T2'])],
  ['stage', ['cols', BASE.stage.cols.indexOf('template')], V.concat(['tpl'])], ['stage', ['cols', BASE.stage.cols.indexOf('unlock_id')], V.concat(['unlock'])],
  ['stage', ['rows', 0, 0], V.concat([102])],
  ['room_template', ['rows', 0, 'room_cnt'], V.concat([7, 8, '8', 9])], ['room_template', ['rows', 0, 'boss_slot'], V.concat(['Z', 'A', 'G'])], ['room_template', ['rooms', 0, 'template'], V.concat(['T9', 'T2'])],
  ['room_template', ['rows', 0, 'id'], V.concat(['T9'])],
  ['mon_slot', ['rows', 0, 'id'], V.concat(['Z', 'Q'])], ['spr_mon', ['rows', 0, 'id'], V.concat(['Z'])],
  ['skill', ['rows', 0, 'id'], ['nobody_s1', 'hero_s4', 'hero\n_s1', 'he\u2028ro_s1', 'he\rro_s1', 'he\u2029ro_s1', '_s1', 'hero_s1', 5, null, 'x_y_s2', 'hero_s1\n', 'a_s1_s2', 'rian_s1_s2', 'hero_s0', 'hero_S1', []]],
  ['skill', ['rows', 0, 'trigger'], V.concat(['cooldown', 'always', 'on_hp_below', 'x'])], ['skill', ['rows', 0, 'trigger_value'], V], ['skill', ['rows', 0, 'effect'], V.concat(['cd_cut', 'x'])],
  ['skill', ['rows', 0, 'target'], V.concat(['all_enemies', 'x'])],
  ['rate_box', ['rows', 0, 'rate_pct'], V.concat([5.5, '10'])], ['rate_box', ['rows', 0, 'box'], V.concat(['box_ring', 'box_armor'])], ['rate_box', ['box_part_rate', 0, 'rate'], V.concat([0.5, '0.25', 0.2500001, 0.2505])], ['rate_box', ['rows', 1, 'rate_pct'], [BASE.rate_box.rows[1].rate_pct + 1e-5, BASE.rate_box.rows[1].rate_pct + 1e-8]],
  ['rate_box', ['box_part_rate'], [null, [], 'x', 0, {}]],
  ['equip', ['rows', 0, 'part'], ['ring', null, 'Helm', '', 5, 'armor', true, [], 'helm_']], ['equip', ['rows', 0, 'id'], ['helm_01', 'helm_0001', 'helm_00a', 'helm_\u0663\u0663\u0663', 'helm_001\n', 'xhelm_001', null, 'helm_999', 5, 'helm001', '_001']],
  ['equip', ['rows', 0, 'grade'], V.concat([7, '2'])],
  ['equip_sell', ['rows', 0, 'sell_gold'], V], ['equip_sell', ['rows', 0, 'grade'], V.concat([9])],
  ['equip_stat', ['rows', 0, 'stat'], V.concat(['def', 'hp', 'atk'])], ['equip_stat', ['rows', 0, 'grade'], V.concat([9])], ['equip_stat', ['rows', 0, 'part'], V.concat(['ring'])],
  ['equip_enh', ['value', 'equip_enh_max'], V.concat([3, 25, '5'])], ['equip_enh', ['rows', 0, 'cost_gold'], V], ['equip_enh', ['rows', 0, 'level'], V.concat([1])], ['equip_enh', ['value'], V]
];
const DROPS = ['theme', 'spr_char', 'chapter', 'cur', 'role', 'cfg_dungeon', 'cfg_pinball', 'xticket', 'mon_slot', 'stage', 'enh', 'grade', 'char', 'account_level', 'cp', 'deck', 'room_template',
  'spr_mon', 'stage_param', 'rate_gacha_main', 'char_add', 'char_slot', 'cfg_skill', 'skill', 'rate_box', 'equip', 'equip_sell', 'equip_stat', 'equip_enh', 'grant_start', 'cfg_reward', 'cfg_run',
  'cfg_skill_cd', 'cfg_view', 'spr_mon_codex16', 'cfg_inventory'];

const cases = [{ ops: [], out: run([]) }];
for (const sw of SWEEP) for (const v of sw[2]) { const ops = usable([['set', sw[0], sw[1], v]]); if (ops.length) cases.push({ ops: ops, out: run(ops) }); }
for (const sw of SWEEP) { const ops = usable([['del', sw[0], sw[1]]]); if (ops.length) cases.push({ ops: ops, out: run(ops) }); }
for (const d of DROPS) cases.push({ ops: [['drop', d]], out: run([['drop', d]]) });
cases.push({ ops: usable([['push', 'rate_gacha_main', ['rows'], { grade: 1, rate_pct: 0 }]]), out: null });
cases.push({ ops: usable([['set', 'rate_gacha_main', ['rows', 2, 'grade'], 1]]), out: null });
cases.push({ ops: usable([['set', 'stage', ['rows', 0, BASE.stage.cols.indexOf('unlock_id')], 99999], ['set', 'stage', ['rows', 1, BASE.stage.cols.indexOf('unlock_id')], 88888]]), out: null });
cases.push({ ops: usable([['set', 'stage', ['rows'], []], ['set', 'stage', ['cols'], 'x']]), out: null });
cases.push({ ops: usable([['set', 'char', ['rows', 1, 'start'], 1], ['set', 'char', ['rows', 1, 'grade'], 2]]), out: null });
cases.push({ ops: usable([['push', 'equip_enh', ['rows'], { grade: 1, level: 0, cost_gold: 5 }]]), out: null });
if (cases[0].out === 'throw' || cases[0].out.length) throw new Error('지금 표가 검사를 지나지 않는다');
for (const c of cases) if (c.out === null) c.out = run(c.ops);
for (const k of KEYS) for (let j = 0; j < 6; j++) { const ops = usable(M[k]()); cases.push({ ops: ops, out: run(ops) }); }   // 갈래마다 몇 번씩
for (let j = 0; j < 220; j++) {   // 섞어서
  const n = 2 + Math.floor(r() * 3), all = [];
  for (let q = 0; q < n; q++) for (const op of M[pick(KEYS)]()) all.push(op);
  const ops = usable(all);
  cases.push({ ops: ops, out: run(ops) });
}

const golden = {
  note: 'Tools/golden/make_u3b.js가 HTML 빌드의 js/rules.js를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
  node: process.version,
  src: [srcInfo('js/rules.js'), srcInfo('tools/sim_dungeon.js'), srcInfo('tools/build_data.js')],
  cases: cases
};
const file = path.join(outDir, 'u3b_validate.json');
fs.writeFileSync(file, JSON.stringify(golden) + '\n');
const thrown = cases.filter(function (c) { return c.out === 'throw'; }).length;
const msgs = cases.reduce(function (a, c) { return a + (c.out === 'throw' ? 0 : c.out.length); }, 0);
const kinds = {}; for (const c of cases) if (c.out !== 'throw') for (const m of c.out) kinds[m.replace(/[ (].*$/, '')] = 1;
console.log(path.relative(repo, file) + ': 판 ' + cases.length + '개 (멈춤 ' + thrown + ', 검사 글 ' + msgs + '줄, 글의 머리 ' + Object.keys(kinds).length + '가지), ' + fs.statSync(file).size + '바이트');
