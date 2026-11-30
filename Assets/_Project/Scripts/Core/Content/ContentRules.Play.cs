using System;
using System.Collections.Generic;
using PD.Core.Rules;

namespace PD.Core.Content
{
    public static partial class ContentRules
    {
        // ───── 반복 던전 (RD, 표 9 rd_reward) ── dungeon: gold, equip ─────

        static double RdEntry(ContentDb db)
        {
            return Or(Cfg(db).RdEntryPerDay, 3);
        }

        static ContentRewardRow RdRewardRow(ContentDb db, string dungeon, JsNode tier)
        {
            if (db.RdReward == null) return null;
            string key = "rd_" + dungeon;
            foreach (ContentRewardRow r in db.RdReward) if (r.Dungeon == key && tier.IsNumber && r.Tier == tier.NumberValue) return r;
            return null;
        }

        public static List<ContentGrant> RdReward(ContentDb db, SaveState save, string dungeon, double tier, string part)
        {
            return RdReward(db, save, dungeon, Num(tier), part);
        }

        /// <summary>
        /// 반복 던전 한 단계의 보상. 장비 던전은 고른 파츠의 상자 amount개 (part가 비면 저장의 파츠),
        /// 골드 던전은 amount판 × base_gold_run × ref 스테이지의 보상 배율.
        /// </summary>
        static List<ContentGrant> RdReward(ContentDb db, SaveState save, string dungeon, JsNode tier, string part)
        {
            var list = new List<ContentGrant>();
            ContentRewardRow r = RdRewardRow(db, dungeon, tier);
            if (r == null) return list;
            StageRow refRow = GameRules.StageRow(db.Rules, r.RefStageId);
            if (dungeon == "equip")
            {
                list.Add(new ContentGrant("box", "box_" + (T(part) ? part : Cc(db, save).Get("rd").Get("part").ToJsString()), Math.Floor(r.Amount)));
                return list;
            }
            list.Add(RowGrant(db, save, new ContentRewardRow { Id = "gold", Amount = r.Amount, Unit = r.Unit }, refRow != null ? refRow.RewardMult : 1));
            return list;
        }

        public static RdInfo RdInfo(ContentDb db, SaveState save, string dungeon)
        {
            JsNode c = Cc(db, save), rd = c.Get("rd");
            JsNode best = Or0(rd.Get("best").Get(dungeon)), left = rd.Get("left").Get(dungeon);
            double cnt = GameRules.RdTierCnt(db.Rules, dungeon);
            return new RdInfo
            {
                Open = Unlocked(db, save, "rd_" + dungeon), Left = left.IsUndefined ? Num(RdEntry(db)) : left, Max = RdEntry(db), Best = best,
                Top = JsMath.Min(cnt, JsOps.Add(best, Num(1)).ToNumber()), Cnt = cnt, Part = rd.Get("part").ToJsString(),
            };
        }

        /// <summary>반복 던전을 이겼다: 횟수 하나를 쓰고 보상 (이긴 판만 횟수를 쓴다, RD-4). 남은 횟수가 없거나 열리지 않은 단계면 null.</summary>
        public static JsDict<double> RdWin(ContentDb db, SaveState save, string dungeon, double tier, string part, IRandom rand)
        {
            JsNode c = Cc(db, save), rd = c.Get("rd");
            RdInfo inf = RdInfo(db, save, dungeon);
            if (JsOps.Lt(inf.Left, 1) || tier > inf.Top) return null;
            rd.Get("left").Set(dungeon, Num(inf.Left.ToNumber() - 1));
            if (JsOps.Gt(Num(tier), Or0(rd.Get("best").Get(dungeon)))) rd.Get("best").Set(dungeon, Num(tier));
            JsDict<double> got = Grant(db, save, RdReward(db, save, dungeon, Num(tier), part), rand);
            Bump(db, save, "rd_run", Num(1));
            Stat(db, save, "rd_run", Num(1));
            AchAdd(db, save, "ach_rd_run", 1);
            return got;
        }

        /// <summary>소탕: 깬 가장 높은 단계의 보상을 한 번(all이면 남은 횟수만큼).</summary>
        public static RdSweepResult RdSweep(ContentDb db, SaveState save, string dungeon, bool all, IRandom rand)
        {
            JsNode c = Cc(db, save), rd = c.Get("rd");
            RdInfo inf = RdInfo(db, save, dungeon);
            if (JsOps.Lt(inf.Best, 1) || JsOps.Lt(inf.Left, 1)) return null;
            JsNode n = all ? inf.Left : Num(1);
            var got = new JsDict<double>();
            for (int i = 0; JsOps.Lt(Num(i), n); i++) MergeGot(got, Grant(db, save, RdReward(db, save, dungeon, inf.Best, rd.Get("part").ToJsString()), rand));
            rd.Get("left").Set(dungeon, Num(inf.Left.ToNumber() - n.ToNumber()));
            Bump(db, save, "rd_run", n);
            Stat(db, save, "rd_run", n);
            AchAdd(db, save, "ach_rd_run", n);
            return new RdSweepResult { N = n, Got = got };
        }

        public static void RdSetPart(ContentDb db, SaveState save, string part)
        {
            if (Array.IndexOf(RulesDb.Parts, part) >= 0) Cc(db, save).Get("rd").Set("part", JsNode.Str(part));
        }

        // ───── 끝없는 탑 (TW, 표 10 tower, 표 11 tower_reward) ── 늘 다음 층. 횟수 제한 없음, 소탕 없음 ─────

        static List<ContentRewardRow> TowerRewardRows(ContentDb db, double f)
        {
            double k = ((f - 1) % 100) + 1;
            var list = new List<ContentRewardRow>();
            foreach (ContentRewardRow r in db.TowerReward) if (r.Floor == k) list.Add(r);
            return list;
        }

        /// <summary>그 층을 처음 깼을 때의 보상. 골드는 층의 ref 스테이지의 보상 배율 (TW-9의 tower_gold_step은 밸런스가 0).</summary>
        public static List<ContentGrant> TowerReward(ContentDb db, SaveState save, double f)
        {
            TierRow fr = GameRules.TowerFloorRow(db.Rules, f);
            StageRow refRow = fr != null ? GameRules.StageRow(db.Rules, fr.RefStageId) : null;
            double rm = refRow != null ? refRow.RewardMult : 1, step = Or(db.TowerGoldStep, 0);
            double gm = step > 0 ? JsMath.Pow(step, Math.Floor((f - 1) / 100)) : 1;
            return RewardOf(db, save, TowerRewardRows(db, f), rm * gm);
        }

        public static TowerInfo TowerInfo(ContentDb db, SaveState save)
        {
            JsNode c = Cc(db, save);
            double best = c.Get("tower_floor").ToNumber();
            return new TowerInfo { Open = Unlocked(db, save, "tower"), Best = best, Next = best + 1 };
        }

        /// <summary>탑 f층을 이겼다 (늘 다음 층, TW-2. 아니면 null).</summary>
        public static JsDict<double> TowerWin(ContentDb db, SaveState save, double f, IRandom rand)
        {
            JsNode c = Cc(db, save);
            if (!(f == c.Get("tower_floor").ToNumber() + 1)) return null;
            c.Set("tower_floor", Num(f));
            JsDict<double> got = Grant(db, save, TowerReward(db, save, f), rand);
            Bump(db, save, "tower_floor", Num(1));
            return got;
        }

        // ───── 잭팟 타임 (JT, 표 14 cfg_jackpot, cfg_daily.jackpot_hours) ── 기기 시각. 시각을 되돌리면 CC-2의 시각 ─────

        public static JackpotCfg JpCfg(ContentDb db)
        {
            return db.Jackpot;
        }

        public static JackpotState JackpotState(ContentDb db, SaveState save, double now)
        {
            double t = Clock(db, save, now);
            DailyCfg cfg = Cfg(db);
            List<double[]> hrs = cfg.JackpotHours ?? new List<double[]>();
            double notice = Or(cfg.JackpotNoticeSec, 600) * 1000, dk = DayKey(db, t);
            double mid = JsDate.LocalMidnight(db.Zone, t);
            for (int i = 0; i < hrs.Count; i++)
            {
                double s = mid + hrs[i][0] * H * 1000, e = mid + hrs[i][1] * H * 1000;
                if (t >= s && t < e) return new JackpotState { On = true, Slot = i, Key = K(dk) + ":" + i, Left = (e - t) / 1000, Mult = db.Jackpot.Mult };
                if (t >= s - notice && t < s) return new JackpotState { On = false, Soon = true, Slot = i, Left = (s - t) / 1000 };
            }
            return new JackpotState();
        }

        /// <summary>잭팟 시간대마다 한 번 주는 구슬. 켜지지 않았거나 1-1 전이면 null.</summary>
        public static JackpotGiftInfo JackpotGiftInfo(ContentDb db, SaveState save, double now)
        {
            JackpotState st = JackpotState(db, save, now);
            JsNode c = Cc(db, save);
            if (!st.On || LastClearRow(db, save) == null) return null;   // 1-1 전에는 없다
            if (JsOps.Is(c.Get("jackpot_gift_key"), st.Key)) return new JackpotGiftInfo { Taken = true, Key = st.Key };
            return new JackpotGiftInfo { Taken = false, Key = st.Key, Ball = Math.Floor(RunBalls(db, save) * db.Jackpot.GiftBallRun) };
        }

        /// <summary>그 구슬의 값은 가장 최근에 깬 스테이지의 reward_mult (JT-3).</summary>
        public static JsDict<double> JackpotGift(ContentDb db, SaveState save, double now)
        {
            JackpotGiftInfo g = JackpotGiftInfo(db, save, now);
            if (g == null || g.Taken) return null;
            Cc(db, save).Set("jackpot_gift_key", JsNode.Str(g.Key));
            return Grant(db, save, new List<ContentGrant> { new ContentGrant("cur", "ball", g.Ball) }, null);
        }

        /// <summary>
        /// 쏘는 순간 잭팟인가 (JT-4): 배수(아니면 0). 한 시간대에 앞의 jackpot_ball_cap개에만 붙는다 (밸런스).
        /// 발사 배수 k인 구슬은 k개로 센다 (16차 1.7, 총괄의 가정).
        /// </summary>
        public static double JackpotShot(ContentDb db, SaveState save, double now, double k)
        {
            JackpotState st = JackpotState(db, save, now);
            if (!st.On) return 0;
            JsNode c = Cc(db, save);
            double cap = Or(db.Jackpot.BallCap, 0);
            JsNode used = Or0(c.Get("jp_used").Get(st.Key));
            if (cap > 0 && JsOps.Ge(used, cap)) return 0;
            var jp = JsNode.NewObject();                                     // 지난 시간대의 수는 지운다
            c.Set("jp_used", jp);
            jp.Set(st.Key, JsOps.Add(used, Num(k)));
            AchAdd(db, save, "ach_jackpot_shot", k);
            string dk = st.Key.Substring(0, st.Key.IndexOf(':'));
            if (!c.Get("jp_days").Get(dk).Truthy())
            {
                var days = JsNode.NewObject();
                c.Set("jp_days", days);
                days.Set(dk, Num(1));
                AchAdd(db, save, "ach_jackpot_day", 1);
            }
            return st.Mult;
        }

        /// <summary>이 시간대의 잭팟 연출을 아직 보이지 않았으면 그 시간대의 열쇠, 아니면 null.</summary>
        public static string JackpotFxDue(ContentDb db, SaveState save, double now)
        {
            JackpotState st = JackpotState(db, save, now);
            return st.On && !JsOps.Is(Cc(db, save).Get("jackpot_fx_key"), st.Key) ? st.Key : null;
        }

        public static void JackpotFxSeen(ContentDb db, SaveState save, string key)
        {
            Cc(db, save).Set("jackpot_fx_key", S(key));
        }

        // ───── 업적 (AC, 표 15 achieve, 표 16 achieve_tier) ── state는 지금의 값, sum은 들어간 뒤로 쌓은 수, max는 가장 컸던 값 ─────

        static List<AchieveRow> AchRows(ContentDb db)
        {
            var list = new List<AchieveRow>();
            foreach (AchieveRow r in db.Achieve) if (r.Use == 1) list.Add(r);
            return list;
        }

        public static void AchAdd(ContentDb db, SaveState save, string id, double n)
        {
            AchAdd(db, save, id, Num(n));
        }

        public static void AchAdd(ContentDb db, SaveState save, string id, JsNode n)
        {
            if (!JsOps.Gt(n, 0)) return;
            JsNode a = Cc(db, save).Get("ach_cnt");
            a.Set(id, JsOps.Add(Or0(a.Get(id)), n));
        }

        public static void AchMax(ContentDb db, SaveState save, string id, double v)
        {
            JsNode a = Cc(db, save).Get("ach_cnt");
            if (JsOps.Gt(Num(v), Or0(a.Get(id)))) a.Set(id, Num(v));
        }

        /// <summary>업적의 지금 값 (state는 저장에서 셈, sum과 max는 쌓아 둔 수).</summary>
        public static JsNode AchState(ContentDb db, SaveState save, string id)
        {
            RulesDb R = db.Rules;
            var chars = new List<string>();
            foreach (string k in save.Chars.Keys())
            {
                CharRow cr;
                if (R.CharOf.TryGetValue(k, out cr) && cr.Hp > 0) chars.Add(k);
            }
            JsNode c = Cc(db, save);
            switch (id)
            {
                case "ach_chapter":
                case "ach_boss_clear":
                {
                    StageRow r = LastClearRow(db, save);
                    return Num(r != null ? (r.Stage >= 10 ? r.Chapter : r.Chapter - 1) : 0);
                }
                case "ach_stage_clear": return Num(GameRules.ClearedCount(R, save));
                case "ach_tower": return c.Get("tower_floor");
                case "ach_rd_gold": return Or0(c.Get("rd").Get("best").Get("gold"));
                case "ach_rd_equip": return Or0(c.Get("rd").Get("best").Get("equip"));
                case "ach_char_own": return Num(chars.Count);
                case "ach_char_rare": return Num(GradeCount(R, chars, 3));
                case "ach_char_epic": return Num(GradeCount(R, chars, 4));
                case "ach_char_legend": return Num(GradeCount(R, chars, 5));
                case "ach_char_mythic": return Num(GradeCount(R, chars, 6));
                case "ach_equip_full":
                {
                    int n = 0;
                    foreach (string k in chars)
                    {
                        bool full = true;
                        foreach (string p in RulesDb.Parts) if (!T(GameRules.EquipWorn(save, k, p))) { full = false; break; }
                        if (full) n++;
                    }
                    return Num(n);
                }
                case "ach_char_enh_max":
                {
                    double m = 0;
                    foreach (string k in chars) m = JsMath.Max(m, Or(save.Chars[k].Enh, 0));
                    return Num(m);
                }
                case "ach_char_99":
                {
                    int n = 0;
                    foreach (string k in chars) if (Or(save.Chars[k].Enh, 0) >= 99) n++;
                    return Num(n);
                }
                case "ach_equip_enh_max":
                {
                    double m = 0;
                    foreach (string u in save.Inv.Items.Keys()) m = JsMath.Max(m, Or(save.Inv.Items[u].Enh, 0));
                    return Num(m);
                }
                case "ach_account_lv": return Num(Or(GameRules.LevelInfo(R, Or(save.Cur.Exp, 0)).Level, 0));
                default: return Or0(c.Get("ach_cnt").Get(id));
            }
        }

        static int GradeCount(RulesDb R, List<string> chars, double g)
        {
            int n = 0;
            foreach (string k in chars) if (R.CharOf[k].Grade >= g) n++;
            return n;
        }

        static List<AchTier> AchTiers(ContentDb db, string id)
        {
            var tiers = new JsDict<AchTier>();
            foreach (ContentRewardRow r in db.AchieveTier)
            {
                if (r.Achieve != id) continue;
                string key = K(r.Tier);
                AchTier t = tiers.Get(key);
                if (t == null)
                {
                    t = new AchTier { Tier = r.Tier, Goal = r.Goal, Rows = new List<ContentRewardRow>() };
                    tiers[key] = t;
                }
                t.Rows.Add(r);
            }
            var keys = new List<double>();
            foreach (string k in tiers.Keys()) keys.Add(JsNum.Parse(k));
            JsSort.Sort(keys, (a, b) => a - b);
            var list = new List<AchTier>();
            foreach (double k in keys) list.Add(tiers.Get(K(k)));
            return list;
        }

        static bool AchEndless(ContentDb db, string id)
        {
            return db.AchEndless.IndexOf(id) >= 0;
        }

        /// <summary>n번째 단계(1부터): 끝없는 업적은 마지막 단계 뒤로 목표 × endless_mult, 보상은 마지막 단계의 것 (AC-4). 없으면 null.</summary>
        public static AchTier AchTierOf(ContentDb db, string id, double n)
        {
            List<AchTier> ts = AchTiers(db, id);
            if (ts.Count == 0) return null;
            if (n <= ts.Count)
            {
                double i = n - 1;
                return i >= 0 && i == Math.Floor(i) ? ts[(int)i] : null;   // JS의 ts[n - 1] (정수가 아니면 undefined)
            }
            if (!AchEndless(db, id)) return null;
            AchTier last = ts[ts.Count - 1];
            double m = Or(db.AchEndlessMult, 2);
            return new AchTier { Tier = n, Goal = last.Goal * JsMath.Pow(m, n - ts.Count), Rows = last.Rows };
        }

        public static List<AchItem> AchView(ContentDb db, SaveState save)
        {
            JsNode c = Cc(db, save);
            var list = new List<AchItem>();
            foreach (AchieveRow a in AchRows(db))
            {
                JsNode got = Or0(c.Get("ach_claimed").Get(a.Id));
                AchTier nx = AchTierOf(db, a.Id, JsOps.Add(got, Num(1)).ToNumber());
                JsNode v = AchState(db, save, a.Id);
                list.Add(new AchItem
                {
                    Id = a.Id, Name = a.Name, Group = a.Group, Value = v, Claimed = got, Next = nx != null ? nx.Tier : 0, Goal = nx != null ? nx.Goal : 0, Done = nx == null,
                    Can = nx != null && JsOps.Ge(v, nx.Goal), Reward = nx != null ? RewardOf(db, save, nx.Rows) : new List<ContentGrant>(), Total = AchTiers(db, a.Id).Count,
                    Endless = AchEndless(db, a.Id),
                });
            }
            return list;
        }

        /// <summary>받기: 낮은 단계부터 차례로 (AC-2). all이 아니면 하나, all이면 이룬 단계 전부. 받은 것이 없으면 null.</summary>
        public static JsDict<double> AchClaim(ContentDb db, SaveState save, string id, bool all, IRandom rand)
        {
            JsNode c = Cc(db, save);
            var got = new JsDict<double>();
            int n = 0;
            for (;;)
            {
                JsNode k = JsOps.Add(Or0(c.Get("ach_claimed").Get(id)), Num(1));
                AchTier t = AchTierOf(db, id, k.ToNumber());
                if (t == null || JsOps.Lt(AchState(db, save, id), t.Goal)) break;
                c.Get("ach_claimed").Set(id, k);
                MergeGot(got, Grant(db, save, RewardOf(db, save, t.Rows), rand));
                n++;
                if (!all) break;
            }
            return n > 0 ? got : null;
        }

        public static JsDict<double> AchClaimGroup(ContentDb db, SaveState save, string group, IRandom rand)
        {
            var got = new JsDict<double>();
            bool any = false;
            foreach (AchieveRow a in AchRows(db))
            {
                if (a.Group != group) continue;
                JsDict<double> g = AchClaim(db, save, a.Id, true, rand);
                if (g != null)
                {
                    MergeGot(got, g);
                    any = true;
                }
            }
            return any ? got : null;
        }
    }
}
