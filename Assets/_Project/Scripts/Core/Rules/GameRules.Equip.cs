using System;
using System.Collections.Generic;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 장비의 장착과 강화 (System/04_장비.md Q-1 ~ Q-9, T-1 ~ T-6, U-1 ~ U-8, A-1 ~ A-4. 밸런스 equip_stat, equip_enh) ─────
        // 낀 장비와 강화한 장비는 하나씩 따로 둔다: inv.items[uid] (05 I-3, I-4).
        // 강화하지 않았고 아무도 끼지 않은 장비는 쌓인 칸(inv.stacks)에 수로 있다. 캐릭터는 chars[id].eq[파츠] = uid로 낀 것을 가리킨다.

        /// <summary>장비 하나의 비율 (base_pct ÷ 100 × (1 + equip_enh_step × 강화 단계)). 표에 없으면 0.</summary>
        public static double EqRatio(RulesDb db, string part, double grade, double enh)
        {
            JsDict<EqStatRow> byGrade;
            EqStatRow r = null;
            if (part != null && db.EqStat.TryGetValue(part, out byGrade)) byGrade.TryGetValue(K(grade), out r);
            return r != null ? (r.Pct / 100) * (1 + db.EqEnhStep * Or(enh, 0)) : 0;
        }

        /// <summary>파츠가 올리는 능력치 (equip_stat의 그 파츠 첫 줄의 stat). 표에 없으면 투구·갑옷은 hp, 나머지는 atk.</summary>
        public static string EqStatOf(RulesDb db, string part)
        {
            JsDict<EqStatRow> r;
            if (part != null && db.EqStat.TryGetValue(part, out r))
                foreach (string g in r.Keys()) return r[g].Stat;
            return part == "helm" || part == "armor" ? "hp" : "atk";
        }

        static void AddStat(EqMultiplier m, string stat, double v)
        {
            if (stat == "hp") m.Hp += v;
            else if (stat == "atk") m.Atk += v;
            // 그 밖의 이름은 HTML에서 쓰이지 않는 칸에 더해진다
        }

        /// <summary>캐릭터 한 명의 장비 배율 (T-2): 공격 = 1 + 무기 + 신발, 체력 = 1 + 갑옷 + 투구.</summary>
        public static EqMultiplier EqMult(RulesDb db, SaveState save, string id)
        {
            var m = new EqMultiplier();
            OwnedChar o;
            if (!save.Chars.TryGetValue(id, out o) || o.Eq == null) return m;
            foreach (string p in RulesDb.Parts)
            {
                string uid = o.Eq.Get(p, null);
                EquipItem it;
                if (T(uid) && save.Inv.Items.TryGetValue(uid, out it)) AddStat(m, EqStatOf(db, p), EqRatio(db, p, it.G, it.Enh));
            }
            return m;
        }

        static string NewItem(SaveState save, string id, string part, double g, double enh, double lockFrom)
        {
            var inv = save.Inv;
            string uid = "e" + K(++inv.Useq);
            inv.Items[uid] = new EquipItem { Id = id, Part = part, G = g, Enh = Or(enh, 0), By = "", Lock = T(lockFrom) ? 1 : 0, Got = ++inv.Seq };
            return uid;
        }

        /// <summary>쌓인 칸에서 하나를 떼어 낸다 (I-4). 떼어 낸 것의 uid (없으면 "").</summary>
        static string SplitStack(RulesDb db, SaveState save, string id)
        {
            var inv = save.Inv;
            EquipStack st;
            if (!inv.Stacks.TryGetValue(id, out st) || !(st.N > 0)) return "";
            string part = PartOfId(db, id);
            st.N--;
            double lk = st.Lock;
            if (st.N <= 0) inv.Stacks.Remove(id);
            return NewItem(save, id, part, EquipGrade(db, id, st), 0, lk);
        }

        /// <summary>강화하지 않았고 아무도 끼지 않은 하나는 쌓인 칸으로 돌아간다 (I-4, 04 예외 4).</summary>
        static bool MergeBack(SaveState save, string uid)
        {
            var inv = save.Inv;
            EquipItem it;
            if (!inv.Items.TryGetValue(uid, out it) || T(it.By) || it.Enh > 0) return false;
            EquipStack st;
            if (!inv.Stacks.TryGetValue(it.Id, out st))
            {
                st = new EquipStack { N = 0, G = it.G };
                inv.Stacks[it.Id] = st;
            }
            st.N++;
            st.G = it.G;
            if (T(it.Lock)) st.Lock = 1;
            st.Got = Max(st.Got, it.Got);
            inv.Items.Remove(uid);
            return true;
        }

        /// <summary>장비를 가리키는 열쇠: 하나면 'u:uid', 쌓인 칸이면 's:장비 ID'. 가리키는 것이 없으면 null.</summary>
        public static ItemRef KeyItem(RulesDb db, SaveState save, string key)
        {
            if (key == null) return null;
            if (key.StartsWith("u:", StringComparison.Ordinal))
            {
                EquipItem it;
                if (!save.Inv.Items.TryGetValue(key.Substring(2), out it)) return null;
                return new ItemRef { Key = key, Uid = key.Substring(2), Id = it.Id, Part = it.Part, Grade = it.G, Enh = it.Enh, By = it.By, Lock = it.Lock, N = 1 };
            }
            if (key.StartsWith("s:", StringComparison.Ordinal))
            {
                string id = key.Substring(2);
                EquipStack st;
                if (!save.Inv.Stacks.TryGetValue(id, out st) || !(st.N > 0)) return null;
                return new ItemRef { Key = key, Uid = "", Id = id, Part = PartOfId(db, id), Grade = EquipGrade(db, id, st), Enh = 0, By = "", Lock = st.Lock, N = st.N };
            }
            return null;
        }

        /// <summary>04 예외 13: 비율이 높은 것, 강화가 높은 것, 등급이 높은 것, ID 순.</summary>
        static double RankCmp(double ra, double ea, double ga, string ia, double rb, double eb, double gb, string ib)
        {
            double d = rb - ra;
            if (T(d)) return d;
            d = eb - ea;
            if (T(d)) return d;
            d = gb - ga;
            if (T(d)) return d;
            return StrCmp(ia, ib);
        }

        static string EquipName(RulesDb db, string id)
        {
            EquipRow e;
            return db.EquipOf.TryGetValue(id, out e) ? e.Name : id;
        }

        /// <summary>장비 고르기 (scr_equip_select): 그 파츠의 장비 전부. 비율이 높은 순 (3.1). 쌓인 칸은 한 줄이다.</summary>
        public static List<EquipOption> EquipOptions(RulesDb db, SaveState save, string charId, string part)
        {
            var outList = new List<EquipOption>();
            OwnedChar o;
            string cur = save.Chars.TryGetValue(charId, out o) ? o.Eq.Get(part, null) : null;
            if (!T(cur)) cur = "";
            foreach (string uid in save.Inv.Items.Keys())
            {
                EquipItem it = save.Inv.Items[uid];
                if (it.Part != part) continue;
                outList.Add(new EquipOption { Key = "u:" + uid, Uid = uid, Id = it.Id, Part = part, Grade = it.G, Enh = it.Enh, By = it.By, Lock = it.Lock, N = 1, Ratio = EqRatio(db, part, it.G, it.Enh), Cur = uid == cur, Name = EquipName(db, it.Id) });
            }
            foreach (string id in save.Inv.Stacks.Keys())
            {
                EquipStack st = save.Inv.Stacks[id];
                if (PartOfId(db, id) != part || !(st.N > 0)) continue;
                double g = EquipGrade(db, id, st);
                outList.Add(new EquipOption { Key = "s:" + id, Uid = "", Id = id, Part = part, Grade = g, Enh = 0, By = "", Lock = st.Lock, N = st.N, Ratio = EqRatio(db, part, g, 0), Cur = false, Name = EquipName(db, id) });
            }
            JsSort.Sort(outList, (a, b) => RankCmp(a.Ratio, a.Enh, a.Grade, a.Id, b.Ratio, b.Enh, b.Grade, b.Id));
            return outList;
        }

        /// <summary>낀다 (Q-1, Q-4, Q-5). 다른 캐릭터가 낀 것이면 그 캐릭터에게서 벗긴다 (묻는 것은 화면이 한다). 원래 낀 장비는 인벤토리로 돌아간다.</summary>
        public static EquipOnResult EquipOn(RulesDb db, SaveState save, string charId, string key)
        {
            OwnedChar o;
            bool owned = save.Chars.TryGetValue(charId, out o);
            ItemRef x = KeyItem(db, save, key);
            if (!owned) return new EquipOnResult { Ok = false, Reason = "not_owned" };
            if (x == null) return new EquipOnResult { Ok = false, Reason = "none" };
            if (T(x.Uid) && x.By == charId) return new EquipOnResult { Ok = false, Reason = "same" };
            string uid = T(x.Uid) ? x.Uid : SplitStack(db, save, x.Id);
            var items = save.Inv.Items;
            EquipItem it = items[uid];
            string from = it.By;
            if (T(from))
            {
                OwnedChar f;
                if (save.Chars.TryGetValue(from, out f) && f.Eq.Get(it.Part, null) == uid) f.Eq.Remove(it.Part);
            }
            string old = o.Eq.Get(it.Part, null);
            EquipItem oldIt;
            if (T(old) && items.TryGetValue(old, out oldIt))
            {
                oldIt.By = "";
                MergeBack(save, old);
            }
            it.By = charId;
            o.Eq[it.Part] = uid;
            return new EquipOnResult { Ok = true, Reason = "", Uid = uid, From = from, Part = it.Part };
        }

        /// <summary>벗긴다 (Q-6).</summary>
        public static OkReason EquipOff(RulesDb db, SaveState save, string charId, string part)
        {
            OwnedChar o;
            if (!save.Chars.TryGetValue(charId, out o) || !T(o.Eq.Get(part, null))) return new OkReason(false, "empty");
            string uid = o.Eq[part];
            o.Eq.Remove(part);
            EquipItem it;
            if (save.Inv.Items.TryGetValue(uid, out it))
            {
                it.By = "";
                MergeBack(save, uid);
            }
            return new OkReason(true, "");
        }

        /// <summary>그 캐릭터가 그 파츠에 낀 장비의 uid (없으면 "").</summary>
        public static string EquipWorn(SaveState save, string charId, string part)
        {
            OwnedChar o;
            if (!save.Chars.TryGetValue(charId, out o) || o.Eq == null) return "";
            string uid = o.Eq.Get(part, null);
            return T(uid) && save.Inv.Items.ContainsKey(uid) ? uid : "";
        }

        /// <summary>비교 (3.1의 2): 이 장비를 끼면 그 능력치의 비율이 몇 %p 바뀌는가.</summary>
        public static double EquipDiff(RulesDb db, SaveState save, string charId, string part, string key)
        {
            ItemRef x = KeyItem(db, save, key);
            string w = EquipWorn(save, charId, part);
            EquipItem it = T(w) ? save.Inv.Items[w] : null;
            return (x != null ? EqRatio(db, part, x.Grade, x.Enh) : 0) - (it != null ? EqRatio(db, part, it.G, it.Enh) : 0);
        }

        /// <summary>장비 강화에 드는 골드: equip_enh의 (등급, 지금 단계) 줄. 없거나 0 이하면 0.</summary>
        public static double EqEnhCost(RulesDb db, double grade, double level)
        {
            double v;
            return db.EqCost.TryGetValue(K(grade) + "_" + K(level), out v) && v > 0 ? v : 0;
        }

        /// <summary>
        /// 장비 강화의 계획 (U-1 ~ U-6). times: 강화할 단계 수 (거짓이면 1). <see cref="double.PositiveInfinity"/>는 HTML의 'all'(최대까지)이다.
        /// </summary>
        public static EqEnhPlan EqEnhPlanOf(RulesDb db, SaveState save, string key, double times)
        {
            ItemRef x = KeyItem(db, save, key);
            if (x == null) return new EqEnhPlan { Ok = false, Reason = "none" };
            double max = db.EqEnhMax;
            if (x.Enh >= max) return new EqEnhPlan { Ok = false, Reason = "max", From = x.Enh, To = x.Enh };
            double gold = 0, lv = x.Enh;
            double want = double.IsPositiveInfinity(times) ? max - x.Enh : Max(1, Floor(Or(times, 1)));
            double next = EqEnhCost(db, x.Grade, x.Enh);
            while (lv < max && lv - x.Enh < want)
            {
                double c = EqEnhCost(db, x.Grade, lv);
                if (!(c > 0) || gold + c > save.Cur.Gold) break;
                gold += c;
                lv++;
            }
            double steps = lv - x.Enh;
            return new EqEnhPlan { Ok = steps > 0, Reason = steps > 0 ? "" : "no_gold", Steps = steps, Gold = gold, From = x.Enh, To = lv, Lack = steps > 0 ? 0 : Max(0, next - save.Cur.Gold), Next = next };
        }

        /// <summary>장비 강화. 쌓인 칸이면 하나가 떨어져 나와 강화된다 (05 예외 7).</summary>
        public static EquipEnhanceResult EquipEnhance(RulesDb db, SaveState save, string key, double times)
        {
            EqEnhPlan p = EqEnhPlanOf(db, save, key, times);
            if (!p.Ok) return new EquipEnhanceResult { Ok = false, Reason = p.Reason, Lack = p.Lack, Steps = 0, Gold = 0 };
            ItemRef x = KeyItem(db, save, key);
            string uid = T(x.Uid) ? x.Uid : SplitStack(db, save, x.Id);
            EquipItem it = save.Inv.Items[uid];
            save.Cur.Gold -= p.Gold;
            it.Enh = p.To;
            return new EquipEnhanceResult { Ok = true, Reason = "", Uid = uid, Key = "u:" + uid, Steps = p.Steps, Gold = p.Gold, From = p.From, To = p.To };
        }

        /// <summary>강화에 쓴 골드 (U-7, P-1의 환급).</summary>
        public static double EqSpent(RulesDb db, double grade, double enh)
        {
            double s = 0;
            for (double l = 0; l < enh; l++) s += EqEnhCost(db, grade, l);
            return s;
        }

        public static double ItemSellGold(RulesDb db, EquipItem it)
        {
            return SellGold(db, it.G) + Floor(db.SellRefund * EqSpent(db, it.G, it.Enh));
        }

        /// <summary>하나씩 둔 장비를 판다. 낀 것과 잠근 것은 팔지 않는다 (P-2, 04 예외 5).</summary>
        public static SellResult SellItem(RulesDb db, SaveState save, string uid)
        {
            EquipItem it;
            if (!save.Inv.Items.TryGetValue(uid, out it)) return new SellResult { Ok = false, Reason = "none" };
            if (T(it.By)) return new SellResult { Ok = false, Reason = "worn" };
            if (T(it.Lock)) return new SellResult { Ok = false, Reason = "locked" };
            double gold = ItemSellGold(db, it);
            save.Inv.Items.Remove(uid);
            save.Cur.Gold += gold;
            return new SellResult { Ok = true, Reason = "", Gold = gold, N = 1 };
        }

        public static bool SetItemLock(SaveState save, string uid, bool on)
        {
            EquipItem it;
            if (!save.Inv.Items.TryGetValue(uid, out it)) return false;
            it.Lock = on ? 1 : 0;
            return true;
        }

        /// <summary>끼지 않은 장비(쌓인 칸은 수만큼)를 파츠마다 모은다. keep: 건드려도 되는 캐릭터들(그들이 낀 것도 넣는다).</summary>
        public static List<FreeUnit> FreeUnits(RulesDb db, SaveState save, string part, IList<string> keep)
        {
            var outList = new List<FreeUnit>();
            foreach (string uid in save.Inv.Items.Keys())
            {
                EquipItem it = save.Inv.Items[uid];
                if (it.Part != part) continue;
                if (T(it.By) && !keep.Contains(it.By)) continue;
                outList.Add(new FreeUnit { Key = "u:" + uid, Uid = uid, Id = it.Id, Grade = it.G, Enh = it.Enh, By = it.By, Ratio = EqRatio(db, part, it.G, it.Enh) });
            }
            foreach (string id in save.Inv.Stacks.Keys())
            {
                EquipStack st = save.Inv.Stacks[id];
                if (PartOfId(db, id) != part) continue;
                double g = EquipGrade(db, id, st), n = Min(st.N, Max(1, keep.Count));
                for (int i = 0; i < n; i++)
                    outList.Add(new FreeUnit { Key = "s:" + id, Uid = "", Id = id, Grade = g, Enh = 0, By = "", Ratio = EqRatio(db, part, g, 0) });
            }
            JsSort.Sort(outList, (a, b) => RankCmp(a.Ratio, a.Enh, a.Grade, a.Id, b.Ratio, b.Enh, b.Grade, b.Id));
            return outList;
        }

        static FreeUnit FirstFree(List<FreeUnit> units)
        {
            foreach (FreeUnit u in units) if (!T(u.By)) return u;
            return null;
        }

        /// <summary>A-1 추천 장착 (캐릭터 한 명): 네 칸마다, 아무도 끼지 않은 것과 지금 낀 것 가운데 비율이 가장 높은 것. 같으면 지금 것을 둔다 (A-3).</summary>
        public static OkChanged RecommendEquip(RulesDb db, SaveState save, string charId)
        {
            if (!save.Chars.ContainsKey(charId)) return new OkChanged { Ok = false };
            var r = new OkChanged { Ok = true };
            foreach (string p in RulesDb.Parts)
            {
                string w = EquipWorn(save, charId, p);
                EquipItem cur = T(w) ? save.Inv.Items[w] : null;
                double cr = cur != null ? EqRatio(db, p, cur.G, cur.Enh) : -1;
                FreeUnit best = FirstFree(FreeUnits(db, save, p, new string[0]));
                if (best != null && best.Ratio > cr + 1e-12)
                {
                    EquipOn(db, save, charId, best.Key);
                    r.Changed.Add(p);
                }
            }
            return r;
        }

        /// <summary>
        /// A-2 덱 추천 장착 (Direction/06 10차 1.4: 덱 전투력이 가장 오르는 것으로). 덱 밖의 캐릭터가 낀 것은 건드리지 않는다 (A-3, 04 예외 12).
        /// 파츠마다 좋은 장비부터, 덱 전투력이 가장 많이 오르는 자리에 하나씩 놓는다. 비율이 같으면 지금 낀 것을 그대로 둔다. 바뀐 캐릭터들을 돌려준다.
        /// </summary>
        public static OkChanged RecommendDeckEquip(RulesDb db, SaveState save)
        {
            var deck = new List<string>(save.Deck);
            int n = deck.Count;
            double acc = AccMult(db, save);
            if (n == 0) return new OkChanged { Ok = false };
            var units = new Dictionary<string, List<FreeUnit>>(StringComparer.Ordinal);
            var idx = new Dictionary<string, int>(StringComparer.Ordinal);
            var give = new Dictionary<string, double[]>(StringComparer.Ordinal);   // give[파츠][자리] = 비율
            foreach (string p in RulesDb.Parts)
            {
                List<FreeUnit> all = FreeUnits(db, save, p, deck);
                units[p] = all.GetRange(0, Math.Min(n, all.Count));
                idx[p] = 0;
                var g = new double[n];
                for (int i = 0; i < n; i++) g[i] = -1;
                give[p] = g;
            }
            Func<double> cpNow = () =>
            {
                var parts = new List<CpPart>(n);
                for (int i = 0; i < n; i++)
                {
                    var m = new EqMultiplier();
                    foreach (string p in RulesDb.Parts) if (give[p][i] > 0) AddStat(m, EqStatOf(db, p), give[p][i]);
                    parts.Add(CpPartOf(db, CharStats(db, deck[i], save.Chars[deck[i]].Enh, acc, m)));
                }
                return CpOfParts(db, parts);
            };
            for (;;)
            {
                string bestP = null;
                int bestI = -1;
                double bestGain = 0, baseCp = cpNow();
                foreach (string p in RulesDb.Parts)
                {
                    if (idx[p] >= units[p].Count) continue;
                    FreeUnit u = units[p][idx[p]];
                    for (int i = 0; i < n; i++)
                    {
                        if (give[p][i] >= 0) continue;
                        give[p][i] = u.Ratio;
                        double gain = cpNow() - baseCp;
                        give[p][i] = -1;
                        if (bestP == null || gain > bestGain + 1e-9)
                        {
                            bestP = p;
                            bestI = i;
                            bestGain = gain;
                        }
                    }
                }
                if (bestP == null) break;
                give[bestP][bestI] = units[bestP][idx[bestP]].Ratio;
                idx[bestP]++;
            }
            // 정한 비율을 실제 장비로 바꾼다: 지금 낀 것의 비율이 같으면 그대로 둔다
            var changed = new JsDict<double>();
            foreach (string p in RulesDb.Parts)
            {
                double[] want = (double[])give[p].Clone();
                var keepIt = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    string w = EquipWorn(save, deck[i], p);
                    EquipItem it = T(w) ? save.Inv.Items[w] : null;
                    keepIt[i] = it != null && want[i] > 0 && Math.Abs(EqRatio(db, p, it.G, it.Enh) - want[i]) < 1e-12;
                }
                var off = new List<KeyValuePair<string, string>>();   // [캐릭터, uid]
                for (int i = 0; i < n; i++)
                {
                    string id = deck[i];
                    if (!keepIt[i] && T(EquipWorn(save, id, p)))
                    {
                        string w = EquipWorn(save, id, p);
                        save.Inv.Items[w].By = "";
                        save.Chars[id].Eq.Remove(p);
                        off.Add(new KeyValuePair<string, string>(id, w));
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    string id = deck[i];
                    if (keepIt[i] || !(want[i] > 0)) continue;
                    var pool = new List<FreeUnit>();
                    foreach (FreeUnit u in FreeUnits(db, save, p, new string[0]))
                        if (!T(u.By) && Math.Abs(u.Ratio - want[i]) < 1e-12) pool.Add(u);
                    string prevUid = null;
                    foreach (var x in off)
                        if (x.Key == id)
                        {
                            prevUid = x.Value;
                            break;
                        }
                    FreeUnit pick = null;
                    if (prevUid != null) foreach (FreeUnit u in pool) if (u.Uid == prevUid) { pick = u; break; }
                    if (pick == null && pool.Count > 0) pick = pool[0];
                    if (pick != null) EquipOn(db, save, id, pick.Key);
                    if (prevUid == null || pick == null || pick.Uid != prevUid) changed[id] = 1;
                }
                foreach (var x in off)
                {
                    if (!T(save.Chars[x.Key].Eq.Get(p, null))) changed[x.Key] = 1;
                    EquipItem it;
                    if (save.Inv.Items.TryGetValue(x.Value, out it) && !T(it.By)) MergeBack(save, x.Value);
                }
            }
            return new OkChanged { Ok = true, Changed = changed.Keys() };
        }

        /// <summary>칸에 초록 ▲: 아무도 끼지 않은 장비 가운데 지금 낀 것보다 비율이 높은 것이 있다 (화면_지도 9장).</summary>
        public static bool EquipBetter(RulesDb db, SaveState save, string charId, string part)
        {
            string w = EquipWorn(save, charId, part);
            EquipItem it = T(w) ? save.Inv.Items[w] : null;
            double cr = it != null ? EqRatio(db, part, it.G, it.Enh) : 0;
            FreeUnit best = FirstFree(FreeUnits(db, save, part, new string[0]));
            return best != null && best.Ratio > cr + 1e-12;
        }
    }
}
