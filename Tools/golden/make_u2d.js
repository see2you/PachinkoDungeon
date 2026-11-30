#!/usr/bin/env node
/* U2-d(판 사이의 규칙: 뽑기, 강화, 인벤토리와 상자, 장비, 덱 편성, 전투력, 계정 레벨, 스킬, 스테이지 진행과 구슬)의 기준 결과 파일을 만든다.
   HTML 빌드의 js/rules.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u2d.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u2d_rules.json
     pow        Math.pow의 입력과 결과 (16진수 비트). V8의 pow는 fdlibm과 한 줄이 달라 따로 맞춘다
     fixed      저장 없이 표만으로 셈하는 함수들의 결과, 한 줄씩 (levelInfo, charStats, charCp, cpBand, rateTable, enhCost, 장비의 비율과 값,
                stageDef, contentStage, towerFloorRow, towerStage, skillsOf, cutinOf, scaleReward, rollOne, rollBox)
     stageJson  stageDef 등이 낸 객체 그대로 (C#이 던전 규칙에 넘기는 모양과 같은지 PD.Data의 DungeonJson으로 견준다)
     scenarios  저장 하나에 규칙 함수를 무작위 차례로 부른 판들. 판마다:
                tables  표를 일부러 바꾼 판이면 바꾼 표의 JSON 글 (갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다)
                seed    규칙이 쓰는 난수의 씨앗 (Math.random도 이것으로 바꿔 둔다), ops: [함수, 인자…], out: 결과 한 줄 + 저장의 지문,
                dumps   25번마다와 마지막의 저장 전체, partyJson: partyOf가 낸 객체 그대로 (앞의 몇 번)
   수는 모두 JS의 String(수)로 적는다. C#은 PD.Core.JsNum.ToString으로 같은 글을 만들어 견준다.
   난수는 tools/sim_dungeon.js의 makeRand(씨앗)다 (U2-a에서 C#의 Lcg와 같음을 확인). */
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
const U = function (x) { return x === undefined ? '-' : String(x); };     // 칸이 없으면 '-'
const hex = function (x) { const b = Buffer.alloc(8); b.writeDoubleBE(x); return b.toString('hex'); };
const freshTables = function () { return JSON.parse(JSON.stringify(loadTables())); };

/* ───── 결과를 글로 (C#의 U2dRulesTests가 같은 글을 만든다) ───── */

function fLevel(r) { return [S(r.level), S(r.cur), S(r.need), B(r.max), S(r.ratio), S(r.statMult)].join(' '); }
function fStats(s) { return [s.id, U(s.name), S(s.grade), U(s.role), S(s.enh), s.atkType, S(s.hp), S(s.atk), S(s.cd), S(s.guard), B(s.aoe), S(s.heal), S(s.healCd), S(s.healPs)].join(' '); }
function fSkill(k) {
  return [k.id, S(k.kind), k.name, U(k.trigger), S(k.triggerValue), S(k.prefill), S(k.prefillGap), S(k.fx), k.desc,
    k.effects.map(function (e) { return [S(e.no), U(e.target), U(e.effect), S(e.value), e.unit, S(e.dur)].join('/'); }).join(';')].join('|');
}
function fCutin(c) { return c ? [B(c.use), S(c.sec), S(c.fxSec), S(c.perRun), S(c.gap)].join(',') : 'null'; }
// 던전 규칙이 읽는 칸은 dungeon_core.js가 읽는 대로 (guard || 1 등). PD.Data의 DungeonJson.Member와 같다
function fMember(p) {
  return [p.id, S(p.grade), S(p.hp), S(p.atk), S(p.cd), S(p.heal), S(p.healCd || 0), S(p.guard || 1), U(p.name), U(p.role), S(p.enh), p.atkType, B(p.aoe), S(p.healPs),
    fCutin(p.cutin), p.skills.map(fSkill).join('#')].join(' ');
}
function fStage(d) {
  if (!d) return 'null';
  const rooms = d.rooms.map(function (r) { return r.kind + ':' + r.mobs.join('') + ':' + S(r.extra || 0); }).join(',');
  const mobs = Object.keys(d.mobs).map(function (k) { const m = d.mobs[k]; return [m.id, U(m.name), U(m.species), S(m.hp), S(m.atk), S(m.cd), S(m.balls), S(m.heavy || 0)].join(':'); }).join(',');
  const f = d.first ? [S(d.first.gold), S(d.first.box), S(d.first.ticket)].join(',') : '-';
  return [S(d.id), d.label, U(d.chapter), U(d.stage), U(d.kind), U(d.template), U(d.chapterName), U(d.theme), U(d.themeName), S(d.roomScale),
    S(d.hpMult || 1), S(d.atkMult || 1), S(d.rewardMult), S(d.recCp), U(d.unlockId), f, B(d.noBalls), U(d.dungeon), U(d.tier), U(d.refStageId), B(d.tower), U(d.floor), B(d.boss),
    d.extraSlots.join(''), rooms, mobs].join(' ');
}
function fTier(r) { return r ? [S(r.id), U(r.tier !== undefined ? r.tier : r.floor), U(r.template), S(r.ref_stage_id), S(r.chapter_ref), S(r.hp_mult), S(r.atk_mult), S(r.rec_cp), U(r.unlock_id), U(r.boss)].join(' ') : 'null'; }
function fOk(r) { return B(r.ok) + ' ' + r.reason; }
function fEnh(r) { return [B(r.ok), r.reason, U(r.cost), U(r.lack), U(r.enh)].join(' '); }
function fBulk(p) { return [U(p.ok === undefined ? undefined : B(p.ok)), S(p.steps), S(p.gold), S(p.from), S(p.to)].join(' '); }
function fGacha(r) { return fOk(r) + ' ' + r.results.map(function (x) { return [x.id, S(x.grade), x.kind, S(x.dupe_cnt), S(x.xticket_cnt), B(x.joined)].join(':'); }).join(','); }
function fBoxes(b) { return Object.keys(b).map(function (k) { return k + '=' + S(b[k]); }).join(','); }
function fOpen(r) { return [fOk(r), S(r.sold), S(r.gold), r.items.map(function (x) { return [x.box, x.id, x.part, S(x.grade), B(x.sold)].join(':'); }).join(',')].join(' '); }
function fSell(r) { return [fOk(r), S(r.gold), S(r.n)].join(' '); }
function fBulkPlan(p) { return [S(p.n), S(p.gold), S(p.skipped), S(p.high), p.ids.join(','), p.uids.join(',')].join(' '); }
function fBulkSell(r) { return [fOk(r), S(r.n), S(r.gold), S(r.skipped)].join(' '); }
function fInv(list) {
  return S(list.length) + ' ' + list.slice(0, 40).map(function (x) { return [x.key, U(x.uid), x.id, x.part, S(x.grade), S(x.n), S(x.lock), S(x.fresh), S(x.got), S(x.enh), x.by, U(x.name)].join(':'); }).join(',');
}
function fOptions(list) {
  return S(list.length) + ' ' + list.slice(0, 30).map(function (x) { return [x.key, x.uid, x.id, x.part, S(x.grade), S(x.enh), x.by, S(x.lock), S(x.n), S(x.ratio), B(x.cur), U(x.name)].join(':'); }).join(',');
}
function fEquipOn(r) { return [fOk(r), U(r.uid), U(r.from), U(r.part)].join(' '); }
function fPlan(p) { return [fOk(p), S(p.steps), S(p.gold), S(p.from), S(p.to), S(p.lack), S(p.next)].join(' '); }
function fEnhance(r) { return [fOk(r), U(r.lack), U(r.uid), U(r.key), S(r.steps), S(r.gold), U(r.from), U(r.to)].join(' '); }
function fItem(x) { return x ? [x.key, x.uid, x.id, x.part, S(x.grade), S(x.enh), x.by, S(x.lock), S(x.n)].join(':') : 'null'; }
function fChanged(r) { return B(r.ok) + ' ' + r.changed.join(','); }
function fSortie(r) { return [fOk(r), r.id === null ? 'null' : S(r.id)].join(' '); }
function fClear(r) {
  const w = r.rewards ? [S(r.rewards.gold), S(r.rewards.box), S(r.rewards.ticket), fBoxes(r.rewards.boxes)].join(',') : 'null';
  return [B(r.first), w, r.unlocked === null ? 'null' : S(r.unlocked)].join(' ');
}
function fRate(rows) {
  return rows.map(function (g) { return [S(g.grade), U(g.name), S(g.rate_pct), S(g.xticket_cnt), g.chars.map(function (c) { return c.id + '=' + S(c.rate_pct); }).join('/')].join(':'); }).join(',');
}

/* 저장 전체를 글로 (차례는 JS 객체의 차례 그대로) */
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

/* ───── pow ───── */

function powCases() {
  const out = [], r = makeRand(4242);
  const add = function (x, y) { out.push([hex(x), hex(y), hex(Math.pow(x, y))]); };
  // 규칙이 실제로 쓰는 꼴: (1 + acc_stat_step)^(레벨 − 1), chapter_growth_last^(c − 500)
  for (let k = 0; k <= 3000; k += 7) { add(1.01, k); add(1.0249999999999968, k); }
  for (let i = 0; i < 1500; i++) add(1 + r() * 0.05, Math.floor(r() * 20000));
  for (let i = 0; i < 1500; i++) add((r() * 2 - 1) * Math.pow(10, r() * 40 - 20), (r() * 2 - 1) * Math.pow(10, r() * 3));
  for (let i = 0; i < 500; i++) add(r() * 1e-305, r() * 4 - 2);
  // fdlibm과 V8이 다른 입력 (V8의 식: r = Divide(z*t1, (t1 - two) - (w + z*w)))
  for (const k of [11, 16, 26, 33, 38, 40, 62]) add(1.01, k);
  const sp = [0, -0, 1, -1, 2, -2, 0.5, -0.5, 3, -3, Infinity, -Infinity, NaN, 1e300, -1e300, 1e-310, -1e-310, 2.5, Math.pow(2, 53), Math.pow(2, 64) + 1, 4294967296.5];
  for (const a of sp) for (const b of sp) add(a, b);
  return out;
}

/* ───── 표만으로 셈하는 것 ───── */

function fixedLines(db, stageJson) {
  const L = [];
  const r = makeRand(777);
  // 계정 레벨 (표의 마지막 줄 뒤는 levelExtend와 Math.pow)
  const cumLast = db.lvCum[db.lvCum.length - 1];
  const exps = [0, -5, 1, 10606, 10607, 10608, 123456, cumLast - 1, cumLast, cumLast + 1, cumLast * 1.5, cumLast * 3, 7.5, NaN];
  for (let i = 0; i < 60; i++) exps.push(Math.floor(r() * cumLast * 2.2));
  for (const e of exps) L.push('levelInfo ' + S(e) + ' ' + fLevel(R.levelInfo(db, e)));
  for (const lv of [1, 2, 50, 1599, 1600, 1601, 1602, 1700, 2500, 4000]) L.push('levelStatMult ' + S(lv) + ' ' + S(R.levelStatMult(db, lv)));
  // 능력치와 전투력
  const ids = db.chars.filter(function (c) { return c.hp > 0; }).map(function (c) { return c.id; });
  const ems = [undefined, { hp: 1.2, atk: 1.5 }, { hp: 0, atk: 2.25 }, { hp: 1.0329, atk: 0 }];
  for (const id of ids) for (const enh of [0, 1, 5, 50, 99, 150, undefined]) for (const acc of [undefined, 1, 1.37, 0]) for (let ei = 0; ei < ems.length; ei++) {
    const em = ems[ei];
    L.push(['charStats', id, U(enh), U(acc), S(ei), fStats(R.charStats(db, id, enh, acc, em)), S(R.charCp(db, id, enh, acc, em))].join(' '));
  }
  for (const cp of [0, 50, 89.9, 90, 100, 109.99, 110, 1e9]) for (const rec of [0, 100, -1]) { const b = R.cpBand(db, cp, rec); L.push('cpBand ' + S(cp) + ' ' + S(rec) + ' ' + (b ? b.id : 'null')); }
  L.push('rateTable ' + fRate(R.rateTable(db)));
  for (const c of db.chars) if (c.use === 1) for (let e = 0; e <= 101; e += (e < 5 ? 1 : 12)) L.push('enhCost ' + c.id + ' ' + S(e) + ' ' + S(R.enhCost(db, c.id, e)));
  // 장비
  for (const p of R.PARTS.concat(['ring'])) {
    L.push('eqStatOf ' + p + ' ' + R.eqStatOf(db, p));
    for (let g = 0; g <= 7; g++) for (const e of [0, 1, 7, 20, 21, undefined]) L.push('eqRatio ' + p + ' ' + S(g) + ' ' + U(e) + ' ' + S(R.eqRatio(db, p, g, e)));
  }
  for (let g = 0; g <= 7; g++) {
    L.push('sellGold ' + S(g) + ' ' + S(R.sellGold(db, g)));
    for (const lv of [0, 1, 10, 19, 20, 21]) L.push('eqEnhCost ' + S(g) + ' ' + S(lv) + ' ' + S(R.eqEnhCost(db, g, lv)) + ' ' + S(R.eqSpent(db, g, lv)) + ' ' + S(R.itemSellGold(db, { g: g, enh: lv })));
  }
  // 스테이지
  const n = db.stageRows.length, sids = [101, 102, 109, 110, 201, 305, 1210, 50009, 50010, 99999, 0];
  for (let i = 0; i < 120; i++) sids.push(db.stageRows[Math.floor(r() * n)][0]);
  for (const id of sids) {
    const d = R.stageDef(db, id);
    L.push(['stageDef', S(id), R.stageLabel(db, id), S(R.unlockNeed(db, id)), fStage(d)].join(' '));
    if (d && stageJson.length < 12) stageJson.push({ call: ['stageDef', id], json: JSON.stringify(d) });
  }
  for (const i of [-1, 0, 1, 5, n - 1, n, n + 3]) L.push('stageAt ' + S(i) + ' ' + S(R.stageAt(db, i)));
  for (const dg of ['gold', 'equip', 'x']) {
    L.push('rdTierCnt ' + dg + ' ' + S(R.rdTierCnt(db, dg)));
    for (const t of [0, 1, 2, 3, 57, 250, 499, 500, 501]) {
      const d = R.contentStage(db, dg, t);
      L.push(['contentStage', dg, S(t), fTier(R.rdTierRow(db, dg, t)), fStage(d)].join(' '));
      if (d && stageJson.length < 18) stageJson.push({ call: ['contentStage', dg, t], json: JSON.stringify(d) });
    }
  }
  const floors = [0, 1, 2, 9, 10, 11, 99, 100, 101, 110, 150, 200, 999, 1000, 4979, 4980, 4981, 4990, 5000, 6000, 12345, 99999];
  for (let i = 0; i < 40; i++) floors.push(1 + Math.floor(r() * 20000));
  for (const f of floors) {
    const d = R.towerStage(db, f);
    L.push(['tower', S(f), fTier(R.towerFloorRow(db, f)), fStage(d)].join(' '));
    if (d && stageJson.length < 24) stageJson.push({ call: ['towerStage', f], json: JSON.stringify(d) });
  }
  // 스킬, 컷인, 보상 배율
  for (const c of db.chars) L.push('skillsOf ' + c.id + ' ' + R.skillsOf(db, c.id).map(fSkill).join('#'));
  for (const g of [0, 1, 2, 3, 4, 5, 6, 7]) L.push('cutinOf ' + S(g) + ' ' + fCutin(R.cutinOf(db, g)));
  for (const k of ['gold', 'exp', 'box', 'ticket', 'x']) for (const a of [0, 7, 1234.5, 99]) for (const m of [undefined, 0, 1, 1.5, 2.475, -1]) L.push('scaleReward ' + k + ' ' + S(a) + ' ' + U(m) + ' ' + S(R.scaleReward(db, k, a, m)));
  // 캐릭터 표 (buildChars: char + char_add + char_slot)
  // (표의 null과 없는 칸은 '-'. C#은 수의 칸에서 둘 다 NaN으로 담는다: RulesDb의 설명)
  const V = function (x) { return x === null || x === undefined ? '-' : String(x); };
  for (const c of db.chars) L.push('char ' + [c.id, V(c.name), V(c.grade), V(c.role), V(c.sort), V(c.use), V(c.hp), V(c.atk), V(c.atk_interval_sec), V(c.guard_mult),
    V(c.basic_aoe), V(c.heal_mult), V(c.heal_sec), V(c.start), V(c.atk_type), V(c.slot), V(c.tmp), V(c.order)].join(' '));
  // 경계의 난수: 누적 확률과 똑같은 값이 나오면 (r < acc라서) 다음 칸이다
  const seq = function (vals) { let i = 0; return function () { return vals[i++ % vals.length]; }; };
  const hexes = function (vals) { return vals.map(hex).join(','); };
  const exact = function (b, k) {   // x * k === b가 되는 x (b / k 둘레의 double을 찾는다)
    let x = b / k; const f = new Float64Array(1), u = new BigInt64Array(f.buffer);
    for (let d = -40; d <= 40; d++) { f[0] = b / k; u[0] += BigInt(d); if (f[0] * k === b) return f[0]; }
    return x;
  };
  {
    const vals = []; let acc = 0;
    for (const row of db.rate) { if (row.rate_pct <= 0) continue; acc += row.rate_pct; vals.push(exact(acc, 100), 0.5, exact(acc, 100) * (1 - 1e-15), 0.999); }
    const t = R.newSave(db); t.cur.ticket = vals.length / 2;
    const ids = []; const rs = seq(vals); while (t.cur.ticket > 0) for (const x of R.gachaDraw(db, t, 10, rs).results) ids.push(x.id);
    L.push('edgeRollOne ' + hexes(vals) + ' ' + ids.join(','));
  }
  {
    const vals = [0.25, 0.5, 0.75, 0, 0.9999999999999999, 0.1, 0.24999999999999997];
    const t = R.newSave(db);
    L.push('edgeAddBoxes ' + hexes(vals) + ' ' + fBoxes(R.addBoxes(db, t, vals.length, seq(vals))));
  }
  for (const b of R.BOX_IDS) {
    const vals = []; let acc = 0;
    for (const x of db.boxRate[b]) { acc += x[1]; vals.push(acc, 0.5, 0, 0.999); }
    const rs = seq(vals), got = [];
    for (let i = 0; i < vals.length / 2; i++) { const e = R.rollBox(db, b, rs); got.push(e ? e.id : 'null'); }
    L.push('edgeRollBox ' + b + ' ' + hexes(vals) + ' ' + got.join(','));
  }
  // 뽑기 한 개와 상자 한 개 (난수를 같은 차례로 쓰는지)
  const rr = makeRand(2468);
  // rollOne은 내보내지 않아 뽑기(gachaDraw: 한 번에 rollOne 하나)로 본다. 뽑기권 3,000장을 10장씩
  const tmp = R.newSave(db); tmp.cur.ticket = 3000;
  const rolls = []; while (tmp.cur.ticket > 0) for (const x of R.gachaDraw(db, tmp, 10, rr).results) rolls.push(x.id);
  L.push('rollOne ' + rolls.join(','));
  for (const b of R.BOX_IDS.concat(['box_ring', 'box'])) {
    const got = []; for (let i = 0; i < 400; i++) { const e = R.rollBox(db, b, rr); got.push(e ? e.id : 'null'); }
    L.push('rollBox ' + b + ' ' + got.join(','));
  }
  return L;
}

/* ───── 저장 하나에 규칙을 무작위로 ───── */

function variantTables(kind) {
  const t = freshTables(), changed = [];
  const mark = function (name) { if (changed.indexOf(name) < 0) changed.push(name); };
  if (kind === 'v1') {
    // 시작 지급에 상자와 캐릭터, 구슬의 한도와 'now', 상자 확률의 합이 100이 아님, 몇 등급에 장비가 없음, 스킬 없이
    t.grant_start.rows.push({ kind: 'cur', id: 'box', amount: 5 }, { kind: 'char', id: 'rian', amount: 1 }, { kind: 'cur', id: 'gold', amount: 50000 }); mark('grant_start');
    t.cfg_run.value.ball_cap = 300; t.cfg_run.value.ball_mult_mode = 'now'; mark('cfg_run');
    for (const r of t.rate_box.rows) if (r.box === 'box_boots') r.rate_pct = r.rate_pct * 1.5;
    t.rate_box.box_part_rate = [{ box: 'box_helm', rate: 0.4 }, { box: 'box_armor', rate: 0.1 }, { box: 'box_boots', rate: 0.2 }, { box: 'box_weapon', rate: 0.3 }]; mark('rate_box');
    t.equip.rows = t.equip.rows.filter(function (e) { return !(e.part === 'weapon' && (e.grade === 3 || e.grade === 4)) && !(e.part === 'helm' && e.grade <= 2); }); mark('equip');
    t.equip_stat.rows = t.equip_stat.rows.filter(function (e) { return !(e.part === 'boots' && e.grade === 2); }); mark('equip_stat');
    t.equip_enh.rows = t.equip_enh.rows.filter(function (e) { return !(e.grade === 2 && e.level === 3); }); mark('equip_enh');
    t.cfg_skill.value.skill_use = 0; mark('cfg_skill');
    t.cfg_reward.value.exp = 1; mark('cfg_reward');
  } else if (kind === 'v2') {
    // 강화 최대 5(교환 티켓 갈래), 덱 3명·최소 2명·위 5명, 끝이 null이 아닌 전투력 띠, 쿨타임 표 없음, 여러 줄의 스킬
    t.enh.enh_max = 5; mark('enh');
    t.deck.value.max_cnt = 3; t.deck.value.min_cnt = 2; t.deck.value.auto_top = 5; mark('deck');
    t.cp.value.band = [{ id: 'low', name: '낮다', max_ratio: 0.9 }, { id: 'mid', name: '보통', max_ratio: 1.2 }]; mark('cp');
    delete t.cfg_skill_cd;
    t.skill.rows = t.skill.rows.concat([
      { id: 'hero_s1', eff_no: 2, name: '베기', trigger: 'cooldown', trigger_value: 4, target: 'front_enemy', effect: 'dmg', value: 1.2, value_unit: 'atk', duration_sec: 0, fx: 1, desc: '' },
      { id: 'hero_s1', eff_no: 1, name: '베기', trigger: 'cooldown', trigger_value: 4, target: 'self', effect: 'atk_up', value: '0.1', value_unit: '', duration_sec: 3, fx: 1, desc: '시험' },
      { id: 'hero_s2', eff_no: '', name: '', trigger: 'always', trigger_value: '', target: 'self', effect: 'guard', value: 0.2, value_unit: null, duration_sec: null, fx: '', desc: null },
      { id: 'rian_s1', eff_no: 1, name: '방패', trigger: 'on_room', trigger_value: 0, target: 'all_allies', effect: 'shield', value: 0.1, value_unit: 'maxhp', duration_sec: 5, fx: 2, desc: 'x' },
      { id: 'x_y_s3', eff_no: 1, name: '', trigger: 'cooldown', trigger_value: 9, target: 'self', effect: 'heal', value: 1, value_unit: 'atk', duration_sec: 0, fx: 0, desc: '' },
      { id: 'sena_s4', eff_no: 1, name: '', trigger: 'cooldown', trigger_value: 9, target: 'self', effect: 'heal', value: 1, value_unit: 'atk', duration_sec: 0, fx: 0, desc: '' }
    ]); mark('skill');
  }
  if (kind === 'v3') {
    // 값이 같은 장비가 많게 (강화가 비율을 바꾸지 않음, 파츠마다 등급이 달라도 비율이 같음), 판매 환급 0.333, 능력치가 같은 캐릭터, 방의 차례를 뒤집은 표
    t.equip_enh.value.equip_enh_step = 0; mark('equip_enh');
    const pct = { helm: 3, armor: 4, boots: 2, weapon: 5 };
    for (const r of t.equip_stat.rows) r.base_pct = pct[r.part]; mark('equip_stat');
    t.equip_sell.value.sell_refund = 0.333; mark('equip_sell');
    const hero = t.char.rows.filter(function (c) { return c.id === 'hero'; })[0];
    t.char.rows.push(Object.assign({}, hero, { id: 'hero_b', name: '주인공 둘', start: 0 })); mark('char');
    t.content_template.rooms.reverse(); mark('content_template');
    t.room_template.rooms.reverse(); mark('room_template');
  }
  const over = {};
  for (const name of changed) over[name] = JSON.stringify(t[name]);
  return { tables: t, over: over, removed: kind === 'v2' ? ['cfg_skill_cd'] : [] };
}

function runScenario(sc) {
  const v = variantTables(sc.variant);
  const db = R.createDb(v.tables);
  const pr = makeRand(sc.opSeed), rr = makeRand(sc.seed);
  const saveRandom = Math.random;
  Math.random = rr;   // 기본값으로 Math.random을 쓰는 함수(stageClear, newSave의 상자)도 같은 난수를 쓰게
  const save = R.newSave(db);
  const ops = [], out = [], dumps = {}, partyJson = {};
  const pick = function (a) { return a[Math.floor(pr() * a.length)]; };
  const owned = function () { return Object.keys(save.chars); };
  const pickChar = function () { const x = pr(); if (x < 0.85) return pick(owned()); if (x < 0.95) return pick(db.pool).id; return 'nobody'; };
  const pickPart = function () { return pr() < 0.95 ? pick(R.PARTS) : 'ring'; };
  const pickKey = function (part) {
    const x = pr();
    if (x < 0.06) return pick(['u:e999', 's:helm_999', 'x', 's:', 'u:']);
    const list = R.invList(db, save, 'grade').filter(function (e) { return !part || e.part === part; });
    if (!list.length) return 's:helm_001';
    return pick(list).key;
  };
  const pickUid = function () {
    const ks = Object.keys(save.inv.items), free = ks.filter(function (u) { return !save.inv.items[u].by; });
    const x = pr();
    if (x < 0.6 && free.length) return pick(free);
    return ks.length && x < 0.92 ? pick(ks) : 'e999';
  };
  const pickCount = function () { return pick([1, 1, 2, 5, 10, 0, 3.7, null, 100]); };
  const W = [
    ['give', 7], ['gacha', 8], ['grantChar', 2], ['enhOnce', 6], ['enhBulk', 4], ['enhCheck', 2], ['enhBulkPlan', 2], ['canEnh', 1], ['drawCount', 1],
    ['addBoxes', 7], ['addBoxesOf', 2], ['openBoxes', 11], ['autoSell', 1], ['sellEquip', 3], ['bulkSellPlan', 2], ['bulkSell', 1],
    ['setLock', 2], ['clearFresh', 1], ['invList', 3], ['equipOptions', 3], ['equipOn', 10], ['equipOff', 3], ['equipDiff', 2],
    ['eqEnhPlan', 2], ['equipEnhance', 6], ['sellItem', 3], ['setItemLock', 2], ['recommendEquip', 4], ['recommendDeckEquip', 4],
    ['equipBetter', 2], ['keyItem', 2], ['deckAdd', 5], ['deckRemove', 3], ['deckMove', 3], ['deckResetOrder', 1], ['deckAuto', 3],
    ['deckRefresh', 1], ['recommendOrder', 2], ['deckCp', 2], ['ownedCp', 2], ['partyOf', 2], ['stageClear', 5], ['stageFail', 2],
    ['sortieCheck', 1], ['autoNext', 1], ['ballGain', 3], ['ballUse', 2], ['ballMult', 1], ['levelInfo', 1], ['accMult', 1], ['canEnter', 1]
  ];
  if (sc.variant === 'v3') W.push(['equipOn', 10], ['recommendDeckEquip', 6], ['equipOptions', 4], ['sellItem', 4], ['stageDef', 1], ['contentStage', 1], ['towerStage', 1]);
  let wsum = 0; for (const w of W) wsum += w[1];
  const chooseOp = function () { let x = pr() * wsum; for (const w of W) { x -= w[1]; if (x < 0) return w[0]; } return W[W.length - 1][0]; };

  function argsFor(op) {
    switch (op) {
      case 'give': { const k = pick(['gold', 'gold', 'exp', 'ticket']); const a = k === 'gold' ? Math.floor(pr() * 3e6) : k === 'exp' ? Math.floor(pr() * (sc.bigExp ? 4e9 : 3e6)) : 1 + Math.floor(pr() * 12); return [k, a]; }
      case 'gacha': return [pick([1, 1, 10, 10, 6, 0, 25])];
      case 'grantChar': return [pick(db.pool).id];
      case 'enhOnce': case 'enhBulk': case 'enhCheck': case 'enhBulkPlan': case 'canEnh': case 'ownedCp': case 'recommendEquip': case 'deckAdd': case 'deckRemove': return [pickChar()];
      case 'addBoxes': return [pick([1, 3, 10, 0, 2.5, -2])];
      case 'addBoxesOf': return [pick(R.BOX_IDS.concat(['box_ring'])), pick([1, 4, 0, 2.9])];
      case 'openBoxes': return [pick(R.BOX_IDS.concat(['all', 'all', 'box_ring'])), pickCount()];
      case 'autoSell': return [pick([0, 0, 1, 2, 3])];
      case 'sellEquip': { const ks = Object.keys(save.inv.stacks); return [ks.length && pr() < 0.9 ? pick(ks) : 'helm_999', pickCount()]; }
      case 'bulkSellPlan': case 'bulkSell': return [pick([[1], [1, 2], [1, 2, 3], [2, 4, 5], [6], [1, 2, 3, 4, 5, 6]]), pick([R.PARTS.slice(), R.PARTS.slice(), ['helm'], ['armor', 'weapon'], []])];
      case 'setLock': { const ks = Object.keys(save.inv.stacks); return [ks.length ? pick(ks) : 'helm_999', pr() < 0.6]; }
      case 'invList': return [pick(['grade', 'part', 'enh', 'got', 'x']), pick([[], ['helm'], ['boots', 'weapon']]), pick([[], [1], [2, 3], [4, 5, 6]])];
      case 'equipOptions': case 'equipBetter': return [pickChar(), pickPart()];
      case 'equipOn': { const p = pickPart(); return [pickChar(), pickKey(p)]; }
      case 'equipOff': return [pickChar(), pickPart()];
      case 'equipDiff': { const p = pickPart(); return [pickChar(), p, pickKey(p)]; }
      case 'eqEnhPlan': case 'equipEnhance': return [pickKey(), pick([1, 1, 3, 'all', 0, 2.5, null, 25])];
      case 'sellItem': return [pickUid()];
      case 'setItemLock': return [pickUid(), pr() < 0.5];
      case 'keyItem': return [pickKey()];
      case 'deckMove': { const n = save.deck.length; return [pick([0, 1, 2, 3, -1, n]), pick([0, 1, 2, 3, 9, -2])]; }
      case 'recommendOrder': { const ks = owned(); const k = Math.min(ks.length, 1 + Math.floor(pr() * 4)); const ids = []; while (ids.length < k) { const id = pick(ks); if (ids.indexOf(id) < 0) ids.push(id); } return [ids]; }
      case 'deckCp': return [pr() < 0.5 ? null : save.deck.slice().reverse()];
      case 'stageClear': { const x = pr(); return [x < 0.8 ? R.nextStageId(db, save) : x < 0.9 ? db.stageRows[Math.floor(pr() * 40)][0] : 99999]; }
      case 'ballGain': return [pick([0, 5, 37, 120, 400, 2.5, null]), pick([1, 1.5, 0, null, 2.475])];
      case 'ballUse': return [pick([1, 10, 100, 1000, 0, null, 7.9])];
      case 'stageDef': return [db.stageRows[Math.floor(pr() * db.stageRows.length)][0]];
      case 'contentStage': return [pick(['gold', 'equip']), 1 + Math.floor(pr() * 500)];
      case 'towerStage': return [1 + Math.floor(pr() * 6000)];
      default: return [];
    }
  }

  function exec(op, a) {
    switch (op) {
      case 'give': save.cur[a[0]] = save.cur[a[0]] + a[1]; return S(save.cur[a[0]]);
      case 'setCur': save.cur[a[0]] = a[1]; return S(save.cur[a[0]]);
      case 'stageDef': return fStage(R.stageDef(db, a[0]));
      case 'contentStage': return fStage(R.contentStage(db, a[0], a[1]));
      case 'towerStage': return fStage(R.towerStage(db, a[0]));
      case 'gacha': return fGacha(R.gachaDraw(db, save, a[0], rr));
      case 'grantChar': { const g = R.grantChar(db, save, a[0]); return [g.id, S(g.grade), g.kind, S(g.dupe_cnt), S(g.xticket_cnt), B(g.joined)].join(':'); }
      case 'enhOnce': return fEnh(R.enhOnce(db, save, a[0]));
      case 'enhCheck': return fEnh(R.enhCheck(db, save, a[0]));
      case 'canEnh': return B(R.canEnh(db, save, a[0]));
      case 'enhBulk': return fBulk(R.enhBulk(db, save, a[0]));
      case 'enhBulkPlan': return fBulk(R.enhBulkPlan(db, save, a[0]));
      case 'drawCount': return S(R.drawCount(db, save));
      case 'addBoxes': return fBoxes(R.addBoxes(db, save, a[0], rr));
      case 'addBoxesOf': return S(R.addBoxesOf(db, save, a[0], a[1]));
      case 'openBoxes': return fOpen(R.openBoxes(db, save, a[0], a[1] === null ? undefined : a[1], rr));
      case 'autoSell': save.inv.auto_sell = a[0]; return S(a[0]);
      case 'sellEquip': return fSell(R.sellEquip(db, save, a[0], a[1] === null ? undefined : a[1]));
      case 'bulkSellPlan': return fBulkPlan(R.bulkSellPlan(db, save, a[0], a[1]));
      case 'bulkSell': return fBulkSell(R.bulkSell(db, save, a[0], a[1]));
      case 'setLock': return B(R.setLock(save, a[0], a[1]));
      case 'clearFresh': R.clearFresh(save); return '';
      case 'invList': return fInv(R.invList(db, save, a[0], { parts: a[1], grades: a[2] }));
      case 'equipOptions': return fOptions(R.equipOptions(db, save, a[0], a[1]));
      case 'equipOn': return fEquipOn(R.equipOn(db, save, a[0], a[1]));
      case 'equipOff': return fOk(R.equipOff(db, save, a[0], a[1]));
      case 'equipDiff': return S(R.equipDiff(db, save, a[0], a[1], a[2]));
      case 'eqEnhPlan': return fPlan(R.eqEnhPlan(db, save, a[0], a[1] === null ? undefined : a[1]));
      case 'equipEnhance': return fEnhance(R.equipEnhance(db, save, a[0], a[1] === null ? undefined : a[1]));
      case 'sellItem': return fSell(R.sellItem(db, save, a[0]));
      case 'setItemLock': return B(R.setItemLock(save, a[0], a[1]));
      case 'recommendEquip': return fChanged(R.recommendEquip(db, save, a[0]));
      case 'recommendDeckEquip': return fChanged(R.recommendDeckEquip(db, save));
      case 'equipBetter': return B(R.equipBetter(db, save, a[0], a[1]));
      case 'keyItem': return fItem(R.keyItem(db, save, a[0]));
      case 'deckAdd': return fOk(R.deckAdd(db, save, a[0]));
      case 'deckRemove': return fOk(R.deckRemove(db, save, a[0]));
      case 'deckMove': return fOk(R.deckMove(db, save, a[0], a[1]));
      case 'deckResetOrder': { const r = R.deckResetOrder(db, save); return B(r.ok); }
      case 'deckAuto': { const r = R.deckAuto(db, save); return B(r.ok) + ' ' + B(r.changed); }
      case 'deckRefresh': R.deckRefresh(db, save); return save.deck.join(',');
      case 'recommendOrder': return R.recommendOrder(db, save, a[0]).join(',');
      case 'deckCp': return S(R.deckCp(db, save, a[0] === null ? undefined : a[0]));
      case 'ownedCp': return S(R.ownedCp(db, save, a[0]));
      case 'partyOf': {
        const p = R.partyOf(db, save);
        if (Object.keys(partyJson).length < 4) partyJson[S(ops.length - 1)] = JSON.stringify(p);
        return p.map(fMember).join(' ; ');
      }
      case 'stageClear': return fClear(R.stageClear(db, save, a[0]));
      case 'stageFail': return S(R.stageFail(db, save));
      case 'sortieCheck': return fSortie(R.sortieCheck(db, save));
      case 'autoNext': return fSortie(R.autoNext(db, save));
      case 'ballGain': return S(R.ballGain(db, save, a[0] === null ? undefined : a[0], a[1] === null ? undefined : a[1]));
      case 'ballUse': return S(R.ballUse(db, save, a[0] === null ? undefined : a[0]));
      case 'ballMult': return S(R.ballMult(db, save));
      case 'levelInfo': return fLevel(R.levelInfo(db, save.cur.exp));
      case 'accMult': return S(R.accMult(db, save));
      case 'canEnter': return B(R.canEnter(db, save));
      default: throw new Error('모르는 일: ' + op);
    }
  }

  out.push('newSave # ' + sha256(dump(save)).slice(0, 16));
  ops.push(['newSave']);
  dumps['0'] = dump(save);
  const step = function (op, a) {
    ops.push([op].concat(a));
    const res = exec(op, a);
    const d = dump(save);
    out.push(res + ' # ' + sha256(d).slice(0, 16));
    if ((ops.length - 1) % 25 === 0) dumps[S(ops.length - 1)] = d;
    return res;
  };
  if (sc.script) sc.script({ db: db, save: save, step: step });
  else for (let i = 0; i < sc.steps; i++) { const op = chooseOp(); step(op, argsFor(op)); }
  dumps[S(ops.length - 1)] = dump(save);
  Math.random = saveRandom;
  return { name: sc.name, variant: sc.variant, tables: v.over, removed: v.removed, seed: sc.seed, ops: ops, out: out, dumps: dumps, partyJson: partyJson };
}

/* 골드가 값과 딱 같을 때 (강화와 장비 강화는 가진 골드가 값보다 작을 때만 멈춘다) */
function exactGold(c) {
  const db = c.db, save = c.save, step = c.step;
  step('setCur', ['ticket', 0]);
  for (let i = 0; i < 6; i++) step('grantChar', ['hero']);
  const cost = function (k) { return R.enhCost(db, 'hero', k); };
  step('setCur', ['gold', cost(1)]); step('enhCheck', ['hero']); step('enhOnce', ['hero']);
  step('setCur', ['gold', cost(2) - 1]); step('enhCheck', ['hero']); step('enhOnce', ['hero']);
  step('setCur', ['gold', cost(2) + cost(3) + cost(4)]); step('enhBulkPlan', ['hero']); step('enhBulk', ['hero']);
  step('setCur', ['gold', cost(5) + cost(6) - 1]); step('enhBulkPlan', ['hero']); step('enhBulk', ['hero']);
  for (const b of R.BOX_IDS) { step('addBoxesOf', [b, 4]); step('openBoxes', [b, 4]); }
  const keys = R.invList(db, save, 'grade').map(function (e) { return e.key; });
  for (const k of keys.slice(0, 6)) {
    const x = R.keyItem(db, save, k);
    if (!x) continue;
    const c0 = R.eqEnhCost(db, x.grade, x.enh), c1 = R.eqEnhCost(db, x.grade, x.enh + 1);
    step('setCur', ['gold', c0]); step('eqEnhPlan', [k, 1]); const r = step('equipEnhance', [k, 'all']);
    const uk = r.charAt(0) === '1' ? r.split(' ')[4] : null;   // 'u:uid'
    if (uk) {
      step('setCur', ['gold', c1 - 1]); step('eqEnhPlan', [uk, 2]); step('equipEnhance', [uk, 2]);
      step('setCur', ['gold', c1 + R.eqEnhCost(db, x.grade, x.enh + 2)]); step('eqEnhPlan', [uk, 'all']); step('equipEnhance', [uk, 5]);
      step('sellItem', [uk.slice(2)]);
    }
  }
  step('equipOn', ['hero', keys[0]]); step('recommendEquip', ['hero']); step('recommendDeckEquip', []); step('invList', ['got', [], []]);
}

const SC = [
  { name: '기본 1', variant: 'v0', seed: 12345, opSeed: 1, steps: 450 },
  { name: '기본 2 (경험치 많이: 표 밖의 레벨)', variant: 'v0', seed: 99, opSeed: 2, steps: 450, bigExp: true },
  { name: '기본 3', variant: 'v0', seed: 2024, opSeed: 3, steps: 450 },
  { name: '시작 지급·한도·상자 확률·빈 등급·스킬 없음', variant: 'v1', seed: 7, opSeed: 4, steps: 450 },
  { name: '시작 지급·한도·상자 확률·빈 등급·스킬 없음 2', variant: 'v1', seed: 31337, opSeed: 5, steps: 450, bigExp: true },
  { name: '강화 최대 5·덱 3명·여러 줄 스킬', variant: 'v2', seed: 42, opSeed: 6, steps: 450 },
  { name: '강화 최대 5·덱 3명·여러 줄 스킬 2', variant: 'v2', seed: 777, opSeed: 7, steps: 450 },
  { name: '같은 값이 많은 장비·같은 캐릭터·뒤집은 방', variant: 'v3', seed: 5150, opSeed: 8, steps: 500 },
  { name: '같은 값이 많은 장비·같은 캐릭터·뒤집은 방 2', variant: 'v3', seed: 8086, opSeed: 9, steps: 500, bigExp: true },
  { name: '골드가 딱 맞을 때', variant: 'v0', seed: 1, opSeed: 10, script: exactGold },
  { name: '골드가 딱 맞을 때 (판매 환급 0.333)', variant: 'v3', seed: 2, opSeed: 11, script: exactGold }
];

const baseDb = R.createDb(freshTables());
const stageJson = [];
const golden = {
  note: 'Tools/golden/make_u2d.js가 HTML 빌드의 js/rules.js를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
  node: process.version,
  src: [srcInfo('js/rules.js'), srcInfo('tools/sim_dungeon.js'), srcInfo('tools/build_data.js')],
  pow: powCases(),
  fixed: fixedLines(baseDb, stageJson),
  stageJson: stageJson,
  scenarios: SC.map(runScenario)
};
const file = path.join(outDir, 'u2d_rules.json');
fs.writeFileSync(file, JSON.stringify(golden, null, 0) + '\n');
const ops = golden.scenarios.reduce(function (a, s) { return a + s.ops.length; }, 0);
console.log(path.relative(repo, file) + ': pow ' + golden.pow.length + ', 표만으로 ' + golden.fixed.length + '줄, 판 ' + golden.scenarios.length + '개 ' + ops + '번, ' + fs.statSync(file).size + '바이트');
