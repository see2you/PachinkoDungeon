using System.Collections.Generic;
using PD.Core.Rules;

namespace PD.Core.Content
{
    public static partial class ContentRules
    {
        // ───── 미션 (MS) ── 줄은 명세 표 3(cfg_daily.mission_spec), 목표는 밸런스 mission.goal_cnt ─────

        static readonly List<MissionSpecRow> NoMissions = new List<MissionSpecRow>();

        static List<MissionSpecRow> MissionRows(ContentDb db)
        {
            List<MissionSpecRow> rows = Cfg(db).MissionSpec ?? NoMissions;
            foreach (MissionSpecRow r in rows) r.N = Or(db.MissionGoal.Get(r.Id ?? "undefined", double.NaN), 1);
            return rows;
        }

        /// <summary><c>missionRows(db).find(r =&gt; r.id === id)</c></summary>
        static MissionSpecRow MissionOf(ContentDb db, JsNode id)
        {
            if (!id.IsString) return null;
            foreach (MissionSpecRow r in MissionRows(db)) if (r.Id == id.StringValue) return r;
            return null;
        }

        static void OpenMissions(ContentDb db, SaveState save, string period, double key)
        {
            JsNode m = Cc(db, save).Get("ms");
            var list = JsNode.NewArray();
            foreach (MissionSpecRow r in MissionRows(db))
            {
                if (r.Period != period || T(r.AltOnly)) continue;
                list.Add(S(T(r.UnlockStage) && !GameRules.StageCleared(db.Rules, save, r.UnlockStage) && T(r.AltId) ? r.AltId : r.Id));   // MS-4
            }
            bool daily = period == "daily";
            JsNode prog = m.Get("prog"), claimed = m.Get("claimed");
            foreach (JsNode id in m.Get(daily ? "list_d" : "list_w").Items)
            {
                Del(prog, id.ToJsString());
                Del(claimed, id.ToJsString());
            }
            if (daily)
            {
                m.Set("list_d", list);
                m.Set("point_d", Num(0));
                m.Set("tier_d", JsNode.NewArray());
                m.Set("day_key", Num(key));
                m.Set("all_d", JsNode.False);
            }
            else
            {
                m.Set("list_w", list);
                m.Set("point_w", Num(0));
                m.Set("tier_w", JsNode.NewArray());
                m.Set("week_key", Num(key));
            }
            foreach (JsNode id in list.Items)
            {
                prog.Set(id.ToJsString(), Num(0));
                Del(claimed, id.ToJsString());
            }
        }

        public static bool Bump(ContentDb db, SaveState save, string type, double n, string period = null)
        {
            return Bump(db, save, type, Num(n), period);
        }

        /// <summary>미션의 진행을 n만큼 (목표까지). 일일 미션을 다 끝내면 주간의 daily_all을 하나. 바뀐 것이 있으면 true.</summary>
        public static bool Bump(ContentDb db, SaveState save, string type, JsNode n, string period = null)
        {
            JsNode m = Cc(db, save).Get("ms");
            bool changed = false;
            JsNode prog = m.Get("prog");
            var ids = new List<JsNode>(m.Get("list_d").Items);
            ids.AddRange(m.Get("list_w").Items);
            foreach (JsNode id in ids)
            {
                MissionSpecRow r = MissionOf(db, id);
                if (r == null || r.Type != type || (T(period) && r.Period != period)) continue;
                JsNode before = Or0(At(prog, id));
                double after = JsMath.Min(r.N, JsOps.Add(before, n).ToNumber());
                if (!JsOps.StrictEquals(Num(after), before))
                {
                    prog.Set(id.ToJsString(), Num(after));
                    changed = true;
                }
            }
            JsNode listD = m.Get("list_d");
            if (!m.Get("all_d").Truthy() && listD.Items.Count > 0 && EveryDone(db, m, listD))
            {
                m.Set("all_d", JsNode.True);
                Bump(db, save, "daily_all", Num(1), "weekly");
                changed = true;
            }
            return changed;
        }

        static bool EveryDone(ContentDb db, JsNode m, JsNode list)
        {
            foreach (JsNode id in list.Items)
            {
                MissionSpecRow r = MissionOf(db, id);
                if (r == null || !JsOps.Ge(Or0(At(m.Get("prog"), id)), r.N)) return false;
            }
            return true;
        }

        /// <summary>단계 상자 (표 4 mission_tier)의 점수들, 작은 것부터.</summary>
        static List<double> TierPts(ContentDb db, string period)
        {
            var s = new JsDict<double>();
            foreach (ContentRewardRow r in db.MissionTier) if (r.Period == period) s[K(r.Point)] = 1;
            var pts = new List<double>();
            foreach (string k in s.Keys()) pts.Add(JsNum.Parse(k));
            JsSort.Sort(pts, (a, b) => a - b);
            return pts;
        }

        static List<ContentRewardRow> TierRows(ContentDb db, JsNode period, JsNode pt)
        {
            var list = new List<ContentRewardRow>();
            foreach (ContentRewardRow r in db.MissionTier)
                if (JsOps.StrictEquals(S(r.Period), period) && JsOps.StrictEquals(Num(r.Point), pt)) list.Add(r);
            return list;
        }

        static double MaxPoint(ContentDb db)
        {
            var a = TierPts(db, "daily");
            a.AddRange(TierPts(db, "weekly"));
            if (a.Count == 0) return 100;
            double m = double.NegativeInfinity;
            foreach (double x in a) m = JsMath.Max(m, x);
            return m;
        }

        public static MissionView MissionView(ContentDb db, SaveState save)
        {
            JsNode m = Cc(db, save).Get("ms");
            var d = new List<MissionItem>();
            var w = new List<MissionItem>();
            foreach (JsNode id in m.Get("list_d").Items) d.Add(MissionOne(db, m, id));
            foreach (JsNode id in m.Get("list_w").Items) w.Add(MissionOne(db, m, id));
            List<MissionTierItem> td = Tiers(db, save, m, "daily"), tw = Tiers(db, save, m, "weekly");
            return new MissionView
            {
                Daily = d, Weekly = w, TierD = td, TierW = tw, PointD = m.Get("point_d").ToNumber(), PointW = m.Get("point_w").ToNumber(), MaxPt = MaxPoint(db),
                DotD = CanClaim(d, td), DotW = CanClaim(w, tw),
            };
        }

        static MissionItem MissionOne(ContentDb db, JsNode m, JsNode id)
        {
            MissionSpecRow r = MissionOf(db, id);
            JsNode p = Or0(At(m.Get("prog"), id));
            return new MissionItem
            {
                IdNode = id, Id = id.ToJsString(), Name = r != null ? r.Name : id.ToJsString(), Type = r != null ? r.Type : "", N = r != null ? r.N : 1, Prog = p,
                Done = r != null && JsOps.Ge(p, r.N), Claimed = At(m.Get("claimed"), id).Truthy(), Point = r != null ? r.Point : 0,
            };
        }

        static List<MissionTierItem> Tiers(ContentDb db, SaveState save, JsNode m, string period)
        {
            bool daily = period == "daily";
            double pts = m.Get(daily ? "point_d" : "point_w").ToNumber();
            JsNode got = m.Get(daily ? "tier_d" : "tier_w");
            var list = new List<MissionTierItem>();
            foreach (double pt in TierPts(db, period))
                list.Add(new MissionTierItem { Pt = pt, Open = pts >= pt, Claimed = IndexOfStrict(got, Num(pt)) >= 0, Reward = RewardOf(db, save, TierRows(db, S(period), Num(pt))) });
            return list;
        }

        static bool CanClaim(List<MissionItem> list, List<MissionTierItem> ts)
        {
            foreach (MissionItem x in list) if (x.Done && !x.Claimed) return true;
            foreach (MissionTierItem t in ts) if (t.Open && !t.Claimed) return true;
            return false;
        }

        public static double MissionClaim(ContentDb db, SaveState save, string id)
        {
            return MissionClaim(db, save, S(id));
        }

        /// <summary>끝낸 미션의 점수를 받는다 (받은 점수, 못 받으면 0). 점수는 단계 상자의 가장 큰 점수까지.</summary>
        public static double MissionClaim(ContentDb db, SaveState save, JsNode id)
        {
            JsNode m = Cc(db, save).Get("ms");
            MissionSpecRow r = MissionOf(db, id);
            if (r == null || At(m.Get("claimed"), id).Truthy() || JsOps.Lt(Or0(At(m.Get("prog"), id)), r.N)) return 0;
            m.Get("claimed").Set(id.ToJsString(), Num(1));
            double cap = MaxPoint(db);
            if (r.Period == "daily") m.Set("point_d", Num(JsMath.Min(cap, m.Get("point_d").ToNumber() + r.Point)));
            else m.Set("point_w", Num(JsMath.Min(cap, m.Get("point_w").ToNumber() + r.Point)));
            return r.Point;
        }

        /// <summary>단계 상자 하나 (점수가 모자라거나 받았으면 null).</summary>
        public static JsDict<double> TierClaim(ContentDb db, SaveState save, string period, double pt, IRandom rand)
        {
            JsNode m = Cc(db, save).Get("ms");
            bool daily = period == "daily";
            double pts = m.Get(daily ? "point_d" : "point_w").ToNumber();
            JsNode got = m.Get(daily ? "tier_d" : "tier_w");
            if (IndexOfNum(TierPts(db, period), pt) < 0 || pts < pt || IndexOfStrict(got, Num(pt)) >= 0) return null;
            got.Add(Num(pt));
            return Grant(db, save, RewardOf(db, save, TierRows(db, S(period), Num(pt))), rand);
        }

        /// <summary>모두 받기: 끝낸 미션의 점수와 열린 단계 상자 모두.</summary>
        public static MissionClaimAllResult MissionClaimAll(ContentDb db, SaveState save, string period, IRandom rand)
        {
            JsNode m = Cc(db, save).Get("ms");
            JsNode list = m.Get(period == "daily" ? "list_d" : "list_w");
            var got = new JsDict<double>();
            double pts = 0;
            foreach (JsNode id in list.Items) pts += MissionClaim(db, save, id);
            foreach (double pt in TierPts(db, period))
            {
                JsDict<double> g = TierClaim(db, save, period, pt, rand);
                if (g != null) MergeGot(got, g);
            }
            return new MissionClaimAllResult { Points = pts, Got = got };
        }

        /// <summary>날·주가 바뀔 때: 받지 않은 미션의 점수로 열렸을 단계 상자를 pending에 (다음에 켜면 준다).</summary>
        static void CollectPending(ContentDb db, SaveState save, string period)
        {
            JsNode m = Cc(db, save).Get("ms");
            bool daily = period == "daily";
            JsNode list = m.Get(daily ? "list_d" : "list_w");
            double cap = MaxPoint(db), pts = m.Get(daily ? "point_d" : "point_w").ToNumber();
            JsNode got = m.Get(daily ? "tier_d" : "tier_w");
            foreach (JsNode id in list.Items)
            {
                MissionSpecRow r = MissionOf(db, id);
                if (r != null && !At(m.Get("claimed"), id).Truthy() && JsOps.Ge(Or0(At(m.Get("prog"), id)), r.N)) pts = JsMath.Min(cap, pts + r.Point);
            }
            foreach (double pt in TierPts(db, period))
            {
                if (pts >= pt && IndexOfStrict(got, Num(pt)) < 0)
                {
                    var p = JsNode.NewObject();
                    p.Set("period", JsNode.Str(period));
                    p.Set("pt", Num(pt));
                    m.Get("pending").Add(p);
                }
            }
        }

        /// <summary>pending의 단계 상자를 모두 주고 비운다 ("지난 미션 보상").</summary>
        public static JsDict<double> TakePending(ContentDb db, SaveState save, IRandom rand)
        {
            JsNode m = Cc(db, save).Get("ms");
            var got = new JsDict<double>();
            foreach (JsNode p in m.Get("pending").Items)
                if (p.Truthy() && p.Get("period").Truthy()) MergeGot(got, Grant(db, save, RewardOf(db, save, TierRows(db, p.Get("period"), p.Get("pt"))), rand));
            m.Set("pending", JsNode.NewArray());
            return got;
        }
    }
}
