#!/usr/bin/env node
/* U4-f4b(장비: 캐릭터 상세의 장비 칸 → 장비 고르기, 끼우기, 벗기기, 옮겨 끼기, 장비 강화 +20(한꺼번에·하나), 인벤토리 장비 상세의 강화)의 기준 결과 파일을 만든다.
   make_u4f2.js ~ make_u4f4.js와 같은 방법이다.
   HTML 빌드(모여라_용자들_샘플.html)를 Chromium(Playwright)으로 390 × 760에 켜고, 저장 글을 넣어 둔 채
   로비 → 캐릭터 → 상세의 장비 칸, 로비 → 인벤토리 → 장비 상세의 [강화]를 씨앗 있는 난수로 골라 누르며, 누를 때마다 화면에 보이는 것을 읽는다.
   상자 열기는 Math.random을 씨앗 있는 난수(sim_dungeon.js makeRand = 유니티 Lcg)로 잠깐 바꿔 누르고, 그 씨앗을 적는다.

   쓰는 법 (저장소 맨 위에서. make_u3a.js를 먼저 돌려 u3a_save.json이 있어야 한다. node에서 require('playwright')가 되어야 한다):
     node Tools/golden/make_u4f4b.js "<HTML 빌드의 Build 폴더>"

   만드는 것: Assets/_Project/Tests/Golden/u4f4b_equip.json
     shapes  장비 아이콘의 모양 번호 (game.js eqShape를 표에 돌린 것)
     runs    판마다 { label, seed, start(켠 뒤 저장 글), steps: [{ a: 누른 것, ...인자, out: 누른 뒤 보이는 것 }], end(끝 저장 글) }
             out: (u4f4와 같다). pop에는 장비 고르기의 줄(opts)과 장비 강화 안의 버튼(enhBtns)도 읽는다. 누른 뒤 연출(#fxui)이 끝나기를 기다려 읽는다 (한 줄 알림은 누른 바로 뒤에 읽는다)
             out: phase, main(큰 버튼 글), toast(누른 뒤 뜬 한 줄), pop(열린 팝업), save(저장 글에서 cc를 null로 둔 것의 sha256 앞 16자), cc(미션의 진행 cc.ms.prog와 화면의 버튼이 세는 업적의 수: 강화 단계, 뽑은 수, 장비 강화 단계),
                  deck | chars | detail (그 화면에 보이는 것. 아래 read*)
   인트로와 로딩은 지운다 (누르지 않으므로 dailyCheck가 돌지 않는다). 지속 콘텐츠(cc)는 강화할 때 미션·업적의 수를 센다(Content.bump, achAdd):
   cc의 나머지(방치 시간, 마지막 본 때)는 화면이 켜져 있는 동안 시계를 따라 늘어 견주지 않는다. 그래서 save는 cc를 뺀 것, cc는 미션의 진행과 업적의 수다 (U5-a ContentRules). */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const build = path.resolve(process.argv[2] || '');
const samplePath = path.join(build, '모여라_용자들_샘플.html');
if (!process.argv[2] || !fs.existsSync(path.join(build, 'js', 'game.js')) || !fs.existsSync(samplePath)) {
  console.error('HTML 빌드의 Build 폴더를 주어야 한다 (js/game.js와 모여라_용자들_샘플.html이 있는 곳).');
  process.exit(1);
}
const { chromium } = require('playwright');
const repo = path.join(__dirname, '..', '..');
const outDir = path.join(repo, 'Assets', '_Project', 'Tests', 'Golden');
const R = require(path.join(build, 'js', 'rules.js'));
const makeRand = require(path.join(build, 'tools', 'sim_dungeon.js')).makeRand;
const loadTables = require(path.join(build, 'tools', 'build_data.js')).loadTables;
function sha256(buf) { return crypto.createHash('sha256').update(buf).digest('hex'); }
function srcInfo(rel) { return { file: rel, sha256: sha256(fs.readFileSync(path.join(build, rel))) }; }

/* 옮긴 줄 (game.js와 샘플 둘 다에 있어야 한다). 바뀌면 유니티 쪽(PD.Game Model의 Meta*)을 다시 본다 */
const gameJs = fs.readFileSync(path.join(build, 'js', 'game.js'), 'utf8'), sample = fs.readFileSync(samplePath, 'utf8');
const LINES = [
  "function renderDeck() {",
  "'<small class=\"pos\">' + (i + 1) + (i === 0 ? ' 맨 앞' : '') + '</small>'",
  "$('deckSub').textContent = (save.deck_manual ? '손으로 놓은 순서입니다. ' : '추천 순서입니다. ') + '오른쪽 1번 자리가 맨 앞에서 먼저 맞습니다. 자리를 끌면 순서가 바뀝니다.';",
  "return charCard(id, { pressed: inDeck, badge: inDeck ? '덱' : save.new_chars[id] ? '새로 얻음' : '' });",
  "if (r.ok) deckChanged(330); else { if (r.reason === 'last') toast('한 명은 있어야 합니다.'); renderDeck(); }",
  "if (!r.ok) { if (r.reason === 'full') toast('자리가 찼습니다. 먼저 한 명을 빼 주세요.'); return; }",
  "if (r.changed) deckChanged(660); else { renderDeck(); toast('지금 덱이 추천 편성과 같습니다.'); }",
  "'<span class=\"stat\"><span>전투력 ' + fmtS(Rules.ownedCp(DB, save, id) || Rules.charCp(DB, id, enh, Rules.accMult(DB, save))) + (opt.extra ? ' · ' + opt.extra : '') + '</span>'",
  "grade: function (a, b) { return DB.charOf[b].grade - DB.charOf[a].grade || enhOf(b) - enhOf(a) || Rules.ownedCp(DB, save, b) - Rules.ownedCp(DB, save, a); },",
  "new: function (a, b) { return (save.new_chars[b] ? 1 : 0) - (save.new_chars[a] ? 1 : 0) || CSORTS.grade(a, b); }",
  "$('charCount').textContent = '가진 캐릭터 ' + ids.length + '종';",
  "const unk = DB.chars.filter(function (c) { return c.use === 1 && c.hp > 0 && !save.chars[c.id] && pass(c.id); });",
  "const num1 = function (v) { return v >= 1000 ? fmtS(v) : String(Math.round(v * 10) / 10); };",
  "const eqx = function (v) { return v > 1 + 1e-9 ? '장비 +' + pctOf(v - 1) + '%' : ''; };",
  "$('detailDupe').textContent = isMax ? '' : '가진 중복 ' + o.dupe + '개' + (full ? ' · 중복을 다 모았습니다' : '');",
  "$('enhAll').innerHTML = '일괄 강화<small>' + (plan.steps >= 1 ? '+' + plan.to + ' · ' + icoHtml('gold') + ' ' + fmtS(plan.gold) : '되는 단계 없음') + '</small>';",
  "if (!r.changed.length) { toast('이미 가장 좋은 장비예요'); return; }",
  "toast(r.changed.map(function (p) { return PART_NAME[p]; }).join(' · ') + ' 바뀜');",
  "toast('장비 ' + cells + '칸이 바뀌었어요 · 덱 전투력 ' + fmtS(cp0) + ' → ' + fmtS(Rules.deckCp(DB, save)));",
  "else if (phase === 'detail') { label = '뒤로'; sub = detailBack === 'deck' ? '덱 편성' : '캐릭터'; }",
  "else { label = '로비'; sub = '돌아가기'; }",
  "$('drawManyTxt').textContent = (n >= 1 ? n : DB.drawMax) + '회 뽑기';",
  "$('gachaMsg').textContent = t < 1 ? '뽑기권이 없습니다. 핀볼의 고리에 넣어 전광판에서 777을 맞히거나, 스테이지를 처음 깨면 얻습니다.' : '';",
  "const tag = x.kind === 'new' ? '새로 얻음' : x.kind === 'dupe' ? '중복 +1 · 지금 ' + x.dupe_cnt + '개' : '최대 강화 · 교환 티켓 +' + x.xticket_cnt;",
  "const r = Rules.gachaDraw(DB, save, want, Math.random);",
  "const pct = function (v) { return (Math.round(v * 1000) / 1000) + '%'; };",
  "if (p === 'gacha' && !save.flag.gacha_tip) { save.flag.gacha_tip = 1; flushSave(); }",
  "else if (phase === 'gres') { label = '닫기'; sub = '뽑기로'; }",
  "const list = (cur ? [cur] : []).concat(opts.filter(function (o) { return !o.cur; }));",
  "function diffHtml(d) { const v = pctOf(d); return v > 0 ? '<span class=\"dup\">▲ +' + v + '%p</span>' : v < 0 ? '<span class=\"ddown\">▼ ' + v + '%p</span>' : '<span class=\"dsame\">= 0%p</span>'; }",
  "function eqLine(o) { const g = DB.gradeOf[o.grade]; return (g ? g.name : '') + ' · ' + statWord(o.part) + ' +' + pctOf(o.ratio) + '%'; }",
  "Content.bump(DB, save, 'enh', r.steps); Content.achAdd(DB, save, 'ach_equip_enh_sum', r.steps);",
  "$('invCount').textContent = '장비 ' + fmtS(all.reduce(function (a, x) { return a + x.n; }, 0)) + '개 · ' + all.length + '칸';",
  "function leaveEquipTab() { if (invSeen) { Rules.clearFresh(save); invSeen = false; touchSave(); } }",
  "if (p === 'inv' && phase !== 'inv') invBack = phase || 'lobby';",
  "const r = Rules.openBoxes(DB, save, bx, n === 'all' ? have : Number(n));",
  "const pct = function (v) { return (Math.round(v * 100000) / 1000) + '%'; };",
  "const pick = { grades: [1, 2], parts: Rules.PARTS.slice() };",
  "k = b.dataset.k === 'all' ? st.n : Math.max(1, Math.min(st.n, k + Number(b.dataset.k))); draw(); }); });",
  "$('invAutoSell').addEventListener('change', function (e) { save.inv.auto_sell = Number(e.target.value) || 0; flushSave(); toast(save.inv.auto_sell ? '상자를 열 때 ' + AUTO_SELL_TXT[save.inv.auto_sell] + ' 장비를 바로 팝니다. 잠근 종류는 팔지 않습니다.' : '자동 판매를 껐습니다.'); });",
];
for (const line of LINES) {
  if (gameJs.indexOf(line) < 0) { console.error('game.js에 이 줄이 없다 (HTML이 바뀌었다): ' + line); process.exit(1); }
  if (sample.indexOf(line) < 0) { console.error('샘플 html에 이 줄이 없다 (샘플을 다시 만든다: python3 tools/build_single.py): ' + line); process.exit(1); }
}

/* 장비 아이콘의 모양 (game.js eqShape) */
const tables = loadTables(), db = R.createDb(JSON.parse(JSON.stringify(tables)));
const shapes = {};
{ const k = {}; Object.keys(db.equipOf).forEach(function (eid) { const e = db.equipOf[eid]; k[e.part] = k[e.part] || 0; shapes[eid] = (e.icon_shape > 0 ? e.icon_shape - 1 : k[e.part]) % 4; k[e.part]++; }); }

/* ───── 저장 글 ───── */
const u3a = JSON.parse(fs.readFileSync(path.join(outDir, 'u3a_save.json'), 'utf8'));
const runs = [];
function base(i) { return JSON.parse(u3a.bases[i]); }
function add(label, seed, steps, s) { runs.push({ label: label, seed: seed, nSteps: steps, raw: JSON.stringify(s) }); }
add('바탕 4', 101, 80, base(4));
add('바탕 2 (장비 37)', 102, 90, base(2));
add('바탕 5, 골드 넉넉', 103, 90, (function () { const s = base(5); s.cur.gold = 9e9; return s; })());
add('바탕 1, 골드 조금', 104, 80, (function () { const s = base(1); s.cur.gold = 2500; return s; })());
add('바탕 0', 105, 80, base(0));
add('바탕 6', 106, 60, base(6));
add('바탕 2, 많이 쌓이고 골드 넉넉', 107, 90, (function () { const s = base(2); s.cur.gold = 9e10; Object.keys(s.inv.stacks).forEach(function (id) { s.inv.stacks[id].n = 3; }); return s; })());
add('장비 없음', 108, 40, (function () { const s = base(4); s.inv.stacks = {}; s.inv.items = {}; Object.keys(s.chars).forEach(function (id) { s.chars[id].eq = {}; }); return s; })());
add('바탕 3, 거의 최대 강화', 109, 80, (function () { const s = base(3); s.cur.gold = 9e12; Object.keys(s.inv.items).forEach(function (u) { s.inv.items[u].enh = Math.min(19, s.inv.items[u].enh + 15); }); return s; })());
add('바탕 4, 골드 넉넉', 110, 80, (function () { const s = base(4); s.cur.gold = 9e11; return s; })());

/* ───── 화면 읽기 (페이지 안에서 돈다) ───── */
function pageHelpers() {
  const $ = function (id) { return document.getElementById(id); };
  const T = function (el) { return el ? el.textContent : null; };
  function cssVar(el, n) { return el ? el.style.getPropertyValue(n).trim() || null : null; }
  function gc(el) {
    if (!el) return null;
    const cls = el.className.split(/\s+/), g = cls.filter(function (c) { return /^g\d+$/.test(c); })[0];
    const orn = el.querySelectorAll('svg.orn'), crest = el.querySelector('svg.crest'), genh = el.querySelector('.genh'), role = el.querySelector('.grole');
    return {
      k: cls.indexOf('s') >= 0 ? 's' : cls.indexOf('m') >= 0 ? 'm' : '', g: g ? Number(g.slice(1)) : null, c: cssVar(el, '--c'),
      gems: el.querySelectorAll('.gems i').length, rivet: el.querySelectorAll('.rivet').length, notch: el.querySelectorAll('.notch').length,
      orn: orn.length, ornFill: orn.length ? orn[0].querySelector('path').getAttribute('fill') : null,
      crest: crest ? crest.querySelector('path').getAttribute('fill') : null, wing: crest ? crest.querySelectorAll('path').length > 1 : false,
      shine: el.querySelectorAll('.shine').length, role: role ? role.getAttribute('title') : null, roleSvg: role ? role.querySelectorAll('svg').length : 0,
      enh: genh ? genh.textContent : null, max: genh ? genh.classList.contains('max') : false, q: el.querySelector('.gface') ? null : el.textContent
    };
  }
  function cpLine(el) {
    const b = el.querySelectorAll('.cp b'), band = el.querySelector('.band');
    return { cp: b[0] ? b[0].textContent : null, rec: b[1] ? b[1].textContent : null, band: band ? band.className.replace('band', '').trim() : null, bandName: band ? band.textContent : null, n: el.children.length };
  }
  function readDeck() {
    const slots = Array.prototype.map.call($('lineup').children, function (li) {
      const b = li.firstElementChild;
      if (b.classList.contains('filled')) return { i: Number(b.dataset.i), id: b.dataset.id, g: cssVar(b, '--g'), pos: T(b.querySelector('.pos')), gc: gc(b.querySelector('.gc')), nm: T(b.querySelector('.nm')), aria: b.getAttribute('aria-label'), sk: b.querySelectorAll('img.skico').length };
      return { empty: true, pos: T(b.querySelector('.pos')), txt: T(b.querySelector('span')) };
    });
    const roster = Array.prototype.map.call($('roster').children, function (b) {
      const badge = b.querySelector('.badge');
      return { id: b.dataset.id, g: cssVar(b, '--g'), pressed: b.getAttribute('aria-pressed'), gc: gc(b.querySelector('.gc')), nm: T(b.querySelector('.who b')), enh: T(b.querySelector('.who small.enh')),
        gtag: T(b.querySelector('.gtag')), trait: T(b.querySelector('.trait')), stat: T(b.querySelector('.stat > span')), badge: badge ? badge.textContent : null };
    });
    return { sub: T($('deckSub')), cp: cpLine($('deckCp')), slots: slots, eqDis: $('deckEq').disabled, ordDis: $('deckOrder').disabled, sort: $('deckSort').value, roster: roster };
  }
  function readChars() {
    const cells = Array.prototype.map.call($('charList').children, function (b) {
      return { id: b.dataset.id, gc: gc(b.querySelector('.gc')), tags: Array.prototype.map.call(b.querySelectorAll('.ctag'), function (t) { return t.className.replace('ctag', '').trim() + '|' + t.textContent; }), nm: T(b.querySelector('.nm')), rl: T(b.querySelector('.rl')) };
    });
    const unk = Array.prototype.map.call($('charUnk').children, function (s) { return s.className + '|' + s.textContent; });
    const on = $('charFilter').querySelector('.fpill.on');
    return { count: T($('charCount')), cells: cells, unkHidden: $('charUnkTitle').hidden, unk: unk, filter: on ? on.dataset.f : null, sort: $('charSort').value };
  }
  function readDetail() {
    const tags = $('detailTags'), gt = tags.querySelector('.gtag'), dg = tags.querySelector('.dgems'), eb = tags.querySelector('b.enh');
    const stats = Array.prototype.map.call($('detailStats').children, function (row) {
      const dd = row.querySelector('dd'), i = dd.querySelector('i'), em = dd.querySelector('em');
      return [T(row.querySelector('dt')), dd.firstChild ? dd.firstChild.textContent : null, i ? i.textContent : null, em ? em.textContent : null, em ? em.className : null, dd.childNodes.length];
    });
    const skills = Array.prototype.map.call($('detailSkills').children, function (li) {
      const d = li.querySelector('div'), sm = d.querySelector('small'), sp = d.querySelector('span');
      return { cls: li.className, b: T(d.querySelector('b')), txt: d.textContent, small: sm ? sm.textContent : null, span: sp ? sp.textContent : null, ico: li.querySelectorAll('img.skico').length };
    });
    const eq = Array.prototype.map.call($('detailEq').children, function (b) {
      const ei = b.querySelector('.eqi'), en = b.querySelector('.eenh');
      return { part: b.dataset.part, empty: b.classList.contains('empty'), none: ei.classList.contains('none'), g: cssVar(ei, '--g'), gems: ei.querySelectorAll('.egem i').length, enh: en ? en.textContent : null,
        better: !!b.querySelector('.better'), lbl: T(b.querySelector('small')), aria: b.getAttribute('aria-label') };
    });
    const msg = $('detailMsg');
    return {
      name: T($('detailName')), prevHidden: $('detPrev').hidden, nextHidden: $('detNext').hidden,
      tags: { txt: tags.textContent, gname: T(gt), gcol: cssVar(gt, '--g'), gems: dg ? dg.querySelectorAll('i').length : null, dcol: cssVar(dg, '--c'), enh: T(eb), max: eb ? eb.classList.contains('max') : null },
      g: $('viewDetail').style.getPropertyValue('--g').trim(), stats: stats, skills: skills, eq: eq,
      dupe: T($('detailDupe')), cost: $('detailCost').innerHTML, msg: msg.textContent, goGacha: !!msg.querySelector('#enhGoGacha'),
      oneHidden: $('enhOne').hidden, allHidden: $('enhAll').hidden, maxHidden: $('enhMax').hidden, oneDis: $('enhOne').disabled, allDis: $('enhAll').disabled,
      one: T($('enhOne')), oneIco: $('enhOne').querySelectorAll('canvas.ico').length, all: T($('enhAll')), allIco: $('enhAll').querySelectorAll('canvas.ico').length
    };
  }
  function drawCtl() { return { oneDis: $('drawOne').disabled, manyDis: $('drawMany').disabled, manyTxt: T($('drawManyTxt')), manyCost: T($('drawManyCost')), barHidden: $('gachaBar').hidden }; }
  function readGacha() {
    const pool = Array.prototype.map.call($('gachaPool').children, function (row) {
      return { g: cssVar(row, '--g'), gtag: T(row.querySelector('.gtag')), chars: Array.prototype.map.call(row.querySelectorAll('.pslot'), function (p) { return { title: p.getAttribute('title'), notyet: p.classList.contains('notyet'), gc: gc(p.querySelector('.gc')) }; }) };
    });
    return { ticket: T($('gachaTicket')), xticket: T($('gachaXticket')), msg: T($('gachaMsg')), draw: drawCtl(), pool: pool };
  }
  function readGres() {
    const cards = Array.prototype.map.call($('gresCards').children, function (li) {
      return { cls: li.className, g: cssVar(li, '--g'), i: cssVar(li, '--i'), gc: gc(li.querySelector('.gc')), gname: T(li.querySelector('.gname')), gkind: T(li.querySelector('.gkind')) };
    });
    return { title: T($('gresTitle')), g: $('viewGres').style.getPropertyValue('--g').trim(), cards: cards, draw: drawCtl(), deckHidden: $('gresDeck').hidden, againHidden: $('gresAgain').hidden, enhHidden: $('gresEnh').hidden };
  }
  function readInv() {
    const tab = $('invTabEquip').getAttribute('aria-selected') === 'true' ? 'equip' : 'box';
    const out = { tab: tab, tabBoxN: T($('invTabBoxN')), equipHidden: $('invEquip').hidden, boxHidden: $('invBox').hidden };
    if (tab === 'equip') {
      out.sort = $('invSort').value;
      out.filter = Array.prototype.map.call(document.querySelectorAll('#invFilter button'), function (b) { return (b.dataset.part || b.dataset.grade) + '|' + b.getAttribute('aria-pressed'); });
      out.count = T($('invCount'));
      out.grid = Array.prototype.map.call($('invGrid').children, function (b) {
        if (!b.classList.contains('eqslot')) return { note: b.textContent };
        const c = b.querySelector('.cnt');
        return { key: b.dataset.key, cls: b.className, g: cssVar(b, '--g'), name: T(b.querySelector('b')), cnt: c ? c.textContent : null, by: !!b.querySelector('.wface'), lock: !!b.querySelector('.lock'), fresh: !!b.querySelector('.new'), aria: b.getAttribute('aria-label') };
      });
    } else {
      out.boxes = Array.prototype.map.call($('invBoxRows').children, function (r) {
        return { cls: r.className, name: T(r.querySelector('.bname b')), n: T(r.querySelector('.bname small')), btns: Array.prototype.map.call(r.querySelectorAll('[data-open]'), function (b) { return b.dataset.open + '|' + b.dataset.n + '|' + b.textContent + '|' + b.disabled; }) };
      });
      out.openAllDis = $('invOpenAll').disabled; out.note = T($('invBoxNote')); out.autoSell = $('invAutoSell').value;
    }
    return out;
  }
  window.__u4f = {
    read: function () {
      const P = window.PD_test.peek(), ph = P.phase, toast = $('toast'), pop = $('pop');
      const s = JSON.parse(JSON.stringify(P.save)); if ('cc' in s) s.cc = null;
      const out = { phase: ph, main: [T($('fireLabel')), T($('fireSub')), $('fire').className], toast: toast.hidden ? null : toast.textContent,
        pop: pop.hidden ? null : { title: T($('popTitle')), lines: Array.prototype.map.call($('popBody').children, function (p) { return p.textContent; }), ico: $('popBody').querySelectorAll('canvas.ico').length,
          btns: Array.prototype.map.call($('popBtns').children, function (b) { return [b.textContent, b.classList.contains('main'), b.disabled]; }) },
        saveJson: JSON.stringify(s), saveFull: JSON.stringify(P.save),
        ccCount: (function () {   // 화면의 버튼이 세는 업적만 (ach_deck_cp, ach_gold_use 등은 1초마다의 ccTick이 센다: U5)
          const a = P.save.cc ? P.save.cc.ach_cnt : undefined, pickA = a ? { enh: a.ach_char_enh_sum, gacha: a.ach_gacha, equip: a.ach_equip_enh_sum, box: a.ach_box_open, epic: a.ach_equip_epic } : undefined;
          return JSON.stringify({ prog: P.save.cc && P.save.cc.ms ? P.save.cc.ms.prog : undefined, ach: pickA });
        })() };
      if (ph === 'deck') out.deck = readDeck(); else if (ph === 'chars') out.chars = readChars(); else if (ph === 'detail') out.detail = readDetail();
      else if (ph === 'gacha') out.gacha = readGacha(); else if (ph === 'gres') out.gres = readGres(); else if (ph === 'inv') out.inv = readInv();
      if (out.pop) {
        const eh = $('popBody').querySelector('.eqhead'), st = $('popBody').querySelector('.stepper');
        out.pop.head = eh ? { g: cssVar(eh, '--g'), name: T(eh.querySelector('b')), small: T(eh.querySelector('small')) } : null;
        out.pop.chips = Array.prototype.map.call($('popBody').querySelectorAll('.chipbtn'), function (b) { return (b.dataset.g ? 'g' + b.dataset.g : 'p' + b.dataset.p) + '|' + b.textContent + '|' + b.getAttribute('aria-pressed'); });
        out.pop.step = st ? T(st.querySelector('output')) : null;
        out.pop.opts = Array.prototype.map.call($('popBody').querySelectorAll('.eqopt'), function (b) {
          const df = b.querySelector('.eqdf > span');
          return { key: b.dataset.key, cls: b.className, pressed: b.getAttribute('aria-pressed'), wc: cssVar(b, '--wc'), name: T(b.querySelector('.eqtx > b')), line: T(b.querySelector('.eqtx > small')), owner: T(b.querySelector('.owner')), df: T(b.querySelector('.eqdf')), dcls: df ? df.className : null };
        });
        out.pop.enhBtns = Array.prototype.map.call($('popBody').querySelectorAll('.eqenh button'), function (b) { return b.textContent + '|' + b.disabled + '|' + (b.id || ''); });
      }
      return out;
    },
    clearToast: function () { const t = $('toast'); t.hidden = true; t.textContent = ''; },
    ids: function (sel) { return Array.prototype.map.call(document.querySelectorAll(sel), function (b) { return b.dataset.id; }); },
    filledSlots: function () { return Array.prototype.map.call(document.querySelectorAll('#lineup .slotbtn.filled'), function (b) { return Number(b.dataset.i); }); },
    click: function (sel) { const el = document.querySelector(sel); if (!el) return false; el.click(); return true; },
    select: function (id, v) { const el = $(id); el.value = v; el.dispatchEvent(new Event('change', { bubbles: true })); },
    rect: function (sel, li) { let el = document.querySelector(sel); if (!el) return null; if (li) el = el.parentElement; el.scrollIntoView({ block: 'center' }); const r = el.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; },
    saveRaw: function () { return JSON.stringify(window.PD_test.peek().save); },
    seeded: function (sel, seed) {   // Math.random을 씨앗 있는 난수(makeRand)로 잠깐 바꿔 누른다
      let s = seed >>> 0; const old = Math.random;
      Math.random = function () { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; };
      try { document.querySelector(sel).click(); } finally { Math.random = old; }
    }
  };
}

async function runOne(browser, run) {
  const ctx = await browser.newContext({ viewport: { width: 390, height: 760 }, deviceScaleFactor: 1, reducedMotion: 'reduce' });
  await ctx.addInitScript(function (r) { try { localStorage.clear(); localStorage.setItem('pd.save', r); } catch (e) { } }, run.raw);
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', function (e) { errors.push(e.message); });
  await page.goto('file://' + samplePath);
  await page.waitForFunction(function () { return window.PD_test && window.PD_test.peek().phase === 'lobby' && document.getElementById('wGold').textContent !== ''; }, null, { timeout: 30000 });
  await page.waitForTimeout(300);
  await page.evaluate(function () { ['intro', 'loading', 'boot'].forEach(function (id) { const e = document.getElementById(id); if (e) e.remove(); }); });
  await page.evaluate(pageHelpers);
  const rand = makeRand(run.seed);
  const pick = function (a) { return a[Math.floor(rand() * a.length)]; };
  const weighted = function (list) { let t = 0; list.forEach(function (x) { t += x[0]; }); let r = rand() * t; for (const x of list) { r -= x[0]; if (r < 0) return x[1]; } return list[list.length - 1][1]; };
  const start = await page.evaluate(function () { return window.__u4f.saveRaw(); });
  const steps = [];
  let last = await page.evaluate(function () { return window.__u4f.read(); });
  for (let n = 0; n < run.nSteps; n++) {
    const ph = last.phase;
    let step = null;
    // 강화·장비의 연출(#fxui)이 화면을 덮는 동안은 누르지 않는다 (연출이 끝나기를 기다린 사람처럼)
    await page.waitForFunction(function () { const f = document.getElementById('fxui'); return !f || f.hidden; }, null, { timeout: 15000 });
    await page.evaluate(function () { window.__u4f.clearToast(); });
    if (last.pop) {
      const opts = [];
      last.pop.btns.forEach(function (b) { if (!b[2]) opts.push({ a: 'popBtn', label: b[0] }); if (b[0] === '강화' || b[0] === '끼우기') opts.push({ a: 'popBtn', label: b[0] }); });
      (last.pop.opts || []).forEach(function (o) { opts.push({ a: 'popOpt', key: o.key }); });
      (last.pop.enhBtns || []).forEach(function (b) { const p = b.split('|'); if (p[1] === 'false' && p[2]) { const t = p[2] === 'eqAll' ? 'all' : 'one'; opts.push({ a: 'popEnh', t: t }); opts.push({ a: 'popEnh', t: t }); } });
      (last.pop.chips || []).forEach(function (c) { opts.push({ a: 'popChip', key: c.split('|')[0] }); });
      if (last.pop.step !== null && last.pop.step !== undefined) ['-1', '1', '1', 'all'].forEach(function (k) { opts.push({ a: 'popStep', k: k }); });
      step = pick(opts);
      if (step.a === 'popBtn') await page.evaluate(function (l) { for (const b of document.querySelectorAll('#popBtns button')) if (b.textContent === l) { b.click(); return; } }, step.label);
      else if (step.a === 'popOpt') await page.evaluate(function (k) { document.querySelector('#popBody .eqopt[data-key="' + k + '"]').click(); }, step.key);
      else if (step.a === 'popEnh') await page.evaluate(function (t) { document.getElementById(t === 'all' ? 'eqAll' : 'eqOne').click(); }, step.t);
      else if (step.a === 'popChip') await page.evaluate(function (k) { document.querySelector('#popBody .chipbtn[data-' + k[0] + '="' + k.slice(1) + '"]').click(); }, step.key);
      else await page.evaluate(function (k) { document.querySelector('#popBody .stepper [data-k="' + k + '"]').click(); }, step.k);
    } else if (ph === 'lobby') {
      const go = pick(['chars', 'chars', 'chars', 'inv']);
      step = { a: go === 'inv' ? 'openInv' : 'openChars' };
      await page.evaluate(function (go) { if (go === 'deck') document.getElementById('lobbyDeck').click(); else document.querySelector('[data-go="' + go + '"]').click(); }, go);
    } else if (ph === 'inv') {
      const tab = last.inv.tab;
      const kind = tab === 'equip' ? weighted([[0.3, 'tabBox'], [0.5, 'filter'], [6, 'slot'], [0.6, 'navBack']]) : weighted([[2, 'tabEquip'], [1, 'open'], [0.6, 'navBack']]);
      if (kind === 'tabBox' || kind === 'tabEquip') { step = { a: kind }; await page.evaluate(function (k) { document.getElementById(k === 'tabBox' ? 'invTabBox' : 'invTabEquip').click(); }, kind); }
      else if (kind === 'invSort') { const v = pick(['grade', 'part', 'enh', 'got']); step = { a: 'invSort', v: v }; await page.evaluate(function (v) { window.__u4f.select('invSort', v); }, v); }
      else if (kind === 'filter') { const f = pick(['helm', 'armor', 'boots', 'weapon', '1', '2', '3', '4', '5', '6']); step = { a: 'invFilter', f: f }; await page.evaluate(function (f) { document.querySelector('#invFilter [data-' + (/^\d$/.test(f) ? 'grade' : 'part') + '="' + f + '"]').click(); }, f); }
      else if (kind === 'slot') {
        const keys = await page.evaluate(function () { return Array.prototype.map.call(document.querySelectorAll('#invGrid .eqslot'), function (b) { return b.dataset.key; }); });
        if (!keys.length) step = { a: 'none' };
        else { const k = pick(keys); step = { a: 'invSlot', key: k }; await page.evaluate(function (k) { document.querySelector('#invGrid .eqslot[data-key="' + k + '"]').click(); }, k); }
      }
      else if (kind === 'bulk') { step = { a: 'bulk' }; await page.evaluate(function () { document.getElementById('invBulk').click(); }); }
      else if (kind === 'navBack') { step = { a: 'navBack' }; await page.evaluate(function () { document.getElementById('navBack').click(); }); }
      else if (kind === 'open' || kind === 'openAll') {
        let sel, bx = 'all', nn = 'all';
        if (kind === 'open') { bx = pick(['box_helm', 'box_armor', 'box_boots', 'box_weapon']); nn = pick(['1', '1', '10', 'all']); sel = '#invBoxRows [data-open="' + bx + '"][data-n="' + nn + '"]'; } else sel = '#invOpenAll';
        const can = await page.evaluate(function (sel) { const el = document.querySelector(sel); return !!el && !el.disabled; }, sel);
        if (!can) step = { a: 'none' };
        else { const seed = Math.floor(rand() * 4294967296) >>> 0; step = { a: 'openBox', bx: bx, n: nn, seed: seed }; await page.evaluate(function (a) { window.__u4f.seeded(a[0], a[1]); }, [sel, seed]); }
      }
      else if (kind === 'boxRates') { step = { a: 'boxRates' }; await page.evaluate(function () { document.getElementById('invRate').click(); }); }
      else if (kind === 'autoSell') { const v = pick(['0', '1', '2', '3', '4', '5']); step = { a: 'autoSell', v: v }; await page.evaluate(function (v) { window.__u4f.select('invAutoSell', v); }, v); }
    } else if (ph === 'gacha' || ph === 'gres') {
      const kind = ph === 'gacha' ? weighted([[3, 'drawOne'], [3, 'drawMany'], [1, 'rates'], [0.6, 'gachaBack'], [0.6, 'navBack']]) : weighted([[2, 'drawOne'], [2, 'drawMany'], [1.5, 'gresDeck'], [1.5, 'navBack']]);
      const sel = { drawOne: '#drawOne', drawMany: '#drawMany', rates: '#rateBtn', gachaBack: '#gachaBack', navBack: '#navBack', gresDeck: '#gresDeck' }[kind];
      const can = await page.evaluate(function (sel) { const el = document.querySelector(sel); return !!el && !el.disabled; }, sel);
      if (!can) step = { a: 'none' };
      else if (kind === 'drawOne' || kind === 'drawMany') {
        const seed = Math.floor(rand() * 4294967296) >>> 0;
        step = { a: kind, seed: seed };
        await page.evaluate(function (a) { window.__u4f.seeded(a[0], a[1]); }, [sel, seed]);
      } else { step = { a: kind }; await page.evaluate(function (sel) { document.querySelector(sel).click(); }, sel); }
    } else if (ph === 'deck') {
      const kind = weighted([[3, 'roster'], [1, 'slot'], [1, 'auto'], [0.5, 'sort'], [2, 'back']]);
      const ids = await page.evaluate(function () { return window.__u4f.ids('#roster .hero'); });
      const filled = await page.evaluate(function () { return window.__u4f.filledSlots(); });
      if (kind === 'roster') {   // 손가락으로 누른 것처럼 (pointerdown이 길게 누름의 표시 pressFired를 지운다)
        const id = pick(ids); step = { a: 'roster', id: id };
        const p = await page.evaluate(function (id) { return window.__u4f.rect('#roster .hero[data-id="' + id + '"]', false); }, id);
        await page.mouse.click(p.x, p.y);
      }
      else if (kind === 'slot') { const i = pick(filled); step = { a: 'slot', i: i }; await page.evaluate(function (i) { document.querySelector('#lineup .slotbtn.filled[data-i="' + i + '"]').click(); }, i); }
      else if (kind === 'auto') { step = { a: 'auto' }; await page.evaluate(function () { document.getElementById('deckAuto').click(); }); }
      else if (kind === 'order') { step = { a: 'order' }; await page.evaluate(function () { document.getElementById('deckOrder').click(); }); }
      else if (kind === 'sort') { const v = pick(['cp', 'grade', 'role']); step = { a: 'sort', v: v }; await page.evaluate(function (v) { window.__u4f.select('deckSort', v); }, v); }
      else if (kind === 'deckEq') { step = { a: 'deckEq' }; await page.evaluate(function () { document.getElementById('deckEq').click(); }); }
      else if (kind === 'back') { step = { a: 'fire' }; await page.evaluate(function () { document.getElementById('fire').click(); }); }
      else if (kind === 'drag' && filled.length >= 2) {
        const from = pick(filled); let to = pick(filled); if (to === from) to = filled[(filled.indexOf(from) + 1) % filled.length];
        step = { a: 'drag', from: from, to: to };
        await page.waitForTimeout(300);   // 사람은 앞의 누름 바로 뒤에 끌지 못한다 (막 다시 그린 자리가 자리를 잡을 때까지)
        await page.evaluate(function () { document.getElementById('viewDeck').scrollTop = 0; });
        const p0 = await page.evaluate(function (i) { return window.__u4f.rect('#lineup .slotbtn.filled[data-i="' + i + '"]', false); }, from);
        const p1 = await page.evaluate(function (i) { return window.__u4f.rect('#lineup .slotbtn.filled[data-i="' + i + '"]', true); }, to);
        await page.mouse.move(p0.x, p0.y); await page.mouse.down();
        for (let k = 1; k <= 6; k++) await page.mouse.move(p0.x + (p1.x - p0.x) * k / 6, p0.y + (p1.y - p0.y) * k / 6);
        await page.mouse.up();
      } else if (kind === 'press' || kind === 'drag') {
        const id = pick(ids); step = { a: 'press', id: id };
        await page.waitForTimeout(300);
        const p = await page.evaluate(function (id) { return window.__u4f.rect('#roster .hero[data-id="' + id + '"]', false); }, id);
        await page.mouse.move(p.x, p.y); await page.mouse.down(); await page.waitForTimeout(650); await page.mouse.up();
      }
    } else if (ph === 'chars') {
      const kind = weighted([[0.5, 'filter'], [0.5, 'csort'], [3, 'cell'], [1, 'back']]);
      const ids = await page.evaluate(function () { return window.__u4f.ids('#charList .ccell'); });
      if (kind === 'filter' || (kind === 'cell' && !ids.length)) { const f = pick(['', 'guard', 'attack', 'support']); step = { a: 'filter', f: f }; await page.evaluate(function (f) { document.querySelector('#charFilter [data-f="' + f + '"]').click(); }, f); }
      else if (kind === 'csort') { const v = pick(['grade', 'enh', 'cp', 'new']); step = { a: 'csort', v: v }; await page.evaluate(function (v) { window.__u4f.select('charSort', v); }, v); }
      else if (kind === 'cell') { const id = pick(ids); step = { a: 'cell', id: id }; await page.evaluate(function (id) { document.querySelector('#charList .ccell[data-id="' + id + '"]').click(); }, id); }
      else { step = { a: 'fire' }; await page.evaluate(function () { document.getElementById('fire').click(); }); }
    } else if (ph === 'detail') {
      const kind = weighted([[6, 'eqCell'], [1, 'next'], [0.6, 'prev'], [0.6, 'eqRec'], [0.6, 'back'], [0.3, 'lobby']]);
      let sel = { enhOne: '#enhOne', enhAll: '#enhAll', next: '#detNext', prev: '#detPrev', eqRec: '#eqRec', back: '#detailBackBtn', lobby: '#navDock [data-go="lobby"]', goGacha: '#enhGoGacha' }[kind];
      if (kind === 'eqCell') { const pt = pick(['helm', 'armor', 'boots', 'weapon']); sel = '#detailEq .eqcell[data-part="' + pt + '"]'; }
      step = kind === 'eqCell' ? { a: 'eqCell', part: sel.split('"')[1] } : { a: kind };
      // 숨은 버튼과 꺼진 버튼은 누르지 못한다 (사람이 누를 수 없으므로 누른 것으로 치지 않는다)
      const can = await page.evaluate(function (sel) { const el = document.querySelector(sel); return !!el && !el.hidden && !el.disabled; }, sel);
      if (!can) step = { a: 'none' };
      else await page.evaluate(function (sel) { document.querySelector(sel).click(); }, sel);
    } else {
      step = { a: 'none' };
    }
    await page.waitForTimeout(40);
    const toastNow = await page.evaluate(function () { const t = document.getElementById('toast'); return t.hidden ? null : t.textContent; });
    await page.waitForFunction(function () { const f = document.getElementById('fxui'); return !f || f.hidden; }, null, { timeout: 20000 });
    await page.waitForTimeout(40);
    last = await page.evaluate(function () { return window.__u4f.read(); });
    last.toast = toastNow;
    const sj = last.saveJson, sf = last.saveFull, cn = last.ccCount; delete last.saveJson; delete last.saveFull; delete last.ccCount;
    last.save = sha256(sj).slice(0, 16);
    last.cc = cn;
    step.out = last;
    steps.push(step);
    if (n === run.nSteps - 1) run.endJson = sj;
  }
  await ctx.close();
  if (errors.length) throw new Error('페이지 오류: ' + errors.join(' / '));
  return { label: run.label, seed: run.seed, start: start, steps: steps, end: run.endJson };
}

(async function () {
  const browser = await chromium.launch();
  const golden = {
    note: 'Tools/golden/make_u4f4b.js가 HTML 빌드(모여라_용자들_샘플.html)를 Chromium으로 켜고 캐릭터 상세의 장비 칸과 인벤토리의 장비 강화를 누르며 읽은 기준 결과. 손으로 고치지 않는다.',
    popEquip: true,
    ccKeys: [['enh', 'ach_char_enh_sum'], ['gacha', 'ach_gacha'], ['equip', 'ach_equip_enh_sum'], ['box', 'ach_box_open'], ['epic', 'ach_equip_epic']],
    node: process.version, chromium: browser.version(),
    src: [srcInfo('js/game.js'), srcInfo('js/rules.js'), srcInfo('index.html'), srcInfo('모여라_용자들_샘플.html')],
    shapes: shapes, runs: []
  };
  for (const run of runs) {
    golden.runs.push(await runOne(browser, run));
    process.stdout.write('.');
  }
  await browser.close();
  const file = path.join(outDir, 'u4f4b_equip.json');
  fs.writeFileSync(file, JSON.stringify(golden) + '\n');
  let n = 0; const acts = {};
  golden.runs.forEach(function (r) { r.steps.forEach(function (s) { n++; acts[s.a] = (acts[s.a] || 0) + 1; }); });
  console.log('\n' + path.relative(repo, file) + ': ' + golden.runs.length + '판, 누름 ' + n + '번 ' + JSON.stringify(acts) + ', ' + fs.statSync(file).size + '바이트');
})().catch(function (e) { console.error(e); process.exit(1); });
