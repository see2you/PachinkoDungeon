#!/usr/bin/env node
/* 앱에 든 표의 목록(Assets/_Project/Config/tables_manifest.json)을 만든다. 표(Assets/_Project/Data/*.json)를 바꾸면 다시 돌린다.
   원격에 올릴 묶음의 목록도 같은 방법으로 만든다 (그 묶음의 표 폴더를 주고, 묶음 판 번호를 올린다).

   쓰는 법 (저장소 맨 위에서):
     node Tools/tables/make_manifest.js                         앱의 표, 묶음 판 번호와 min_app은 지금 목록의 것 그대로
     node Tools/tables/make_manifest.js --bundle 2 --min-app 1.0
     node Tools/tables/make_manifest.js --data <표 폴더> --out <목록 파일> --bundle 3

   지문은 PD.Data.TableFingerprint와 같다 (Tools/golden/make_u2a.js의 canon): 값 전체를 한 가지 글로 펴서 SHA-256.
   EditMode 테스트 U3bTableTests.BundledManifestMatchesData가 C#으로 다시 내서 이 파일과 한 글자도 같은지 본다. */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const repo = path.join(__dirname, '..', '..');
const args = process.argv.slice(2);
const opt = function (name, def) { const i = args.indexOf(name); return i >= 0 ? args[i + 1] : def; };
const dataDir = path.resolve(opt('--data', path.join(repo, 'Assets', '_Project', 'Data')));
const outFile = path.resolve(opt('--out', path.join(repo, 'Assets', '_Project', 'Config', 'tables_manifest.json')));
let old = null;
try { old = JSON.parse(fs.readFileSync(outFile, 'utf8')); } catch (e) { old = null; }
const bundle = Number(opt('--bundle', old ? old.bundle : 1));
const minApp = String(opt('--min-app', old ? old.min_app : '1.0'));
if (!(bundle >= 0) || bundle !== Math.floor(bundle)) { console.error('--bundle은 0 이상의 정수'); process.exit(1); }
if (!/^\d{1,9}(\.\d{1,9}){0,3}$/.test(minApp)) { console.error('--min-app은 1.0 같은 판'); process.exit(1); }

function bitsHex(x) { const b = Buffer.alloc(8); b.writeDoubleBE(x); return b.toString('hex'); }
function canon(v, out) {
  if (v === null) out.push('n');
  else if (v === true) out.push('t');
  else if (v === false) out.push('f');
  else if (typeof v === 'number') out.push('d' + bitsHex(v));
  else if (typeof v === 'string') out.push('s' + v.length + ':' + v);
  else if (Array.isArray(v)) { out.push('['); for (const x of v) canon(x, out); out.push(']'); }
  else if (typeof v === 'object') {
    out.push('{');
    for (const k of Object.keys(v).sort()) { if (v[k] === undefined) continue; out.push('s' + k.length + ':' + k); canon(v[k], out); }
    out.push('}');
  } else throw new Error('표에 올 수 없는 값: ' + typeof v);
}
function fingerprint(v) { const out = []; canon(v, out); return crypto.createHash('sha256').update(Buffer.from(out.join(''), 'utf8')).digest('hex'); }

const names = fs.readdirSync(dataDir).filter(function (f) { return f.endsWith('.json'); }).map(function (f) { return f.slice(0, -5); }).sort();
const parts = [];
for (const n of names) {
  if (!/^[a-z0-9_]{1,64}$/.test(n)) { console.error('목록에 쓸 수 없는 표 이름: ' + n); process.exit(1); }
  parts.push(JSON.stringify(n) + ':' + JSON.stringify(fingerprint(JSON.parse(fs.readFileSync(path.join(dataDir, n + '.json'), 'utf8')))));
}
const text = '{"format":1,"bundle":' + bundle + ',"min_app":' + JSON.stringify(minApp) + ',"tables":{' + parts.join(',') + '}}';
fs.mkdirSync(path.dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, text);
console.log(path.relative(repo, outFile) + ': 표 ' + names.length + '개, 묶음 ' + bundle + ', min_app ' + minApp);
