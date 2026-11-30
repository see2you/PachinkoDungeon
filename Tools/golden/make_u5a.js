#!/usr/bin/env node
/* U5-a(지속 콘텐츠의 규칙: js/content.js)의 기준 결과 파일을 만든다.
   HTML 빌드의 js/content.js와 js/rules.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u5a.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u5a_content.json
     scenarios  판마다: tz(시간대, IANA), tables(일부러 바꾼 표의 JSON 글. 갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다),
                removed(뺀 표), seed(규칙의 난수. Math.random도 이것), cc(처음 save.cc의 JSON 글, 손댄 저장의 시험. 없으면 newSave 그대로),
                ops: [일, 인자…], out: 결과 한 줄 + ' # ' + 저장의 지문(SHA-256 앞 16자리), dumps: 50번마다와 마지막의 저장 글
     zone       시간대 셈(getTimezoneOffset, 그날 0시)만 따로: [tz, 시각, 차, 0시]
   시각 now는 'at' 일로 정한다 (뒤로 가는 것도 있다: 기기 시각을 되돌린 경우).
   수는 모두 JS의 String(수)로 적는다. C#은 PD.Core.JsNum.ToString으로 같은 글을 만들어 견준다.
   난수는 tools/sim_dungeon.js의 makeRand(씨앗)다 (U2-a에서 C#의 Lcg와 같음을 확인). */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'content.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/content.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');

const R = require(path.join(build, 'js', 'rules.js'));
const C = require(path.join(build, 'js', 'content.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const loadTables = require(path.join(build, 'tools', 'build_data.js')).loadTables;

function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
const S = function (x) { return String(x); };
const B = function (x) { return x ? '1' : '0'; };
const U = function (x) { return x === undefined ? '-' : String(x); };

/* ───── 결과를 글로 (C#의 U5aContentTests가 같은 글을 만든다) ───── */
function fGot(g) { return g === null || g === undefined ? 'null' : Object.keys(g).map(function (k) { return k + '=' + S(g[k]); }).join(','); }
function fGrants(list) { return list.map(function (g) { return g ? g.kind + ':' + g.id + ':' + S(g.amount) : 'null'; }).join(','); }
function fTick(o) { return [B(o.newDay), B(o.newWeek), B(o.attend), o.pending ? JSON.stringify(o.pending) : '-'].join(' '); }
function fIdleAmt(a) { return [S(a.ball), S(a.gold), S(a.exp), S(a.mult), a.label].join(':'); }
function fIdle(i) { return [S(i.sec), S(i.max), B(i.full), fIdleAmt(i.amount), fIdleAmt(i.fast), S(i.fastLeft), B(i.canClaim), B(i.hasStage), B(i.dot)].join(' '); }
function fMs(x) { return [x.id, x.name, x.type, S(x.n), S(x.prog), B(x.done), B(x.claimed), S(x.point)].join(':'); }
function fTier(t) { return [S(t.pt), B(t.open), B(t.claimed), fGrants(t.reward)].join(':'); }
function fMission(v) {
  return [v.daily.map(fMs).join('|'), v.weekly.map(fMs).join('|'), v.tierD.map(fTier).join('|'), v.tierW.map(fTier).join('|'), S(v.pointD), S(v.pointW), S(v.maxPt), B(v.dotD), B(v.dotW)].join(' ; ');
}
function fAttend(v) { return S(v.idx) + ' ' + v.rows.map(function (r) { return S(r.day) + '=' + fGrants(r.reward); }).join('|'); }
function fRd(r) { return [B(r.open), S(r.left), S(r.max), S(r.best), S(r.top), S(r.cnt), r.part].join(' '); }
function fJp(s) { return [B(s.on), B(s.soon), U(s.slot), U(s.key), U(s.left), U(s.mult)].join(' '); }
function fAch(a) { return [a.id, a.name, a.group, S(a.value), S(a.claimed), S(a.next), S(a.goal), B(a.done), B(a.can), fGrants(a.reward), S(a.total), B(a.endless)].join(':'); }
function fDots(d) { return [B(d.idle), B(d.mission), B(d.challenge), B(d.achieve)].join(' '); }

/* 저장 가운데 지속 콘텐츠가 고치는 곳 (cc 전체, 재화, 구슬의 값, 상자, 깬 스테이지) */
function dump(s) {
  return [s.cc === undefined ? 'undefined' : JSON.stringify(s.cc), JSON.stringify(s.cur), S(s.ball_mult), JSON.stringify(s.inv.boxes), S(s.stage.clear_id)].join('|');
}

/* ───── 표의 변형 ───── */
function variantTables(kind) {
  const t = JSON.parse(JSON.stringify(loadTables()));
  const changed = [], removed = [];
  if (kind === 'v1') {
    t.cfg_jackpot.value.jackpot_ball_cap = 20; t.cfg_jackpot.value.jackpot_mult = 2;
    t.cfg_daily.value.jackpot_hours = [[0, 1], [5, 6], [12, 13], [20, 24]];
    t.cfg_daily.value.jackpot_notice_sec = 1800;
    t.tower_reward.value.tower_gold_step = 1.5;
    delete t.achieve_tier.value.endless_mult;
    t.cfg_idle.value.idle_fast_per_day = 2;
    changed.push('cfg_jackpot', 'cfg_daily', 'tower_reward', 'achieve_tier', 'cfg_idle');
  } else if (kind === 'v2') {
    delete t.cfg_daily; removed.push('cfg_daily');
    delete t.cfg_jackpot; removed.push('cfg_jackpot');
    t.content.rows.forEach(function (r) { if (r.id === 'rd_gold') r.unlock_stage = 0; if (r.id === 'achieve') r.use = 0; });
    changed.push('content');
  }
  const over = {};
  for (const name of changed) over[name] = JSON.stringify(t[name]);
  return { tables: t, over: over, removed: removed };
}

/* ───── 판 ───── */
const T0 = Date.UTC(2026, 10, 29, 15, 30, 0);   // 2026-11-30 00:30 KST
const SC = [
  { name: 'seoul_fresh', tz: 'Asia/Seoul', variant: 'base', seed: 501, opSeed: 9001, start: T0, steps: 520 },
  { name: 'seoul_late', tz: 'Asia/Seoul', variant: 'base', seed: 502, opSeed: 9002, start: T0 + 3 * 86400000 + 11 * 3600000, steps: 520, clear: 310 },
  { name: 'newyork_dst', tz: 'America/New_York', variant: 'base', seed: 503, opSeed: 9003, start: Date.UTC(2027, 2, 12, 4, 0, 0), steps: 420, clear: 120 },
  { name: 'kolkata', tz: 'Asia/Kolkata', variant: 'base', seed: 504, opSeed: 9004, start: T0 + 7 * 3600000, steps: 320, clear: 215 },
  { name: 'seoul_v1', tz: 'Asia/Seoul', variant: 'v1', seed: 505, opSeed: 9005, start: T0, steps: 360, clear: 230,
    pre: function (h) {   // 한 시간대의 잭팟 구슬 한도(20)에 딱 닿고 넘기, 끝없는 업적의 단계
      h.step('at', [h.localAt(12, 10)]);
      for (let i = 0; i < 23; i++) h.step('jackpotShot', [i < 15 ? 1 : i < 17 ? 2 : 1]);
      h.step('jackpotState', []); h.step('achState', ['ach_jackpot_shot']);
      h.step('achAdd', ['ach_ring', 1e7]); h.step('achView', []); h.step('achClaim', ['ach_ring', true]); h.step('achView', []);
      h.step('bumpDaily', []); h.step('missionView', []); h.step('missionClaimAll', ['weekly']);
    } },
  { name: 'utc_v2', tz: 'UTC', variant: 'v2', seed: 506, opSeed: 9006, start: T0, steps: 220 },
  { name: 'cc_number', tz: 'Asia/Seoul', variant: 'base', seed: 507, opSeed: 9007, start: T0, steps: 50, cc: '5' },
  { name: 'cc_array', tz: 'Asia/Seoul', variant: 'base', seed: 508, opSeed: 9008, start: T0, steps: 50, cc: '[1,2]' },
  { name: 'cc_null', tz: 'Asia/Seoul', variant: 'base', seed: 509, opSeed: 9009, start: T0, steps: 50, cc: 'null' },
  { name: 'cc_old8', tz: 'Asia/Seoul', variant: 'base', seed: 510, opSeed: 9010, start: T0, steps: 80, clear: 110,
    cc: JSON.stringify({ last_seen_ts: T0 - 5 * 3600000, day_key: 20000, ms: { day_key: 20000, list_d: ['md_login', 'md_run'], list_w: ['mw_x'], prog: { md_login: 1 }, pending: [{ period: 'daily', pt: 20 }] }, rd: { part: 'ring' }, attend_idx: 3 }) },
  { name: 'cc_weird', tz: 'Asia/Seoul', variant: 'base', seed: 511, opSeed: 9011, start: T0, steps: 140, clear: 212,
    cc: JSON.stringify({
      last_seen_ts: '1796000000000', idle_sec: '900', idle_fast_day: 'x', attend_idx: 9.5, attend_day_key: null, tower_floor: -3, jackpot_gift_key: 5, jackpot_fx_key: { a: 1 },
      ms: { list_d: ['msd_login', 'msd_ball_shot'], list_w: [], prog: { msd_ball_shot: '30', msd_login: true }, claimed: { msd_login: 0 }, point_d: '40', tier_d: ['20', 20], pending: [null, 7, { period: 'weekly', pt: 40 }, { period: 'daily', pt: '20' }], all_d: 'yes', extra: [1] },
      rd: { left: { gold: '2', equip: null }, best: { gold: '3', equip: 2 }, day_key: '20786', part: 'boots' },
      stat: { rd_run: '4' }, seen_open: [], jp_used: { '20786:0': '7' }, ach_cnt: { ach_gacha: '7', ach_ring: 3 }, ach_claimed: { ach_gacha: 1, ach_ring: '1' }, ach_seen: 1, other: 'keep?'
    }) },
  { name: 'cc_frac', tz: 'Asia/Seoul', variant: 'base', seed: 512, opSeed: 9012, start: T0 + 0.75, steps: 120, clear: 105, frac: true }
];

const DAILY_TYPES = ['login', 'dungeon_run', 'ball_shot', 'enh', 'rd_run', 'box_open'];
const ACH_IDS = loadTables().achieve.rows.map(function (r) { return r.id; });
const CONTENT_IDS = loadTables().content.rows.map(function (r) { return r.id; });

function runScenario(sc) {
  process.env.TZ = sc.tz;
  const v = variantTables(sc.variant);
  const db = R.createDb(v.tables);
  const pr = makeRand(sc.opSeed), rr = makeRand(sc.seed);
  const saveRandom = Math.random;
  Math.random = rr;
  const save = R.newSave(db);
  if (sc.cc !== undefined) save.cc = JSON.parse(sc.cc);
  if (sc.clear) save.stage.clear_id = sc.clear;
  const ops = [], out = [], dumps = {};
  let now = sc.start;
  const pick = function (a) { return a[Math.floor(pr() * a.length)]; };
  const ri = function (a, b) { return a + Math.floor(pr() * (b - a + 1)); };
  const cc = function () { return save.cc && save.cc.ms && save.cc.ach_cnt ? save.cc : null; };
  const localAt = function (h, m) {   // 다음에 오는 지역 시각 h:m
    const d = new Date(now); const x = new Date(d.getFullYear(), d.getMonth(), d.getDate(), h, m, 0, 0).getTime();
    return x > now ? x : new Date(d.getFullYear(), d.getMonth(), d.getDate() + 1, h, m, 0, 0).getTime();
  };
  const W = [
    ['at', 16], ['tick', 8], ['touch', 6], ['touch0', 2], ['idleInfo', 3], ['idleClaim', 3], ['idleFast', 2],
    ['missionView', 3], ['missionClaim', 9], ['missionClaimAll', 3], ['tierClaim', 5], ['takePending', 2], ['bump', 14],
    ['attendView', 1], ['attendClaim', 3], ['rdInfo', 2], ['rdReward', 1], ['rdWin', 4], ['rdSweep', 2], ['rdSetPart', 1],
    ['towerInfo', 1], ['towerReward', 1], ['towerWin', 4], ['jackpotState', 3], ['jackpotGiftInfo', 2], ['jackpotGift', 2], ['jackpotShot', 5],
    ['jackpotFxDue', 1], ['jackpotFxSeen', 1], ['achView', 1], ['achClaim', 3], ['achClaimGroup', 1], ['achAdd', 3], ['achMax', 2], ['achState', 2],
    ['dots', 2], ['newlyOpened', 1], ['dayKey', 1], ['weekKey', 1], ['nextResetTs', 1], ['unlocked', 1], ['runBalls', 1], ['norm', 0.3],
    ['setClear', 3], ['gacha', 2], ['give', 2], ['openBoxes', 1], ['recommendDeckEquip', 1], ['enhOnce', 2], ['bumpDaily', 1.5]
  ];
  let wsum = 0; for (const w of W) wsum += w[1];
  const chooseOp = function () { let x = pr() * wsum; for (const w of W) { x -= w[1]; if (x < 0) return w[0]; } return W[W.length - 1][0]; };

  function argsFor(op) {
    const c = cc();
    switch (op) {
      case 'at': {
        const x = pr();
        let t;
        if (x < 0.25) t = now + ri(1, 120) * 1000;
        else if (x < 0.45) t = now + ri(1, 90) * 60000;
        else if (x < 0.6) t = now + ri(3, 30) * 3600000 + ri(0, 3599) * 1000;
        else if (x < 0.8) t = localAt(pick([4, 5, 5, 11, 12, 12, 13, 19, 20, 20, 21, 0, 23]), pick([0, 0, 0, 59, 50, 30, 1]));
        else if (x < 0.88) t = now - ri(1, 180) * 60000;
        else if (x < 0.95) t = now + ri(2, 10) * 86400000;
        else t = now + pick([0, 1, 999, 1000, 60000]);
        if (sc.frac && pr() < 0.5) t += pick([0.25, 0.5, 0.999]);
        return [t];
      }
      case 'touch': return [true];
      case 'touch0': return [false];
      case 'missionClaim': {
        const ids = c ? c.ms.list_d.concat(c.ms.list_w) : [];
        return [ids.length && pr() < 0.85 ? pick(ids) : pick(['msd_zzz', 'x', 'msw_gacha', 'msd_login'])];
      }
      case 'missionClaimAll': return [pick(['daily', 'weekly'])];
      case 'tierClaim': {
        const per = pick(['daily', 'weekly']);
        const open = c ? C.missionView(db, save)[per === 'daily' ? 'tierD' : 'tierW'].filter(function (t) { return t.open && !t.claimed; }) : [];
        return [per, open.length && pr() < 0.7 ? pick(open).pt : pick([20, 40, 60, 80, 100, 100, 50, 0, 120])];
      }
      case 'bump': return [pick(['login', 'dungeon_run', 'dungeon_run', 'ball_shot', 'ball_shot', 'enh', 'rd_run', 'box_open', 'daily_all', 'gacha', 'tower_floor', 'zzz']), pick([1, 1, 1, 2, 5, 30, 100, 300, 1000, 0, -3, 0.5]), pick([null, null, null, 'daily', 'weekly'])];
      case 'rdInfo': return [pick(['gold', 'equip', 'gold', 'equip', 'zzz'])];
      case 'rdReward': return [pick(['gold', 'equip']), pick([1, 2, 10, 100, 500, 501, 0]), pick([null, 'helm', 'weapon', 'ring'])];
      case 'rdWin': {
        const d = pick(['gold', 'equip', 'gold', 'equip', 'zzz']);
        const inf = c ? C.rdInfo(db, save, d) : { best: 0, top: 1 };
        return [d, pick([1, Number(inf.best) || 1, inf.top, inf.top, inf.top + 1, 0, 50]), pick([null, null, 'helm', 'boots', 'ring'])];
      }
      case 'rdSweep': return [pick(['gold', 'equip', 'gold', 'equip', 'zzz']), pr() < 0.4];
      case 'rdSetPart': return [pick(['helm', 'armor', 'boots', 'weapon', 'ring'])];
      case 'towerReward': return [pick([1, 2, 10, 50, 100, 101, 150, 205, 300, ri(1, 400)])];
      case 'towerWin': { const nx = c ? c.tower_floor + 1 : 1; return [pick([nx, nx, nx, nx, nx + 1, nx - 1, 1])]; }
      case 'jackpotShot': return [pick([1, 1, 1, 2, 5, 10])];
      case 'jackpotFxSeen': { const k = c ? C.jackpotFxDue(db, save, now) : null; return [k && pr() < 0.8 ? k : pick(['x', ''])]; }
      case 'achClaim': return [pick(ACH_IDS.concat(['ach_zzz'])), pr() < 0.5];
      case 'achClaimGroup': return [pick(['prog', 'collect', 'grow', 'pinball', 'zzz'])];
      case 'achAdd': return [pick(ACH_IDS), pick([1, 1, 5, 30, 0, -2, 1000, 2.5, 1e6, 1e9])];
      case 'achMax': return [pick(ACH_IDS), pick([1, 10, 500, 50000, 0, 1e7])];
      case 'achState': return [pick(ACH_IDS.concat(['ach_zzz']))];
      case 'unlocked': return [pick(CONTENT_IDS.concat(['zzz']))];
      case 'dayKey': case 'weekKey': case 'nextResetTs': return [now + pick([0, -3600000, 86400000 * 3, 0.5])];
      case 'setClear': {
        const i = db.stageIdx[save.stage.clear_id];
        const base = i === undefined ? -1 : i;
        const x = pr();
        const j = x < 0.85 ? Math.min(db.stageRows.length - 1, base + ri(1, 25)) : x < 0.97 ? ri(0, 80) : -1;
        return [j < 0 ? 0 : db.stageRows[j][0]];
      }
      case 'gacha': return [pick([1, 10])];
      case 'give': { const k = pick(['gold', 'exp', 'ticket']); return [k, k === 'ticket' ? ri(1, 12) : ri(0, 3000000)]; }
      case 'enhOnce': return [pick(Object.keys(save.chars))];
      default: return [];
    }
  }

  function exec(op, a) {
    switch (op) {
      case 'at': now = a[0]; return S(now);
      case 'norm': C.norm(db, save, now); return '';
      case 'tick': return fTick(C.tick(db, save, now));
      case 'touch': case 'touch0': return S(C.touch(db, save, now, a[0]));
      case 'idleInfo': return fIdle(C.idleInfo(db, save, now));
      case 'idleClaim': return fGot(C.idleClaim(db, save, now));
      case 'idleFast': return fGot(C.idleFast(db, save, now));
      case 'missionView': return fMission(C.missionView(db, save));
      case 'missionClaim': return S(C.missionClaim(db, save, a[0]));
      case 'missionClaimAll': { const r = C.missionClaimAll(db, save, a[0], rr); return S(r.points) + ' ' + fGot(r.got); }
      case 'tierClaim': return fGot(C.tierClaim(db, save, a[0], a[1], rr));
      case 'takePending': return fGot(C.takePending(db, save, rr));
      case 'bump': return B(C.bump(db, save, a[0], a[1], a[2] === null ? undefined : a[2]));
      case 'bumpDaily': return DAILY_TYPES.map(function (t) { return B(C.bump(db, save, t, 1000, 'daily')); }).join('');
      case 'attendView': return fAttend(C.attendView(db, save));
      case 'attendClaim': { const r = C.attendClaim(db, save, now, rr); return r ? S(r.day) + ' ' + fGot(r.got) : 'null'; }
      case 'rdInfo': return fRd(C.rdInfo(db, save, a[0]));
      case 'rdReward': return fGrants(C.rdReward(db, save, a[0], a[1], a[2] === null ? undefined : a[2]));
      case 'rdWin': return fGot(C.rdWin(db, save, a[0], a[1], a[2] === null ? undefined : a[2], rr));
      case 'rdSweep': { const r = C.rdSweep(db, save, a[0], a[1], rr); return r ? S(r.n) + ' ' + fGot(r.got) : 'null'; }
      case 'rdSetPart': C.rdSetPart(db, save, a[0]); return '';
      case 'towerInfo': { const t = C.towerInfo(db, save); return [B(t.open), S(t.best), S(t.next)].join(' '); }
      case 'towerReward': return fGrants(C.towerReward(db, save, a[0]));
      case 'towerWin': return fGot(C.towerWin(db, save, a[0], rr));
      case 'jackpotState': return fJp(C.jackpotState(db, save, now));
      case 'jackpotGiftInfo': { const g = C.jackpotGiftInfo(db, save, now); return g ? [B(g.taken), g.key, U(g.ball)].join(' ') : 'null'; }
      case 'jackpotGift': return fGot(C.jackpotGift(db, save, now));
      case 'jackpotShot': return S(C.jackpotShot(db, save, now, a[0]));
      case 'jackpotFxDue': { const k = C.jackpotFxDue(db, save, now); return k === null ? 'null' : k; }
      case 'jackpotFxSeen': C.jackpotFxSeen(db, save, a[0]); return '';
      case 'achView': return C.achView(db, save).map(fAch).join('|');
      case 'achClaim': return fGot(C.achClaim(db, save, a[0], a[1], rr));
      case 'achClaimGroup': return fGot(C.achClaimGroup(db, save, a[0], rr));
      case 'achAdd': C.achAdd(db, save, a[0], a[1]); return '';
      case 'achMax': C.achMax(db, save, a[0], a[1]); return '';
      case 'achState': return S(C.achState(db, save, a[0]));
      case 'dots': return fDots(C.dots(db, save, now));
      case 'newlyOpened': return C.newlyOpened(db, save).join(',');
      case 'dayKey': return S(C.dayKey(db, a[0]));
      case 'weekKey': return S(C.weekKey(db, a[0]));
      case 'nextResetTs': return S(C.nextResetTs(db, a[0]));
      case 'unlocked': return B(C.unlocked(db, save, a[0]));
      case 'runBalls': return S(C.runBalls(db, save));
      case 'setClear': save.stage.clear_id = a[0]; return '';
      case 'gacha': { const r = R.gachaDraw(db, save, a[0], rr); return B(r.ok); }
      case 'give': save.cur[a[0]] = save.cur[a[0]] + a[1]; return S(save.cur[a[0]]);
      case 'openBoxes': { const r = R.openBoxes(db, save, 'all', 999, rr); return B(r.ok) + ' ' + r.items.length; }
      case 'recommendDeckEquip': { const r = R.recommendDeckEquip(db, save); return B(r.ok) + ' ' + r.changed.join(','); }
      case 'enhOnce': { const r = R.enhOnce(db, save, a[0]); return B(r.ok) + ' ' + r.reason; }
      default: throw new Error('모르는 일: ' + op);
    }
  }

  const step = function (op, a) {
    ops.push([op].concat(a));
    const res = exec(op, a);
    const d = dump(save);
    out.push(res + ' # ' + sha256(d).slice(0, 16));
    if ((ops.length - 1) % 50 === 0) dumps[S(ops.length - 1)] = d;
  };
  out.push('start # ' + sha256(dump(save)).slice(0, 16));
  ops.push(['start']);
  dumps['0'] = dump(save);
  // 처음 켤 때 (game.js boot): norm → touch(쌓기) → tick
  step('norm', []); step('touch', [true]); step('tick', []);
  if (sc.pre) sc.pre({ step: step, localAt: localAt, now: function () { return now; } });
  for (let i = 0; i < sc.steps; i++) { const op = chooseOp(); step(op, argsFor(op)); }
  dumps[S(ops.length - 1)] = dump(save);
  Math.random = saveRandom;
  return { name: sc.name, tz: sc.tz, variant: sc.variant, tables: v.over, removed: v.removed, seed: sc.seed, start: sc.start, cc: sc.cc === undefined ? null : sc.cc, clear: sc.clear || 0, ops: ops, out: out, dumps: dumps };
}

/* 시간대 셈만 따로 (서머타임이 바뀌는 날, 0시가 없는 날 포함) */
function zoneRows() {
  const rows = [];
  const tzs = ['Asia/Seoul', 'America/New_York', 'Asia/Kolkata', 'UTC', 'Europe/London', 'America/Santiago', 'Australia/Lord_Howe', 'Pacific/Chatham'];
  const pr = makeRand(77);
  for (const tz of tzs) {
    process.env.TZ = tz;
    const ts = [];
    for (let i = 0; i < 40; i++) ts.push(Date.UTC(2026, 0, 1) + Math.floor(pr() * 3 * 365 * 86400) * 1000);
    for (const y of [2026, 2027]) for (const m of [2, 3, 8, 9, 10]) for (const d of [1, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14]) ts.push(Date.UTC(y, m, d, Math.floor(pr() * 24), Math.floor(pr() * 60)));
    ts.push(0, -1, 1796000000000.5, -0.5);
    for (const t of ts) {
      const dd = new Date(t);
      rows.push([tz, S(t), S(dd.getTimezoneOffset()), S(new Date(dd.getFullYear(), dd.getMonth(), dd.getDate()).getTime())]);
    }
  }
  return rows;
}

const golden = {
  made_by: 'Tools/golden/make_u5a.js',
  sources: [srcInfo('js/content.js'), srcInfo('js/rules.js')],
  node: process.version,
  zone: zoneRows(),
  scenarios: SC.map(runScenario)
};
fs.mkdirSync(outDir, { recursive: true });
const file = path.join(outDir, 'u5a_content.json');
fs.writeFileSync(file, JSON.stringify(golden));
const ops = golden.scenarios.reduce(function (a, s) { return a + s.ops.length; }, 0);
console.log(path.relative(repo, file) + ': 시간대 ' + golden.zone.length + '줄, 판 ' + golden.scenarios.length + '개 ' + ops + '번, ' + fs.statSync(file).size + '바이트');
