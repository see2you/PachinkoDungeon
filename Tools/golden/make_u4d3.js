#!/usr/bin/env node
/* U4-d3a(컷인과 등급의 빛)의 기준 결과 파일을 만든다. HTML 빌드의 js/fx.js(컷인: startCut, drawCutin, drawCut과 그 조각 glow, runeRing, drawMotif, streak)와
   js/art.js + js/art/kit.js(Art.light → Kit.light)를 node로 그대로 돌려 가짜 캔버스에 부른 것을 적는다 (fx_loader.js).

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u4d3.js "<HTML 빌드의 Build 폴더>"

   컷인: 캐릭터 넷(hero 불꽃·문양 없음, rian 강철과 문양, mora, 표에 속성이 없는 가짜 'zzz' = 고유색의 색 단) × 등급 1 ~ 6 × 때 다섯(들어옴, 이름, 가운데, 퇴장 둘).
     글은 SHA-256 앞 16자리 (넷에 하나는 글 전체도).
     q = { i, grade, id, role, color, ranged, name, skill, dur = G3[등급].cut, font: 'disp', face: Art.draw → 'art|…' }. 시계: tick(1)에서 startCut, tick(t) 뒤 drawCutin.
     startCut의 seed는 연출의 난수 makeRand(씨앗).
   등급의 빛: Art.light(ctx, x, y, 115/335, t, 등급 4 ~ 6, 색, 1) × 때 넷 × 색 셋.
   화소: 몇 가지를 Chromium의 캔버스에 다시 그린다 (글(fillText·strokeText)과 캐릭터 그림('art')은 빼고: 유니티는 글을 UI로, 얼굴을 스프라이트 그림으로 그린다).
     판 좌표 2배, 검은 바탕, 장면 자리(13, 206, 406 × 316), 8 × 8 화소의 평균 RGB. 빛 알갱이와 문양 그림은 fx.js의 glowSpr·motifSprite 글 그대로 만든다.

   만드는 것: Assets/_Project/Tests/Golden/u4d3_fx.json */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const L = require('./fx_loader.js');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'fx.js'))) { console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/fx.js가 있는 곳).'); process.exit(1); }
const repo = path.join(__dirname, '..', '..');
const outFile = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden', 'u4d3_fx.json');
const Rules = require(path.join(build, 'js', 'rules.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const tables = require(path.join(build, 'tools', 'build_data.js')).loadTables();
const DB = Rules.createDb(JSON.parse(JSON.stringify(tables)));
function sha256(s) { return crypto.createHash('sha256').update(s).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }

/* 가짜 캔버스 (make_u4d2.js와 같다) */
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

/* ───── 컷인 ───── */
const G3 = tables.fxgrade.grades;
function cutSec(g) { for (const k in G3) if (G3[k].grade === g) return G3[k].s3.cutin_sec; return G3.fxgrade_common.s3.cutin_sec; }
const IDS = ['hero', 'rian', 'mora', 'zzz'];
const cuts = [];
let seed = 100;
for (const id of IDS) {
  for (let g = 1; g <= 6; g++) {
    const D = cutSec(g), ts = [0.03, 0.15, 0.3, D - 0.04, D - 0.005];
    for (const t of ts) {
      seed++;
      const rand = makeRand(seed), Fx = L.loadFx(build, tables, rand);
      const c = DB.charOf[id] || { color: '#3aa0ff', atk_type: 'ranged', name: '시험', role: 'support' };
      const out = [], ctx = makeCtx(out);
      const q = { i: 0, grade: g, id: id, role: c.role, color: c.color, ranged: c.atk_type === 'ranged', name: c.name, skill: id === 'hero' ? '' : '큰 스킬 ' + id, dur: D, font: 'disp',
        face: function (cc, x, yb, k) { out.push(['art', id, x - 4 * k, yb + 168 * k, k, 0.7, -1, false].map(S).join('|')); } };
      Fx.tick(1, 0, 0);
      Fx.startCut(q);
      Fx.tick(t, 0, 0);
      Fx.drawCutin(ctx);
      const log = out.join('\n');
      cuts.push({ id: id, grade: g, t: t, seed: seed, color: c.color, ranged: q.ranged, name: q.name, skill: q.skill, role: q.role, dur: D, sha: sha256(log).slice(0, 16), log: cuts.length % 4 === 0 ? log : undefined, _log: log });
    }
  }
}

/* ───── 등급의 빛 ───── */
const Art = L.loadArt(build);
const lights = [];
for (const g of [3, 4, 5, 6]) for (const col of ['#e9a26b', '#59e3d0', '#ff6fb5']) for (const t of [0, 0.7, 1.9, 3.3]) {
  const out = [], ctx = makeCtx(out);
  Art.light(ctx, 200, 470, 115 / 335, t, g, col, 1);
  lights.push({ grade: g, color: col, t: t, x: 200, y: 470, scale: 115 / 335, log: out.join('\n') });
}

/* ───── 화소 (Chromium) ───── */
const PIX = [];
cuts.forEach(function (c, i) {
  const mid = c.t === 0.3, exit = Math.abs(c.t - (c.dur - 0.04)) < 1e-9;
  if ((c.id === 'rian' && mid) || (c.id === 'mora' && c.grade >= 4 && (mid || exit)) || (c.id === 'zzz' && c.grade === 2 && exit)) PIX.push({ kind: 'cut', cut: i, id: c.id, grade: c.grade, t: c.t, _log: c._log });
});
lights.forEach(function (l, i) { if (l.color === '#e9a26b' && l.t === 0.7 && l.grade >= 4) PIX.push({ kind: 'light', light: i, grade: l.grade, t: l.t, _log: l.log }); });

(async function () {
  const { chromium } = require('playwright');
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.setContent('<html><body></body></html>');
  const res = await page.evaluate(new Function('args', 'return (async function () {\n' + L.spriteSource(build) + `
    const S = 2, X0 = 13, Y0 = 206, W = 406 * S, H = 316 * S, B = 8, res = [];
    const sprite = function (name) {
      if (name.slice(0, 5) === 'glow:') return glowSpr(name.slice(5).split(',').map(Number));
      if (name.slice(0, 6) === 'motif:') { const r = name.slice(6), i = r.indexOf(':'), id = r.slice(0, i), c = r.slice(i + 1).split(';').map(function (x) { return x.split(',').map(Number); });
        return motifSprite(id, { deep: c[0], mid: c[1], hot: c[2], core: c[3] }); }
      return null;
    };
    for (const sm of args.samples) {
      const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
      const c = cv.getContext('2d');
      c.fillStyle = '#000'; c.fillRect(0, 0, W, H);
      c.setTransform(S, 0, 0, S, -X0 * S, -Y0 * S);
      c.lineJoin = 'round'; c.lineCap = 'round';
      const grads = {}; let gn = 0;
      for (const ln of sm.split('\\n')) {
        const p = ln.split('|'), op = p[0], n = p.slice(1).map(Number);
        if (op === 'set') {
          const k = p[1], v = p.slice(2).join('|');
          if (k === 'fillStyle' || k === 'strokeStyle') c[k] = v.slice(0, 5) === 'grad:' ? grads[v.slice(5)] : v;
          else if (k === 'lineWidth' || k === 'globalAlpha' || k === 'shadowBlur') c[k] = Number(v);
          else if (k === 'imageSmoothingEnabled') c[k] = v === 'true';
          else c[k] = v;
        }
        else if (op === 'createLinearGradient') grads[++gn] = c.createLinearGradient(n[0], n[1], n[2], n[3]);
        else if (op === 'createRadialGradient') grads[++gn] = c.createRadialGradient(n[0], n[1], n[2], n[3], n[4], n[5]);
        else if (op === 'addColorStop') grads[p[1]].addColorStop(Number(p[2]), p.slice(3).join('|'));
        else if (['save', 'restore', 'beginPath', 'closePath', 'clip', 'fill', 'stroke'].indexOf(op) >= 0) c[op]();
        else if (['moveTo', 'lineTo', 'rect', 'arc', 'ellipse', 'quadraticCurveTo', 'translate', 'scale', 'rotate', 'fillRect', 'strokeRect'].indexOf(op) >= 0) c[op].apply(c, n);
        else if (op === 'drawImage') { const img = sprite(p[1]); if (img) c.drawImage.apply(c, [img].concat(p.slice(2).map(Number))); }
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
  for (const c of cuts) delete c._log;
  const golden = {
    note: 'Tools/golden/make_u4d3.js가 HTML 빌드의 js/fx.js(컷인)와 js/art.js·kit.js(등급의 빛)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.',
    node: process.version, src: [srcInfo('js/fx.js'), srcInfo('js/art.js'), srcInfo('js/art/kit.js')],
    cuts: cuts, lights: lights, pixels: PIX
  };
  fs.writeFileSync(outFile, JSON.stringify(golden) + '\n');
  console.log(path.relative(repo, outFile) + ': 컷인 ' + cuts.length + ', 빛 ' + lights.length + ', 화소 ' + PIX.length + ' (' + PIX.map(function (x) { return x.kind + (x.id ? ':' + x.id : '') + ':' + x.grade; }).join(', ') + '), ' + fs.statSync(outFile).size + '바이트');
})().catch(function (e) { console.error(e); process.exit(1); });
