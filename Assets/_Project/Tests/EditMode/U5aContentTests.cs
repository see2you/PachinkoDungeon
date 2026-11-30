using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Content;
using PD.Core.Rules;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U5-a: 지속 콘텐츠의 규칙(PD.Core.Content.ContentRules)이 HTML의 js/content.js와 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u5a_content.json (Tools/golden/make_u5a.js가 HTML 코드로 돌린 것).
    /// 판마다 같은 시간대·같은 씨앗·같은 일을 차례로 하고, 결과를 make_u5a.js의 f…() 함수들과 같은 글로 만들어 한 줄씩 견준다.
    /// 저장(cc 전체, 재화, 구슬의 값, 상자, 깬 스테이지)은 매번 지문을, 50번마다 전체를 견준다.
    /// </summary>
    public class U5aContentTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u5a_content.json");
                return _g;
            }
        }

        // ───── 글 만들기 (make_u5a.js와 같게) ─────

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string S(JsNode x)
        {
            return x.ToJsString();
        }

        static string B(bool x)
        {
            return x ? "1" : "0";
        }

        static string U(double x)
        {
            return double.IsNaN(x) ? "-" : S(x);
        }

        static string U(string s)
        {
            return s ?? "-";
        }

        static string FGot(JsDict<double> g)
        {
            if (g == null) return "null";
            var a = new List<string>();
            foreach (string k in g.Keys()) a.Add(k + "=" + S(g[k]));
            return string.Join(",", a);
        }

        static string FGrants(List<ContentGrant> list)
        {
            var a = new List<string>();
            foreach (ContentGrant g in list) a.Add(g != null ? g.Kind + ":" + g.Id + ":" + S(g.Amount) : "null");
            return string.Join(",", a);
        }

        static string FTick(TickResult o)
        {
            string pending = "-";
            if (o.Pending != null)
            {
                var arr = JsNode.NewArray();
                foreach (JsNode p in o.Pending) arr.Add(p);
                pending = JsJson.Stringify(arr);
            }
            return string.Join(" ", new[] { B(o.NewDay), B(o.NewWeek), B(o.Attend), pending });
        }

        static string FIdleAmt(IdleAmount a)
        {
            return string.Join(":", new[] { S(a.Ball), S(a.Gold), S(a.Exp), S(a.Mult), a.Label });
        }

        static string FIdle(IdleInfo i)
        {
            return string.Join(" ", new[] { S(i.Sec), S(i.Max), B(i.Full), FIdleAmt(i.Amount), FIdleAmt(i.Fast), S(i.FastLeft), B(i.CanClaim), B(i.HasStage), B(i.Dot) });
        }

        static string FMs(MissionItem x)
        {
            return string.Join(":", new[] { x.Id, x.Name, x.Type, S(x.N), S(x.Prog), B(x.Done), B(x.Claimed), S(x.Point) });
        }

        static string FTier(MissionTierItem t)
        {
            return string.Join(":", new[] { S(t.Pt), B(t.Open), B(t.Claimed), FGrants(t.Reward) });
        }

        static string Join<T>(string sep, List<T> list, Func<T, string> f)
        {
            var a = new List<string>();
            foreach (T x in list) a.Add(f(x));
            return string.Join(sep, a);
        }

        static string FMission(MissionView v)
        {
            return string.Join(" ; ", new[]
            {
                Join("|", v.Daily, FMs), Join("|", v.Weekly, FMs), Join("|", v.TierD, FTier), Join("|", v.TierW, FTier), S(v.PointD), S(v.PointW), S(v.MaxPt), B(v.DotD), B(v.DotW),
            });
        }

        static string FAttend(AttendView v)
        {
            return S(v.Idx) + " " + Join("|", v.Rows, r => S(r.Day) + "=" + FGrants(r.Reward));
        }

        static string FRd(RdInfo r)
        {
            return string.Join(" ", new[] { B(r.Open), S(r.Left), S(r.Max), S(r.Best), S(r.Top), S(r.Cnt), r.Part });
        }

        static string FJp(JackpotState s)
        {
            return string.Join(" ", new[] { B(s.On), B(s.Soon), U(s.Slot), U(s.Key), U(s.Left), U(s.Mult) });
        }

        static string FAch(AchItem a)
        {
            return string.Join(":", new[] { a.Id, a.Name, a.Group, S(a.Value), S(a.Claimed), S(a.Next), S(a.Goal), B(a.Done), B(a.Can), FGrants(a.Reward), S(a.Total), B(a.Endless) });
        }

        static string FDots(ContentDots d)
        {
            return string.Join(" ", new[] { B(d.Idle), B(d.Mission), B(d.Challenge), B(d.Achieve) });
        }

        /// <summary>make_u5a.js의 dump: cc 전체 | cur | ball_mult | inv.boxes | clear_id</summary>
        static string Dump(SaveState s)
        {
            string cc = s.Cc == null ? "undefined" : JsJson.Stringify(s.Cc);
            var cur = JsNode.NewObject();
            cur.Set("gold", JsNode.Num(s.Cur.Gold));
            cur.Set("exp", JsNode.Num(s.Cur.Exp));
            cur.Set("box", JsNode.Num(s.Cur.Box));
            cur.Set("ticket", JsNode.Num(s.Cur.Ticket));
            cur.Set("xticket", JsNode.Num(s.Cur.Xticket));
            cur.Set("ball", JsNode.Num(s.Cur.Ball));
            foreach (string k in s.Cur.Extra.Keys()) cur.Set(k, JsNode.Num(s.Cur.Extra[k]));
            var boxes = JsNode.NewObject();
            foreach (string k in s.Inv.Boxes.Keys()) boxes.Set(k, JsNode.Num(s.Inv.Boxes[k]));
            return string.Join("|", new[] { cc, JsJson.Stringify(cur), S(s.BallMult), JsJson.Stringify(boxes), S(s.Stage.ClearId) });
        }

        static string Hash16(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static string OpText(JArray op)
        {
            var a = new List<string>();
            foreach (JToken t in op) a.Add(JsValue.ToJsString(t));
            return "[" + string.Join(" ", a) + "]";
        }

        static double N(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return double.NaN;
            return JsValue.ToNumber(t);
        }

        static string Str(JToken t)
        {
            return t == null || t.Type == JTokenType.Null ? null : (string)t;
        }

        /// <summary>IANA 시간대. 없으면(윈도의 Mono 등) 이 판을 건너뛴다.</summary>
        static TimeZoneInfo Zone(string id)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception)
            {
                Assert.Ignore("시간대 " + id + "를 찾지 못했다 (IANA 시간대가 없는 기기)");
                return null;
            }
        }

        static TableSet TablesWith(JObject over, JArray removed)
        {
            var files = new List<string>(Directory.GetFiles(TestPaths.DataDir, "*.json"));
            files.Sort(StringComparer.Ordinal);
            var texts = new List<KeyValuePair<string, string>>();
            var gone = new HashSet<string>();
            if (removed != null) foreach (JToken r in removed) gone.Add((string)r);
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (gone.Contains(name)) continue;
                JToken o = over != null ? over[name] : null;
                texts.Add(new KeyValuePair<string, string>(name, o != null ? (string)o : File.ReadAllText(f, new UTF8Encoding(false, true))));
            }
            return TableSet.FromJson(texts);
        }

        // ───── 시간대 ─────

        [Test]
        public void ZoneMatchesJsDate()
        {
            var rows = (JArray)G["zone"];
            int n = 0;
            var cache = new Dictionary<string, TimeZoneInfo>();
            foreach (JArray r in rows)
            {
                string id = (string)r[0];
                TimeZoneInfo z;
                if (!cache.TryGetValue(id, out z)) cache[id] = z = Zone(id);
                double t = JsNum.Parse((string)r[1]);
                Assert.AreEqual((string)r[2], S(JsDate.TimezoneOffset(z, t)), id + " " + (string)r[1] + "의 getTimezoneOffset");
                Assert.AreEqual((string)r[3], S(JsDate.LocalMidnight(z, t)), id + " " + (string)r[1] + "의 그날 0시");
                n++;
            }
            Assert.Greater(n, 1000);
        }

        // ───── 판 ─────

        static IEnumerable<TestCaseData> Scenarios()
        {
            var list = new List<TestCaseData>();
            JArray sc = (JArray)TestPaths.Golden("u5a_content.json")["scenarios"];
            for (int i = 0; i < sc.Count; i++) list.Add(new TestCaseData(i).SetName("U5aScenario_" + i + "_" + (string)sc[i]["name"]));
            return list;
        }

        [TestCaseSource("Scenarios")]
        public void ScenarioMatchesHtml(int index)
        {
            var sc = (JObject)((JArray)G["scenarios"])[index];
            TableSet t = TablesWith(sc["tables"] as JObject, sc["removed"] as JArray);
            RulesDb rdb = RulesJson.DbFromTables(t);
            ContentDb db = ContentJson.DbFromTables(t, rdb);
            db.Zone = Zone((string)sc["tz"]);
            var rr = new Lcg((uint)(long)sc["seed"]);
            SaveState save = GameRules.NewSave(rdb, rr);
            if (sc["cc"].Type != JTokenType.Null) save.Cc = JsJson.Parse((string)sc["cc"]);
            if (N(sc["clear"]) != 0) save.Stage.ClearId = N(sc["clear"]);
            double now = N(sc["start"]);
            var ops = (JArray)sc["ops"];
            var outs = (JArray)sc["out"];
            var dumps = (JObject)sc["dumps"];
            for (int i = 0; i < ops.Count; i++)
            {
                var op = (JArray)ops[i];
                string name = (string)op[0];
                string res;
                switch (name)
                {
                    case "start": res = "start"; break;
                    case "at": now = N(op[1]); res = S(now); break;
                    case "norm": ContentRules.Norm(db, save, now); res = ""; break;
                    case "tick": res = FTick(ContentRules.Tick(db, save, now)); break;
                    case "touch": case "touch0": res = S(ContentRules.Touch(db, save, now, (bool)op[1])); break;
                    case "idleInfo": res = FIdle(ContentRules.IdleInfo(db, save, now)); break;
                    case "idleClaim": res = FGot(ContentRules.IdleClaim(db, save, now)); break;
                    case "idleFast": res = FGot(ContentRules.IdleFast(db, save, now)); break;
                    case "missionView": res = FMission(ContentRules.MissionView(db, save)); break;
                    case "missionClaim": res = S(ContentRules.MissionClaim(db, save, (string)op[1])); break;
                    case "missionClaimAll":
                    {
                        MissionClaimAllResult r = ContentRules.MissionClaimAll(db, save, (string)op[1], rr);
                        res = S(r.Points) + " " + FGot(r.Got);
                        break;
                    }
                    case "tierClaim": res = FGot(ContentRules.TierClaim(db, save, (string)op[1], N(op[2]), rr)); break;
                    case "takePending": res = FGot(ContentRules.TakePending(db, save, rr)); break;
                    case "bump": res = B(ContentRules.Bump(db, save, (string)op[1], N(op[2]), Str(op[3]))); break;
                    case "bumpDaily":
                    {
                        var sb = new StringBuilder();
                        foreach (string ty in new[] { "login", "dungeon_run", "ball_shot", "enh", "rd_run", "box_open" }) sb.Append(B(ContentRules.Bump(db, save, ty, 1000, "daily")));
                        res = sb.ToString();
                        break;
                    }
                    case "attendView": res = FAttend(ContentRules.AttendView(db, save)); break;
                    case "attendClaim":
                    {
                        AttendClaimResult r = ContentRules.AttendClaim(db, save, now, rr);
                        res = r != null ? S(r.Day) + " " + FGot(r.Got) : "null";
                        break;
                    }
                    case "rdInfo": res = FRd(ContentRules.RdInfo(db, save, (string)op[1])); break;
                    case "rdReward": res = FGrants(ContentRules.RdReward(db, save, (string)op[1], N(op[2]), Str(op[3]))); break;
                    case "rdWin": res = FGot(ContentRules.RdWin(db, save, (string)op[1], N(op[2]), Str(op[3]), rr)); break;
                    case "rdSweep":
                    {
                        RdSweepResult r = ContentRules.RdSweep(db, save, (string)op[1], (bool)op[2], rr);
                        res = r != null ? S(r.N) + " " + FGot(r.Got) : "null";
                        break;
                    }
                    case "rdSetPart": ContentRules.RdSetPart(db, save, (string)op[1]); res = ""; break;
                    case "towerInfo":
                    {
                        TowerInfo r = ContentRules.TowerInfo(db, save);
                        res = string.Join(" ", new[] { B(r.Open), S(r.Best), S(r.Next) });
                        break;
                    }
                    case "towerReward": res = FGrants(ContentRules.TowerReward(db, save, N(op[1]))); break;
                    case "towerWin": res = FGot(ContentRules.TowerWin(db, save, N(op[1]), rr)); break;
                    case "jackpotState": res = FJp(ContentRules.JackpotState(db, save, now)); break;
                    case "jackpotGiftInfo":
                    {
                        JackpotGiftInfo g = ContentRules.JackpotGiftInfo(db, save, now);
                        res = g != null ? string.Join(" ", new[] { B(g.Taken), g.Key, U(g.Ball) }) : "null";
                        break;
                    }
                    case "jackpotGift": res = FGot(ContentRules.JackpotGift(db, save, now)); break;
                    case "jackpotShot": res = S(ContentRules.JackpotShot(db, save, now, N(op[1]))); break;
                    case "jackpotFxDue": res = ContentRules.JackpotFxDue(db, save, now) ?? "null"; break;
                    case "jackpotFxSeen": ContentRules.JackpotFxSeen(db, save, (string)op[1]); res = ""; break;
                    case "achView": res = Join("|", ContentRules.AchView(db, save), FAch); break;
                    case "achClaim": res = FGot(ContentRules.AchClaim(db, save, (string)op[1], (bool)op[2], rr)); break;
                    case "achClaimGroup": res = FGot(ContentRules.AchClaimGroup(db, save, (string)op[1], rr)); break;
                    case "achAdd": ContentRules.AchAdd(db, save, (string)op[1], N(op[2])); res = ""; break;
                    case "achMax": ContentRules.AchMax(db, save, (string)op[1], N(op[2])); res = ""; break;
                    case "achState": res = S(ContentRules.AchState(db, save, (string)op[1])); break;
                    case "dots": res = FDots(ContentRules.Dots(db, save, now)); break;
                    case "newlyOpened": res = string.Join(",", ContentRules.NewlyOpened(db, save)); break;
                    case "dayKey": res = S(ContentRules.DayKey(db, N(op[1]))); break;
                    case "weekKey": res = S(ContentRules.WeekKey(db, N(op[1]))); break;
                    case "nextResetTs": res = S(ContentRules.NextResetTs(db, N(op[1]))); break;
                    case "unlocked": res = B(ContentRules.Unlocked(db, save, (string)op[1])); break;
                    case "runBalls": res = S(ContentRules.RunBalls(db, save)); break;
                    case "setClear": save.Stage.ClearId = N(op[1]); res = ""; break;
                    case "gacha": res = B(GameRules.GachaDraw(rdb, save, N(op[1]), rr).Ok); break;
                    case "give":
                    {
                        string k = (string)op[1];
                        save.Cur.Set(k, save.Cur.Get(k) + N(op[2]));
                        res = S(save.Cur.Get(k));
                        break;
                    }
                    case "openBoxes":
                    {
                        OpenBoxesResult r = GameRules.OpenBoxes(rdb, save, "all", 999, rr);
                        res = B(r.Ok) + " " + r.Items.Count;
                        break;
                    }
                    case "recommendDeckEquip":
                    {
                        OkChanged r = GameRules.RecommendDeckEquip(rdb, save);
                        res = B(r.Ok) + " " + string.Join(",", r.Changed);
                        break;
                    }
                    case "enhOnce":
                    {
                        EnhResult r = GameRules.EnhOnce(rdb, save, (string)op[1]);
                        res = B(r.Ok) + " " + r.Reason;
                        break;
                    }
                    default: throw new InvalidDataException("모르는 일: " + name);
                }
                string d = Dump(save);
                string got = res + " # " + Hash16(d);
                string want = (string)outs[i];
                string where = sc["name"] + " " + i + "번째 " + OpText(op);
                if (want != got)
                {
                    string near = "";
                    JToken wd = dumps[i.ToString(System.Globalization.CultureInfo.InvariantCulture)];
                    if (wd != null) near = "\n--- HTML 저장 ---\n" + (string)wd;
                    Assert.Fail(where + "\n기대: " + want + "\n결과: " + got + "\n--- C# 저장 ---\n" + d + near);
                }
                JToken full = dumps[i.ToString(System.Globalization.CultureInfo.InvariantCulture)];
                if (full != null) Assert.AreEqual((string)full, d, where + "의 저장 전체");
            }
        }
    }
}
