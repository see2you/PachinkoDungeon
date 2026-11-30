#!/usr/bin/env node
/* U4-a(켜기와 장면의 틀)의 기준 결과 파일을 만든다. HTML 빌드의 js/rules.js를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서. make_u3a.js를 먼저 돌려 u3a_save.json이 있어야 한다):
     node Tools/golden/make_u4a.js "<HTML 빌드의 Build 폴더>"

   만드는 것:
   Assets/_Project/Tests/Golden/u4a_fmt.json   수의 표기 (rules.js의 fmtNum)
     cases  [수의 IEEE 비트(16자리 16진), fmtNum(수)]. 경계(10만, 만·억·조·경·해·자, 100배, 10배)와 그 바로 위아래, 소수, 음수, -0, NaN, 무한, 2^53 넘는 수, 무작위
   Assets/_Project/Tests/Golden/u4a_boot.json  켤 때 (game.js의 앞머리와 start())
     boot   저장 글 하나마다 game.js가 켤 때 하는 일:
              save = readSave() || Rules.newSave(DB)      (readSave: try { Rules.loadSave(DB, localStorage.getItem(KEY)) } catch → storageOk = false, null)
              if (!storageOk || !localStorage.getItem(KEY)) flushSave()
            저장 글은 u3a_save.json의 v0(게임의 표) 판의 글 전부 (null = 저장이 없음). 적는 것:
              u3a    u3a_save.json의 cases 번호 (글은 거기서 되살린다)
              seed   Math.random 대신 쓰는 makeRand의 씨앗
              loaded loadSave가 저장을 돌려주었는가 (아니면 새 저장)
              flush  켜자마자 쓰는가
              draws  Math.random을 부른 수 (loadSave + newSave)
              sha    JSON.stringify(save)의 SHA-256
            Content.norm·touch(지속 콘텐츠, js/content.js)는 U5라서 넣지 않았다. 켠 뒤의 저장은 그 앞의 것이다.
     fatal  표에 틀린 곳이 있는 판: 게임을 열지 않고 Rules.validate(DB)의 글을 보인다 (game.js 10 ~ 15줄). 바꾼 표의 JSON 글(over)과 글(errors)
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

/* game.js가 이 기준 결과가 옮긴 줄을 그대로 갖고 있는지 본다 (HTML이 바뀌면 여기서 멈춘다) */
const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8');
for (const line of [
  'const tableErrors = Rules.validate(DB);',
  'if (tableErrors.length) {',
  "document.body.innerHTML = '<div class=\"fatal\"><h1>표에 틀린 곳이 있습니다</h1><ul>' +",
  'try { return Rules.loadSave(DB, window.localStorage.getItem(Rules.SAVE_KEY)); } catch (e) { storageOk = false; return null; }',
  'save = readSave() || Rules.newSave(DB);',
  'if (!storageOk || !window.localStorage.getItem(Rules.SAVE_KEY)) flushSave();',
  'if (saveDirty && now - lastSaveAt > 1000) flushSave();',
  "window.addEventListener('pagehide', function () { if (saveDirty) flushSave(); });",
  "document.addEventListener('visibilitychange', function () { if (document.hidden && saveDirty) flushSave(); });",
]) if (gameJs.indexOf(line) < 0) { console.error('game.js에 이 줄이 없다 (HTML이 바뀌었다. 옮긴 것을 다시 본다): ' + line); process.exit(1); }

/* ───── 수의 표기 ───── */

const buf = new ArrayBuffer(8), f64 = new Float64Array(buf), u32 = new Uint32Array(buf);
function bits(x) { f64[0] = x; return ('00000000' + u32[1].toString(16)).slice(-8) + ('00000000' + u32[0].toString(16)).slice(-8); }
function fromBits(hi, lo) { u32[1] = hi >>> 0; u32[0] = lo >>> 0; return f64[0]; }
function next(x, d) {   // x 바로 옆의 double (d = +1 위, -1 아래). 0과 무한은 쓰지 않는다
  f64[0] = x; let hi = u32[1], lo = u32[0];
  if ((x > 0) === (d > 0)) { lo = (lo + 1) >>> 0; if (lo === 0) hi = (hi + 1) >>> 0; } else { if (lo === 0) hi = (hi - 1) >>> 0; lo = (lo - 1) >>> 0; }
  return fromBits(hi, lo);
}

const nums = [];
const add = function (x) { nums.push(x); };
[0, -0, NaN, Infinity, -Infinity, 1, -1, 0.5, -0.5, 0.999999999, 0.9999999989, 0.99999999899, 0.9999999991, 1e-9, 1 - 1e-9, 1.5, 7, 12, 123, 999, 1000, 1001, 9999, 10000, 12345,
  99999, 99999.4, 99999.999999998, 99999.999999999, 99999.9999999995, 100000, 100001, 123456, 999999, 1e6, 1234567, 9999999, 1e7, 12345678, 99999999, 99999999.9999999,
  1e8, 100000001, 123456789, 999999999, 1e9, 1e10, 99e10, 999999999999, 1e12, 1234567890123, 99e12, 1e15, 1e16, 2 ** 53, 2 ** 53 + 2, 9.999e17, 1e18, 1e20, 123456789012345680000,
  1e21, 2 ** 70, 99e22, 1e24, 1.2345678901234567e25, 1e26, 1e27, 1e30, 1e100, 1e276, 1e300, Number.MAX_VALUE, Number.MIN_VALUE, -123456, -1e8, -99999.5, -1e30,
  10965, 11480, 12070, 20538380, 6919765, 597, 1574].forEach(add);
for (const u of [1e4, 1e5, 1e8, 1e12, 1e16, 1e20, 1e24]) {
  for (const k of [1, 2, 9.99, 10, 10.01, 99, 99.99, 99.999, 100, 100.01, 999, 1000, 1234, 9999, 9999.99]) {
    const x = u * k;
    add(x); add(next(x, 1)); add(next(x, -1)); add(-x);
  }
}
const rr = makeRand(4242);
for (let i = 0; i < 1500; i++) {
  const e = rr() * 32, m = rr();
  add(Math.pow(10, e) * (0.5 + m));                    // 0 ~ 1e32 고르게 (자릿수로)
  add(Math.floor(Math.pow(10, rr() * 12)));            // 정수
  if (i % 5 === 0) add(-Math.pow(10, rr() * 20));
}
const fmt = { note: 'Tools/golden/make_u4a.js가 HTML 빌드의 js/rules.js(fmtNum)를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.', node: process.version,
  icu: process.versions.icu, src: [srcInfo('js/rules.js')], cases: [] };
const seenBits = {};
for (const x of nums) { const b = bits(x); if (seenBits[b]) continue; seenBits[b] = 1; fmt.cases.push([b, R.fmtNum(x)]); }

/* ───── 켤 때 ───── */

function patchBack(a, p, from) { return a.slice(0, p[from]) + p[from + 2] + a.slice(a.length - p[from + 1]); }
const u3a = JSON.parse(fs.readFileSync(path.join(outDir, 'u3a_save.json'), 'utf8'));
if (sha256(fs.readFileSync(path.join(build, 'js', 'rules.js'))) !== u3a.src[0].sha256) { console.error('u3a_save.json이 다른 rules.js로 만들어졌다. make_u3a.js를 먼저 돌린다.'); process.exit(1); }
const db = R.createDb(JSON.parse(JSON.stringify(loadTables())));
if (R.validate(db).length) { console.error('게임의 표에 틀린 곳이 있다'); process.exit(1); }

function htmlBoot(raw, seed) {
  let draws = 0;
  const r = makeRand(seed);
  Math.random = function () { draws++; return r(); };
  let storageOk = true, save;
  try { save = R.loadSave(db, raw); } catch (e) { storageOk = false; save = null; }   // readSave()
  const loaded = !!save;
  if (!save) save = R.newSave(db);                                                    // readSave() || Rules.newSave(DB)
  const flush = !storageOk || !raw;                                                   // !storageOk || !localStorage.getItem(KEY)
  return { loaded: loaded ? 1 : 0, flush: flush ? 1 : 0, storageOk: storageOk, draws: draws, json: JSON.stringify(save) };
}

const saveRandom = Math.random;
const boot = { note: 'Tools/golden/make_u4a.js가 HTML 빌드의 js/rules.js와 game.js의 켤 때 차례를 node로 돌려 만든 기준 결과. 손으로 고치지 않는다.', node: process.version,
  src: [srcInfo('js/rules.js'), srcInfo('js/game.js'), srcInfo('tools/sim_dungeon.js'), srcInfo('tools/build_data.js')], boot: [], fatal: [] };
let seed = 7000;
u3a.cases.forEach(function (c, i) {
  if (c.t !== 'v0') return;
  const raw = c.raw === null ? null : patchBack(u3a.bases[c.rawP[0]], c.rawP, 1);
  const o = htmlBoot(raw, seed);
  if (!o.storageOk) throw new Error('loadSave가 멈춘 저장 (C#과 견줄 수 없다): ' + i);
  boot.boot.push({ u3a: i, seed: seed, loaded: o.loaded, flush: o.flush, draws: o.draws, sha: sha256(Buffer.from(o.json, 'utf8')) });
  seed++;
});
Math.random = saveRandom;

/* 표에 틀린 곳이 있는 판 (갈래를 지나가게 하려는 시험 값이고 게임의 값이 아니다) */
function fatalCase(label, change) {
  const t = JSON.parse(JSON.stringify(loadTables())), changed = [];
  change(t, function (name) { if (changed.indexOf(name) < 0) changed.push(name); });
  const errors = R.validate(R.createDb(JSON.parse(JSON.stringify(t))));
  if (!errors.length) throw new Error('틀린 곳이 나오지 않았다: ' + label);
  const over = {};
  for (const name of changed) over[name] = JSON.stringify(t[name]);
  boot.fatal.push({ label: label, over: over, errors: errors });
}
fatalCase('뽑기 확률의 합이 101', function (t, mark) { t.rate_gacha_main.rows[0].rate_pct += 1; mark('rate_gacha_main'); });
fatalCase('시작 캐릭터 둘, 체력 0', function (t, mark) { t.char.rows[1].start = 1; t.char.rows[0].hp = 0; mark('char'); });
fatalCase('덱 최대 0', function (t, mark) { t.deck.value.max_cnt = 0; mark('deck'); });

fs.writeFileSync(path.join(outDir, 'u4a_fmt.json'), JSON.stringify(fmt) + '\n');
fs.writeFileSync(path.join(outDir, 'u4a_boot.json'), JSON.stringify(boot) + '\n');
const nl = boot.boot.filter(function (b) { return b.loaded; }).length, nf = boot.boot.filter(function (b) { return b.flush; }).length;
console.log('u4a_fmt.json: 수 ' + fmt.cases.length + '개 (ICU ' + process.versions.icu + ')');
console.log('u4a_boot.json: 저장 글 ' + boot.boot.length + '개 (읽힘 ' + nl + ', 새 저장 ' + (boot.boot.length - nl) + ', 바로 씀 ' + nf + '), 틀린 표 ' + boot.fatal.length + '판 (글 ' +
  boot.fatal.reduce(function (a, f) { return a + f.errors.length; }, 0) + '줄)');
