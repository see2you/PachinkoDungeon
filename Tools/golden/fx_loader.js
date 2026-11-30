/* HTML 빌드의 이펙트(js/fx.js)와 캐릭터 그림의 빛(js/art.js + js/art/kit.js와 그것이 쓰는 rig.js, body.js, gear.js)을 node에서 부른다 (make_u4d2.js, make_u4d3.js가 쓴다).
   fx.js는 글을 세 곳만 바꿔 새 상자(vm)에서 돌린다:
     Math.random → __fxRandom (화면만 쓰는 난수를 따로 둔다. 유니티도 따로 둔다)
     glow()의 drawImage(glowSpr(c), …) → drawImage(__spr('glow:r,g,b'), …)
     drawMotif()의 drawImage(motifSprite(id, th), …) → drawImage(__spr('motif:id:deep;mid;hot;core'), …)
   (미리 그려 두는 그림을 이름으로 적으려고. 그림 자체는 SPRITE_SRC의 함수로 Chromium에서 다시 만든다) */
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');

function fail(msg) { console.error(msg); process.exit(1); }
function replaceOnce(src, from, to) { const n = src.split(from).length - 1; if (n !== 1) fail('fx.js에서 바꿀 곳이 ' + n + '개: ' + from); return src.replace(from, to); }

function fxSource(build) {
  let src = fs.readFileSync(path.join(build, 'js', 'fx.js'), 'utf8');
  src = replaceOnce(src, 'ctx.drawImage(glowSpr(c), ', "ctx.drawImage(__spr('glow:' + c[0] + ',' + c[1] + ',' + c[2]), ");
  src = replaceOnce(src, 'ctx.drawImage(motifSprite(id, th), ', "ctx.drawImage(__spr('motif:' + id + ':' + th.deep.join(',') + ';' + th.mid.join(',') + ';' + th.hot.join(',') + ';' + th.core.join(',')), ");
  src = src.replace(/Math\.random/g, '__fxRandom');
  return src;
}

/* 새 fx.js 하나 (판마다 시계와 상태가 따로). tables: data/의 표 전부. random: 연출의 난수 */
function loadFx(build, tables, random) {
  const box = { __fxRandom: random, __spr: function (name) { return { toString: function () { return name; } }; }, Math: Math, console: console,
    Path2D: function (d) { this.d = d; this.toString = function () { return 'path2d:' + d; }; } };   // 모듈을 부를 때 만드는 길 (컷인에는 쓰지 않는다)
  box.window = box;
  vm.runInNewContext(fxSource(build), box, { filename: 'fx.js' });
  box.PD_Fx.init(tables, false);
  return box.PD_Fx;
}

/* 캐릭터 그림의 빛 (art.js의 light, kit.js의 Kit.light). draw는 쓰지 않는다 (그림 데이터 cast_img.js는 부르지 않는다) */
function loadArt(build) {
  const box = { Math: Math, console: console };
  box.window = box;
  for (const f of ['art/rig.js', 'art/body.js', 'art/gear.js', 'art/kit.js', 'art.js']) vm.runInNewContext(fs.readFileSync(path.join(build, 'js', f), 'utf8'), box, { filename: f });
  if (!box.PD_Art || !box.Kit) fail('art.js나 kit.js를 부르지 못했다');
  return box.PD_Art;
}

/* Chromium에서 그림을 다시 만들 함수의 글 (fx.js의 rgba, glowSpr, SKILL_MOTIF, motifSprite 그대로) */
function spriteSource(build) {
  const src = fs.readFileSync(path.join(build, 'js', 'fx.js'), 'utf8');
  function cut(head) {
    const a = src.indexOf(head); if (a < 0) fail('fx.js에 없다: ' + head);
    let i = src.indexOf('{', a), depth = 0;
    for (; i < src.length; i++) { const c = src[i]; if (c === '{') depth++; else if (c === '}') { depth--; if (depth === 0) break; } }
    let end = i + 1; if (src[end] === ';') end++;
    return src.slice(a, end) + '\n';
  }
  return cut('  function rgba(c, a)') + '  const _glow = {}, _pil = {};\n' + cut('  function glowSpr(c)') + cut('  const SKILL_MOTIF = {') + '  const motifSprites = new Map();\n' + cut('  function motifSprite(id, th)');
}

module.exports = { loadFx: loadFx, loadArt: loadArt, spriteSource: spriteSource, fxSource: fxSource };
