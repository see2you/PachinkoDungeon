using System;
using System.Collections.Generic;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 새 저장 ─────

        static CharRow StartChar(RulesDb db)
        {
            foreach (CharRow c in db.Pool) if (c.Start == 1) return c;
            return null;
        }

        /// <summary>
        /// 새 저장. 시작 캐릭터(S-1: 일반 등급 1종, 강화 0, 덱의 첫 자리)와 시작 지급(grant_start)을 준다.
        /// 시작 지급은 저장을 만들 때 한 번만 준다 (01 예외 21). 시작 지급에 상자가 있으면 받을 때 종류를 정하느라 <paramref name="rand"/>를 쓴다.
        /// </summary>
        public static SaveState NewSave(RulesDb db, IRandom rand)
        {
            CharRow s = StartChar(db);
            if (s == null) throw new InvalidOperationException("시작 캐릭터(start = 1, use = 1)가 표에 없다");
            var save = new SaveState();
            save.Chars[s.Id] = new OwnedChar();
            save.Deck.Add(s.Id);
            save.Set.Burst = db.PinballBursts.Count > 0 ? db.PinballBursts[0] : double.NaN;
            foreach (GrantRow g in db.GrantStart)
            {
                if (g.Kind == "cur")
                {
                    if (g.Id == "box") AddBoxes(db, save, g.Amount, rand);
                    else save.Cur.Set(g.Id, Or(save.Cur.Get(g.Id), 0) + g.Amount);
                }
                else if (g.Kind == "char" && g.Id != null && db.CharOf.ContainsKey(g.Id) && !save.Chars.ContainsKey(g.Id))
                    save.Chars[g.Id] = new OwnedChar();   // 시작 지급의 캐릭터도 덱에 넣지 않는다
            }
            return save;
        }

        // ───── 인벤토리와 상자 (System/05_인벤토리 2장) ─────

        public static double BoxTotal(SaveState save)
        {
            double n = 0;
            foreach (string k in RulesDb.BoxIds) n += Or(save.Inv.Boxes.Get(k, double.NaN), 0);
            return n;
        }

        static string PickWeighted(List<WeightedBox> list, double r)
        {
            double acc = 0;
            foreach (WeightedBox x in list)
            {
                acc += x.Rate;
                if (r < acc) return x.Box;
            }
            return list[list.Count - 1].Box;
        }

        static double PickWeighted(List<WeightedGrade> list, double r)
        {
            double acc = 0;
            foreach (WeightedGrade x in list)
            {
                acc += x.Rate;
                if (r < acc) return x.Grade;
            }
            return list[list.Count - 1].Grade;
        }

        /// <summary>상자 n개를 받는다. 받을 때 종류가 정해진다 (X-10, box_part_rate). cur.box는 네 종류의 합으로 맞춘다. 종류마다 받은 수를 돌려준다.</summary>
        public static JsDict<double> AddBoxes(RulesDb db, SaveState save, double n, IRandom rand)
        {
            var inv = save.Inv;
            var got = new JsDict<double>();
            foreach (string b in RulesDb.BoxIds) got[b] = 0;
            n = Max(0, Floor(n));
            for (int i = 0; i < n; i++)
            {
                string b = PickWeighted(db.BoxPartRate, rand.Next());
                inv.Boxes[b] = Or(inv.Boxes.Get(b, double.NaN), 0) + 1;
                got[b] = got.Get(b, double.NaN) + 1;
            }
            save.Cur.Box = BoxTotal(save);
            return got;
        }

        /// <summary>
        /// 상자에서 장비 하나를 뽑는다: 상자의 등급 표에서 등급을 뽑고, 그 파츠와 등급의 장비 가운데 하나를 같은 확률로 (X-2).
        /// 그 등급에 장비가 없으면 아래 등급으로 내려간다 (예외 24). 없으면 null.
        /// </summary>
        public static EquipRow RollBox(RulesDb db, string box, IRandom rand)
        {
            string part = box.Length > 4 ? box.Substring(4) : "";
            Dictionary<string, List<EquipRow>> by;
            if (!db.EquipBy.TryGetValue(part, out by)) by = new Dictionary<string, List<EquipRow>>(StringComparer.Ordinal);
            List<WeightedGrade> rates;
            if (!db.BoxRate.TryGetValue(box, out rates)) rates = new List<WeightedGrade> { new WeightedGrade(1, 1) };
            double g = PickWeighted(rates, rand.Next());
            List<EquipRow> list;
            while (g > 1 && !(by.TryGetValue(K(g), out list) && list.Count > 0)) g--;
            if (!by.TryGetValue(K(g), out list) || list.Count == 0) return null;
            return list[(int)Min(list.Count - 1, Floor(rand.Next() * list.Count))];
        }

        /// <summary>장비 하나를 파는 값. 보상 배율을 곱하지 않는다 (equip_sell의 note).</summary>
        public static double SellGold(RulesDb db, double grade)
        {
            SellRow r;
            return db.SellOf.TryGetValue(K(grade), out r) ? r.SellGold : 0;
        }

        static void AddEquip(SaveState save, EquipRow e, double k)
        {
            var inv = save.Inv;
            EquipStack st;
            if (!inv.Stacks.TryGetValue(e.Id, out st))
            {
                st = new EquipStack { N = 0, G = e.Grade };
                inv.Stacks[e.Id] = st;
            }
            st.N += k;
            st.G = e.Grade;
            st.Fresh = 1;
            st.Got = ++inv.Seq;
        }

        /// <summary>
        /// 상자를 연다 (X-3, X-4, X-6). box: 상자 ID나 "all"(가진 종류를 전부), count: 여는 수(가진 것보다 많으면 가진 만큼. "all"이면 무시).
        /// 결과를 저장에 먼저 넣는다. 자동 판매의 등급 이하이고 잠그지 않은 종류는 넣지 않고 판다.
        /// </summary>
        public static OpenBoxesResult OpenBoxes(RulesDb db, SaveState save, string box, double count, IRandom rand)
        {
            var inv = save.Inv;
            string[] list = box == "all" ? RulesDb.BoxIds : new[] { box };
            var items = new List<OpenedItem>();
            double sold = 0, gold = 0;
            foreach (string b in list)
            {
                if (Array.IndexOf(RulesDb.BoxIds, b) < 0) continue;
                double have = Or(inv.Boxes.Get(b, double.NaN), 0);
                double k = box == "all" ? have : Min(have, Max(0, Floor(count)));
                for (int i = 0; i < k; i++)
                {
                    inv.Boxes[b] = inv.Boxes[b] - 1;
                    EquipRow e = RollBox(db, b, rand);
                    if (e == null) continue;
                    EquipStack st;
                    bool locked = inv.Stacks.TryGetValue(e.Id, out st) && T(st.Lock);
                    bool sell = inv.AutoSell > 0 && e.Grade <= inv.AutoSell && !locked;
                    if (sell)
                    {
                        sold++;
                        gold += SellGold(db, e.Grade);
                    }
                    else AddEquip(save, e, 1);
                    items.Add(new OpenedItem { Box = b, Id = e.Id, Part = e.Part, Grade = e.Grade, Sold = sell });
                }
            }
            save.Cur.Gold += gold;
            save.Cur.Box = BoxTotal(save);
            if (items.Count == 0) return new OpenBoxesResult { Ok = false, Reason = "no_box", Sold = 0, Gold = 0 };
            return new OpenBoxesResult { Ok = true, Reason = "", Items = items, Sold = sold, Gold = gold };
        }

        static double EquipGrade(RulesDb db, string id, EquipStack st)
        {
            EquipRow e;
            return db.EquipOf.TryGetValue(id, out e) ? e.Grade : st.G;
        }

        static string PartOfId(RulesDb db, string id)
        {
            EquipRow e;
            if (db.EquipOf.TryGetValue(id, out e)) return e.Part;
            int i = id.IndexOf('_');
            return i < 0 ? id : id.Substring(0, i);   // JS id.split('_')[0]
        }

        /// <summary>쌓인 칸에서 n개 팔기 (P-1 ~ P-3). 잠근 것은 팔지 않는다. n이 거짓(0, NaN)이면 1개.</summary>
        public static SellResult SellEquip(RulesDb db, SaveState save, string id, double n)
        {
            var inv = save.Inv;
            EquipStack st;
            if (!inv.Stacks.TryGetValue(id, out st) || st.N <= 0) return new SellResult { Ok = false, Reason = "none" };
            if (T(st.Lock)) return new SellResult { Ok = false, Reason = "locked" };
            double k = Min(st.N, Max(1, Floor(Or(n, 1)))), gold = k * SellGold(db, EquipGrade(db, id, st));
            st.N -= k;
            if (st.N <= 0) inv.Stacks.Remove(id);
            save.Cur.Gold += gold;
            return new SellResult { Ok = true, Reason = "", Gold = gold, N = k };
        }

        /// <summary>한꺼번에 팔기 (P-4, P-5): 고른 등급과 파츠 안에서 잠그지 않은 것. 미리 보기와 팔기가 같은 셈을 쓴다.</summary>
        public static BulkSellPlan BulkSellPlanOf(RulesDb db, SaveState save, IList<double> grades, IList<string> parts)
        {
            var inv = save.Inv;
            var plan = new BulkSellPlan();
            foreach (string id in inv.Stacks.Keys())
            {
                EquipStack st = inv.Stacks[id];
                double g = EquipGrade(db, id, st);
                string part = PartOfId(db, id);
                if (!Has(grades, g) || !parts.Contains(part)) continue;
                if (T(st.Lock))
                {
                    plan.Skipped += st.N;
                    continue;
                }
                plan.N += st.N;
                plan.Gold += st.N * SellGold(db, g);
                plan.Ids.Add(id);
                if (g >= 4) plan.High += st.N;
            }
            foreach (string uid in inv.Items.Keys())
            {
                // 하나씩 둔 것: 낀 것과 잠근 것은 빠진다 (P-2). 강화한 것은 환급이 붙는다 (P-1)
                EquipItem it = inv.Items[uid];
                if (!Has(grades, it.G) || !parts.Contains(it.Part)) continue;
                if (T(it.By) || T(it.Lock))
                {
                    plan.Skipped++;
                    continue;
                }
                plan.N++;
                plan.Gold += ItemSellGold(db, it);
                plan.Uids.Add(uid);
                if (it.G >= 4) plan.High++;
            }
            return plan;
        }

        public static BulkSellResult BulkSell(RulesDb db, SaveState save, IList<double> grades, IList<string> parts)
        {
            BulkSellPlan plan = BulkSellPlanOf(db, save, grades, parts);
            if (!T(plan.N)) return new BulkSellResult { Ok = false, Reason = "none", N = 0, Gold = 0, Skipped = plan.Skipped };
            foreach (string id in plan.Ids) save.Inv.Stacks.Remove(id);
            foreach (string uid in plan.Uids) save.Inv.Items.Remove(uid);
            save.Cur.Gold += plan.Gold;
            return new BulkSellResult { Ok = true, Reason = "", N = plan.N, Gold = plan.Gold, Skipped = plan.Skipped };
        }

        /// <summary>잠금 (S-3): 쌓인 칸을 잠그면 그 종류가 잠기고 나중에 들어오는 같은 종류도 그 칸에 합쳐진다.</summary>
        public static bool SetLock(SaveState save, string id, bool on)
        {
            EquipStack st;
            if (!save.Inv.Stacks.TryGetValue(id, out st)) return false;
            st.Lock = on ? 1 : 0;
            return true;
        }

        /// <summary>장비 칸을 보고 나가면 "새" 표시가 사라진다 (S-4).</summary>
        public static void ClearFresh(SaveState save)
        {
            foreach (string id in save.Inv.Stacks.Keys()) save.Inv.Stacks[id].Fresh = 0;
        }

        /// <summary>JS <c>list.indexOf(x) &gt;= 0</c> (===로 견준다: NaN은 어디에도 없고, 0과 -0은 같다).</summary>
        static bool Has(IList<double> list, double x)
        {
            foreach (double v in list) if (v == x) return true;
            return false;
        }

        static int PartIndex(string p)
        {
            int i = Array.IndexOf(RulesDb.Parts, p);
            return i < 0 ? 9 : i;
        }

        static double StrCmp(string a, string b)
        {
            int c = string.CompareOrdinal(a, b);
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }

        static double InvTie(InvEntry a, InvEntry b)
        {
            double d = b.Grade - a.Grade;
            if (T(d)) return d;
            d = PartIndex(a.Part) - PartIndex(b.Part);
            if (T(d)) return d;
            d = StrCmp(a.Id, b.Id);
            if (T(d)) return d;
            d = b.Enh - a.Enh;
            if (T(d)) return d;
            return string.CompareOrdinal(a.Key, b.Key) < 0 ? -1 : 1;
        }

        /// <summary>
        /// 칸 목록 (S-1, S-2). sort: grade 등급(높은 순), part 파츠, enh 강화 단계, got 얻은 순(새것 먼저). 그 밖은 grade.
        /// parts, grades: 비거나 null이면 거르지 않는다.
        /// </summary>
        public static List<InvEntry> InvList(RulesDb db, SaveState save, string sort, IList<string> parts = null, IList<double> grades = null)
        {
            var inv = save.Inv;
            var outList = new List<InvEntry>();
            foreach (string id in inv.Stacks.Keys())
            {
                EquipStack st = inv.Stacks[id];
                if (!(st.N > 0)) continue;
                double g = EquipGrade(db, id, st);
                string part = PartOfId(db, id);
                if (parts != null && parts.Count > 0 && !parts.Contains(part)) continue;
                if (grades != null && grades.Count > 0 && !Has(grades, g)) continue;
                EquipRow e;
                db.EquipOf.TryGetValue(id, out e);
                outList.Add(new InvEntry { Key = "s:" + id, Uid = null, Id = id, Part = part, Grade = g, N = st.N, Lock = st.Lock, Fresh = st.Fresh, Got = st.Got, Enh = 0, By = "", Name = e != null ? e.Name : id });
            }
            foreach (string uid in inv.Items.Keys())
            {
                // 낀 장비와 강화한 장비는 하나씩 칸을 차지한다 (I-3)
                EquipItem it = inv.Items[uid];
                if (parts != null && parts.Count > 0 && !parts.Contains(it.Part)) continue;
                if (grades != null && grades.Count > 0 && !Has(grades, it.G)) continue;
                outList.Add(new InvEntry { Key = "u:" + uid, Uid = uid, Id = it.Id, Part = it.Part, Grade = it.G, N = 1, Lock = it.Lock, Fresh = 0, Got = it.Got, Enh = it.Enh, By = it.By, Name = EquipName(db, it.Id) });
            }
            Func<InvEntry, InvEntry, double> cmp;
            switch (sort)
            {
                case "part": cmp = (a, b) => { double d = PartIndex(a.Part) - PartIndex(b.Part); return T(d) ? d : InvTie(a, b); }; break;
                case "enh": cmp = (a, b) => { double d = b.Enh - a.Enh; return T(d) ? d : InvTie(a, b); }; break;
                case "got": cmp = (a, b) => { double d = b.Got - a.Got; return T(d) ? d : InvTie(a, b); }; break;
                default: cmp = InvTie; break;
            }
            JsSort.Sort(outList, cmp);
            return outList;
        }

        /// <summary>상자를 한 종류로 n개 받는다 (장비 던전, 10 RD-2). 받은 수.</summary>
        public static double AddBoxesOf(RulesDb db, SaveState save, string box, double n)
        {
            n = Max(0, Floor(n));
            if (Array.IndexOf(RulesDb.BoxIds, box) < 0 || !T(n)) return 0;
            save.Inv.Boxes[box] = Or(save.Inv.Boxes.Get(box, double.NaN), 0) + n;
            save.Cur.Box = BoxTotal(save);
            return n;
        }
    }
}
