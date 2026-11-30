#!/usr/bin/env node
/* U2-b(던전 한 판의 전투 규칙)의 기준 결과 파일을 만든다. HTML 빌드의 js/dungeon_core.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u2b.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u2b_dungeon.json
     cfg        HTML의 db.dungeon (cfg_dungeon + slot_hold_sec)
     scenarios  판마다: 입력(스테이지 = stageDef/contentStage, 덱 = partyOf, 스킬을 일부러 바꾼 판도 있다), 씨앗, 시간을 흘리는 법,
                그리고 그 판에서 일어난 일(hooks)과 60걸음마다의 상태, 마지막 상태를 한 줄씩 적은 trace.
                수는 모두 JS의 String(수)로 적는다. C#은 PD.Core.JsNum.ToString으로 같은 글을 만들어 견준다.
   난수는 tools/sim_dungeon.js의 makeRand(씨앗)다 (U2-a에서 C#과 같음을 확인). */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'dungeon_core.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/dungeon_core.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');

const Rules = require(path.join(build, 'js', 'rules.js'));
const Dungeon = require(path.join(build, 'js', 'dungeon_core.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const db = Rules.createDb(require(path.join(build, 'tools', 'build_data.js')).loadTables());

function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };
const B = function (x) { return x ? '1' : '0'; };

/* ───── 입력 ───── */

function partyFor(spec, opt) {
  opt = opt || {};
  const save = Rules.newSave(db);
  save.chars = {}; save.deck = [];
  for (const p of spec.split(',')) {
    const a = p.split(':');
    save.chars[a[0]] = { enh: Number(a[1]) || 0, dupe: 0 }; save.deck.push(a[0]);
  }
  if (opt.level > 1) save.cur.exp = db.lvCum[opt.level];
  const party = Rules.partyOf(db, save);
  if (opt.noSkill) for (const p of party) p.skills = [];
  if (opt.lead) party.forEach(function (p, i) { p.lead = opt.lead[i] || 0; });
  if (opt.mutate) opt.mutate(party);
  return party;
}

function sk(id, kind, trigger, triggerValue, effects, extra) {
  const s = { id: id, kind: kind, trigger: trigger, triggerValue: triggerValue, effects: effects.map(function (e, i) {
    return { no: i + 1, target: e[0], effect: e[1], value: e[2], unit: e[3] || '', dur: e[4] || 0 };
  }), prefill: 0, prefillGap: 0 };
  if (extra) Object.assign(s, extra);
  return s;
}

// 스킬 엔진의 갈래를 다 지나가게 일부러 짠 스킬 (HTML의 같은 코드로 돌리므로 견주기에 쓸 수 있다. 게임의 값이 아니다)
function synthA(party) {
  const [hero, rian, sena, fin] = party;
  hero.skills = [
    sk('hero_s1', 1, 'cooldown', 3, [['weak_enemy', 'dmg', 1.5, 'atk']]),
    sk('hero_s2', 2, 'on_attack', 3, [['self', 'atk_up', 0.2, '', 4]]),
    sk('hero_s2b', 2, 'on_kill', 2, [['all_enemies', 'weaken', 0.3, '', 2]]),
    sk('hero_s3', 3, 'cooldown', 6, [['front_enemy', 'dmg', 2, 'atk'], ['all_enemies', 'stun', 1, '', 1.5]], { prefill: 0.5, prefillGap: 0.15 })
  ];
  hero.cutin = { use: true, sec: 0.6, fxSec: 0.7, perRun: 2, gap: 0.2 };
  rian.skills = [
    sk('rian_s2', 2, 'always', 0, [['self', 'guard', 0.3, '', 0]]),
    sk('rian_s2b', 2, 'on_room', 0, [['all_allies', 'shield', 0.1, 'maxhp', 5]]),
    sk('rian_s2c', 2, 'on_hp_below', 0.5, [['self', 'invuln', 1, '', 2]]),
    sk('rian_s1', 1, 'cooldown', 4, [['front_enemy', 'atk_down', 0.5, '', 3]]),
    sk('rian_s3', 3, 'cooldown', 9, [['all_allies', 'shield', 0.4, 'atk', 0]], { prefill: 0.5, prefillGap: 0.15 })
  ];
  rian.cutin = { use: false, sec: 0.7, fxSec: 0.7, perRun: 1, gap: 0.2 };
  sena.skills = [
    sk('sena_s1', 1, 'cooldown', 2.5, [['weak_ally', 'heal', 0.2, 'maxhp']]),
    sk('sena_s3', 3, 'cooldown', 7, [['down_ally', 'revive', 0.37, 'maxhp']]),
    sk('sena_s2', 2, 'on_attack', 1, [['front_ally', 'cover', 1, '', 1]])
  ];
  sena.cutin = { use: true, sec: 0, fxSec: 0.7, perRun: 1, gap: 0.2 };
  fin.skills = [
    sk('fin_s1', 1, 'cooldown', 5, [['all_allies', 'cd_cut', 1]]),
    sk('fin_s2', 2, 'on_kill', 1, [['self', 'spd_up', 0.5, '', 2]]),
    sk('fin_s3', 3, 'cooldown', 8, [['all_enemies', 'dmg', 0.8, 'atk']], { prefill: 0.5, prefillGap: 0.15 })
  ];
}
function synthB(party) {
  const [a, b] = party;
  a.skills = [
    sk('a_s2', 2, 'always', 0, [['all_allies', 'atk_up', 0.1, '', 0], ['self', 'spd_up', 2, '', 0]]),   // spd_up 2는 상한 0.9에 걸린다
    sk('a_s2b', 2, 'on_hp_below', 0.7, [['all_allies', 'heal', 0.5, 'atk'], ['self', 'stun', 1, '', 3]]),
    sk('a_s1', 1, 'cooldown', 1.5, [['all_enemies', 'atk_down', 2, '', 1]]),                           // atk_down 2도 상한
    sk('a_s3', 3, 'cooldown', 5, [['weak_enemy', 'dmg', 3, 'atk']])
  ];
  a.cutin = { use: true, sec: 0.5, fxSec: 0, perRun: 3, gap: 0 };
  b.skills = [
    sk('b_s1', 1, 'cooldown', 2, [['all_enemies', 'stun', 1, '', 0.8]]),
    sk('b_s1b', 1, 'cooldown', 3, [['front_enemy', 'weaken', 0.5, '', 0], ['front_enemy', 'dmg', 1, 'atk']]),
    sk('b_s3', 3, 'cooldown', 4, [['self', 'invuln', 1, '', 1], ['all_allies', 'guard', 0.95, '', 2]]),
    sk('b_s2', 2, 'on_kill', 3, [['self', 'cd_cut', 2]])
  ];
  b.cutin = null;
}

// 다시 걸린 기절·무적(긴 쪽), 체력 조건(한 판에 한 번), 일으키기의 반올림
function synthC(party) {
  const [a, b, c] = party;
  a.skills = [
    sk('a_s2', 2, 'on_hp_below', 0.9, [['self', 'atk_up', 0.1, '', 0]]),
    sk('a_s2b', 2, 'on_hp_below', 0.6, [['all_allies', 'heal', 0.1, 'maxhp']]),
    sk('a_s1', 1, 'cooldown', 1, [['front_enemy', 'stun', 1, '', 2.5]])
  ];
  b.skills = [
    sk('b_s1', 1, 'cooldown', 1, [['self', 'invuln', 1, '', 1.6]]),
    sk('b_s2', 2, 'on_hp_below', 0.95, [['self', 'weaken', 0.2, '', 3]])
  ];
  c.skills = [
    sk('c_s3', 3, 'cooldown', 5, [['down_ally', 'revive', 0.37, 'maxhp']]),
    sk('c_s2', 2, 'on_hp_below', 0.8, [['self', 'spd_up', 0.3, '', 0]])
  ];
}

const SC = [
  { name: '1-1 hero', stage: 101, deck: 'hero', seed: 12345 },
  { name: '1-1 hero noskill', stage: 101, deck: 'hero', seed: 12345, noSkill: true },
  { name: '1-6 hero wipe', stage: 106, deck: 'hero', seed: 7 },
  { name: '1-10 4명', stage: 110, deck: 'rian,hero,fin,orvin', seed: 99 },
  { name: '1-5 4명 3배속', stage: 105, deck: 'rian,hero,sena,fin', seed: 42, speed: 3 },
  { name: '2-1 강화 lv50 프레임', stage: 201, deck: 'hero:10,rian:5,fin:3,sena:2', seed: 2024, level: 50, frames: 555, speed: 2 },
  { name: '1-3 hero 끝내기', stage: 103, deck: 'hero', seed: 5, quitAt: 1500 },
  { name: '1-8 lead', stage: 108, deck: 'rian,hero,fin,orvin', seed: 314, lead: [0.3, 0.25, 0.4, 0.5] },
  { name: '골드 던전 3단계', content: ['gold', 3], deck: 'rian,hero,sena,fin', seed: 8 },
  { name: '장비 던전 1단계', content: ['equip', 1], deck: 'hero,sena', seed: 9, speed: 3 },
  { name: '스킬 갈래 A', stage: 109, deck: 'hero,rian,sena,fin', seed: 31337, mutate: synthA, lead: [0.2, 0, 0.3, 0.1] },
  { name: '스킬 갈래 A 프레임', stage: 107, deck: 'hero:2,rian:2,sena:2,fin:2', seed: 777, mutate: synthA, frames: 9, speed: 3 },
  { name: '스킬 갈래 B', stage: 106, deck: 'hero,rian', seed: 4242, mutate: synthB },
  { name: '2-5 4명', stage: 205, deck: 'rian:8,hero:12,sena:6,orvin:7', seed: 1 },
  { name: '스킬 갈래 A 어려움', stage: 201, deck: 'hero,rian,sena,fin', seed: 55, mutate: synthA },
  { name: '스킬 갈래 A 2-3', stage: 203, deck: 'hero:5,rian:5,sena:5,fin:5', seed: 56, mutate: synthA, speed: 2 },
  { name: '골드 던전 1단계 클리어', content: ['gold', 1], deck: 'rian:20,hero:20,sena:20,fin:20', seed: 3 },
  { name: '스킬 갈래 C', stage: 202, deck: 'hero,rian,sena', seed: 606, mutate: synthC },
  { name: '스킬 갈래 C 1-9', stage: 109, deck: 'hero:3,rian:3,sena:3', seed: 707, mutate: synthC, frames: 11 }
];

/* ───── 한 판 돌리기 ───── */

function U(u) { return u ? (u.skills ? 'h' : 'm') + u.idx : '-'; }   // 캐릭터에만 skills가 있다
function buffs(u) { return Object.keys(u.buffs).sort().map(function (k) { return k + '=' + S(u.buffs[k].v) + '@' + S(u.buffs[k].left); }).join('+'); }
function snap(run) {
  const head = [run.t, run.bt, run.room, run.phase, run.phaseT, run.balls, run.base, run.kills, run.cleared, run.gauge,
    B(run.slot.on), B(run.slot.spinning), run.slot.mult, run.slot.left, run.slot.spinLeft, run.slot.count,
    run.roomMult, run.s3Hold, run.cutSec, run.casts, run.cut ? 'h' + run.cut.hero.idx + ':' + S(run.cut.left) : '-',
    run.roulette ? [run.roulette.idx, run.roulette.mult, run.roulette.before, run.roulette.after].map(S).join(':') : '-'].map(S).join(' ');
  const hs = run.heroes.map(function (h) {
    return [h.hp, h.cd, h.healCd, B(h.alive), h.shield, h.shieldLeft, h.atkN, h.killN, h.cutins, B(h.wound), h.windB, h.actB, h.act, h.hit,
      buffs(h), h.skills.map(function (s) { return S(s.left); }).join('/')].map(S).join(',');
  }).join(';');
  const ms = run.mobs.map(function (m) { return [m.type, m.hp, m.cd, B(m.alive), m.atk, m.shield, buffs(m)].map(S).join(','); }).join(';');
  return head + ' | ' + hs + ' | ' + ms;
}

function runScenario(sc) {
  const stage = sc.content ? Rules.contentStage(db, sc.content[0], sc.content[1]) : Rules.stageDef(db, sc.stage);
  if (!stage) throw new Error('스테이지가 없다: ' + sc.name);
  const party = partyFor(sc.deck, sc);
  const inStage = JSON.parse(JSON.stringify(stage)), inParty = JSON.parse(JSON.stringify(party));   // 입력은 돌리기 전의 것
  const trace = [];
  let stepNo = -1;
  const ctx = { run: null };
  const L = function () { trace.push(stepNo + ' ' + Array.prototype.map.call(arguments, S).join(' ')); };
  const hooks = {
    onSlotSpin: function (m) { L('slotSpin', m); },
    onSlotOn: function (m) { L('slotOn', m); },
    onSlotOff: function () { L('slotOff'); },
    onHit: function (h, m, dmg, crit, bySkill) { L('hit', U(h), U(m), dmg, B(crit), B(bySkill), m.hp); },
    onKill: function (m, gain, base, k) { L('kill', U(m), gain, base, k, ctx.run ? ctx.run.balls : '-', ctx.run ? ctx.run.gauge : '-'); },
    onHeal: function (h, t, v) { L('heal', U(h), U(t), v, t.hp); },
    onBuff: function (h, t, eff, v) { L('buff', U(h), U(t), eff, v, t.shield); },
    onRevive: function (h, t) { L('revive', U(h), U(t), t.hp); },
    onSkill: function (h, s) { L('skill', U(h), s.id, ctx.run ? ctx.run.s3Hold : '-'); },
    onWalk: function (room) { L('walk', room); },
    onRoom: function (room, kind, mult) { L('room', room, kind, mult, ctx.run.mobs.map(function (m) { return [m.type, m.hp, m.atk, m.cd].map(S).join(':'); }).join(',')); },
    onEnd: function (kind) { L('end', kind); },
    onCutin: function (h, s, sec) { L('cutin', U(h), s.id, sec); },
    onCutinEnd: function (h, s) { L('cutinEnd', U(h), s.id); },
    onWindup: function (h) { L('windup', U(h), h.windB); },
    onHurt: function (m, h, dmg, heavy) { L('hurt', U(m), U(h), dmg, B(heavy), h.hp, h.shield); },
    onFall: function (h) { L('fall', U(h)); },
    onClear: function (r) { L('clear', r ? [r.idx, r.mult, r.before, r.after].map(S).join(':') : 'null'); },
    onRouletteStart: function (i, m) { L('rStart', i, m); },
    onRouletteStop: function (m, balls) { L('rStop', m, balls); }
  };
  const run = Dungeon.createRun(db.dungeon, party, stage, makeRand(sc.seed), hooks);
  ctx.run = run;
  trace.push('-1 snap ' + snap(run));
  const speed = sc.speed || 1;
  const frameRand = sc.frames ? makeRand(sc.frames) : null;
  let guard = 0;
  function one(d) {
    stepNo++;
    run.step(d, d / speed);
    if (sc.quitAt && stepNo === sc.quitAt) L('quit', B(run.quit()));
    if (stepNo % 60 === 0) trace.push(stepNo + ' snap ' + snap(run));
  }
  while (run.phase !== 'done' && guard++ < 400000) {
    if (frameRand) {
      // 게임의 frame()과 같게: 한 화면의 시간(0 ~ 0.05초) × 배속을 1/60씩 나눠 흘린다
      let left = Math.min(0.05, frameRand() * 0.05) * speed;
      while (left > 1e-6 && run.phase !== 'done') { const d = Math.min(1 / 60, left); left -= d; one(d); }
    } else one(1 / 60);
  }
  trace.push(stepNo + ' final ' + S(run.ended) + ' ' + snap(run));
  return {
    name: sc.name, seed: sc.seed, speed: speed, frames: sc.frames || 0, quitAt: sc.quitAt || -1,
    stage: inStage, party: inParty, steps: stepNo + 1, ended: run.ended, balls: run.balls,
    traceSha256: sha256(Buffer.from(trace.join('\n'), 'utf8')), trace: trace
  };
}

const scenarios = SC.map(runScenario);
const out = {
  note: 'Tools/golden/make_u2b.js가 HTML 빌드의 dungeon_core.js로 만든 기준 결과. 손으로 고치지 않는다.',
  made: new Date().toISOString(),
  source: [srcInfo('js/dungeon_core.js'), srcInfo('js/rules.js'), srcInfo('tools/sim_dungeon.js')],
  cfg: db.dungeon,
  scenarios: scenarios
};
// 한 판에 한 덩어리, trace는 한 줄에 하나
const parts = [];
for (const k of Object.keys(out)) {
  if (k !== 'scenarios') { parts.push(JSON.stringify(k) + ': ' + JSON.stringify(out[k])); continue; }
  parts.push('"scenarios": [\n' + out.scenarios.map(function (s) {
    const head = Object.keys(s).filter(function (x) { return x !== 'trace'; }).map(function (x) { return JSON.stringify(x) + ': ' + JSON.stringify(s[x]); }).join(',\n  ');
    return ' {\n  ' + head + ',\n  "trace": [\n' + s.trace.map(function (l) { return '   ' + JSON.stringify(l); }).join(',\n') + '\n  ]\n }';
  }).join(',\n') + '\n]');
}
fs.writeFileSync(path.join(outDir, 'u2b_dungeon.json'), '{\n' + parts.join(',\n') + '\n}\n');
for (const s of scenarios) console.log(s.name.padEnd(22) + ' ' + String(s.ended).padEnd(6) + ' 구슬 ' + String(s.balls).padStart(5) + '  걸음 ' + String(s.steps).padStart(6) + '  줄 ' + s.trace.length);
