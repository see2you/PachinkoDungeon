#!/usr/bin/env node
/* 글을 수로 바꾸기(JS의 Number(글)와 JSON.parse의 수)의 기준 결과를 만든다. HTML 빌드는 필요 없다 (node만).

   쓰는 법 (저장소 맨 위에서):  node Tools/golden/make_u2a_num.js
   만드는 것: Assets/_Project/Tests/Golden/u2a_num.json
     cases  [글, Number(글)의 64비트(16진수), JSON.parse(글)의 64비트(JSON의 수가 아니면 "")]
   왜: 유니티의 Mono·IL2CPP에서 double.Parse(Json.NET이 부른다)가 정확히 반올림하지 않아 표의 소수 14개가 마지막 비트 하나 다르게 읽혔다
       (2026-11-30). C#은 PD.Core.JsNum.Parse와 PD.Data.TableJson으로 이 값들과 같아야 한다.
   어려운 것: 표에서 틀렸던 수, 17자리, 반올림의 한가운데(반이면 짝수 쪽)와 그 바로 위아래, 가장 작은 수·가장 큰 수 근처, 지수 표기,
             아주 긴 자릿수, 큰 정수, JS Number()만 받는 글(빈칸, 0x, Infinity 등). 그리고 씨앗이 있는 난수로 만든 것. */
'use strict';
const fs = require('fs');
const path = require('path');
const outFile = path.join(__dirname, '..', '..', 'Assets', '_Project', 'Tests', 'Golden', 'u2a_num.json');

function hex(x) { const d = new DataView(new ArrayBuffer(8)); d.setFloat64(0, x); return d.getUint32(0).toString(16).padStart(8, '0') + d.getUint32(4).toString(16).padStart(8, '0'); }
function bitsOf(x) { const d = new DataView(new ArrayBuffer(8)); d.setFloat64(0, x); return d.getBigUint64(0); }
function fromBits(b) { const d = new DataView(new ArrayBuffer(8)); d.setBigUint64(0, b); return d.getFloat64(0); }
function lcg(seed) { let s = seed >>> 0; return function () { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; }; }

// 양의 유한 double x와 그다음 double의 정확한 한가운데를 십진수 글로 (BigInt로 정확하게)
function midpoint(x) {
  const b = bitsOf(x), e = Number((b >> 52n) & 0x7ffn), f = b & 0xfffffffffffffn;
  const m = e === 0 ? f : f | (1n << 52n), E = e === 0 ? -1074 : e - 1075;   // x = m × 2^E
  const mm = 2n * m + 1n, EE = E - 1;                                            // 한가운데 = mm × 2^EE
  if (EE >= 0) return (mm << BigInt(EE)).toString();
  const digits = (mm * 5n ** BigInt(-EE)).toString();                            // mm × 5^-EE × 10^EE
  return digits + 'e' + EE;
}

const hard = [
  // 유니티(Mono)에서 틀렸던 표의 수 (stage, dgn_gold, dgn_equip)
  '10230090.3343781', '14.8441343181673', '454893.614828316', '48157313.58640166', '4995536.47347887', '5084.805726795184', '513.991611416485',
  '674611.555887044', '86576.3554271424', '3.9354796081739862', '2.54599844036756',
  '0.1', '0.2', '0.3', '0.7', '1.1', '1.5', '1.9', '2.25', '1.37', '1e23', '8.589973e9', '9.999999999999999e22', '123456789012345680000',
  '2.2250738585072011e-308', '2.2250738585072012e-308', '2.2250738585072014e-308', '2.225073858507201e-308', '2.2250738585072009e-308',
  '4.9406564584124654e-324', '5e-324', '4.94e-324', '3e-324', '2.4703282292062328e-324', '2.4703282292062327e-324', '2e-324', '1e-323', '1e-400', '-1e-400',
  '1.7976931348623157e308', '1.7976931348623158e308', '1.7976931348623159e308', '1.797693134862315807937289714053e308', '1e308', '1e309', '1e400', '-1e400',
  '9007199254740992', '9007199254740993', '9007199254740995', '9007199254740993.0000000001', '18014398509481985', '18014398509481987', '-9007199254740993',
  '1.00000000000000011102230246251565404236316680908203125', '1.00000000000000011102230246251565404236316680908203126', '1.00000000000000011102230246251565404236316680908203124',
  '1.00000000000000033306690738754696212708950042724609375', '0.99999999999999994448884876874217297882', '0.999999999999999944488848768742172978818416595458984375',
  '123456789012345678901234567890', '12345678901234567890123', '1000000000000000000', '9223372036854775807', '9223372036854775808', '-9223372036854775808', '-9223372036854775809',
  '999999999999999999', '-999999999999999999', '0', '-0', '0.0', '-0.0', '0e999999999', '0e-999999999', '1e-2147483649', '1e2147483648', '1e1000000000000',
  '0.000000000000000000000000000000000000000000001e45', '100000000000000000000000000000000000000000e-30', '1E+2', '1e-0', '1E-7', '1e21', '1e-7', '123e-20', '-2.5e-3',
  '0.' + '1234567890'.repeat(80), '1' + '0'.repeat(400) + 'e-400', '0.' + '0'.repeat(330) + '1e330', '7.' + '9'.repeat(60) + 'e-2',
  // JS Number(글)만 받는 것 (JSON의 수가 아니다)
  '', ' ', '  12  ', '\t\n 3.5 \u00a0', '\u2028 7 \u2029', '\ufeff8', '\u3000 9', '+5', '-.5e1', '.5', '1.', '.', '1e', '1e+', 'e5', 'abc', '1a', '1 2', '--1', '+-1', '+',
  'Infinity', '-Infinity', '+Infinity', 'infinity', 'INFINITY', 'NaN', '0x1F', '0X1f', '0b101', '0B11', '0o17', '0O7', '0x', '0b2', '0o8', '-0x10', '+0x10', '0x1fffffffffffff1',
  '0x' + 'f'.repeat(300), '00012', '-00.5', '1_000', '1,5', '\u0661\u0662'
];

const r = lcg(20261130);
const rnd = [];
for (let i = 0; i < 400; i++) {
  // 유한한 double 아무거나 (비트를 고르게)
  let x;
  do { x = fromBits((BigInt(Math.floor(r() * 4294967296)) << 32n) | BigInt(Math.floor(r() * 4294967296))); } while (!isFinite(x));
  x = Math.abs(x);
  rnd.push(String(x), x.toPrecision(17), x.toExponential(19));
  if (x > 0 && x < 1.7976931348623157e308) {
    const mid = midpoint(x);
    rnd.push(mid);                                          // 한가운데: 짝수 쪽
    const k = mid.indexOf('e'), body = k < 0 ? mid : mid.slice(0, k), tail = k < 0 ? '' : mid.slice(k);
    rnd.push(body + '0000001' + tail.replace(/e(-?\d+)/, function (_, n) { return 'e' + (Number(n) - 7); }));   // 한가운데 바로 위
    const low = body.replace(/(\d)$/, function (d) { return String(Number(d) - 1); }) + '9999999';            // 한가운데 바로 아래 (끝자리 하나 내리고 9를 붙임)
    rnd.push(low + tail.replace(/e(-?\d+)/, function (_, n) { return 'e' + (Number(n) - 7); }));
  }
}
for (let i = 0; i < 1500; i++) {
  // 자릿수 1 ~ 40, 지수 -340 ~ 320의 십진수
  const nd = 1 + Math.floor(r() * 40);
  let d = String(1 + Math.floor(r() * 9));
  for (let k = 1; k < nd; k++) d += String(Math.floor(r() * 10));
  const e = Math.floor(r() * 660) - 340, point = Math.floor(r() * (nd + 1));
  const s = (r() < 0.3 ? '-' : '') + (point === 0 ? '0' : d.slice(0, point)) + (point < nd ? '.' + d.slice(point) : '') + (r() < 0.5 ? 'e' + (e - (nd - point)) : 'E' + (e >= 0 ? '+' : '') + e);
  rnd.push(s);
}
for (let i = 0; i < 600; i++) rnd.push(String(Math.floor(r() * 1e6) / 1000), (r() * 100000).toFixed(Math.floor(r() * 16)), String(r() * Math.pow(10, Math.floor(r() * 40) - 20)));

const jsonNum = /^-?(0|[1-9]\d*)(\.\d+)?([eE][+-]?\d+)?$/;
const cases = hard.concat(rnd).map(function (s) { return [s, hex(Number(s)), jsonNum.test(s) ? hex(JSON.parse(s)) : '']; });
const out = { note: 'Tools/golden/make_u2a_num.js가 node ' + process.version + '로 낸 값. 손으로 고치지 않는다. [글, Number(글), JSON.parse(글) 또는 ""] (double의 64비트, 16진수)', cases: cases };
fs.writeFileSync(outFile, '{"note":' + JSON.stringify(out.note) + ',\n"cases":[\n' + cases.map(function (c) { return JSON.stringify(c); }).join(',\n') + '\n]}\n');
console.log('글 ' + cases.length + '개, 그 가운데 JSON의 수 ' + cases.filter(function (c) { return c[2]; }).length + '개');
