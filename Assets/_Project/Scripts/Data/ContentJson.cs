using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PD.Core.Content;
using PD.Core.Rules;

namespace PD.Data
{
    /// <summary>
    /// 지속 콘텐츠의 규칙(PD.Core.Content.ContentRules)이 읽는 <see cref="ContentDb"/>를 표에서 만든다.
    /// HTML <c>js/content.js</c>가 <c>db.tables.이름</c>에서 읽는 칸을 그대로 담는다 (표를 고치지 않는다).
    /// 수의 칸은 없거나 null이면 NaN, HTML이 <c>===</c>로 견주는 칸(use, day, tier, floor, point)은 수일 때만 그 값이다.
    /// </summary>
    public static class ContentJson
    {
        public static ContentDb DbFromTables(TableSet t, RulesDb rules)
        {
            var db = new ContentDb { Rules = rules };

            JToken daily = t.TryGet("cfg_daily");
            if (daily != null) db.Daily = Daily(daily["value"] as JObject);

            JObject idle = t.Value("cfg_idle");
            db.Idle.MaxSec = Raw(idle["idle_max_sec"]);
            db.Idle.MinClaimSec = Raw(idle["idle_min_claim_sec"]);
            db.Idle.DotSec = Raw(idle["idle_dot_sec"]);
            db.Idle.FastSec = Raw(idle["idle_fast_sec"]);
            db.Idle.FastPerDay = Raw(idle["idle_fast_per_day"]);
            db.Idle.RunPerHr = Raw(idle["idle_run_per_hr"]);
            db.Idle.BallRunPerHr = Raw(idle["idle_ball_run_per_hr"]);
            db.Idle.GoldPerBall = Raw(idle["idle_gold_per_ball"]);
            db.Idle.ExpPerBall = Raw(idle["idle_exp_per_ball"]);

            JToken content = t.TryGet("content");
            if (content != null)
            {
                db.Content = new List<ContentRow>();
                foreach (JToken r in (JArray)content["rows"])
                    db.Content.Add(new ContentRow { Id = Str(r["id"]), Name = Str(r["name"]), UnlockStage = Raw(r["unlock_stage"]), Use = Strict(r["use"]) });
            }

            foreach (JToken r in t.Rows("mission")) db.MissionGoal[Key(r["id"])] = Raw(r["goal_cnt"]);
            foreach (JToken r in t.Rows("mission_tier")) db.MissionTier.Add(Reward(r));
            foreach (JToken r in t.Rows("attend_reward")) db.AttendReward.Add(Reward(r));

            JToken rd = t.TryGet("rd_reward");
            if (rd != null)
            {
                db.RdReward = new List<ContentRewardRow>();
                foreach (JToken r in (JArray)rd["rows"]) db.RdReward.Add(Reward(r));
                var v = rd["value"] as JObject;
                if (v != null) db.RdBaseGoldRun = Raw(v["base_gold_run"]);
            }

            foreach (JToken r in t.Rows("tower_reward")) db.TowerReward.Add(Reward(r));
            var tv = t.Get("tower_reward")["value"] as JObject;
            if (tv != null) db.TowerGoldStep = Raw(tv["tower_gold_step"]);

            JToken jp = t.TryGet("cfg_jackpot");
            var jv = jp != null ? jp["value"] as JObject : null;
            if (jv != null)
            {
                if (jv["jackpot_mult"] != null) db.Jackpot.Mult = Raw(jv["jackpot_mult"]);
                if (jv["jackpot_gift_ball_run"] != null) db.Jackpot.GiftBallRun = Raw(jv["jackpot_gift_ball_run"]);
                if (jv["jackpot_ball_cap"] != null) db.Jackpot.BallCap = Raw(jv["jackpot_ball_cap"]);
            }

            JToken ach = t.TryGet("achieve");
            if (ach != null)
                foreach (JToken r in (JArray)ach["rows"])
                    db.Achieve.Add(new AchieveRow { Id = Str(r["id"]), Sort = Raw(r["sort"]), Group = Str(r["group"]), Name = Str(r["name"]), Measure = Str(r["measure"]), Use = Strict(r["use"]) });

            foreach (JToken r in t.Rows("achieve_tier")) db.AchieveTier.Add(Reward(r));
            var av = t.Get("achieve_tier")["value"] as JObject;
            if (av != null)
            {
                var endless = av["endless"] as JArray;
                if (endless != null) foreach (JToken x in endless) db.AchEndless.Add(x.Type == JTokenType.String ? (string)x : null);
                db.AchEndlessMult = Raw(av["endless_mult"]);
            }

            foreach (JToken r in t.Rows("room_template")) db.TemplateBallAvg[Key(r["id"])] = Raw(r["final_ball_avg_cnt"]);
            return db;
        }

        /// <summary>파츠의 이름 equip.value.part_name (HTML <c>PART_NAME</c>). 없으면 null (부르는 쪽이 HTML의 기본값을 쓴다).</summary>
        public static Dictionary<string, string> PartNames(TableSet t)
        {
            JToken eq = t.TryGet("equip");
            var names = eq != null && eq["value"] != null ? eq["value"]["part_name"] as JObject : null;
            if (names == null) return null;
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in names) d[kv.Key] = JsValue.ToJsString(kv.Value);
            return d;
        }

        static DailyCfg Daily(JObject v)
        {
            var d = new DailyCfg();
            if (v == null) return d;
            d.DayResetHour = Raw(v["day_reset_hour"]);
            d.WeekResetWday = Raw(v["week_reset_wday"]);
            d.BaseExpRun = Raw(v["base_exp_run"]);
            d.RunBallScale = Raw(v["run_ball_scale"]);
            d.RdEntryPerDay = Raw(v["rd_entry_per_day"]);
            d.JackpotNoticeSec = Raw(v["jackpot_notice_sec"]);
            var hrs = v["jackpot_hours"] as JArray;
            if (hrs != null)
            {
                d.JackpotHours = new List<double[]>();
                foreach (JToken h in hrs) d.JackpotHours.Add(new[] { Raw(h[0]), Raw(h[1]) });
            }
            var spec = v["mission_spec"] as JArray;
            if (spec != null)
            {
                d.MissionSpec = new List<MissionSpecRow>();
                foreach (JToken r in spec)
                    d.MissionSpec.Add(new MissionSpecRow
                    {
                        Id = Str(r["id"]), Period = Str(r["period"]), Type = Str(r["type"]), Point = Raw(r["point"]), UnlockStage = Raw(r["unlock_stage"]),
                        AltId = Str(r["alt_id"]), Name = Str(r["name"]), AltOnly = Raw(r["alt_only"]),
                    });
            }
            return d;
        }

        static ContentRewardRow Reward(JToken r)
        {
            return new ContentRewardRow
            {
                Period = Str(r["period"]), Point = Strict(r["point"]), Day = Strict(r["day"]), Dungeon = Str(r["dungeon"]), Tier = Strict(r["tier"]), Floor = Strict(r["floor"]),
                RefStageId = Raw(r["ref_stage_id"]), Achieve = Str(r["achieve"]), Goal = Raw(r["goal"]), Kind = Str(r["kind"]), Id = Str(r["id"]), Amount = Raw(r["amount"]),
                Unit = Str(r["unit"]),
            };
        }

        static double Raw(JToken v)
        {
            return RulesJson.Raw(v);
        }

        /// <summary>수일 때만 그 값 (HTML이 <c>===</c>로 견주는 칸).</summary>
        static double Strict(JToken v)
        {
            return v != null && (v.Type == JTokenType.Integer || v.Type == JTokenType.Float) ? JsValue.ToNumber(v) : double.NaN;
        }

        static string Str(JToken v)
        {
            if (v == null || v.Type == JTokenType.Null || v.Type == JTokenType.Undefined) return null;
            return JsValue.ToJsString(v);
        }

        static string Key(JToken v)
        {
            return JsValue.ToJsString(v);
        }
    }
}
