using System;
using System.Collections.Generic;
using PD.Core.Dungeon;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 덱 편성 (D-1 ~ D-14) ─────

        /// <summary>D-1: 최대 4명 (확정).</summary>
        public static double DeckMax(RulesDb db)
        {
            return db.DeckRule.MaxCnt;
        }

        /// <summary>추천 순서와 추천 편성이 쓰는 재료: 캐릭터, 정렬 번호(sort), 전투력의 재료.</summary>
        sealed class CpItem
        {
            public string Id;
            public double Sort;
            public CpPart P;
        }

        /// <summary>list의 모든 순서를 fn에 넘긴다 (힙의 방법. 4명이면 24가지). HTML과 같은 차례로 돈다.</summary>
        static void Permute<TItem>(List<TItem> list, Action<List<TItem>> fn)
        {
            var a = new List<TItem>(list);
            int n = a.Count;
            var c = new int[n];
            fn(a);
            int i = 0;
            while (i < n)
            {
                if (c[i] < i)
                {
                    int k = i % 2 != 0 ? c[i] : 0;
                    TItem t = a[k];
                    a[k] = a[i];
                    a[i] = t;
                    fn(a);
                    c[i]++;
                    i = 0;
                }
                else
                {
                    c[i] = 0;
                    i++;
                }
            }
        }

        static List<CpPart> PartsOfItems(List<CpItem> items)
        {
            var list = new List<CpPart>(items.Count);
            foreach (CpItem x in items) list.Add(x.P);
            return list;
        }

        /// <summary>parts를 가장 큰 덱 전투력이 되는 순서로 놓는다. 값이 같으면 버티는 힘 ÷ 공격(front)이 큰 쪽이 앞인 순서를 둔다.</summary>
        static KeyValuePair<List<CpItem>, double> BestOrder(RulesDb db, List<CpItem> items)
        {
            Func<CpPart, double> front = p => ((p.Hp + db.Cp.HealSec * p.H) / p.G) / Or(p.D, 1e-9);
            var start = new List<CpItem>(items);
            JsSort.Sort(start, (a, b) =>
            {
                double d = front(b.P) - front(a.P);
                return T(d) ? d : a.Sort - b.Sort;
            });
            List<CpItem> best = start;
            double bestCp = CpOfParts(db, PartsOfItems(start));
            Permute(start, a =>
            {
                double cp = CpOfParts(db, PartsOfItems(a));
                if (cp > bestCp * (1 + 1e-12))
                {
                    bestCp = cp;
                    best = new List<CpItem>(a);
                }
            });
            return new KeyValuePair<List<CpItem>, double>(best, bestCp);
        }

        static List<CpItem> CpItems(RulesDb db, SaveState save, IList<string> ids)
        {
            double acc = AccMult(db, save);
            var list = new List<CpItem>(ids.Count);
            foreach (string id in ids)
                list.Add(new CpItem { Id = id, Sort = db.CharOf[id].Sort, P = CpPartOf(db, CharStats(db, id, save.Chars[id].Enh, acc, EqMult(db, save, id))) });
            return list;
        }

        static List<string> IdsOf(List<CpItem> items)
        {
            var list = new List<string>(items.Count);
            foreach (CpItem x in items) list.Add(x.Id);
            return list;
        }

        /// <summary>D-7 추천 순서: 설 수 있는 모든 순서 가운데 덱 전투력이 가장 큰 순서 (밸런스 문서 12의 5장).</summary>
        public static List<string> RecommendOrder(RulesDb db, SaveState save, IList<string> ids)
        {
            if (ids.Count < 2) return new List<string>(ids);
            return IdsOf(BestOrder(db, CpItems(db, save, ids)).Key);
        }

        static void ReorderIfAuto(RulesDb db, SaveState save)
        {
            if (!save.DeckManual) save.Deck = RecommendOrder(db, save, save.Deck);
        }

        /// <summary>강화나 계정 레벨로 능력치가 바뀐 뒤에 부른다. 추천 순서를 쓰는 덱이면 다시 놓고, 손으로 놓은 덱은 그대로 둔다 (예외 10).</summary>
        public static void DeckRefresh(RulesDb db, SaveState save)
        {
            ReorderIfAuto(db, save);
        }

        /// <summary>목록의 캐릭터를 덱에 넣는다. 추천 순서를 쓰는 덱이면 다시 놓고, 손으로 놓은 덱이면 맨 뒤에 선다 (D-6, 예외 6).</summary>
        public static OkReason DeckAdd(RulesDb db, SaveState save, string id)
        {
            if (!save.Chars.ContainsKey(id)) return new OkReason(false, "not_owned");
            if (save.Deck.Contains(id)) return new OkReason(false, "in_deck");             // D-2
            if (save.Deck.Count >= DeckMax(db)) return new OkReason(false, "full");        // 예외 3
            save.Deck.Add(id);
            ReorderIfAuto(db, save);
            return new OkReason(true, "");
        }

        /// <summary>덱에서 뺀다. 뒤가 당겨진다 (D-4). 마지막 한 명은 빼지 못한다 (D-11, 예외 2).</summary>
        public static OkReason DeckRemove(RulesDb db, SaveState save, string id)
        {
            int i = save.Deck.IndexOf(id);
            if (i < 0) return new OkReason(false, "not_in_deck");
            if (save.Deck.Count <= Max(1, db.DeckRule.MinCnt)) return new OkReason(false, "last");
            save.Deck.RemoveAt(i);
            ReorderIfAuto(db, save);
            return new OkReason(true, "");
        }

        /// <summary>자리의 캐릭터를 끌어 다른 자리에 놓는다. 이때부터 손으로 놓은 덱이다 (D-6).</summary>
        public static OkReason DeckMove(RulesDb db, SaveState save, double from, double to)
        {
            int n = save.Deck.Count;
            if (from < 0 || from >= n) return new OkReason(false, "range");
            to = Max(0, Min(n - 1, to));
            if (from == to) return new OkReason(false, "same");
            int f = SpliceIndex(from, n), t = SpliceIndex(to, n - 1);   // HTML의 splice가 자리를 정수로 바꾸는 것과 같게
            string id = save.Deck[f];
            save.Deck.RemoveAt(f);
            save.Deck.Insert(t, id);
            save.DeckManual = true;
            return new OkReason(true, "");
        }

        /// <summary>JS <c>splice(start, …)</c>의 start: 정수로 자르고(NaN은 0) 0 ~ len 안으로.</summary>
        static int SpliceIndex(double x, int len)
        {
            double v = double.IsNaN(x) ? 0 : Math.Truncate(x);
            if (v < 0) v = Math.Max(len + v, 0);
            return (int)Math.Min(v, len);
        }

        /// <summary>"추천 순서" 버튼: 추천 순서로 돌아온다.</summary>
        public static OkReason DeckResetOrder(RulesDb db, SaveState save)
        {
            save.DeckManual = false;
            save.Deck = RecommendOrder(db, save, save.Deck);
            return new OkReason(true, "");
        }

        /// <summary>
        /// D-8 추천 편성: 캐릭터 한 명의 전투력이 높은 위 여덟 명(deck.auto_top) 안에서 덱 전투력이 가장 큰 넷 (4명보다 적게 가졌으면 전부).
        /// 그 순서도 덱 전투력이 가장 큰 순서다. 덱이 바뀌었으면 Changed에 "1".
        /// </summary>
        public static bool DeckAuto(RulesDb db, SaveState save)
        {
            var owned = new List<string>();
            foreach (string id in save.Chars.Keys())
            {
                CharRow c;
                if (db.CharOf.TryGetValue(id, out c) && c.Hp > 0) owned.Add(id);
            }
            List<CpItem> items = CpItems(db, save, owned);
            Func<CpItem, double> single = x => ((x.P.Hp + db.Cp.HealSec * x.P.H) / x.P.G) * x.P.D;
            JsSort.Sort(items, (a, b) =>
            {
                double d = single(b) - single(a);
                return T(d) ? d : a.Sort - b.Sort;
            });
            double top = db.DeckRule.AutoTop > 0 ? db.DeckRule.AutoTop : 8;
            if (items.Count > top) items.RemoveRange((int)top, items.Count - (int)top);
            int k = (int)Min(DeckMax(db), items.Count);
            var pick = new List<CpItem>();
            List<CpItem> bestOrder = null;
            double bestCp = 0;
            bool has = false;
            Action<int> choose = null;
            choose = from =>
            {
                if (pick.Count == k)
                {
                    var r = BestOrder(db, pick);
                    if (!has || r.Value > bestCp * (1 + 1e-12))
                    {
                        has = true;
                        bestOrder = r.Key;
                        bestCp = r.Value;
                    }
                    return;
                }
                for (int i = from; i <= items.Count - (k - pick.Count); i++)
                {
                    pick.Add(items[i]);
                    choose(i + 1);
                    pick.RemoveAt(pick.Count - 1);
                }
            };
            choose(0);
            string before = string.Join(",", save.Deck);
            save.DeckManual = false;
            save.Deck = has ? IdsOf(bestOrder) : new List<string>();
            return string.Join(",", save.Deck) != before;
        }

        /// <summary>D-9 (고침): 뽑은 캐릭터를 덱에 넣지 않는다 (현 확정 11/27 21:16).</summary>
        static bool DeckJoin(RulesDb db, SaveState save, string id)
        {
            return false;
        }

        /// <summary>D-11: 덱이 비지 않으므로 늘 참이다.</summary>
        public static bool CanEnter(RulesDb db, SaveState save)
        {
            return save.Deck.Count >= db.DeckRule.MinCnt;
        }

        // ───── 스킬 (03 K-1 ~ K-16) ─────

        /// <summary>JS <c>/^(.+)_s([123])$/</c>: 맞으면 캐릭터 ID와 번호.</summary>
        static bool SplitSkillId(string id, out string charId, out int kind)
        {
            charId = null;
            kind = 0;
            if (id == null || id.Length < 4) return false;
            char d = id[id.Length - 1];
            if (d < '1' || d > '3' || id[id.Length - 2] != 's' || id[id.Length - 3] != '_') return false;
            string head = id.Substring(0, id.Length - 3);
            foreach (char ch in head) if (ch == '\n' || ch == '\r' || ch == '\u2028' || ch == '\u2029') return false;   // JS의 .은 줄바꿈을 받지 않는다
            charId = head;
            kind = d - '0';
            return true;
        }

        /// <summary>
        /// 캐릭터의 스킬 목록. 스킬 표(skill)의 줄을 스킬 ID로 묶는다. 번호는 1 스킬, 2 특성, 3 큰 스킬이다 (표 1).
        /// cfg_skill의 skill_use가 0이면 스킬 없이 싸운다. 쿨타임은 cfg_skill_cd가 있으면 그 값 (특성은 쿨타임이 없다).
        /// 판을 시작할 때 쿨타임을 채워 둔 몫: 큰 스킬은 s3_prefill, 스킬은 s1_prefill (03 K-6 6차).
        /// </summary>
        public static List<SkillDef> SkillsOf(RulesDb db, string charId)
        {
            var outList = new List<SkillDef>();
            if (db.SkillCfg == null || !T(db.SkillCfg.SkillUse)) return outList;
            var by = new Dictionary<string, SkillDef>(StringComparer.Ordinal);
            foreach (SkillRow r in db.SkillRows)
            {
                string cid;
                int kind;
                if (!SplitSkillId(r.Id, out cid, out kind) || cid != charId) continue;
                SkillDef sk;
                if (!by.TryGetValue(r.Id, out sk))
                {
                    sk = new SkillDef
                    {
                        Id = r.Id, Kind = kind, Name = T(r.Name) ? r.Name : "", Trigger = r.Trigger ?? "", TriggerValue = Or(r.TriggerValue, 0),
                        Fx = Or(r.Fx, 0), Desc = T(r.Desc) ? r.Desc : "",
                    };
                    by[r.Id] = sk;
                    outList.Add(sk);
                }
                sk.Effects.Add(new SkillEffectDef
                {
                    No = Or(r.EffNo, sk.Effects.Count + 1), Target = r.Target ?? "", Effect = r.Effect ?? "", Value = Or(r.Value, 0),
                    Unit = T(r.ValueUnit) ? r.ValueUnit : "", Dur = Or(r.DurationSec, 0),
                });
            }
            SkillCdCfg cd = db.SkillCd;
            foreach (SkillDef sk in outList)
            {
                sk.Prefill = 0;
                sk.PrefillGap = 0;
            }
            if (cd != null)
                foreach (SkillDef sk in outList)
                {
                    if (sk.Trigger != "cooldown") continue;
                    double v = sk.Kind == 3 ? cd.S3CdSec : sk.Kind == 1 ? cd.S1CdSec : 0;
                    if (v > 0) sk.TriggerValue = v;
                    double f = sk.Kind == 3 ? cd.S3Prefill : sk.Kind == 1 ? cd.S1Prefill : 0;
                    sk.Prefill = Max(0, Min(1, Or(f, 0)));
                    if (sk.Kind == 3) sk.PrefillGap = Max(0, Or(cd.S3PrefillGap, 0));
                }
            foreach (SkillDef sk in outList) JsSort.Sort(sk.Effects, (a, b) => a.No - b.No);
            JsSort.Sort(outList, (a, b) => a.Kind - b.Kind);
            return outList;
        }

        /// <summary>등급의 컷인 설정 (03 표 5): 넣는지, 길이, 큰 스킬 이펙트의 길이(없으면 0.7초).</summary>
        public static CutinDef CutinOf(RulesDb db, double grade)
        {
            CutinRow r;
            bool has = db.CutinOf.TryGetValue(K(grade), out r);
            SkillCfg v = db.SkillCfg;
            return new CutinDef
            {
                Use = has && r.CutinUse == 1,
                Sec = has ? r.CutinSec : 0,
                FxSec = has && r.FxSec > 0 ? r.FxSec : 0.7,
                PerRun = v != null ? Or(v.CutinPerRun, 0) : 0,
                Gap = v != null ? Or(v.CutinGapSec, 0) : 0,
            };
        }

        /// <summary>
        /// 던전에 들어갈 덱 (던전 규칙 <see cref="DungeonRun"/>이 받는다). 강화, 계정 보너스, 장비가 들어간 능력치다. 자리 1번이 맨 앞이다 (D-3).
        /// 계정 레벨은 판을 시작할 때의 값을 쓴다 (L-10). 던전 규칙이 읽는 칸은 HTML의 던전 코드가 읽는 대로 맞춘다 (guard가 0이면 1 등).
        /// </summary>
        public static List<PartyMemberDef> PartyOf(RulesDb db, SaveState save)
        {
            double acc = AccMult(db, save);
            var list = new List<PartyMemberDef>(save.Deck.Count);
            foreach (string id in save.Deck)
            {
                CharStats s = CharStats(db, id, save.Chars[id].Enh, acc, EqMult(db, save, id));
                list.Add(new PartyMemberDef
                {
                    Id = s.Id, Grade = s.Grade, Hp = s.Hp, Atk = s.Atk, Cd = s.Cd, Heal = s.Heal, HealCd = Or(s.HealCd, 0), Guard = Or(s.Guard, 1), Lead = 0,
                    Skills = SkillsOf(db, id), Cutin = CutinOf(db, s.Grade),
                    Name = s.Name, Role = s.Role, Enh = s.Enh, AtkType = s.AtkType, Aoe = s.Aoe, HealPs = s.HealPs,
                });
            }
            return list;
        }
    }
}
