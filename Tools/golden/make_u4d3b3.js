#!/usr/bin/env node
/* U4-d3b3(전투 중 캐릭터의 상태 표시: js/fx_status.js의 FxStatus.shield·shieldHit·shieldBreak·heal)의 기준 결과 파일을 만든다.
   HTML 빌드의 fx_status.js를 node로 그대로 불러(vm) 가짜 캔버스에 부른 것을 적는다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d3b3.js "<HTML 빌드의 Build 폴더>"

   cases: 함수 넷 × 키(h) 셋 × 색 단(없음 = STEEL·HEAL, 속성의 색 단 둘: fx.js의 theme) × 움직임 줄이기 있음·없음 × 함수마다의 때
     shield: 실제 시계 t 넷 × 남은 몫 frac 여섯(1, 0.62, 0.3, 0.29, 0.08, 0 · 없음 = 1), shieldHit: age 일곱(0 ~ 0.25 넘김), shieldBreak: age 일곱, heal: age 일곱.
     글의 SHA-256 앞 16자리와 줄 수, 글 전체는 마흔째 판마다 (반원 하나가 수십 줄이라 모두 적으면 20MB). 화소: 몇 판을 Chromium의 캔버스에 다시 그려 8 × 8 화소의 평균 색 (SceneMesh와 견준다).

   만드는 것: Assets/_Project/Tests/Golden/u4d3b3_status.json */
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const crypto = require('crypto');
const L = require('./fx_loader.js');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'fx_status.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/fx_status.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outFile = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden', 'u4d3b3_status.json');
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const Rules = require(path.join(build, 'js', 'rules.js'));
const DB = Rules.createDb(JSON.parse(JSON.stringify(tables)));
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }
function fail(msg) { console.error(msg); process.exit(1); }

const box = { Math: Math, console: console };
box.window = box;
vm.runInNewContext(fs.readFileSync(path.join(build, 'js', 'fx_status.js'), 'utf8'), box, { filename: 'fx_status.js' });
const FS = box.FxStatus;
if (!FS || !FS.shield || !FS.LEN) fail('fx_status.js에서 FxStatus를 찾지 못했다');
const Fx = L.loadFx(build, tables, makeRand(1));

/* 가짜 캔버스 (make_u4d3b2.js와 같다) */
function S(v) { return typeof v === 'number' ? String(v) : String(v); }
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

const TH = { none: null, rian: Fx.theme('rian', DB.charOf.rian.color), lia: Fx.theme('lia', DB.charOf.lia.color) };   // game.js drawHero: Fx.theme(h.shieldBy, heroCol(h.shieldBy))
for (const k in TH) if (k !== 'none' && (!TH[k] || !TH[k].core)) fail('색 단이 없다: ' + k);
function th4(th) { return th ? [th.core, th.hot, th.mid, th.deep] : null; }

const cases = [];
const HS = [64, 88.5, 120];
const POS = [[110, 470], [206.5, 452]];
let pi = 0;
for (const fn of ['shield', 'shieldHit', 'shieldBreak', 'heal']) {
  for (const h of HS) for (const thk of ['none', 'rian', 'lia']) for (const reduce of [false, true]) {
    const times = fn === 'shield' ? [0, 0.37, 1.9, 13.25] : fn === 'shieldHit' ? [0, 0.03, 0.08, 0.125, 0.2, 0.2499, 0.26] : fn === 'shieldBreak' ? [0, 0.05, 0.15, 0.3, 0.42, 0.4499, 0.5] : [0, 0.06, 0.2, 0.33, 0.45, 0.5999, 0.61];
    const fracs = fn === 'shield' ? [1, 0.62, 0.3, 0.29, 0.08, 0, undefined] : [undefined];
    for (const tt of times) for (const frac of fracs) {
      const p = POS[(pi++) % POS.length];
      const o = { th: TH[thk] || undefined, reduce: reduce };
      if (fn === 'shield') { o.t = tt; if (frac !== undefined) o.frac = frac; } else o.age = tt;
      const out = [], ctx = makeCtx(out);
      FS[fn](ctx, p[0], p[1], h, o);
      cases.push({ fn: fn, x: p[0], y: p[1], h: h, th: th4(TH[thk]), reduce: reduce, t: fn === 'shield' ? tt : null, age: fn === 'shield' ? null : tt, frac: frac === undefined ? null : frac, log: out.join('\n') });
    }
  }
}
/* h가 0이나 음수면 그리지 않는다 */
for (const fn of ['shield', 'shieldHit', 'shieldBreak', 'heal']) {
  const out = [], ctx = makeCtx(out);
  FS[fn](ctx, 110, 470, 0, { t: 1, age: 0.1 });
  cases.push({ fn: fn, x: 110, y: 470, h: 0, th: null, reduce: false, t: fn === 'shield' ? 1 : null, age: fn === 'shield' ? null : 0.1, frac: null, log: out.join('\n') });
}

/* ───── 화소 (Chromium) ───── */
const want = [['shield', 120, 'none', 1.9, 1], ['shield', 88.5, 'rian', 0.37, 0.29], ['shield', 120, 'lia', 13.25, 0.08], ['shieldHit', 120, 'rian', 0.08], ['shieldBreak', 120, 'none', 0.15],
  ['shieldBreak', 88.5, 'lia', 0.3], ['heal', 120, 'none', 0.2], ['heal', 88.5, 'lia', 0.33]];
const PIX = [];
for (const w of want) {
  const i = cases.findIndex(function (c) {
    return c.fn === w[0] && c.h === w[1] && JSON.stringify(c.th) === JSON.stringify(th4(TH[w[2]])) && !c.reduce && (c.fn === 'shield' ? c.t === w[3] && c.frac === w[4] : c.age === w[3]);
  });
  if (i < 0 || !cases[i].log) fail('화소 판이 없다: ' + w.join(' '));
  PIX.push({ case: i, fn: w[0], _log: cases[i].log });
}

cases.forEach(function (c, i) { c.n = c.log ? c.log.split('\n').length : 0; c.sha = sha256(c.log).slice(0, 16); if (i % 40 !== 0) delete c.log; });   // 글 전체는 마흔째마다 (크다)

(async function () {
  const { chromium } = require('playwright');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<html><body></body></html>');
  const res = await page.evaluate(function (args) {
    const S = 2, X0 = 13, Y0 = 206, W = 406 * S, H = 316 * S, B = 8, res = [];
    for (const sm of args.samples) {
      const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
      const c = cv.getContext('2d');
      c.fillStyle = '#000'; c.fillRect(0, 0, W, H);
      c.setTransform(S, 0, 0, S, -X0 * S, -Y0 * S);
      const grads = {};
      for (const ln of sm.split('\n')) {
        const p = ln.split('|'), op = p[0], n = p.slice(1).map(Number);
        if (op === 'set') {
          const k = p[1], v = p.slice(2).join('|');
          if (k === 'fillStyle' || k === 'strokeStyle') c[k] = v.slice(0, 5) === 'grad:' ? grads[v.slice(5)] : v;
          else if (k === 'lineWidth' || k === 'globalAlpha') c[k] = Number(v);
          else c[k] = v;
        }
        else if (op === 'createLinearGradient') grads[Object.keys(grads).length + 1] = c.createLinearGradient(n[0], n[1], n[2], n[3]);
        else if (op === 'createRadialGradient') grads[Object.keys(grads).length + 1] = c.createRadialGradient(n[0], n[1], n[2], n[3], n[4], n[5]);
        else if (op === 'addColorStop') grads[p[1]].addColorStop(Number(p[2]), p.slice(3).join('|'));
        else if (['save', 'restore', 'beginPath', 'closePath', 'clip', 'fill', 'stroke'].indexOf(op) >= 0) c[op]();
        else if (['moveTo', 'lineTo', 'rect', 'arc', 'ellipse', 'quadraticCurveTo', 'bezierCurveTo', 'translate', 'scale', 'rotate', 'fillRect', 'strokeRect'].indexOf(op) >= 0) c[op].apply(c, n);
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
  }, { samples: PIX.map(function (x) { return x._log; }) });
  await browser.close();
  for (let i = 0; i < PIX.length; i++) { Object.assign(PIX[i], res[i]); delete PIX[i]._log; }
  const golden = {
    note: 'Tools/golden/make_u4d3b3.js가 HTML 빌드의 js/fx_status.js(상태 표시: 보호막·막음·깨짐·회복)를 node로 불러 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/fx_status.js')], len: FS.LEN, steel: th4(FS.STEEL), heal: th4(FS.HEAL), cases: cases, pixels: PIX
  };
  fs.writeFileSync(outFile, JSON.stringify(golden) + '\n');
  let drawn = 0; for (const c of cases) if (c.n) drawn++;
  console.log(path.relative(repo, outFile) + ': 판 ' + cases.length + ' (그린 것 ' + drawn + '), 화소 ' + PIX.length + ', ' + fs.statSync(outFile).size + '바이트');
})().catch(function (e) { console.error(e); process.exit(1); });
