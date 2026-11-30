#!/usr/bin/env node
/* U4-d3b2a(스킬의 이펙트: playSkill의 틀, skillAccent, impact·shake·zoomPunch, 잠깐 나오는 것, 역할의 FX 셋 crossfire·bulwark·grove, sceneTransform의 흔들림과 당겨 보기,
   drawBack의 어둡게·번짐, casting)의 기준 결과 파일을 만든다. HTML 빌드의 js/fx.js를 node로 그대로 돌려(fx_loader.js) 가짜 캔버스에 부른 것을 적는다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d3b2.js "<HTML 빌드의 Build 폴더>"

   cases: 역할 셋(attack → crossfire, guard → bulwark, support → grove) × 등급 1 ~ 6 × 작은 스킬과 큰 스킬(hero·rian·sena: fx_theme의 s3가 역할의 FX와 같다).
     일(ops)을 차례대로 적고 C#이 그대로 다시 한다 (make_u4d3b.js와 같은 꼴):
     ['tick', dtReal, bt, dtBattle], ['sync', 적들], ['skill', 캐릭터 자리, id, 등급, 역할, 색, 원거리, 큰 스킬] → Fx.playSkill(q), ['enemy', 캐릭터 자리],
     ['draw'] → Fx.sceneTransform(ctx); Fx.drawBack(ctx); Fx.drawFront(ctx) 그리고 줄 'casting|참거짓' (그 글의 SHA-256 앞 16자리).
     글 전체는 등급 1과 4의 12프레임만 (크다). 스킬은 3프레임과 40프레임에. 등급 6은 6 · 9 · 12 · 15프레임에 넷 더 (넷을 넘으면 가장 오래된 것을 지운다). 짝수 등급은 맨 앞 적이 20프레임에 쓰러진다.
     난수: 연출의 난수 makeRand(씨앗) 하나 (FX의 seed, 섬광, 파편, 흔들림. flameSmoke는 제 난수).
   화소: 몇 프레임을 Chromium의 캔버스에 다시 그린다 (make_u4d3b.js와 같다. 문양 고리·방패 판 그림은 fx.js의 글 그대로 만든다).

   만드는 것: Assets/_Project/Tests/Golden/u4d3b2_skill.json */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const L = require('./fx_loader.js');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'fx.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/fx.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outFile = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden', 'u4d3b2_skill.json');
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
    else if (k === 'skill') Fx.playSkill({ i: op[1], id: op[2], grade: op[3], role: op[4], color: op[5], ranged: op[6], big: op[7] });
    else if (k === 'enemy') Fx.enemyAttack(heroes[op[1]]);
    else if (k === 'draw') {
      const out = [], ctx = makeCtx(out);
      Fx.sceneTransform(ctx); Fx.drawBack(ctx); Fx.drawFront(ctx);
      out.push('casting|' + Fx.casting());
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

const FXS = [['crossfire', 'attack', 'hero', ['fin', 'dor', 'orvin', 'kiki', 'nell', 'mora']], ['bulwark', 'guard', 'rian', ['goro', 'karl', 'taon', 'aila', 'rian', 'goro']],
  ['grove', 'support', 'sena', ['teo', 'hana', 'pip', 'mira', 'lia', 'sena']]];
for (const f of FXS) if (tables.fx_theme.chars[f[2]].s3 !== f[0]) fail('fx_theme의 s3가 바뀌었다: ' + f[2]);
function makeCase(fx, grade, big, seed) {
  const id = big ? fx[2] : fx[3][grade - 1], ch = DB.charOf[id], n = 110;
  if (!big && ch.role !== fx[1]) fail('역할이 다르다: ' + id);
  const heroes = [[0, 206, -18, 1], [1, 164, 18, 2], [2, 152, -18, 3], [3, 110, 18, 4]];
  const en = [[286, 46, 52, 0, 1, 0, 1], [334, 64, 78, 0, 1, 1, 1], [372, 40, 40, 34, 1, 2, 1]];
  const ops = [], who = grade % 4;
  const skill = function () { ops.push(['skill', who, id, grade, ch.role, ch.color, ch.atk_type === 'ranged', big]); };
  let real = 0, bt = 0;
  for (let f = 0; f < n; f++) {
    real += DT; bt += DT;
    ops.push(['tick', DT, bt, DT]);
    if (grade % 2 === 0 && f === 20) en[0][4] = 0;
    if (grade % 2 === 0 && f === 35) en[0][6] = 0;
    ops.push(['sync', en.map(function (e) { return e.slice(); })]);
    if (f === 3 || f === 40) skill();
    if (grade === 6 && (f === 6 || f === 9 || f === 12 || f === 15)) skill();
    if (f === 25) ops.push(['enemy', 0]);
    ops.push(['draw']);
  }
  return { fx: fx[0], id: id, grade: grade, big: big, seed: seed, heroes: heroes, ops: ops, full: grade === 1 || grade === 4 ? [12] : [] };   // 글 전체는 크다 (프레임 하나에 수십 KB)
}
const cases = [];
let seed = 900;
for (const fx of FXS) for (let g = 1; g <= 6; g++) for (const big of [false, true]) cases.push(makeCase(fx, g, big, ++seed));
const results = cases.map(runCase);
cases.forEach(function (c, i) { c.out = results[i].out; });

/* ───── 화소 (Chromium) ───── */
const PIX = [];
const want = [['crossfire', 6, true, 20], ['crossfire', 3, false, 30], ['bulwark', 5, true, 12], ['bulwark', 2, false, 25], ['grove', 4, true, 15], ['grove', 6, false, 35], ['crossfire', 1, true, 50], ['bulwark', 6, true, 40]];
for (const w of want) {
  const i = cases.findIndex(function (c) { return c.fx === w[0] && c.grade === w[1] && c.big === w[2]; });
  PIX.push({ kind: 'case', case: i, id: cases[i].id, fx: w[0], grade: w[1], big: w[2], draw: w[3], _log: results[i].logs[w[3]].split('\n').filter(function (l) { return l.slice(0, 8) !== 'casting|'; }).join('\n') });
}

(async function () {
  const { chromium } = require('playwright');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<html><body></body></html>');
  const res = await page.evaluate(new Function('args', 'return (async function () {\n' + L.spriteSource(build) + L.spriteSource2(build) + L.spriteSource3(build) + `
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
      if (name.slice(0, 5) === 'seal:') { const r = name.slice(5), i = r.indexOf(':'), n = Number(r.slice(0, i)), c = cols(r.slice(i + 1)); return sealSprite({ deep: c[0], mid: c[1], hot: c[2], core: c[3] }, n); }
      if (name.slice(0, 6) === 'plate:') { const c = cols(name.slice(6)); return shieldPlate({ deep: c[0], mid: c[1], hot: c[2], core: c[3] }); }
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
    note: 'Tools/golden/make_u4d3b2.js가 HTML 빌드의 js/fx.js(스킬의 이펙트: playSkill, 역할의 FX 셋, skillAccent, 흔들림·당겨 보기, 어둡게·번짐)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/fx.js'), srcInfo('data/fxgrade.json'), srcInfo('data/fx_theme.json')],
    cases: cases.map(function (c) { return { fx: c.fx, id: c.id, grade: c.grade, big: c.big, seed: c.seed, heroes: c.heroes, ops: c.ops, out: c.out }; }), pixels: PIX
  };
  fs.writeFileSync(outFile, JSON.stringify(golden) + '\n');
  let dn = 0, fl = 0; for (const c of cases) { dn += c.out.draws.length; fl += c.out.full.length; }
  console.log(path.relative(repo, outFile) + ': 판 ' + cases.length + ' (그리기 ' + dn + ', 글 전체 ' + fl + '), 화소 ' + PIX.length + ', ' + fs.statSync(outFile).size + '바이트');
  console.log('  끝의 이펙트·파편(가장 많을 때): ' + cases.map(function (c) { return c.fx[0] + c.grade + (c.big ? 'B' : 's') + ':' + c.out.fx + '/' + c.out.parts + '(' + c.out.peak + ')'; }).join(' '));
})().catch(function (e) { console.error(e); process.exit(1); });
