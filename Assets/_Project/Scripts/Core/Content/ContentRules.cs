using System;
using System.Collections.Generic;
using PD.Core.Rules;

namespace PD.Core.Content
{
    /// <summary>
    /// 지속 콘텐츠의 규칙: 하루와 한 주, 방치 보상, 일일·주간 미션과 출석, 반복 던전, 끝없는 탑, 잭팟 타임, 업적.
    /// HTML <c>js/content.js</c>를 줄마다 옮겼다 (System/10_지속_콘텐츠.md). 화면을 모른다. 시각은 부르는 쪽이 넘긴다 (now, 밀리초).
    /// <para>
    /// 저장의 기록은 <c>save.cc</c>(<see cref="SaveState.Cc"/>, JsNode)에 HTML과 같은 모양·같은 열쇠 차례로 둔다. 저장에서 읽은 값은 JS처럼
    /// 어떤 꼴이든 될 수 있어(손댄 저장) 미션의 진행, 남은 횟수, 업적의 수 같은 칸은 JS의 연산(<see cref="JsOps"/>)으로 다룬다.
    /// </para>
    /// 난수는 상자(box_rand)에만 쓴다. HTML은 넘기지 않으면 Math.random을 쓰고, 게임은 세션의 난수를 넘긴다.
    /// 이번 빌드에 넣지 않은 것 (HTML과 같다): 주간 보스, 특별 판.
    /// </summary>
    public static partial class ContentRules
    {
        const double H = 3600, DAY = 86400000;
        static readonly DailyCfg FallbackDaily = DailyCfg.Fallback();
        static readonly string[] RdDungeons = { "gold", "equip" };

        // ───── 작은 도움 ─────

        static bool T(double x)
        {
            return x != 0 && !double.IsNaN(x);
        }

        static bool T(string s)
        {
            return !string.IsNullOrEmpty(s);
        }

        static double Or(double x, double fallback)
        {
            return T(x) ? x : fallback;
        }

        static string K(double x)
        {
            return JsNum.ToString(x);
        }

        static JsNode Num(double x)
        {
            return JsNode.Num(x);
        }

        static JsNode S(string s)
        {
            return s == null ? JsNode.Undefined : JsNode.Str(s);
        }

        /// <summary>JS <c>v || 0</c>.</summary>
        static JsNode Or0(JsNode v)
        {
            return v.Truthy() ? v : Num(0);
        }

        /// <summary>객체의 칸 (<c>o[String(k)]</c>).</summary>
        static JsNode At(JsNode o, JsNode k)
        {
            return o.Get(k.ToJsString());
        }

        static void Del(JsNode o, string k)
        {
            if (o.IsObject) o.Props.Remove(k);
        }

        /// <summary>HTML <c>num(v, d)</c>: <c>Number(v)</c>가 유한하면 그 값, 아니면 d.</summary>
        static double NumOr(JsNode v, double d)
        {
            double x = v.ToNumber();
            return double.IsNaN(x) || double.IsInfinity(x) ? d : x;
        }

        /// <summary>HTML <c>obj(v)</c>: 배열이 아닌 객체면 그것, 아니면 새 빈 객체.</summary>
        static JsNode Obj(JsNode v)
        {
            return v.IsObject ? v : JsNode.NewObject();
        }

        static JsNode Arr(JsNode v)
        {
            return v.IsArray ? v : JsNode.NewArray();
        }

        /// <summary>배열에서 <c>a.indexOf(x)</c> (=== 비교).</summary>
        static int IndexOfStrict(JsNode arr, JsNode x)
        {
            for (int i = 0; i < arr.Items.Count; i++) if (JsOps.StrictEquals(arr.Items[i], x)) return i;
            return -1;
        }

        static int IndexOfNum(List<double> list, double x)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == x) return i;
            return -1;
        }

        static DailyCfg Cfg(ContentDb db)
        {
            return db.Daily ?? FallbackDaily;
        }

        static ContentRow ContentRowOf(ContentDb db, string id)
        {
            if (db.Content == null) return null;
            foreach (ContentRow r in db.Content) if (r.Id == id) return r;
            return null;
        }

        /// <summary>열렸는가 (CC-6): 표 1의 use가 1이고 unlock_stage를 깼다.</summary>
        public static bool Unlocked(ContentDb db, SaveState save, string id)
        {
            ContentRow r = ContentRowOf(db, id);
            if (r == null || r.Use != 1) return false;
            return !T(r.UnlockStage) || GameRules.StageCleared(db.Rules, save, r.UnlockStage);
        }

        // ───── 게임의 날 (CC-1): 기기 시각에서 오전 5시를 뺀 날짜의 번호. 한 주는 월요일 오전 5시 ─────

        public static double DayKey(ContentDb db, double ts)
        {
            double off = JsDate.TimezoneOffset(db.Zone, ts) * 60000;
            return Math.Floor((ts - off - Cfg(db).DayResetHour * H * 1000) / DAY);
        }

        /// <summary>1970-01-01은 목요일 (번호 0).</summary>
        public static double WeekKey(ContentDb db, double ts)
        {
            double k = DayKey(db, ts), w = Or(Cfg(db).WeekResetWday, 1);
            return Math.Floor((k + 3 - (w - 1)) / 7);
        }

        public static double NextResetTs(ContentDb db, double ts)
        {
            double off = JsDate.TimezoneOffset(db.Zone, ts) * 60000, k = DayKey(db, ts);
            return (k + 1) * DAY + off + Cfg(db).DayResetHour * H * 1000;
        }

        // ───── 저장의 모양 (10의 3.5, 4.6, 5.5, 6.5, 7.5, 8.5). save.cc에 둔다 ─────

        /// <summary>HTML <c>norm(db, save, now)</c>: save.cc를 정해진 모양으로 새로 만들어 넣는다. now가 null이면 JS의 undefined.</summary>
        public static JsNode Norm(ContentDb db, SaveState save, double? now = null)
        {
            JsNode c = save.Cc != null && save.Cc.IsObjectLike ? save.Cc : JsNode.NewObject();
            var o = JsNode.NewObject();
            o.Set("last_seen_ts", Num(NumOr(c.Get("last_seen_ts"), 0)));
            o.Set("day_key", Num(NumOr(c.Get("day_key"), -1)));
            o.Set("week_key", Num(NumOr(c.Get("week_key"), -1)));
            o.Set("idle_sec", Num(JsMath.Max(0, JsMath.Min(NumOr(c.Get("idle_sec"), 0), IdleMaxSec(db)))));
            o.Set("idle_fast_day", Num(NumOr(c.Get("idle_fast_day"), -1)));
            o.Set("ms", Obj(c.Get("ms")));
            o.Set("attend_idx", Num(JsMath.Min(7, JsMath.Max(1, NumOr(c.Get("attend_idx"), 1)))));
            o.Set("attend_day_key", Num(NumOr(c.Get("attend_day_key"), -1)));
            o.Set("rd", Obj(c.Get("rd")));
            o.Set("stat", Obj(c.Get("stat")));
            o.Set("seen_open", Obj(c.Get("seen_open")));
            o.Set("tower_floor", Num(JsMath.Max(0, NumOr(c.Get("tower_floor"), 0))));
            o.Set("jackpot_gift_key", JsNode.Str(JsOps.Or(c.Get("jackpot_gift_key"), JsNode.Str("")).ToJsString()));
            o.Set("jackpot_fx_key", JsNode.Str(JsOps.Or(c.Get("jackpot_fx_key"), JsNode.Str("")).ToJsString()));
            o.Set("jp_used", Obj(c.Get("jp_used")));
            o.Set("jp_days", Obj(c.Get("jp_days")));
            o.Set("ach_cnt", Obj(c.Get("ach_cnt")));
            o.Set("ach_claimed", Obj(c.Get("ach_claimed")));
            o.Set("ach_seen", JsNode.Bool(c.Get("ach_seen").Truthy()));

            JsNode m = o.Get("ms");
            m.Set("day_key", Num(NumOr(m.Get("day_key"), -1)));
            m.Set("week_key", Num(NumOr(m.Get("week_key"), -1)));
            m.Set("list_d", Arr(m.Get("list_d")));
            m.Set("list_w", Arr(m.Get("list_w")));
            m.Set("prog", Obj(m.Get("prog")));
            m.Set("claimed", Obj(m.Get("claimed")));
            m.Set("point_d", Num(NumOr(m.Get("point_d"), 0)));
            m.Set("point_w", Num(NumOr(m.Get("point_w"), 0)));
            m.Set("tier_d", Arr(m.Get("tier_d")));
            m.Set("tier_w", Arr(m.Get("tier_w")));
            m.Set("pending", Arr(m.Get("pending")));
            m.Set("all_d", JsNode.Bool(m.Get("all_d").Truthy()));
            // 8차의 이름(md_*, mw_*)으로 저장된 미션은 그날을 새로 연다
            bool old = false;
            foreach (JsNode id in m.Get("list_d").Items) if (!IsMsId(id)) old = true;
            foreach (JsNode id in m.Get("list_w").Items) if (!IsMsId(id)) old = true;
            if (old)
            {
                m.Set("list_d", JsNode.NewArray());
                m.Set("list_w", JsNode.NewArray());
                m.Set("day_key", Num(-1));
                m.Set("week_key", Num(-1));
                m.Set("pending", JsNode.NewArray());
            }
            JsNode r = o.Get("rd");
            r.Set("left", Obj(r.Get("left")));
            r.Set("best", Obj(r.Get("best")));
            r.Set("day_key", Num(NumOr(r.Get("day_key"), -1)));
            JsNode part = r.Get("part");
            r.Set("part", IsPart(part) ? part : JsNode.Str(RulesDb.Parts[0]));
            save.Cc = o;
            if (now.HasValue && !o.Get("last_seen_ts").Truthy()) o.Set("last_seen_ts", Num(now.Value));
            return o;
        }

        /// <summary><c>/^ms[dw]_/.test(id)</c></summary>
        static bool IsMsId(JsNode id)
        {
            string s = id.ToJsString();
            return s.Length >= 4 && s[0] == 'm' && s[1] == 's' && (s[2] == 'd' || s[2] == 'w') && s[3] == '_';
        }

        static bool IsPart(JsNode v)
        {
            return v.IsString && Array.IndexOf(RulesDb.Parts, v.StringValue) >= 0;
        }

        /// <summary>HTML <c>cc(db, save)</c>: 모양을 맞춘 save.cc (아직이면 <see cref="Norm"/>).</summary>
        public static JsNode Cc(ContentDb db, SaveState save)
        {
            JsNode s = save.Cc;
            if (s != null && s.Truthy() && s.Get("ms").Truthy() && s.Get("ach_cnt").Truthy()) return s;
            return Norm(db, save);
        }

        /// <summary>시각을 되돌리면 last_seen_ts를 쓴다 (CC-2). last_seen_ts는 커지기만 한다.</summary>
        static double Clock(ContentDb db, SaveState save, double now)
        {
            JsNode c = Cc(db, save);
            return JsMath.Max(now, JsOps.Or(c.Get("last_seen_ts"), Num(0)).ToNumber());
        }

        // ───── 한 판 몫과 보상 줄 ─────
        // 한 판의 구슬 = 가장 최근에 깬 스테이지 템플릿의 final_ball_avg_cnt × run_ball_scale (IR-5, 16차 1.6의 0.645).
        // 보상 줄 {kind, id, amount, unit}: unit run이면 골드 = amount × base_gold_run × reward_mult, 경험치 = amount × base_exp_run (밸런스 15). cnt면 개수 그대로

        static StageRow LastClearRow(ContentDb db, SaveState save)
        {
            double id = save.Stage.ClearId;
            return T(id) ? GameRules.StageRow(db.Rules, id) : null;
        }

        /// <summary>1-1 전에는 1 (구현의 가정).</summary>
        static double RunMult(ContentDb db, SaveState save)
        {
            StageRow r = LastClearRow(db, save);
            return r != null ? r.RewardMult : 1;
        }

        public static double RunBalls(ContentDb db, SaveState save)
        {
            StageRow r = LastClearRow(db, save);
            if (r == null) return 0;
            double tp;
            bool has = db.TemplateBallAvg.TryGetValue(r.Template ?? "undefined", out tp);
            return (has ? tp : 0) * Or(Cfg(db).RunBallScale, 1);
        }

        static double BaseGold(ContentDb db)
        {
            return Or(db.RdBaseGoldRun, 10965);
        }

        static double BaseExp(ContentDb db)
        {
            return Or(Cfg(db).BaseExpRun, 10430);
        }

        /// <summary>HTML <c>rowGrant(db, save, row, rm)</c>. rm이 null이면 JS의 undefined (가장 최근에 깬 스테이지의 보상 배율).</summary>
        static ContentGrant RowGrant(ContentDb db, SaveState save, ContentRewardRow row, double? rm)
        {
            if (row == null || !(row.Amount > 0)) return null;
            bool run = row.Unit == "run";
            string id = row.Id ?? "undefined";
            if (id == "gold") return new ContentGrant("cur", "gold", Math.Floor(run ? row.Amount * BaseGold(db) * (rm.HasValue ? rm.Value : RunMult(db, save)) : row.Amount));
            if (id == "exp") return new ContentGrant("cur", "exp", Math.Floor(run ? row.Amount * BaseExp(db) : row.Amount));
            if (id == "ball") return new ContentGrant("cur", "ball", Math.Floor(run ? row.Amount * RunBalls(db, save) : row.Amount));
            if (id == "box_rand" || id.StartsWith("box_", StringComparison.Ordinal)) return new ContentGrant("box", id, Math.Floor(row.Amount));
            return new ContentGrant("cur", id, Math.Floor(row.Amount));
        }

        /// <summary>HTML <c>rewardOf</c>(<c>rowsGrant</c>): 표의 줄들 → 받을 것 (수가 0보다 큰 것만).</summary>
        public static List<ContentGrant> RewardOf(ContentDb db, SaveState save, IEnumerable<ContentRewardRow> rows, double? rm = null)
        {
            var list = new List<ContentGrant>();
            foreach (ContentRewardRow r in rows)
            {
                ContentGrant g = RowGrant(db, save, r, rm);
                if (g != null && g.Amount > 0) list.Add(g);
            }
            return list;
        }

        static double GotOf(JsDict<double> got, string k)
        {
            return Or(got.Get(k, double.NaN), 0);
        }

        /// <summary>
        /// 보상을 준다. 구슬은 ball_mult(그 구슬의 값)와 함께 (IR-11. NaN이나 0이면 가장 최근에 깬 스테이지의 보상 배율). 받은 것을 합쳐 돌려준다 (pop_reward).
        /// </summary>
        public static JsDict<double> Grant(ContentDb db, SaveState save, IList<ContentGrant> list, IRandom rand, double ballMult = double.NaN)
        {
            var got = new JsDict<double>();
            foreach (ContentGrant g in list)
            {
                if (g == null || !(g.Amount > 0)) continue;
                if (g.Kind == "box")
                {
                    if (g.Id == "box_rand")
                    {
                        JsDict<double> b = GameRules.AddBoxes(db.Rules, save, g.Amount, rand);
                        foreach (string k in b.Keys()) if (T(b[k])) got[k] = GotOf(got, k) + b[k];
                    }
                    else got[g.Id] = GotOf(got, g.Id) + GameRules.AddBoxesOf(db.Rules, save, g.Id, g.Amount);
                }
                else if (g.Id == "ball") got["ball"] = GotOf(got, "ball") + GameRules.BallGain(db.Rules, save, g.Amount, T(ballMult) ? ballMult : RunMult(db, save));
                else
                {
                    save.Cur.Set(g.Id, Or(save.Cur.Get(g.Id), 0) + g.Amount);
                    got[g.Id] = GotOf(got, g.Id) + g.Amount;
                }
            }
            return got;
        }

        static JsDict<double> MergeGot(JsDict<double> a, JsDict<double> b)
        {
            foreach (string k in b.Keys()) a[k] = GotOf(a, k) + b[k];
            return a;
        }

        static void Stat(ContentDb db, SaveState save, string k, JsNode n)
        {
            JsNode s = Cc(db, save).Get("stat");
            s.Set(k, JsOps.Add(Or0(s.Get(k)), n));
        }

        // ───── 날이 바뀜 (CC-14, CC-15) ─────

        public static TickResult Tick(ContentDb db, SaveState save, double now)
        {
            JsNode c = Cc(db, save);
            double t = Clock(db, save, now), dk = DayKey(db, t), wk = WeekKey(db, t);
            var res = new TickResult();
            JsNode ms = c.Get("ms");
            if (!JsOps.StrictEquals(ms.Get("day_key"), Num(dk)))
            {
                res.NewDay = JsOps.Ge(ms.Get("day_key"), 0);
                if (JsOps.Ge(ms.Get("day_key"), 0)) CollectPending(db, save, "daily");
                OpenMissions(db, save, "daily", dk);
                Bump(db, save, "login", Num(1), "daily");
            }
            if (!JsOps.StrictEquals(ms.Get("week_key"), Num(wk)))
            {
                res.NewWeek = JsOps.Ge(ms.Get("week_key"), 0);
                if (JsOps.Ge(ms.Get("week_key"), 0)) CollectPending(db, save, "weekly");
                OpenMissions(db, save, "weekly", wk);
            }
            JsNode rd = c.Get("rd");
            if (!JsOps.StrictEquals(rd.Get("day_key"), Num(dk)))   // 남은 횟수는 넘어가지 않는다 (RD-3)
            {
                rd.Set("day_key", Num(dk));
                var left = JsNode.NewObject();
                rd.Set("left", left);
                foreach (string d in RdDungeons) left.Set(d, Num(RdEntry(db)));
            }
            c.Set("day_key", Num(dk));
            c.Set("week_key", Num(wk));
            res.Attend = Unlocked(db, save, "attend") && !JsOps.StrictEquals(c.Get("attend_day_key"), Num(dk));
            JsNode pending = ms.Get("pending");
            if (pending.Items.Count > 0) res.Pending = new List<JsNode>(pending.Items);
            return res;
        }

        /// <summary>마지막으로 본 때에서 지난 초. accrue이고 방치 보상이 열렸으면 그만큼 쌓는다 (한도까지).</summary>
        public static double Touch(ContentDb db, SaveState save, double now, bool accrue)
        {
            JsNode c = Cc(db, save);
            double last = JsOps.Or(c.Get("last_seen_ts"), Num(now)).ToNumber(), t = Clock(db, save, now), d = JsMath.Max(0, (t - last) / 1000);
            if (accrue && Unlocked(db, save, "idle")) c.Set("idle_sec", Num(JsMath.Min(IdleMaxSec(db), JsOps.Add(c.Get("idle_sec"), Num(d)).ToNumber())));
            c.Set("last_seen_ts", Num(t));
            return d;
        }

        // ───── 방치 보상 (IR) ── 한 시간에 골드와 경험치는 idle_run_per_hr판 몫, 구슬은 idle_ball_run_per_hr판 몫 ─────

        static double IdleMaxSec(ContentDb db)
        {
            return Or(db.Idle.MaxSec, 12 * H);
        }

        static IdleAmount IdleAmountOf(ContentDb db, SaveState save, double sec)
        {
            IdleCfg I = db.Idle;
            StageRow r = LastClearRow(db, save);
            double h = sec / H;
            if (r == null) return new IdleAmount();   // 1-1 전에는 0 (IR-7)
            double rb = RunBalls(db, save);
            return new IdleAmount
            {
                Ball = Math.Floor(rb * I.BallRunPerHr * h),
                Gold = Math.Floor(rb * I.RunPerHr * h * I.GoldPerBall * r.RewardMult),
                Exp = Math.Floor(rb * I.RunPerHr * h * I.ExpPerBall),
                Mult = r.RewardMult,
                Label = K(r.Chapter) + "-" + K(r.Stage),
            };
        }

        public static IdleInfo IdleInfo(ContentDb db, SaveState save, double now)
        {
            JsNode c = Cc(db, save);
            IdleCfg I = db.Idle;
            double dk = DayKey(db, Clock(db, save, now)), sec = c.Get("idle_sec").ToNumber(), max = IdleMaxSec(db);
            double fastLeft = JsOps.StrictEquals(c.Get("idle_fast_day"), Num(dk)) ? 0 : Or(I.FastPerDay, 1);
            bool has = LastClearRow(db, save) != null;
            return new IdleInfo
            {
                Sec = sec, Max = max, Full = sec >= max - 0.5, Amount = IdleAmountOf(db, save, sec), Fast = IdleAmountOf(db, save, Or(I.FastSec, 2 * H)), FastLeft = fastLeft,
                CanClaim = sec >= Or(I.MinClaimSec, 60), HasStage = has, Dot = sec >= Or(I.DotSec, H) || (fastLeft > 0 && has),
            };
        }

        static List<ContentGrant> IdleList(IdleAmount a)
        {
            return new List<ContentGrant> { new ContentGrant("cur", "ball", a.Ball), new ContentGrant("cur", "gold", a.Gold), new ContentGrant("cur", "exp", a.Exp) };
        }

        /// <summary>쌓인 방치 보상을 받는다 (idle_min_claim_sec 전이면 null).</summary>
        public static JsDict<double> IdleClaim(ContentDb db, SaveState save, double now)
        {
            JsNode c = Cc(db, save);
            IdleInfo inf = IdleInfo(db, save, now);
            if (!inf.CanClaim) return null;
            IdleAmount a = inf.Amount;
            JsDict<double> got = Grant(db, save, IdleList(a), null, a.Mult);
            c.Set("idle_sec", Num(0));
            Stat(db, save, "idle_claim", Num(1));
            AchAdd(db, save, "ach_idle_claim", 1);
            return got;
        }

        /// <summary>빠른 보상 (하루 idle_fast_per_day번, idle_fast_sec 몫). 쌓인 시간은 그대로 (IR-13).</summary>
        public static JsDict<double> IdleFast(ContentDb db, SaveState save, double now)
        {
            JsNode c = Cc(db, save);
            IdleInfo inf = IdleInfo(db, save, now);
            if (inf.FastLeft < 1 || !inf.HasStage) return null;
            IdleAmount a = inf.Fast;
            JsDict<double> got = Grant(db, save, IdleList(a), null, a.Mult);
            c.Set("idle_fast_day", Num(DayKey(db, Clock(db, save, now))));
            Stat(db, save, "idle_claim", Num(1));
            AchAdd(db, save, "ach_idle_claim", 1);
            return got;
        }

        // ───── 출석 (AT, 표 5 attend_reward: 하루에 여러 줄) ─────

        static List<ContentRewardRow> AttendRows(ContentDb db, double day)
        {
            var list = new List<ContentRewardRow>();
            foreach (ContentRewardRow r in db.AttendReward) if (r.Day == day) list.Add(r);
            return list;
        }

        public static AttendView AttendView(ContentDb db, SaveState save)
        {
            JsNode c = Cc(db, save);
            var rows = new List<AttendDay>();
            for (int d = 1; d <= 7; d++) rows.Add(new AttendDay { Day = d, Reward = RewardOf(db, save, AttendRows(db, d)) });
            return new AttendView { Idx = c.Get("attend_idx").ToNumber(), Rows = rows };
        }

        /// <summary>오늘의 출석 (이미 받았으면 null). 7일째 다음은 1일째 (AT-2, AT-3).</summary>
        public static AttendClaimResult AttendClaim(ContentDb db, SaveState save, double now, IRandom rand)
        {
            JsNode c = Cc(db, save);
            double dk = DayKey(db, Clock(db, save, now));
            if (JsOps.StrictEquals(c.Get("attend_day_key"), Num(dk))) return null;
            double day = c.Get("attend_idx").ToNumber();
            JsDict<double> got = Grant(db, save, RewardOf(db, save, AttendRows(db, day)), rand);
            c.Set("attend_day_key", Num(dk));
            c.Set("attend_idx", Num(day >= 7 ? 1 : day + 1));
            return new AttendClaimResult { Day = day, Got = got };
        }

        // ───── 빨간 점과 처음 열림 (CC-7, CC-11, AC-5) ─────

        public static ContentDots Dots(ContentDb db, SaveState save, double now)
        {
            MissionView mv = MissionView(db, save);
            IdleInfo inf = IdleInfo(db, save, now);
            bool rd = false;
            foreach (string d in RdDungeons)
            {
                RdInfo r = RdInfo(db, save, d);
                if (r.Open && JsOps.Gt(r.Left, 0)) { rd = true; break; }
            }
            bool ach = false;
            if (Unlocked(db, save, "achieve"))
                foreach (AchItem a in AchView(db, save)) if (a.Can) { ach = true; break; }
            return new ContentDots { Idle = inf.Dot, Mission = mv.DotD || mv.DotW, Challenge = rd, Achieve = ach };
        }

        /// <summary>처음 열린 콘텐츠 (반복 던전 둘, 탑). 한 번 알리면 seen_open에 적는다.</summary>
        public static List<string> NewlyOpened(ContentDb db, SaveState save)
        {
            JsNode c = Cc(db, save);
            var list = new List<string>();
            foreach (string id in new[] { "rd_gold", "rd_equip", "tower" })
            {
                if (Unlocked(db, save, id) && !c.Get("seen_open").Get(id).Truthy())
                {
                    c.Get("seen_open").Set(id, Num(1));
                    list.Add(id);
                }
            }
            return list;
        }
    }
}
