using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PD.Core.Pinball;

namespace PD.Data
{
    /// <summary>
    /// 핀볼 판 규칙(PD.Core.Pinball)이 받는 설정을 JSON에서 만든다. 모양은 HTML의 <c>db.pinball</c>(<c>cfg_pinball.value</c>)과
    /// <c>db.rewardCfg</c>(<c>cfg_reward.value</c>)다. HTML이 <c>x || 기본값</c>으로 읽는 칸은 없거나 0이면 기본값,
    /// 그대로 읽는 칸은 없으면 NaN이다 (HTML과 같은 결과가 나게). 숫자 읽기는 <see cref="DungeonJson"/>과 같다.
    /// </summary>
    public static class PinballJson
    {
        /// <summary>HTML <c>createDb</c>: <c>db.pinball = cfg_pinball.value</c>, <c>db.rewardCfg = cfg_reward ? cfg_reward.value : 기본</c>.</summary>
        public static PinballCfg CfgFromTables(TableSet tables)
        {
            JToken reward = tables.TryGet("cfg_reward");
            return Cfg(tables.Value("cfg_pinball"), reward != null ? reward["value"] as JObject : null);
        }

        /// <summary><c>db.pinball</c> 모양의 객체와 <c>db.rewardCfg</c>(없으면 <c>null</c>: gold 1, exp 0, box 0, ticket 0)에서.</summary>
        public static PinballCfg Cfg(JObject v, JObject reward)
        {
            var c = new PinballCfg();
            c.W = R(v, "W");
            c.H = R(v, "H");
            c.DomeR = R(v, "domeR");
            c.Gravity = R(v, "gravity");
            c.Drag = R(v, "drag");
            JToken pin = v["pin"];
            c.Pin.Y0 = R(pin, "y0");
            c.Pin.Dy = R(pin, "dy");
            c.Pin.Rows = R(pin, "rows");
            c.Pin.Dx = R(pin, "dx");
            c.Pin.OffA = R(pin, "offA");
            c.Pin.OffB = R(pin, "offB");
            c.BallR = R(v, "ballR");
            c.PinR = R(v, "pinR");
            c.RestPin = R(v, "restPin");
            c.RestWall = R(v, "restWall");
            c.RestBall = R(v, "restBall");
            c.RestDivider = R(v, "restDivider");
            c.RestGuide = R(v, "restGuide");
            JToken entry = v["entry"];
            c.Entry.X = R(entry, "x");
            c.Entry.Jitter = R(entry, "jitter");
            c.Entry.Vx = R(entry, "vx");
            c.Entry.Vy = R(entry, "vy");
            c.RailSpeed = R(v, "railSpeed");
            JToken sw = v["swing"];
            c.Swing.X = R(sw, "x");
            c.Swing.Y = R(sw, "y");
            c.Swing.Half = R(sw, "half");
            c.Swing.R = R(sw, "r");
            c.Swing.Amp = R(sw, "amp");
            c.Swing.Period = R(sw, "period");
            c.Swing.Rest = R(sw, "rest");
            JToken roof = v["roof"], bowl = v["bowl"];
            c.Roof.Y0 = R(roof, "apexY");
            c.Roof.HalfW = R(roof, "halfW");
            c.Roof.Sag = R(roof, "sag");
            c.Bowl.Y0 = R(bowl, "endY");
            c.Bowl.HalfW = R(bowl, "halfW");
            c.Bowl.Sag = R(bowl, "sag");
            c.GuideR = R(v, "guideR");
            c.GuideN = R(v, "guideN");
            c.ExtraPins = Rows(v["extraPins"]);
            c.Ledges = Rows(v["ledges"]);
            JToken ring = v["ring"];
            c.Ring.X = R(ring, "x");
            c.Ring.Y = R(ring, "y");
            c.Ring.R = R(ring, "r");
            c.Ring.CatchR = R(ring, "catchR");
            c.Ring.EntryGold = R(ring, "entryGold");
            c.Ring.OverflowGold = R(ring, "overflowGold");
            c.SlotTop = R(v, "slotTop");
            c.SlotLine = R(v, "slotLine");
            var slots = v["slots"] as JArray;
            if (slots != null)
                foreach (JToken s in slots)
                    c.Slots.Add(new SlotDef { Kind = s["kind"] != null ? (string)s["kind"] : null, Amount = R(s, "amount") });
            JToken my = v["mystery"];
            c.Mystery.BoxChance = R(my, "boxChance");
            c.Mystery.Min = R(my, "min");
            c.Mystery.Max = R(my, "max");
            c.Mystery.Step = R(my, "step");
            var bumpers = v["bumpers"] as JArray;
            if (bumpers != null) foreach (JToken b in bumpers) c.Bumpers.Add(new[] { R(b, "x"), R(b, "y") });
            c.BumperR = R(v, "bumperR");
            c.BumperHP = R(v, "bumperHP");
            c.BumperRespawn = R(v, "bumperRespawn");
            c.BumperHitGold = R(v, "bumperHitGold");
            c.BumperKick = R(v, "bumperKick");
            JToken led = v["led"];
            c.Led.Ticket = R(led, "ticket");
            c.Led.Fever = R(led, "fever");
            c.Led.Gold = R(led, "gold");
            c.Led.GoldAmount = R(led, "goldAmount");
            c.Led.MaxPending = R(led, "maxPending");
            var sm = v["shot_mults"] as JArray;
            if (sm != null) foreach (JToken x in sm) c.ShotMults.Add(DungeonJson.Num(x));
            else c.ShotMults.Add(1);                                   // HTML (db.pinball.shot_mults || [1])
            c.FeverBallCnt = R(v, "fever_ball_cnt");
            c.FeverMult = R(v, "fever_mult");
            c.FeverKeep = DungeonJson.Truthy(v["fever_keep"]);
            c.BallStuckSec = DungeonJson.NumOr(v, "ball_stuck_sec", 0);
            c.LeaveShowSec = DungeonJson.NumOr(v, "leave_show_sec", 0);
            c.FireLock = DungeonJson.Truthy(v["fire_lock"]);
            c.HoldGapSec = DungeonJson.NumOr(v, "hold_gap_sec", 0.145);
            c.HoldLimit = DungeonJson.NumOr(v, "hold_limit", 30);
            c.BgFrames = DungeonJson.NumOr(v, "bg_frames", 0);        // game.js loadPinBg: CFG.bg_frames || 0
            c.BgFps = DungeonJson.NumOr(v, "bg_fps", 15);             // pinBgFrame: CFG.bg_fps || 15
            JToken bgDim = v["bg_dim"];
            c.BgDim = bgDim == null || bgDim.Type == JTokenType.Undefined ? 0.3 : DungeonJson.Num(bgDim);   // draw: CFG.bg_dim === undefined ? 0.3 : CFG.bg_dim
            var launch = v["launch"] as JObject;
            if (launch != null)
            {
                var l = new LaunchDef();
                var rail = launch["rail"] as JArray;
                for (int i = 0; i < 4; i++)
                {
                    var p = rail != null && i < rail.Count ? rail[i] as JArray : null;
                    l.Rail[i] = new[] { p != null ? DungeonJson.Num(p[0]) : double.NaN, p != null && p.Count > 1 ? DungeonJson.Num(p[1]) : double.NaN };
                }
                l.Tube = R(launch, "tube");                             // 그리기만 쓴다 (관의 굵기)
                l.TBend = R(launch, "t_bend");
                l.TExit = R(launch, "t_exit");
                l.THit = R(launch, "t_hit");
                JToken d = launch["deflector"];
                l.Deflector.X = R(d, "x");
                l.Deflector.Y = R(d, "y");
                l.Deflector.R = R(d, "r");
                l.Deflector.Gap = R(d, "gap");
                l.Deflector.AngleMin = R(d, "angle_min");
                l.Deflector.AngleMax = R(d, "angle_max");
                l.Deflector.Bounce = R(d, "bounce");
                l.Deflector.Keep = R(d, "keep");
                var wall = launch["wall"] as JObject;
                if (wall != null && DungeonJson.Truthy(wall))
                    l.Wall = new LaunchWallDef { Gap = R(wall, "gap"), N = DungeonJson.NumOr(wall, "n", 8), Cap = DungeonJson.NumOr(wall, "cap", 6) };
                c.Launch = l;
            }
            if (reward != null)
            {
                foreach (KeyValuePair<string, JToken> kv in reward) c.Reward[kv.Key] = DungeonJson.Num(kv.Value);
            }
            else
            {
                c.Reward["gold"] = 1;
                c.Reward["exp"] = 0;
                c.Reward["box"] = 0;
                c.Reward["ticket"] = 0;
            }
            return c;
        }

        static double R(JToken o, string key)
        {
            return DungeonJson.NumRaw(o, key);
        }

        static List<double[]> Rows(JToken t)
        {
            var list = new List<double[]>();
            var a = t as JArray;
            if (a == null) return list;
            foreach (JToken row in a)
            {
                var r = (JArray)row;
                var x = new double[r.Count];
                for (int i = 0; i < r.Count; i++) x[i] = DungeonJson.Num(r[i]);
                list.Add(x);
            }
            return list;
        }
    }
}
