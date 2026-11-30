#!/usr/bin/env node
/* U2-a(난수와 표 읽기)의 기준 결과 파일을 만든다. HTML 빌드의 코드를 그대로 node로 돌린다.

   쓰는 법 (저장소 맨 위에서):
     node Tools/golden/make_u2a.js "<HTML 빌드의 Build 폴더>"
     예: node Tools/golden/make_u2a.js "$HOME/Documents/Pachinko Dungeon/Build"

   만드는 것 (Assets/_Project/Tests/Golden/):
     u2a_rng.json     난수: Build/tools/sim_dungeon.js의 makeRand(= test_rules.js의 lcg)가 씨앗마다 낸 수열(× 2^32, 곧 상태),
                      JS의 seed >>> 0, String(수)
     u2a_tables.json  표: Build/tools/build_data.js의 loadTables()가 읽은 표마다 파일의 SHA-256, 값의 지문(PD.Data.TableFingerprint와 같은 법)

   표를 바꿨으면: Build/data/*.json을 Assets/_Project/Data/에 그대로 복사하고 이 스크립트를 다시 돌린 뒤 Tools/dotnet/test.sh. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'tools', 'sim_dungeon.js'))) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (tools/sim_dungeon.js가 있는 곳).');
  process.exit(1);
}
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
fs.mkdirSync(outDir, { recursive: true });

function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function bitsHex(x) { const b = Buffer.alloc(8); b.writeDoubleBE(x); return b.toString('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }

/* ───── 난수 ───── */

const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
// test_rules.js는 부르면 테스트가 돌아서, lcg 함수의 글만 꺼내 같은 수열인지 본다
const trText = fs.readFileSync(path.join(build, 'tools', 'test_rules.js'), 'utf8');
const lcgSrc = trText.match(/function lcg\(seed\) \{[^\n]*\}/);
if (!lcgSrc) { console.error('test_rules.js에서 lcg를 찾지 못했다'); process.exit(1); }
const lcg = new Function(lcgSrc[0] + '\nreturn lcg;')();

const SEEDS = [0, 1, 2, 7, 42, 99, 12345, 2147483647, 2147483648, 4294967295, 4294967296, 4294967301,
  -1, -2147483648, -12345.9, 3.7, 0.5, 1e10, 1795804646882, 9007199254740991];
const N_LIST = 256, N_LONG = 10000;

const seeds = SEEDS.map(function (seed) {
  const a = makeRand(seed), b = lcg(seed), first = [];
  let sum = 0, at = 0;
  for (let i = 0; i < N_LONG; i++) {
    const x = a(), y = b();
    if (x !== y) { console.error('makeRand와 lcg가 다르다: 씨앗 ' + seed + ', ' + i + '번째'); process.exit(1); }
    if (i < N_LIST) first.push(x * 4294967296);   // 수 = 상태 / 2^32라 상태(정수)로 적는다. 어느 런타임에서 읽어도 정확하다
    sum += x; at = x;
  }
  return { seed: seed, seedBits: bitsHex(seed), state0: seed >>> 0, int32: seed | 0, firstStates: first, last: at, lastBits: bitsHex(at), sum: sum, sumBits: bitsHex(sum) };
});

/* ───── String(수) ───── */

const nums = [];
function addNum(x) { nums.push([bitsHex(x), String(x)]); }
[0, -0, NaN, Infinity, -Infinity, 1, -1, 2, 10, 100, 1000, 123, 0.5, -0.5, 1.5, 0.1, 0.2, 0.1 + 0.2, 0.3, 1 / 3, 2 / 3, 10 / 3,
  4.35, 0.07, 1.005, 100.0001, 123.456, Math.PI, Math.E, Math.SQRT2, 1e15, 1e16, 1e17, 1e20, 1e21, 1.5e21, 123e18, 123456789012345680000,
  9007199254740991, 9007199254740992, 9007199254740993, 4294967295, 4294967296, 1e-6, 1e-7, 1.5e-7, 0.000001234, 0.0000001234,
  5e-324, 1e-323, 2.2250738585072014e-308, 2.225073858507201e-308, 1.7976931348623157e308, 8.98846567431158e307,
  Math.pow(2, 52), Math.pow(2, 53), Math.pow(2, -1022), Math.pow(2, 1023), Math.pow(2, -1074) * 3, 1e300, 1e-300,
  0.645, 0.71, 1.45, 12070 * 0.25, 192 * 0.04, 11480 * 0.08, 64.5, 0.00001, 0.000001, 1e-5, 33.33, 99.99, 1 - 1e-16
].forEach(addNum);
{ const r = makeRand(12345); for (let i = 0; i < 64; i++) { const x = r(); addNum(x); addNum(x * 100); addNum(Math.floor(x * 1e6) / 1e4); } }
{ // 아무 비트나: 두 uint32로 64비트를 만들어 유한한 수만
  const r = makeRand(777), dv = new DataView(new ArrayBuffer(8));
  let made = 0;
  while (made < 3000) {
    dv.setUint32(0, Math.floor(r() * 4294967296)); dv.setUint32(4, Math.floor(r() * 4294967296));
    const x = dv.getFloat64(0);
    if (!isFinite(x)) continue;
    addNum(x); made++;
  }
}
{ // 짧은 소수 (표에 흔한 모양)
  const r = makeRand(31337);
  for (let i = 0; i < 1000; i++) addNum(Math.round(r() * 1e7) / Math.pow(10, 1 + (i % 7)));
}

const rngOut = {
  note: 'Tools/golden/make_u2a.js가 HTML 빌드의 코드로 만든 기준 결과. 손으로 고치지 않는다.',
  made: new Date().toISOString(),
  source: [srcInfo('tools/sim_dungeon.js'), srcInfo('tools/test_rules.js')],
  algorithm: 's = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296',
  nList: N_LIST, nLong: N_LONG,
  seeds: seeds,
  numToString: nums
};

/* ───── 표 ───── */

function canon(v, out) {
  if (v === null) out.push('n');
  else if (v === true) out.push('t');
  else if (v === false) out.push('f');
  else if (typeof v === 'number') out.push('d' + bitsHex(v));
  else if (typeof v === 'string') out.push('s' + v.length + ':' + v);
  else if (Array.isArray(v)) { out.push('['); for (const x of v) canon(x, out); out.push(']'); }
  else if (typeof v === 'object') {
    out.push('{');
    for (const k of Object.keys(v).sort()) { if (v[k] === undefined) continue; out.push('s' + k.length + ':' + k); canon(v[k], out); }   // JSON처럼 undefined는 없는 것
    out.push('}');
  } else throw new Error('표에 올 수 없는 값: ' + typeof v);
}
function fingerprint(v) { const out = []; canon(v, out); return sha256(Buffer.from(out.join(''), 'utf8')); }
function leaves(v) {
  if (v === null || typeof v !== 'object') return 1;
  let n = 0; for (const k in v) n += leaves(v[k]); return n;
}

const loadTables = require(path.join(build, 'tools', 'build_data.js')).loadTables;
const tables = loadTables();
const names = Object.keys(tables).sort();
const tableOut = names.map(function (name) {
  const t = tables[name];
  const raw = fs.readFileSync(path.join(build, 'data', name + '.json'));
  return {
    name: name,
    fileSha256: sha256(raw),
    fingerprint: fingerprint(t),
    kind: Array.isArray(t) ? 'array' : typeof t,
    keys: (t && typeof t === 'object' && !Array.isArray(t)) ? Object.keys(t).sort() : [],
    rows: (t && Array.isArray(t.rows)) ? t.rows.length : -1,
    cols: (t && Array.isArray(t.cols)) ? t.cols.length : -1,
    leaves: leaves(t)
  };
});

/* rules.js의 byKey, rowObj를 글에서 꺼내 그대로 돌린다 */
const rulesText = fs.readFileSync(path.join(build, 'js', 'rules.js'), 'utf8');
function pick(name) {
  const m = rulesText.match(new RegExp('function ' + name + '\\([^)]*\\) \\{[^\\n]*\\}'));
  if (!m) { console.error('rules.js에서 ' + name + '를 찾지 못했다'); process.exit(1); }
  return new Function(m[0] + '\nreturn ' + name + ';')();
}
const byKey = pick('byKey'), rowObj = pick('rowObj');
// rules.js가 byKey를 부르는 표와 열 (createDb 등)
const BY_KEY = [['char', 'rows', 'id'], ['char_add', 'rows', 'id'], ['char_slot', 'rows', 'slot'], ['grade', 'rows', 'grade'], ['role', 'rows', 'id'],
  ['enh', 'rows', 'enh'], ['xticket', 'rows', 'grade'], ['cfg_skill', 'rows', 'grade'], ['mon_slot', 'rows', 'id'], ['room_template', 'rows', 'id'],
  ['theme', 'rows', 'id'], ['spr_char', 'rows', 'id'], ['spr_mon', 'rows', 'id'], ['spr_mon', 'species', 'id'], ['equip', 'rows', 'id'],
  ['equip_sell', 'rows', 'grade'], ['spr_mon_codex16', 'species', 'id'], ['spr_mon_codex16', 'variants', 'id']];
const byKeyOut = BY_KEY.map(function (x) {
  const m = byKey(tables[x[0]][x[1]] || [], x[2]);
  return { table: x[0], field: x[1], key: x[2], keys: Object.keys(m).sort(), fingerprint: fingerprint(m) };
});
const rowObjOut = names.filter(function (n) { return Array.isArray(tables[n].cols) && Array.isArray(tables[n].rows); }).map(function (n) {
  const t = tables[n];
  return { table: n, rows: t.rows.length, fingerprint: fingerprint(t.rows.map(function (r) { return rowObj(t.cols, r); })) };
});

const tablesOut = {
  note: 'Tools/golden/make_u2a.js가 HTML 빌드의 loadTables()로 만든 기준 결과. 손으로 고치지 않는다.',
  made: new Date().toISOString(),
  source: [srcInfo('tools/build_data.js'), srcInfo('js/rules.js')],
  fingerprint: 'PD canonical v1 (PD.Data.TableFingerprint)',
  count: names.length,
  tables: tableOut,
  byKey: byKeyOut,
  rowObj: rowObjOut
};

/* 한 줄에 하나씩 쓴다 (git diff를 읽기 쉽게) */
function writeLines(file, obj, listKeys) {
  const parts = [];
  for (const k of Object.keys(obj)) {
    if (listKeys.indexOf(k) >= 0) parts.push(JSON.stringify(k) + ': [\n' + obj[k].map(function (x) { return '  ' + JSON.stringify(x); }).join(',\n') + '\n]');
    else parts.push(JSON.stringify(k) + ': ' + JSON.stringify(obj[k]));
  }
  fs.writeFileSync(file, '{\n' + parts.join(',\n') + '\n}\n');
}
writeLines(path.join(outDir, 'u2a_rng.json'), rngOut, ['seeds', 'numToString']);
writeLines(path.join(outDir, 'u2a_tables.json'), tablesOut, ['tables', 'byKey', 'rowObj']);
console.log('u2a_rng.json: 씨앗 ' + seeds.length + '개 × ' + N_LIST + '개 (+ ' + N_LONG + '번째와 합), String(수) ' + nums.length + '개');
console.log('u2a_tables.json: 표 ' + names.length + '개, byKey ' + byKeyOut.length + '개, rowObj ' + rowObjOut.length + '개');
