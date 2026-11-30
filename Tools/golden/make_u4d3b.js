#!/usr/bin/env node
/* U4-d3b1(기본 공격의 이펙트, 적의 공격, 파편, 잠깐 나오는 섬광, drawBack·drawFront, releaseBattle·clearAttacks)의 기준 결과 파일을 만든다.
   HTML 빌드의 js/fx.js를 node로 그대로 돌려(fx_loader.js) 가짜 캔버스에 부른 것을 적는다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d3b.js "<HTML 빌드의 Build 폴더>"

   math: Math.exp, Math.atan2의 node 값 (C#의 JsMath.Exp, Atan2가 비트까지 같은지). 수는 64비트 그대로의 16진 글.
   atk: 캐릭터 21종의 game.js atkSpec(id) (글 그대로 잘라 와 돌린다). Art.tipOf(id)는 js/art/cast_img.js의 MARK.attack_right_end (Cast[ID].TIP)이고
     표 fx_{id}_atk.sprite.tip과 같은지 본다 (유니티는 표의 것을 쓴다).
   cases: 캐릭터마다 둘. 일(ops)을 차례대로 적고 C#이 그대로 다시 한다:
     ['tick', dtReal, bt, dtBattle] → Fx.tick, ['sync', 적들] → Fx.sync(heroes, 적들), ['attack', 캐릭터 자리, id, t0] → Fx.attack(heroes[i], atk[id], t0, false),
     ['enemy', 캐릭터 자리] → Fx.enemyAttack, ['release'] → Fx.releaseBattle, ['clear'] → Fx.clearAttacks, ['draw'] → Fx.drawBack(ctx); Fx.drawFront(ctx) (그 글의 SHA-256 앞 16자리).
     적: [x, w, h, lift, alive, ref 번호, shown]. 공격은 두 번, 적의 공격 둘. 둘째 판은 맨 앞 적이 쓰러져(맞기 전) 흐려진 뒤 사라지고, 전투가 끝나(releaseBattle) 전투 시계가 멈추고,
     방이 바뀐다(clearAttacks).
     난수: 연출의 난수 makeRand(씨앗) 하나 (공격의 seed, 파편).
   화소: 몇 판의 몇 프레임을 Chromium의 캔버스에 다시 그린다 (판 좌표 2배, 검은 바탕, 장면 자리(13, 206, 406 × 316), 8 × 8 화소의 평균 RGB).
     빛 알갱이, 문양, 파편, 불티, 빛기둥 그림은 fx.js의 글 그대로 만든다 (fx_loader.js spriteSource, spriteSource2).

   만드는 것: Assets/_Project/Tests/Golden/u4d3b_attack.json */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const L = require('./fx_loader.js');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'fx.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/fx.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outFile = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden', 'u4d3b_attack.json');
const Rules = require(path.join(build, 'js', 'rules.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const DB = Rules.createDb(JSON.parse(JSON.stringify(tables)));
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
function fail(msg) { console.error(msg); process.exit(1); }

/* 가짜 캔버스 (make_u4d3.js와 같다) */
function S(v) { return typeof v === 'number' ? String(v) : typeof v === 'string' ? v : String(v); }
function makeCtx(out) {
  const props = {};
  let gradN = 0;
  function grad(kind, args) {
    const id = ++gradN;
    out.push([kind].concat([].slice.call(args).map(S)).join('|'));
    return { toString: function () { return 'grad:' + id; }, addColorStop: function (o, c) { out.push('addColorStop|' + id + '|' + S(o) + '|' + c); } };
  }
  const target = {
    createLinearGradient: function () { return grad('createLinearGradient', arguments); },
    createRadialGradient: function () { return grad('createRadialGradient', arguments); },
    measureText: function () { throw new Error('measureText는 쓰지 않는다'); }
  };
  return new Proxy(target, {
    get: function (t, k) { if (k in t) return t[k]; if (k in props) return props[k]; return function () { out.push([k].concat([].slice.call(arguments).map(S)).join('|')); }; },
    set: function (t, k, v) { props[k] = v; out.push('set|' + k + '|' + S(v)); return true; }
  });
}

/* ───── Math.exp, Math.atan2 ───── */
const mr = makeRand(777), math = { exp: [], atan2: [] };
function hex(v) { const b = Buffer.alloc(8); b.writeDoubleBE(v); return b.toString('hex'); }   // 비트 그대로 (−0과 NaN도)
const expIn = [0, -0, 1, -1, 0.5, 1e-300, -1e-300, 2e-9, 709.7, 709.8, -745.2, -746, 1e308, -1e308, Infinity, -Infinity, NaN, 0.34657359, 0.3465736, 1.0397207708, 1.04];
for (let i = 0; i < 4000; i++) { const k = i % 4; expIn.push(k === 0 ? -mr() * 0.1 : k === 1 ? -mr() * 3 : k === 2 ? (mr() - 0.5) * 60 : (mr() - 0.5) * 1400); }
for (const x of expIn) math.exp.push([hex(x), hex(Math.exp(x))]);
const at = [[0, 0], [-0, 0], [0, -0], [-0, -0], [0, -1], [-0, -1], [1, 0], [-1, 0], [1, 1], [-1, -1], [1, -1], [Infinity, Infinity], [-Infinity, Infinity], [Infinity, -Infinity], [-Infinity, -Infinity],
  [1, Infinity], [1, -Infinity], [-1, -Infinity], [Infinity, 1], [-Infinity, 1], [NaN, 1], [1, NaN], [1e300, 1e-300], [1e-300, -1e300], [-1e-300, -1e300], [5, 1], [0.4375, 1], [2.4375, 1]];
for (let i = 0; i < 4000; i++) { const k = i % 3; at.push(k === 0 ? [(mr() - 0.5) * 200, (mr() - 0.5) * 400] : k === 1 ? [(mr() - 0.5) * 2, mr() * 2] : [(mr() - 0.5) * 1e-3, (mr() - 0.5) * 300]); }
for (const p of at) math.atan2.push([hex(p[0]), hex(p[1]), hex(Math.atan2(p[0], p[1]))]);

/* ───── atkSpec (game.js 글 그대로) ───── */
const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
function fnText(name) {
  const head = '\n  function ' + name + '(';
  const a = gameJs.indexOf(head); if (a < 0) fail('game.js에 함수가 없다: ' + name);
  let i = gameJs.indexOf('{', a), depth = 0, q = null;
  for (; i < gameJs.length; i++) {
    const c = gameJs[i];
    if (q) { if (c === '\\') { i++; continue; } if (c === q) q = null; continue; }
    if (c === "'" || c === '"' || c === '`') { q = c; continue; }
    if (c === '/' && gameJs[i + 1] === '/') { i = gameJs.indexOf('\n', i); continue; }
    if (c === '/' && gameJs[i + 1] === '*') { i = gameJs.indexOf('*/', i) + 1; continue; }
    if (c === '{') depth++;
    else if (c === '}') { depth--; if (depth === 0) return gameJs.slice(a + 1, i + 1) + '\n'; }
  }
  fail('함수의 끝을 찾지 못했다: ' + name);
}
function lineText(s) { if (gameJs.indexOf(s) < 0) fail('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + s); return s + '\n'; }
const castImg = fs.readFileSync(path.join(build, 'js', 'art', 'cast_img.js'), 'utf8');
const mm = /\n  const MARK = (\{.*\});\n/.exec(castImg); if (!mm) fail('cast_img.js에 MARK가 없다');
const MARK = JSON.parse(mm[1]);
const TIP = {}; for (const id in MARK) if (MARK[id].attack_right_end) TIP[id] = { x: MARK[id].attack_right_end[0], y: MARK[id].attack_right_end[1] };
for (const id in TIP) {
  const t = tables['fx_' + id + '_atk'], s = t && t.sprite && t.sprite.tip;
  if (!s || s[0] !== TIP[id].x || s[1] !== TIP[id].y) fail('cast_img.js의 TIP과 표 fx_' + id + '_atk.sprite.tip이 다르다: ' + id);
}
const fxForAtk = L.loadFx(build, tables, makeRand(1));
const atkFactory = new Function('env', "'use strict';\nconst DB = env.DB, Fx = env.Fx, Art = env.Art, VIEW = DB.view;\n" +
  lineText('  const SC = DB.sprChar, SPEC = DB.sprCharOf;') +
  lineText('  const TILE_D = (VIEW.tile && VIEW.tile.dungeon) || null;') +
  lineText('  const HERO_MULT = VIEW.hero_h_mult || 1, HERO_H = TILE_D ? TILE_D.key : SC.base_h * HERO_MULT, HERO_SC = HERO_H / SC.unit_h;') +
  lineText('  const TIP_K = HERO_MULT / 1.4;') +
  fnText('atkSpec') + 'return atkSpec;');
const atkSpec = atkFactory({ DB: DB, Fx: fxForAtk, Art: { tipOf: function (id) { return TIP[id] || null; } } });
const IDS = DB.chars.map(function (c) { return c.id; });
const ATK = {}, atkOut = [];
for (const id of IDS) {
  const A = atkSpec(id); ATK[id] = A;
  const th = A.th;
  atkOut.push({ id: id, type: A.type, base: A.base, sprite: A.sprite, trailOff: A.trailOff, from: A.from, pre: A.pre, hit: A.hit, tv: A.tv, arc: A.arc, aoe: A.aoe, rate: A.rate, animLen: A.animLen, lead: A.lead,
    th: [th.core, th.hot, th.mid, th.deep].map(function (c) { return c.join(','); }).join(';') + ';' + th.motif + ';' + th.pg });
}

/* ───── 판 ───── */
const DT = 1 / 60;
function runCase(c) {
  const rand = makeRand(c.seed), Fx = L.loadFx(build, tables, rand);
  Fx.reset();
  const heroes = c.heroes.map(function (h) { return { i: h[0], x: h[1], fy: h[2], grade: h[3] }; });
  const refs = [{}, {}, {}, {}];
  Fx.sync(heroes, []);
  const shas = [], full = [], logs = [];
  let draws = 0;
  for (const op of c.ops) {
    const k = op[0];
    if (k === 'tick') Fx.tick(op[1], op[2], op[3]);
    else if (k === 'sync') Fx.sync(heroes, op[1].map(function (e) { return { x: e[0], w: e[1], h: e[2], lift: e[3], alive: !!e[4], kb: -9, ref: refs[e[5]], shown: !!e[6] }; }));
    else if (k === 'attack') Fx.attack(heroes[op[1]], ATK[op[2]], op[3], false);
    else if (k === 'enemy') Fx.enemyAttack(heroes[op[1]]);
    else if (k === 'release') Fx.releaseBattle();
    else if (k === 'clear') Fx.clearAttacks();
    else if (k === 'draw') {
      const out = [], ctx = makeCtx(out);
      Fx.drawBack(ctx); Fx.drawFront(ctx);
      const log = out.join('\n');
      shas.push(sha256(log).slice(0, 16));
      if (c.full.indexOf(draws) >= 0) full.push([draws, log]);
      logs.push(log);
      draws++;
    } else fail('모르는 일: ' + k);
  }
  const st = Fx.stats();
  return { out: { draws: shas, full: full, parts: st.parts, peak: st.peak, fx: st.fx }, logs: logs };
}

/* 판의 일: 캐릭터 둘 (뒤 150, 앞 200), 적 셋. v는 0 또는 1 */
function makeCase(id, v, seed) {
  const A = ATK[id], speed = v ? 2 : 1, n = 84;
  const heroes = [[0, 200, -18, 1], [1, 150, 18, 1]];
  const who = (IDS.indexOf(id) + v) % 2;                 // 앞이나 뒤의 캐릭터가 친다 (찌르기와 창의 줄기가 맨 앞 캐릭터 앞에서 시작한다)
  const en = [[286, 46, 52, 0, 1, 0, 1], [334, 64, 78, 0, 1, 1, 1], [372, 40, 40, 34, 1, 2, 1]];
  const hitF = 3 + Math.ceil((A.hit + A.tv) / (DT * speed));   // 첫 공격이 맞는 프레임쯤
  const ops = [];
  let real = 0, bt = 0, fight = true, died = -1;
  for (let f = 0; f < n; f++) {
    const dtB = fight ? DT * speed : 0;
    real += DT; bt += dtB;
    ops.push(['tick', DT, bt, dtB]);
    if (v === 1 && f === hitF - 2) { en[0][4] = 0; died = f; }                      // 맞기 직전에 맨 앞 적이 쓰러진다
    if (v === 1 && died >= 0 && f === died + 15) en[0][6] = 0;                       // 흐려져 사라진다 (0.25초)
    if (v === 1 && f === 56) { fight = false; ops.push(['release']); }               // 전투가 끝났다 (전투 시계가 멈춘다)
    if (v === 1 && f === 66) { ops.push(['clear']); en[1][4] = 1; en[1][0] = 300; } // 다음 방
    ops.push(['sync', en.map(function (e) { return e.slice(); })]);
    if (f === 3) ops.push(['attack', who, id, bt - DT * speed * 0.5]);
    if (f === 10) ops.push(['enemy', 0]);
    if (f === 30) ops.push(['attack', who, id, bt]);
    if (f === 44) ops.push(['enemy', 1]);
    if (f === 70) ops.push(['attack', 1 - who, id, bt]);
    ops.push(['draw']);
  }
  return { id: id, v: v, seed: seed, heroes: heroes, ops: ops, full: v === 0 ? [hitF - 3, hitF, hitF + 3, 33 + hitF - 3] : [hitF, 60, 72] };
}

const cases = [];
let seed = 500;
for (const id of IDS) for (const v of [0, 1]) cases.push(makeCase(id, v, ++seed));
const results = cases.map(runCase);
cases.forEach(function (c, i) { c.out = results[i].out; });

/* ───── 화소 (Chromium) ───── */
const PIX = [];
const want = { hero: [0, 2], rian: [0, 1], fin: [0, 0], sena: [0, 3], dor: [0, 4], orvin: [0, 6], mira: [0, 2], kiki: [0, 1], mora: [0, 2], karl: [0, 2], hana: [0, 1], teo: [0, 4], rumi: [0, 3], lia: [0, 6], bram: [1, 0] };
cases.forEach(function (c, i) {
  const w = want[c.id]; if (!w || w[0] !== c.v) return;
  const hit = c.full[c.v ? 0 : 1], at = hit + w[1];
  PIX.push({ kind: 'case', case: i, id: c.id, v: c.v, draw: at, _log: results[i].logs[at] });
});
{ const i = cases.findIndex(function (c) { return c.id === 'hero' && c.v === 0; }); PIX.push({ kind: 'case', case: i, id: 'hero', v: 0, draw: 12, _log: results[i].logs[12] }); }   // 적의 공격 (10프레임에 시작)

(async function () {
  const { chromium } = require('playwright');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<html><body></body></html>');
  const res = await page.evaluate(new Function('args', 'return (async function () {\n' + L.spriteSource(build) + L.spriteSource2(build) + `
    const S = 2, X0 = 13, Y0 = 206, W = 406 * S, H = 316 * S, B = 8, res = [];
    const cols = function (s) { return s.split(';').map(function (x) { return x.split(',').map(Number); }); };
    const sprite = function (name) {
      if (name.slice(0, 5) === 'glow:') return glowSpr(name.slice(5).split(',').map(Number));
      if (name.slice(0, 6) === 'motif:') { const r = name.slice(6), i = r.indexOf(':'), id = r.slice(0, i), c = cols(r.slice(i + 1));
        return motifSprite(id, { deep: c[0], mid: c[1], hot: c[2], core: c[3] }); }
      if (name.slice(0, 5) === 'frag:') { const r = name.slice(5), i = r.indexOf(':'), kind = r.slice(0, i), c = cols(r.slice(i + 1));
        return fragmentSprite(kind, { deep: c[0], mid: c[1], hot: c[2], core: c[3] }); }
      if (name.slice(0, 6) === 'ember:') { const c = cols(name.slice(6)); return emberSprite({ mid: c[0], core: c[1] }); }
      if (name.slice(0, 5) === 'dome:') { const c = cols(name.slice(5)); return domeSprite({ mid: c[0], hot: c[1], core: c[2] }); }
      if (name.slice(0, 7) === 'pillar:') return pillarSpr(name.slice(7).split(',').map(Number));
      return null;
    };
    for (const sm of args.samples) {
      const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
      const c = cv.getContext('2d');
      c.fillStyle = '#000'; c.fillRect(0, 0, W, H);
      c.setTransform(S, 0, 0, S, -X0 * S, -Y0 * S);
      const grads = {};
      for (const ln of sm.split('\\n')) {
        const p = ln.split('|'), op = p[0], n = p.slice(1).map(Number);
        if (op === 'set') {
          const k = p[1], v = p.slice(2).join('|');
          if (k === 'fillStyle' || k === 'strokeStyle') c[k] = v.slice(0, 5) === 'grad:' ? grads[v.slice(5)] : v;
          else if (k === 'lineWidth' || k === 'globalAlpha' || k === 'shadowBlur') c[k] = Number(v);
          else c[k] = v;
        }
        else if (op === 'createLinearGradient') grads[Object.keys(grads).length + 1] = c.createLinearGradient(n[0], n[1], n[2], n[3]);
        else if (op === 'createRadialGradient') grads[Object.keys(grads).length + 1] = c.createRadialGradient(n[0], n[1], n[2], n[3], n[4], n[5]);
        else if (op === 'addColorStop') grads[p[1]].addColorStop(Number(p[2]), p.slice(3).join('|'));
        else if (['save', 'restore', 'beginPath', 'closePath', 'clip', 'fill', 'stroke'].indexOf(op) >= 0) c[op]();
        else if (['moveTo', 'lineTo', 'rect', 'arc', 'ellipse', 'quadraticCurveTo', 'bezierCurveTo', 'translate', 'scale', 'rotate', 'fillRect', 'strokeRect'].indexOf(op) >= 0) c[op].apply(c, n);
        else if (op === 'drawImage') { const img = sprite(p[1]); if (!img) throw new Error('그림: ' + p[1]); c.drawImage.apply(c, [img].concat(p.slice(2).map(Number))); }
        else if (op) throw new Error('모르는 것: ' + op);
      }
      const d = c.getImageData(0, 0, W, H).data, bw = Math.ceil(W / B), bh = Math.ceil(H / B), o = new Uint8Array(bw * bh * 3);
      for (let by = 0; by < bh; by++) for (let bx = 0; bx < bw; bx++) {
        let r = 0, g = 0, b = 0, k = 0;
        for (let y = by * B; y < Math.min(H, by * B + B); y++) for (let x = bx * B; x < Math.min(W, bx * B + B); x++) { const i = (y * W + x) * 4; r += d[i]; g += d[i + 1]; b += d[i + 2]; k++; }
        const j = (by * bw + bx) * 3; o[j] = Math.round(r / k); o[j + 1] = Math.round(g / k); o[j + 2] = Math.round(b / k);
      }
      let s = ''; for (let i = 0; i < o.length; i++) s += String.fromCharCode(o[i]);
      res.push({ bw: bw, bh: bh, x0: X0, y0: Y0, w: W / S, h: H / S, scale: S, block: B, rgb: btoa(s) });
    }
    return res;
  })();`), { samples: PIX.map(function (x) { return x._log; }) });
  await browser.close();
  for (let i = 0; i < PIX.length; i++) { Object.assign(PIX[i], res[i]); delete PIX[i]._log; }
  const golden = {
    note: 'Tools/golden/make_u4d3b.js가 HTML 빌드의 js/fx.js(기본 공격과 적의 공격의 이펙트, 파편, 섬광, drawBack·drawFront)와 game.js의 atkSpec을 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/fx.js'), srcInfo('js/game.js'), srcInfo('js/art/cast_img.js')],
    math: math, atk: atkOut, cases: cases.map(function (c) { return { id: c.id, v: c.v, seed: c.seed, heroes: c.heroes, ops: c.ops, out: c.out }; }), pixels: PIX
  };
  fs.writeFileSync(outFile, JSON.stringify(golden) + '\n');
  let dn = 0, fl = 0; for (const c of cases) { dn += c.out.draws.length; fl += c.out.full.length; }
  console.log(path.relative(repo, outFile) + ': math exp ' + math.exp.length + ' · atan2 ' + math.atan2.length + ', 캐릭터 ' + atkOut.length + ', 판 ' + cases.length + ' (그리기 ' + dn + ', 글 전체 ' + fl + '), 화소 ' + PIX.length + ', ' + fs.statSync(outFile).size + '바이트');
  console.log('  파편(끝, 가장 많을 때): ' + cases.map(function (c) { return c.id + c.v + ':' + c.out.parts + '/' + c.out.peak; }).join(' '));
})().catch(function (e) { console.error(e); process.exit(1); });
