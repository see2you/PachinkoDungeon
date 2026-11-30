using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using PD.Core.Dungeon;

namespace PD.Data
{
    /// <summary>
    /// 던전 규칙(PD.Core.Dungeon)이 받는 것을 JSON에서 만든다. 모양은 HTML의 <c>db.dungeon</c>, <c>partyOf()</c>, <c>stageDef()</c>가 내는 객체와 같다.
    /// HTML이 <c>x || 기본값</c>으로 읽는 칸은 없거나 0이면 기본값, 그대로 읽는 칸은 없으면 NaN이다 (HTML과 같은 결과가 나게).
    /// </summary>
    public static class DungeonJson
    {
        /// <summary>HTML <c>createDb</c>의 <c>db.dungeon</c>: <c>cfg_dungeon.value</c>에 <c>cfg_skill.value.slot_hold_sec</c>(없으면 0)를 더한 것.</summary>
        public static DungeonCfg CfgFromTables(TableSet tables)
        {
            var v = (JObject)tables.Value("cfg_dungeon").DeepClone();
            JToken skill = tables.TryGet("cfg_skill");
            double hold = 0;
            if (skill != null)
            {
                var sv = skill["value"] as JObject;
                hold = sv != null ? NumOr(sv, "slot_hold_sec", 0) : double.NaN;
            }
            v["slotHoldSec"] = hold;
            return Cfg(v);
        }

        /// <summary><c>db.dungeon</c> 모양의 객체에서.</summary>
        public static DungeonCfg Cfg(JObject v)
        {
            var c = new DungeonCfg();
            JToken crit = v["crit"], gauge = v["gauge"], slot = v["slot"], roulette = v["roulette"];
            c.CritChance = NumRaw(crit, "chance");
            c.CritMult = NumRaw(crit, "mult");
            c.AtkSpread = NumRaw(v, "atkSpread");
            c.HeavyMult = NumRaw(v, "heavyMult");
            c.MobSpread = NumRaw(v, "mobSpread");
            c.WalkSec = NumRaw(v, "walkSec");
            c.EnterSec = NumRaw(v, "enterSec");
            c.GaugeMax = NumRaw(gauge, "max");
            c.GaugePerHit = NumRaw(gauge, "perHit");
            c.GaugePerKill = NumRaw(gauge, "perKill");
            c.SlotSec = NumRaw(slot, "sec");
            c.SlotSpinSec = NumRaw(slot, "spinSec");
            var mt = v["multTable"] as JArray;
            if (mt != null)
                foreach (JToken e in mt)
                {
                    var a = (JArray)e;
                    c.MultTable.Add(new WeightedValue(Num(a[0]), Num(a[1])));
                }
            var segs = roulette != null ? roulette["segs"] as JArray : null;
            if (segs != null) foreach (JToken e in segs) c.RouletteSegs.Add(Num(e));
            c.RouletteSpinSec = NumRaw(roulette, "spinSec");
            c.MultSumCap = NumRaw(v, "mult_sum_cap");
            c.SlotHoldSec = NumOr(v, "slotHoldSec", 0);
            return c;
        }

        /// <summary><c>partyOf()</c>가 낸 배열에서 (자리 1번이 맨 앞).</summary>
        public static List<PartyMemberDef> Party(JArray party)
        {
            var list = new List<PartyMemberDef>(party.Count);
            foreach (JToken p in party) list.Add(Member((JObject)p));
            return list;
        }

        public static PartyMemberDef Member(JObject p)
        {
            var d = new PartyMemberDef
            {
                Id = Str(p, "id"),
                Grade = NumRaw(p, "grade"),
                Hp = NumRaw(p, "hp"),
                Atk = NumRaw(p, "atk"),
                Cd = NumRaw(p, "cd"),
                Heal = NumRaw(p, "heal"),
                HealCd = NumOr(p, "healCd", 0),
                Guard = NumOr(p, "guard", 1),
                Lead = NumOr(p, "lead", 0),
            };
            var skills = p["skills"] as JArray;
            if (skills != null) foreach (JToken s in skills) d.Skills.Add(Skill((JObject)s));
            var c = p["cutin"] as JObject;
            if (c != null)
            {
                d.Cutin = new CutinDef
                {
                    Use = Truthy(c["use"]),
                    Sec = NumRaw(c, "sec"),
                    FxSec = NumOr(c, "fxSec", 0),
                    PerRun = NumRaw(c, "perRun"),
                    Gap = NumOr(c, "gap", 0),
                };
            }
            return d;
        }

        public static SkillDef Skill(JObject s)
        {
            double kind = NumRaw(s, "kind");
            var d = new SkillDef
            {
                Id = Str(s, "id"),
                Kind = double.IsNaN(kind) ? 0 : (int)kind,
                Trigger = Str(s, "trigger"),
                TriggerValue = NumRaw(s, "triggerValue"),
                Prefill = NumOr(s, "prefill", 0),
                PrefillGap = NumOr(s, "prefillGap", 0),
            };
            var effects = s["effects"] as JArray;
            if (effects != null)
                foreach (JToken e in effects)
                {
                    var eo = (JObject)e;
                    d.Effects.Add(new SkillEffectDef
                    {
                        Target = Str(eo, "target"),
                        Effect = Str(eo, "effect"),
                        Value = NumRaw(eo, "value"),
                        Unit = Str(eo, "unit"),
                        Dur = NumRaw(eo, "dur"),
                    });
                }
            return d;
        }

        /// <summary><c>stageDef()</c>(반복 던전은 <c>contentStage()</c>)가 낸 객체에서.</summary>
        public static StageDef Stage(JObject st)
        {
            var d = new StageDef
            {
                Id = JsValue.ToJsString(st["id"]),
                RoomScale = NumRaw(st, "roomScale"),
                HpMult = NumOr(st, "hpMult", 1),
                AtkMult = NumOr(st, "atkMult", 1),
                NoBalls = Truthy(st["noBalls"]),
            };
            foreach (JToken r in (JArray)st["rooms"])
            {
                var room = new RoomDef { Kind = Str(r, "kind"), Extra = NumOr(r, "extra", 0) };
                foreach (JToken m in (JArray)r["mobs"]) room.Mobs.Add(JsValue.ToJsString(m));
                d.Rooms.Add(room);
            }
            foreach (var kv in (JObject)st["mobs"])
            {
                JToken m = kv.Value;
                d.Mobs[kv.Key] = new MobDef
                {
                    Id = Str(m, "id"),
                    Hp = NumRaw(m, "hp"),
                    Atk = NumRaw(m, "atk"),
                    Cd = NumRaw(m, "cd"),
                    Balls = NumRaw(m, "balls"),
                    Heavy = NumOr(m, "heavy", 0),
                };
            }
            var ex = st["extraSlots"] as JArray;
            if (ex != null) foreach (JToken e in ex) d.ExtraSlots.Add(JsValue.ToJsString(e));
            return d;
        }

        // ───── JS처럼 값 읽기 ─────

        /// <summary>JS의 <c>Number(값)</c>: 없음은 NaN, null은 0, 참거짓은 1·0, 글은 수로 바꾼다.</summary>
        public static double Num(JToken t)
        {
            if (t == null || t.Type == JTokenType.Undefined) return double.NaN;
            switch (t.Type)
            {
                case JTokenType.Null: return 0;
                case JTokenType.Boolean: return (bool)t ? 1 : 0;
                case JTokenType.Integer:
                case JTokenType.Float: return JsValue.ToNumber(t);
                case JTokenType.String:
                {
                    string s = ((string)t).Trim();
                    if (s.Length == 0) return 0;
                    double v;
                    return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
                }
                default: return double.NaN;
            }
        }

        /// <summary>HTML이 <c>o.key</c>를 그대로 쓰는 칸 (없으면 NaN).</summary>
        public static double NumRaw(JToken o, string key)
        {
            return o == null || o.Type != JTokenType.Object ? double.NaN : Num(o[key]);
        }

        /// <summary>HTML이 <c>o.key || 기본값</c>으로 읽는 칸 (없음, 0, NaN이면 기본값).</summary>
        public static double NumOr(JToken o, string key, double fallback)
        {
            if (o == null || o.Type != JTokenType.Object) return fallback;
            JToken t = o[key];
            if (!Truthy(t)) return fallback;
            return Num(t);
        }

        /// <summary>JS의 참거짓 (없음, null, false, 0, NaN, 빈 글이 거짓).</summary>
        public static bool Truthy(JToken t)
        {
            if (t == null) return false;
            switch (t.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined: return false;
                case JTokenType.Boolean: return (bool)t;
                case JTokenType.Integer:
                case JTokenType.Float:
                {
                    double v = JsValue.ToNumber(t);
                    return v != 0 && !double.IsNaN(v);
                }
                case JTokenType.String: return ((string)t).Length > 0;
                default: return true;
            }
        }

        static string Str(JToken o, string key)
        {
            JToken t = o[key];
            return t == null ? "" : JsValue.ToJsString(t);
        }
    }
}
