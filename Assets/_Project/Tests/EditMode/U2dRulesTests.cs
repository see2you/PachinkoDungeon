using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U2-d: 판 사이의 규칙(PD.Core.Rules.GameRules)이 HTML의 rules.js와 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u2d_rules.json (Tools/golden/make_u2d.js가 HTML 코드로 돌린 것).
    /// 결과를 make_u2d.js의 f…() 함수들과 같은 글로 만들어 한 줄씩 견준다. 저장은 매번 지문(SHA-256의 앞 16자리)을, 25번마다 전체를 견준다.
    /// </summary>
    public class U2dRulesTests
    {
        static JObject _g;
        static RulesDb _base;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2d_rules.json");
                return _g;
            }
        }

        static RulesDb BaseDb
        {
            get
            {
                if (_base == null) _base = RulesJson.DbFromTables(TableSet.LoadDirectory(TestPaths.DataDir));
                return _base;
            }
        }

        // ───── 글 만들기 (make_u2d.js와 같게) ─────

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string B(bool x)
        {
            return x ? "1" : "0";
        }

        static string U(string s)
        {
            return s ?? "-";
        }

        static string J(string sep, IEnumerable<string> parts)
        {
            return string.Join(sep, parts);
        }

        static string FLevel(LevelInfo r)
        {
            return J(" ", new[] { S(r.Level), S(r.Cur), S(r.Need), B(r.Max), S(r.Ratio), S(r.StatMult) });
        }

        static string FStats(CharStats s)
        {
            return J(" ", new[] { s.Id, U(s.Name), S(s.Grade), U(s.Role), S(s.Enh), s.AtkType, S(s.Hp), S(s.Atk), S(s.Cd), S(s.Guard), B(s.Aoe), S(s.Heal), S(s.HealCd), S(s.HealPs) });
        }

        static string FSkill(SkillDef k)
        {
            var effs = new List<string>();
            foreach (SkillEffectDef e in k.Effects) effs.Add(J("/", new[] { S(e.No), e.Target, e.Effect, S(e.Value), e.Unit, S(e.Dur) }));
            return J("|", new[] { k.Id, S(k.Kind), k.Name, k.Trigger, S(k.TriggerValue), S(k.Prefill), S(k.PrefillGap), S(k.Fx), k.Desc, J(";", effs) });
        }

        static string FCutin(CutinDef c)
        {
            return c == null ? "null" : J(",", new[] { B(c.Use), S(c.Sec), S(c.FxSec), S(c.PerRun), S(c.Gap) });
        }

        static string FSkills(List<SkillDef> list)
        {
            var a = new List<string>();
            foreach (SkillDef k in list) a.Add(FSkill(k));
            return J("#", a);
        }

        static string FMember(PartyMemberDef p)
        {
            return J(" ", new[] { p.Id, S(p.Grade), S(p.Hp), S(p.Atk), S(p.Cd), S(p.Heal), S(p.HealCd), S(p.Guard), U(p.Name), U(p.Role), S(p.Enh), p.AtkType, B(p.Aoe), S(p.HealPs), FCutin(p.Cutin), FSkills(p.Skills) });
        }

        /// <summary>던전 규칙이 읽는 칸만 (DungeonJson.Member와 견줄 때).</summary>
        static string FMemberCore(PartyMemberDef p)
        {
            var sk = new List<string>();
            foreach (SkillDef k in p.Skills)
            {
                var effs = new List<string>();
                foreach (SkillEffectDef e in k.Effects) effs.Add(J("/", new[] { e.Target, e.Effect, S(e.Value), e.Unit, S(e.Dur) }));
                sk.Add(J("|", new[] { k.Id, S(k.Kind), k.Trigger, S(k.TriggerValue), S(k.Prefill), S(k.PrefillGap), J(";", effs) }));
            }
            return J(" ", new[] { p.Id, S(p.Grade), S(p.Hp), S(p.Atk), S(p.Cd), S(p.Heal), S(p.HealCd), S(p.Guard), S(p.Lead), FCutin(p.Cutin), J("#", sk) });
        }

        enum StageKind { Stage, Content, Tower }

        static string FStage(RulesDb db, StageDef d, StageKind kind)
        {
            if (d == null) return "null";
            var rooms = new List<string>();
            foreach (RoomDef r in d.Rooms) rooms.Add(r.Kind + ":" + string.Join("", r.Mobs) + ":" + S(r.Extra));
            var mobs = new List<string>();
            foreach (string k in db.SlotOf.Keys())
            {
                MobDef m = d.Mobs[k];
                mobs.Add(J(":", new[] { m.Id, U(m.Name), U(m.Species), S(m.Hp), S(m.Atk), S(m.Cd), S(m.Balls), S(m.Heavy) }));
            }
            bool st = kind == StageKind.Stage, ct = kind == StageKind.Content, tw = kind == StageKind.Tower;
            string f = st ? J(",", new[] { S(d.FirstGold), S(d.FirstBox), S(d.FirstTicket) }) : "-";
            return J(" ", new[]
            {
                d.Id, d.Label, S(d.Chapter), st ? S(d.Stage) : "-", st ? U(d.Kind) : "-", st ? U(d.Template) : "-", st ? U(d.ChapterName) : "-", U(d.Theme),
                st ? U(d.ThemeName) : "-", S(d.RoomScale), S(d.HpMult), S(d.AtkMult), S(d.RewardMult), S(d.RecCp), st ? S(d.UnlockId) : "-", f, B(d.NoBalls),
                ct ? U(d.Dungeon) : "-", ct ? S(d.Tier) : "-", st ? "-" : S(d.RefStageId), B(d.Tower), tw ? S(d.Floor) : "-", B(d.Boss),
                string.Join("", d.ExtraSlots), J(",", rooms), J(",", mobs),
            });
        }

        /// <summary>던전 규칙이 읽는 칸만 (DungeonJson.Stage와 견줄 때).</summary>
        static string FStageCore(StageDef d)
        {
            var rooms = new List<string>();
            foreach (RoomDef r in d.Rooms) rooms.Add(r.Kind + ":" + string.Join("", r.Mobs) + ":" + S(r.Extra));
            var keys = new List<string>(d.Mobs.Keys);
            keys.Sort(StringComparer.Ordinal);
            var mobs = new List<string>();
            foreach (string k in keys)
            {
                MobDef m = d.Mobs[k];
                mobs.Add(J(":", new[] { k, m.Id, S(m.Hp), S(m.Atk), S(m.Cd), S(m.Balls), S(m.Heavy) }));
            }
            return J(" ", new[] { d.Id, S(d.RoomScale), S(d.HpMult), S(d.AtkMult), B(d.NoBalls), string.Join("", d.ExtraSlots), J(",", rooms), J(",", mobs) });
        }

        static string FTier(TierRow r, bool tower)
        {
            if (r == null) return "null";
            return J(" ", new[] { S(r.Id), S(r.Tier), U(r.Template), S(r.RefStageId), S(r.ChapterRef), S(r.HpMult), S(r.AtkMult), S(r.RecCp), tower ? "-" : S(r.UnlockId), tower ? S(r.Boss) : "-" });
        }

        static string FOk(bool ok, string reason)
        {
            return B(ok) + " " + reason;
        }

        static string FEnh(EnhResult r)
        {
            return J(" ", new[] { B(r.Ok), r.Reason, S(r.Cost), r.HasEnh ? "-" : S(r.Lack), r.HasEnh ? S(r.Enh) : "-" });
        }

        static string FBulk(EnhBulkPlan p, bool withOk)
        {
            return J(" ", new[] { withOk ? B(p.Ok) : "-", S(p.Steps), S(p.Gold), S(p.From), S(p.To) });
        }

        static string FGrant(GrantResult x)
        {
            return J(":", new[] { x.Id, S(x.Grade), x.Kind, S(x.DupeCnt), S(x.XticketCnt), B(x.Joined) });
        }

        static string FGacha(GachaResult r)
        {
            var a = new List<string>();
            foreach (GrantResult x in r.Results) a.Add(FGrant(x));
            return FOk(r.Ok, r.Reason) + " " + J(",", a);
        }

        static string FBoxes(JsDict<double> b)
        {
            var a = new List<string>();
            foreach (string k in b.Keys()) a.Add(k + "=" + S(b[k]));
            return J(",", a);
        }

        static string FOpen(OpenBoxesResult r)
        {
            var a = new List<string>();
            foreach (OpenedItem x in r.Items) a.Add(J(":", new[] { x.Box, x.Id, x.Part, S(x.Grade), B(x.Sold) }));
            return J(" ", new[] { FOk(r.Ok, r.Reason), S(r.Sold), S(r.Gold), J(",", a) });
        }

        static string FSell(SellResult r)
        {
            return J(" ", new[] { FOk(r.Ok, r.Reason), S(r.Gold), S(r.N) });
        }

        static string FBulkPlan(BulkSellPlan p)
        {
            return J(" ", new[] { S(p.N), S(p.Gold), S(p.Skipped), S(p.High), J(",", p.Ids), J(",", p.Uids) });
        }

        static string FBulkSell(BulkSellResult r)
        {
            return J(" ", new[] { FOk(r.Ok, r.Reason), S(r.N), S(r.Gold), S(r.Skipped) });
        }

        static string FInv(List<InvEntry> list)
        {
            var a = new List<string>();
            for (int i = 0; i < list.Count && i < 40; i++)
            {
                InvEntry x = list[i];
                a.Add(J(":", new[] { x.Key, U(x.Uid), x.Id, x.Part, S(x.Grade), S(x.N), S(x.Lock), S(x.Fresh), S(x.Got), S(x.Enh), x.By, U(x.Name) }));
            }
            return S(list.Count) + " " + J(",", a);
        }

        static string FOptions(List<EquipOption> list)
        {
            var a = new List<string>();
            for (int i = 0; i < list.Count && i < 30; i++)
            {
                EquipOption x = list[i];
                a.Add(J(":", new[] { x.Key, x.Uid, x.Id, x.Part, S(x.Grade), S(x.Enh), x.By, S(x.Lock), S(x.N), S(x.Ratio), B(x.Cur), U(x.Name) }));
            }
            return S(list.Count) + " " + J(",", a);
        }

        static string FEquipOn(EquipOnResult r)
        {
            return J(" ", new[] { FOk(r.Ok, r.Reason), U(r.Uid), U(r.From), U(r.Part) });
        }

        static string FPlan(EqEnhPlan p)
        {
            return J(" ", new[] { FOk(p.Ok, p.Reason), S(p.Steps), S(p.Gold), S(p.From), S(p.To), S(p.Lack), S(p.Next) });
        }

        static string FEnhance(EquipEnhanceResult r)
        {
            return J(" ", new[] { FOk(r.Ok, r.Reason), r.Ok ? "-" : S(r.Lack), U(r.Uid), U(r.Key), S(r.Steps), S(r.Gold), r.Ok ? S(r.From) : "-", r.Ok ? S(r.To) : "-" });
        }

        static string FItem(ItemRef x)
        {
            return x == null ? "null" : J(":", new[] { x.Key, x.Uid, x.Id, x.Part, S(x.Grade), S(x.Enh), x.By, S(x.Lock), S(x.N) });
        }

        static string FChanged(OkChanged r)
        {
            return B(r.Ok) + " " + J(",", r.Changed);
        }

        static string FSortie(SortieResult r)
        {
            return J(" ", new[] { FOk(r.Ok, r.Reason), r.HasId ? S(r.Id) : "null" });
        }

        static string FClear(StageClearResult r)
        {
            string w = r.Rewards != null ? J(",", new[] { S(r.Rewards.Gold), S(r.Rewards.Box), S(r.Rewards.Ticket), FBoxes(r.Rewards.Boxes) }) : "null";
            return J(" ", new[] { B(r.First), w, r.HasUnlocked ? S(r.Unlocked) : "null" });
        }

        static string FRate(List<RateTableRow> rows)
        {
            var a = new List<string>();
            foreach (RateTableRow g in rows)
            {
                var cs = new List<string>();
                foreach (RateChar c in g.Chars) cs.Add(c.Id + "=" + S(c.RatePct));
                a.Add(J(":", new[] { S(g.Grade), U(g.Name), S(g.RatePct), S(g.XticketCnt), J("/", cs) }));
            }
            return J(",", a);
        }

        /// <summary>make_u2d.js의 dump()와 같은 글.</summary>
        static string Dump(SaveState s)
        {
            var L = new List<string>();
            L.Add("v=" + S(s.V));
            var cur = new List<string>();
            foreach (string k in RulesDb.CurIds) cur.Add(k + ":" + S(s.Cur.Get(k)));
            foreach (string k in s.Cur.Extra.Keys()) cur.Add(k + ":" + S(s.Cur.Extra[k]));
            L.Add("cur=" + J(",", cur));
            L.Add("bm=" + S(s.BallMult) + " fl=" + S(s.FeverLeft));
            var chars = new List<string>();
            foreach (string id in s.Chars.Keys())
            {
                OwnedChar o = s.Chars[id];
                var eq = new List<string>();
                foreach (string p in o.Eq.Keys()) eq.Add(p + "=" + o.Eq[p]);
                chars.Add(id + ":" + S(o.Enh) + ":" + S(o.Dupe) + ":" + J("/", eq));
            }
            L.Add("chars=" + J(",", chars));
            L.Add("new=" + J(",", s.NewChars.Keys()));
            L.Add("deck=" + J(",", s.Deck) + " manual=" + B(s.DeckManual));
            L.Add("stage=" + S(s.Stage.ClearId) + ":" + S(s.Stage.FailCnt));
            var xc = new List<string>();
            foreach (string g in s.Gacha.Xconv.Keys()) xc.Add(g + "=" + S(s.Gacha.Xconv[g]));
            L.Add("gacha=" + S(s.Gacha.DrawCnt) + ":" + J("/", xc));
            L.Add("flag=" + J(",", s.Flag.Keys()));
            L.Add("set=" + J(",", new[] { B(s.Set.Sound), S(s.Set.Speed), S(s.Set.Burst), S(s.Set.AutoAdvance), S(s.Set.ShotMult) }));
            InventoryState inv = s.Inv;
            L.Add("boxes=" + FBoxes(inv.Boxes));
            var st = new List<string>();
            foreach (string id in inv.Stacks.Keys())
            {
                EquipStack t = inv.Stacks[id];
                st.Add(J(":", new[] { id, S(t.N), S(t.G), S(t.Lock), S(t.Fresh), S(t.Got) }));
            }
            L.Add("stacks=" + J(",", st));
            var it = new List<string>();
            foreach (string u in inv.Items.Keys())
            {
                EquipItem t = inv.Items[u];
                it.Add(J(":", new[] { u, t.Id, t.Part, S(t.G), S(t.Enh), t.By, S(t.Lock), S(t.Got) }));
            }
            L.Add("items=" + J(",", it));
            L.Add("inv=" + J(",", new[] { S(inv.Useq), S(inv.Seq), S(inv.AutoSell), inv.Sort }));
            return string.Join("\n", L);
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

        /// <summary>정해 둔 수를 차례로 내는 난수 (make_u2d.js의 seq).</summary>
        sealed class SeqRandom : IRandom
        {
            readonly double[] _v;
            int _i;

            public SeqRandom(double[] v)
            {
                _v = v;
            }

            public double Next()
            {
                return _v[_i++ % _v.Length];
            }
        }

        static double[] Hexes(string list)
        {
            string[] a = list.Split(',');
            var v = new double[a.Length];
            for (int i = 0; i < a.Length; i++) v[i] = TestPaths.Bits(a[i]);
            return v;
        }

        /// <summary>표의 null과 없는 칸은 '-' (C#은 NaN과 null로 담는다).</summary>
        static string V(double x)
        {
            return double.IsNaN(x) ? "-" : S(x);
        }

        static string V(string x)
        {
            return x ?? "-";
        }

        /// <summary>일의 이름과 인자를 글로 (Json.NET의 글쓰기를 쓰지 않는다: 우분투의 Mono에는 그것이 부르는 어셈블리가 없다).</summary>
        static string OpText(JArray op)
        {
            var a = new List<string>();
            foreach (JToken t in op) a.Add(JsValue.ToJsString(t));
            return "[" + string.Join(" ", a) + "]";
        }

        // ───── 인자 읽기 ─────

        /// <summary>글로 적은 수 ("undefined", "NaN"은 NaN).</summary>
        static double N(string s)
        {
            if (s == "undefined" || s == "NaN") return double.NaN;
            return JsNum.Parse(s);
        }

        /// <summary>JSON의 인자 (null은 HTML의 undefined: NaN).</summary>
        static double N(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return double.NaN;
            return JsValue.ToNumber(t);
        }

        static string Str(JToken t)
        {
            return t == null || t.Type == JTokenType.Null ? null : (string)t;
        }

        static List<string> Strs(JToken t)
        {
            var a = new List<string>();
            foreach (JToken x in (JArray)t) a.Add((string)x);
            return a;
        }

        static List<double> Nums(JToken t)
        {
            var a = new List<double>();
            foreach (JToken x in (JArray)t) a.Add(N(x));
            return a;
        }

        static double Times(JToken t)
        {
            if (t != null && t.Type == JTokenType.String && (string)t == "all") return double.PositiveInfinity;
            return N(t);
        }

        // ───── 테스트 ─────

        [Test]
        public void PowMatchesV8()
        {
            int n = 0, bad = 0;
            string first = null;
            foreach (JToken c in (JArray)G["pow"])
            {
                double x = TestPaths.Bits(c[0]), y = TestPaths.Bits(c[1]), want = TestPaths.Bits(c[2]);
                double got = JsMath.Pow(x, y);
                n++;
                bool same = double.IsNaN(want) ? double.IsNaN(got) : TestPaths.BitsOf(got) == TestPaths.BitsOf(want);
                if (!same)
                {
                    bad++;
                    if (first == null) first = S(x) + " ** " + S(y) + ": node " + S(want) + ", C# " + S(got);
                }
            }
            Assert.Greater(n, 4000);
            Assert.AreEqual(0, bad, "Math.pow가 다르다 (" + bad + "/" + n + "). 처음: " + first);
        }

        [Test]
        public void FixedMatchesHtml()
        {
            RulesDb db = RulesJson.DbFromTables(TableSet.LoadDirectory(TestPaths.DataDir));
            Lcg rr = null;
            int i = 0;
            foreach (JToken lineT in (JArray)G["fixed"])
            {
                string want = (string)lineT;
                string[] a = want.Split(' ');
                string got;
                switch (a[0])
                {
                    case "levelInfo": got = "levelInfo " + a[1] + " " + FLevel(GameRules.LevelInfo(db, N(a[1]))); break;
                    case "levelStatMult": got = "levelStatMult " + a[1] + " " + S(GameRules.LevelStatMult(db, N(a[1]))); break;
                    case "charStats":
                    {
                        EqMultiplier[] ems = { null, new EqMultiplier { Hp = 1.2, Atk = 1.5 }, new EqMultiplier { Hp = 0, Atk = 2.25 }, new EqMultiplier { Hp = 1.0329, Atk = 0 } };
                        double enh = N(a[2]), acc = N(a[3]);
                        EqMultiplier em = ems[int.Parse(a[4])];
                        got = J(" ", new[] { "charStats", a[1], a[2], a[3], a[4], FStats(GameRules.CharStats(db, a[1], enh, acc, em)), S(GameRules.CharCp(db, a[1], enh, acc, em)) });
                        break;
                    }
                    case "cpBand":
                    {
                        CpBandRow b = GameRules.CpBand(db, N(a[1]), N(a[2]));
                        got = "cpBand " + a[1] + " " + a[2] + " " + (b != null ? b.Id : "null");
                        break;
                    }
                    case "rateTable": got = "rateTable " + FRate(GameRules.RateTable(db)); break;
                    case "enhCost": got = "enhCost " + a[1] + " " + a[2] + " " + S(GameRules.EnhCost(db, a[1], N(a[2]))); break;
                    case "eqStatOf": got = "eqStatOf " + a[1] + " " + GameRules.EqStatOf(db, a[1]); break;
                    case "eqRatio": got = J(" ", new[] { "eqRatio", a[1], a[2], a[3], S(GameRules.EqRatio(db, a[1], N(a[2]), N(a[3]))) }); break;
                    case "sellGold": got = "sellGold " + a[1] + " " + S(GameRules.SellGold(db, N(a[1]))); break;
                    case "eqEnhCost":
                    {
                        double g = N(a[1]), lv = N(a[2]);
                        got = J(" ", new[] { "eqEnhCost", a[1], a[2], S(GameRules.EqEnhCost(db, g, lv)), S(GameRules.EqSpent(db, g, lv)), S(GameRules.ItemSellGold(db, new EquipItem { G = g, Enh = lv })) });
                        break;
                    }
                    case "stageDef":
                    {
                        double id = N(a[1]);
                        got = J(" ", new[] { "stageDef", a[1], GameRules.StageLabel(db, id), S(GameRules.UnlockNeed(db, id)), FStage(db, GameRules.StageDef(db, id), StageKind.Stage) });
                        break;
                    }
                    case "stageAt":
                    {
                        double v = GameRules.StageAt(db, N(a[1]));
                        got = "stageAt " + a[1] + " " + (double.IsNaN(v) ? "null" : S(v));
                        break;
                    }
                    case "rdTierCnt": got = "rdTierCnt " + a[1] + " " + S(GameRules.RdTierCnt(db, a[1])); break;
                    case "contentStage":
                    {
                        double t = N(a[2]);
                        got = J(" ", new[] { "contentStage", a[1], a[2], FTier(GameRules.RdTierRow(db, a[1], t), false), FStage(db, GameRules.ContentStage(db, a[1], t), StageKind.Content) });
                        break;
                    }
                    case "tower":
                    {
                        double f = N(a[1]);
                        got = J(" ", new[] { "tower", a[1], FTier(GameRules.TowerFloorRow(db, f), true), FStage(db, GameRules.TowerStage(db, f), StageKind.Tower) });
                        break;
                    }
                    case "skillsOf": got = "skillsOf " + a[1] + " " + FSkills(GameRules.SkillsOf(db, a[1])); break;
                    case "cutinOf": got = "cutinOf " + a[1] + " " + FCutin(GameRules.CutinOf(db, N(a[1]))); break;
                    case "scaleReward": got = J(" ", new[] { "scaleReward", a[1], a[2], a[3], S(GameRules.ScaleReward(db, a[1], N(a[2]), N(a[3]))) }); break;
                    case "char":
                    {
                        CharRow c = db.CharOf[a[1]];
                        got = "char " + J(" ", new[] { c.Id, V(c.Name), V(c.Grade), V(c.Role), V(c.Sort), V(c.Use), V(c.Hp), V(c.Atk), V(c.AtkIntervalSec), V(c.GuardMult),
                            V(c.BasicAoe), V(c.HealMult), V(c.HealSec), V(c.Start), V(c.AtkType), V(c.Slot), V(c.Tmp), S(c.Order) });
                        break;
                    }
                    case "edgeRollOne":
                    {
                        double[] v = Hexes(a[1]);
                        var seq = new SeqRandom(v);
                        var ids = new List<string>();
                        for (int k = 0; k < v.Length / 2; k++) ids.Add(GameRules.RollOne(db, seq).Id);
                        got = "edgeRollOne " + a[1] + " " + J(",", ids);
                        break;
                    }
                    case "edgeAddBoxes":
                    {
                        double[] v = Hexes(a[1]);
                        SaveState t = GameRules.NewSave(db, new SeqRandom(new[] { 0.5 }));
                        got = "edgeAddBoxes " + a[1] + " " + FBoxes(GameRules.AddBoxes(db, t, v.Length, new SeqRandom(v)));
                        break;
                    }
                    case "edgeRollBox":
                    {
                        double[] v = Hexes(a[2]);
                        var seq = new SeqRandom(v);
                        var ids = new List<string>();
                        for (int k = 0; k < v.Length / 2; k++)
                        {
                            EquipRow e = GameRules.RollBox(db, a[1], seq);
                            ids.Add(e != null ? e.Id : "null");
                        }
                        got = "edgeRollBox " + a[1] + " " + a[2] + " " + J(",", ids);
                        break;
                    }
                    case "rollOne":
                    {
                        rr = new Lcg(2468);
                        var ids = new List<string>();
                        for (int k = 0; k < 3000; k++) ids.Add(GameRules.RollOne(db, rr).Id);
                        got = "rollOne " + J(",", ids);
                        break;
                    }
                    case "rollBox":
                    {
                        var ids = new List<string>();
                        for (int k = 0; k < 400; k++)
                        {
                            EquipRow e = GameRules.RollBox(db, a[1], rr);
                            ids.Add(e != null ? e.Id : "null");
                        }
                        got = "rollBox " + a[1] + " " + J(",", ids);
                        break;
                    }
                    default: throw new InvalidDataException("모르는 줄: " + a[0]);
                }
                Assert.AreEqual(want, got, "fixed " + i + "번째 줄");
                i++;
            }
            Assert.Greater(i, 3000);
        }

        [Test]
        public void StageDefsGoToDungeonLikeHtml()
        {
            RulesDb db = BaseDb;
            int n = 0;
            foreach (JToken e in (JArray)G["stageJson"])
            {
                var call = (JArray)e["call"];
                StageDef mine;
                switch ((string)call[0])
                {
                    case "stageDef": mine = GameRules.StageDef(db, N(call[1])); break;
                    case "contentStage": mine = GameRules.ContentStage(db, (string)call[1], N(call[2])); break;
                    default: mine = GameRules.TowerStage(db, N(call[1])); break;
                }
                StageDef html = DungeonJson.Stage((JObject)TableJson.Parse((string)e["json"]));
                Assert.AreEqual(FStageCore(html), FStageCore(mine), OpText(call));
                n++;
            }
            Assert.Greater(n, 15);
        }

        static IEnumerable<TestCaseData> Scenarios()
        {
            var list = new List<TestCaseData>();
            JArray sc = (JArray)TestPaths.Golden("u2d_rules.json")["scenarios"];
            for (int i = 0; i < sc.Count; i++) list.Add(new TestCaseData(i).SetName("U2dScenario_" + i));
            return list;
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

        [TestCaseSource("Scenarios")]
        public void ScenarioMatchesHtml(int index)
        {
            var sc = (JObject)((JArray)G["scenarios"])[index];
            RulesDb db = RulesJson.DbFromTables(TablesWith(sc["tables"] as JObject, sc["removed"] as JArray));
            var rr = new Lcg((uint)(long)sc["seed"]);
            var ops = (JArray)sc["ops"];
            var outs = (JArray)sc["out"];
            var dumps = (JObject)sc["dumps"];
            var partyJson = (JObject)sc["partyJson"];
            SaveState save = null;
            for (int i = 0; i < ops.Count; i++)
            {
                var op = (JArray)ops[i];
                string name = (string)op[0];
                string res;
                List<PartyMemberDef> party = null;
                switch (name)
                {
                    case "newSave": save = GameRules.NewSave(db, rr); res = "newSave"; break;
                    case "give":
                    {
                        string k = (string)op[1];
                        save.Cur.Set(k, save.Cur.Get(k) + N(op[2]));
                        res = S(save.Cur.Get(k));
                        break;
                    }
                    case "setCur":
                    {
                        string k = (string)op[1];
                        save.Cur.Set(k, N(op[2]));
                        res = S(save.Cur.Get(k));
                        break;
                    }
                    case "stageDef": res = FStage(db, GameRules.StageDef(db, N(op[1])), StageKind.Stage); break;
                    case "contentStage": res = FStage(db, GameRules.ContentStage(db, (string)op[1], N(op[2])), StageKind.Content); break;
                    case "towerStage": res = FStage(db, GameRules.TowerStage(db, N(op[1])), StageKind.Tower); break;
                    case "gacha": res = FGacha(GameRules.GachaDraw(db, save, N(op[1]), rr)); break;
                    case "grantChar": res = FGrant(GameRules.GrantChar(db, save, (string)op[1])); break;
                    case "enhOnce": res = FEnh(GameRules.EnhOnce(db, save, (string)op[1])); break;
                    case "enhCheck": res = FEnh(GameRules.EnhCheck(db, save, (string)op[1])); break;
                    case "canEnh": res = B(GameRules.CanEnh(db, save, (string)op[1])); break;
                    case "enhBulk": res = FBulk(GameRules.EnhBulk(db, save, (string)op[1]), true); break;
                    case "enhBulkPlan": res = FBulk(GameRules.EnhBulkPlanOf(db, save, (string)op[1]), false); break;
                    case "drawCount": res = S(GameRules.DrawCount(db, save)); break;
                    case "addBoxes": res = FBoxes(GameRules.AddBoxes(db, save, N(op[1]), rr)); break;
                    case "addBoxesOf": res = S(GameRules.AddBoxesOf(db, save, (string)op[1], N(op[2]))); break;
                    case "openBoxes": res = FOpen(GameRules.OpenBoxes(db, save, (string)op[1], N(op[2]), rr)); break;
                    case "autoSell": save.Inv.AutoSell = N(op[1]); res = S(save.Inv.AutoSell); break;
                    case "sellEquip": res = FSell(GameRules.SellEquip(db, save, (string)op[1], N(op[2]))); break;
                    case "bulkSellPlan": res = FBulkPlan(GameRules.BulkSellPlanOf(db, save, Nums(op[1]), Strs(op[2]))); break;
                    case "bulkSell": res = FBulkSell(GameRules.BulkSell(db, save, Nums(op[1]), Strs(op[2]))); break;
                    case "setLock": res = B(GameRules.SetLock(save, (string)op[1], (bool)op[2])); break;
                    case "clearFresh": GameRules.ClearFresh(save); res = ""; break;
                    case "invList": res = FInv(GameRules.InvList(db, save, (string)op[1], Strs(op[2]), Nums(op[3]))); break;
                    case "equipOptions": res = FOptions(GameRules.EquipOptions(db, save, (string)op[1], (string)op[2])); break;
                    case "equipOn": res = FEquipOn(GameRules.EquipOn(db, save, (string)op[1], (string)op[2])); break;
                    case "equipOff":
                    {
                        OkReason r = GameRules.EquipOff(db, save, (string)op[1], (string)op[2]);
                        res = FOk(r.Ok, r.Reason);
                        break;
                    }
                    case "equipDiff": res = S(GameRules.EquipDiff(db, save, (string)op[1], (string)op[2], (string)op[3])); break;
                    case "eqEnhPlan": res = FPlan(GameRules.EqEnhPlanOf(db, save, (string)op[1], Times(op[2]))); break;
                    case "equipEnhance": res = FEnhance(GameRules.EquipEnhance(db, save, (string)op[1], Times(op[2]))); break;
                    case "sellItem": res = FSell(GameRules.SellItem(db, save, (string)op[1])); break;
                    case "setItemLock": res = B(GameRules.SetItemLock(save, (string)op[1], (bool)op[2])); break;
                    case "recommendEquip": res = FChanged(GameRules.RecommendEquip(db, save, (string)op[1])); break;
                    case "recommendDeckEquip": res = FChanged(GameRules.RecommendDeckEquip(db, save)); break;
                    case "equipBetter": res = B(GameRules.EquipBetter(db, save, (string)op[1], (string)op[2])); break;
                    case "keyItem": res = FItem(GameRules.KeyItem(db, save, (string)op[1])); break;
                    case "deckAdd":
                    {
                        OkReason r = GameRules.DeckAdd(db, save, (string)op[1]);
                        res = FOk(r.Ok, r.Reason);
                        break;
                    }
                    case "deckRemove":
                    {
                        OkReason r = GameRules.DeckRemove(db, save, (string)op[1]);
                        res = FOk(r.Ok, r.Reason);
                        break;
                    }
                    case "deckMove":
                    {
                        OkReason r = GameRules.DeckMove(db, save, N(op[1]), N(op[2]));
                        res = FOk(r.Ok, r.Reason);
                        break;
                    }
                    case "deckResetOrder": res = B(GameRules.DeckResetOrder(db, save).Ok); break;
                    case "deckAuto": res = "1 " + B(GameRules.DeckAuto(db, save)); break;
                    case "deckRefresh": GameRules.DeckRefresh(db, save); res = J(",", save.Deck); break;
                    case "recommendOrder": res = J(",", GameRules.RecommendOrder(db, save, Strs(op[1]))); break;
                    case "deckCp": res = S(GameRules.DeckCp(db, save, op[1].Type == JTokenType.Null ? null : Strs(op[1]))); break;
                    case "ownedCp": res = S(GameRules.OwnedCp(db, save, (string)op[1])); break;
                    case "partyOf":
                    {
                        party = GameRules.PartyOf(db, save);
                        var a = new List<string>();
                        foreach (PartyMemberDef p in party) a.Add(FMember(p));
                        res = J(" ; ", a);
                        break;
                    }
                    case "stageClear": res = FClear(GameRules.StageClear(db, save, N(op[1]), rr)); break;
                    case "stageFail": res = S(GameRules.StageFail(db, save)); break;
                    case "sortieCheck": res = FSortie(GameRules.SortieCheck(db, save)); break;
                    case "autoNext": res = FSortie(GameRules.AutoNext(db, save)); break;
                    case "ballGain": res = S(GameRules.BallGain(db, save, N(op[1]), N(op[2]))); break;
                    case "ballUse": res = S(GameRules.BallUse(db, save, N(op[1]))); break;
                    case "ballMult": res = S(GameRules.BallMult(db, save)); break;
                    case "levelInfo": res = FLevel(GameRules.LevelInfo(db, save.Cur.Exp)); break;
                    case "accMult": res = S(GameRules.AccMult(db, save)); break;
                    case "canEnter": res = B(GameRules.CanEnter(db, save)); break;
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
                JToken pj = partyJson[i.ToString(System.Globalization.CultureInfo.InvariantCulture)];
                if (pj != null)
                {
                    List<PartyMemberDef> html = DungeonJson.Party((JArray)TableJson.Parse((string)pj));
                    Assert.AreEqual(html.Count, party.Count, where);
                    for (int k = 0; k < html.Count; k++) Assert.AreEqual(FMemberCore(html[k]), FMemberCore(party[k]), where + " 던전에 넘기는 덱 " + k);
                }
            }
        }

        [Test]
        public void JsDictKeepsJsOrder()
        {
            var d = new JsDict<int>();
            d["b"] = 1;
            d["10"] = 2;
            d["a"] = 3;
            d["2"] = 4;
            d["01"] = 5;      // 0으로 시작하면 배열 번호가 아니다
            d["4294967295"] = 6;   // 2^32 − 1은 배열 번호가 아니다
            d["b"] = 7;       // 있는 열쇠는 자리 그대로
            Assert.AreEqual("2,10,b,a,01,4294967295", string.Join(",", d.Keys()));
            d.Remove("b");
            d["b"] = 8;       // 지웠다 다시 넣으면 맨 뒤
            Assert.AreEqual("2,10,a,01,4294967295,b", string.Join(",", d.Keys()));
            Assert.AreEqual(8, d["b"]);
        }

        [Test]
        public void JsSortIsStable()
        {
            var list = new List<KeyValuePair<int, int>>();
            for (int i = 0; i < 200; i++) list.Add(new KeyValuePair<int, int>(i % 7, i));
            JsSort.Sort(list, (a, b) => a.Key - b.Key);
            for (int i = 1; i < list.Count; i++)
            {
                Assert.LessOrEqual(list[i - 1].Key, list[i].Key);
                if (list[i - 1].Key == list[i].Key) Assert.Less(list[i - 1].Value, list[i].Value);
            }
        }
    }
}
