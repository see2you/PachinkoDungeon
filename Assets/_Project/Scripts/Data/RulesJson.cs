using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PD.Core;
using PD.Core.Rules;

namespace PD.Data
{
    /// <summary>
    /// 판 사이의 규칙(PD.Core.Rules.GameRules)이 읽는 <see cref="RulesDb"/>를 표에서 만든다. HTML <c>js/rules.js</c>의 <c>createDb(t)</c>와
    /// <c>buildChars(t)</c>를 그대로 옮겼다 (표를 고치지 않는다. 받은 표의 값을 그대로 담는다).
    /// 수의 칸은 표에 없거나 null이면 NaN이다 (<see cref="RulesDb"/>의 설명).
    /// </summary>
    public static class RulesJson
    {
        /// <summary>표 묶음 전체에서 (HTML <c>createDb(loadTables())</c>).</summary>
        public static RulesDb DbFromTables(TableSet t)
        {
            var db = new RulesDb();

            var bursts = t.Value("cfg_pinball")["bursts"] as JArray;
            if (bursts != null) foreach (JToken b in bursts) db.PinballBursts.Add(Raw(b));
            var shotMults = t.Value("cfg_pinball")["shot_mults"];
            if (DungeonJson.Truthy(shotMults)) db.PinballShotMults = Strictly(shotMults);   // (db.pinball.shot_mults || [1])
            var speeds = t.Value("cfg_dungeon")["speeds"];
            if (speeds != null) db.DungeonSpeeds = Strictly(speeds);
            JObject param = t.Value("stage_param");
            db.Param.BaseCp = Raw(param["base_cp"]);
            db.Param.RoomScale = Raw(param["room_scale"]);
            JToken run = t.TryGet("cfg_run");
            if (run != null)
            {
                JToken v = run["value"];
                db.RunCfg.BallCap = Raw(v["ball_cap"]);
                db.RunCfg.BallMultMode = Str(v["ball_mult_mode"]);
                db.RunCfg.HintFailCnt = Raw(v["hint_fail_cnt"]);
            }
            else
            {
                db.RunCfg.BallCap = 0;
                db.RunCfg.BallMultMode = "avg";
                db.RunCfg.HintFailCnt = 2;
            }
            JToken reward = t.TryGet("cfg_reward");
            if (reward != null)
            {
                foreach (var kv in (JObject)reward["value"]) db.RewardCfg[kv.Key] = Strict(kv.Value);
            }
            else
            {
                db.RewardCfg["gold"] = 1;
                db.RewardCfg["exp"] = 0;
                db.RewardCfg["box"] = 0;
                db.RewardCfg["ticket"] = 0;
            }
            JToken grant = t.TryGet("grant_start");
            if (grant != null)
                foreach (JToken r in (JArray)grant["rows"])
                    db.GrantStart.Add(new GrantRow { Kind = Str(r["kind"]), Id = Str(r["id"]), Amount = Raw(r["amount"]) });

            // 등급, 캐릭터, 뽑기, 강화
            foreach (JToken r in t.Rows("grade"))
            {
                var g = new GradeRow { Grade = Raw(r["grade"]), Id = Str(r["id"]), Name = Str(r["name"]) };
                db.Grades.Add(g);
                db.GradeOf[Key(r["grade"])] = g;
            }
            foreach (JObject c in BuildChars(t))
            {
                var row = CharOf(c, db.Chars.Count);
                db.Chars.Add(row);
                db.CharOf[Key(c["id"])] = row;
            }
            foreach (CharRow c in db.Chars)
            {
                if (c.Use != 1) continue;   // pool_main: use가 1인 캐릭터 전부 (G-2)
                db.Pool.Add(c);
                string gk = JsNum.ToString(c.Grade);
                List<CharRow> list;
                if (!db.PoolByGrade.TryGetValue(gk, out list)) db.PoolByGrade[gk] = list = new List<CharRow>();
                list.Add(c);
            }
            JToken rate = t.Get("rate_gacha_main");
            foreach (JToken r in (JArray)rate["rows"]) db.Rate.Add(new RateRow { Grade = Raw(r["grade"]), RatePct = Raw(r["rate_pct"]) });
            db.DrawMax = Raw(rate["draw_max_cnt"]);
            JToken enh = t.Get("enh");
            foreach (JToken r in (JArray)enh["rows"])
            {
                var e = new EnhRow { Enh = Raw(r["enh"]), StatMult = Raw(r["stat_mult"]) };
                foreach (var kv in (JObject)r) if (kv.Value.Type == JTokenType.Integer || kv.Value.Type == JTokenType.Float) e.Cols[kv.Key] = JsValue.ToNumber(kv.Value);
                db.EnhRows.Add(e);
                db.EnhOf[Key(r["enh"])] = e;
            }
            db.EnhMax = Raw(enh["enh_max"]);
            foreach (JToken r in t.Rows("xticket")) db.XticketOf[Key(r["grade"])] = new XticketRow { Grade = Raw(r["grade"]), XticketCnt = Raw(r["xticket_cnt"]) };

            // 계정 레벨
            JToken acc = t.Get("account_level");
            foreach (JToken r in (JArray)acc["rows"]) db.Levels.Add(new LevelRow { Level = Raw(r["level"]), NeedExp = Raw(r["need_exp"]), StatMult = Raw(r["stat_mult"]) });
            var lv = acc["value"] as JObject;
            if (lv != null)
            {
                db.LevelCfg.NeedExpGrowth = Raw(lv["need_exp_growth"]);
                db.LevelCfg.AccStatStep = Raw(lv["acc_stat_step"]);
            }
            db.LvNeed.Add(0);
            db.LvCum.Add(0);
            db.LvCum.Add(0);
            foreach (LevelRow r in db.Levels)
            {
                db.LvNeed.Add(r.NeedExp);
                db.LvCum.Add(db.LvCum[db.LvCum.Count - 1] + r.NeedExp);
            }

            // 전투력, 덱
            JObject cp = t.Value("cp");
            db.Cp.K = Raw(cp["k"]);
            db.Cp.AoeMult = Raw(cp["aoe_mult"]);
            db.Cp.HealSec = Raw(cp["heal_sec"]);
            db.Cp.SoloMult = Raw(cp["solo_mult"]);
            var band = cp["band"] as JArray;
            if (band != null)
                foreach (JToken b in band)
                    db.Cp.Band.Add(new CpBandRow { Id = Str(b["id"]), Name = Str(b["name"]), MaxRatioIsNull = b["max_ratio"] != null && b["max_ratio"].Type == JTokenType.Null, MaxRatio = Raw(b["max_ratio"]) });
            JObject deck = t.Value("deck");
            db.DeckRule.MaxCnt = Raw(deck["max_cnt"]);
            db.DeckRule.MinCnt = Raw(deck["min_cnt"]);
            db.DeckRule.AutoTop = Raw(deck["auto_top"]);

            // 스킬
            JToken skillCfg = t.TryGet("cfg_skill");
            if (skillCfg != null)
            {
                JToken v = skillCfg["value"];
                db.SkillCfg = new SkillCfg { SkillUse = Raw(v["skill_use"]), CutinPerRun = Raw(v["cutin_per_run"]), CutinGapSec = Raw(v["cutin_gap_sec"]) };
                foreach (JToken r in (JArray)skillCfg["rows"])
                    db.CutinOf[Key(r["grade"])] = new CutinRow { Grade = Raw(r["grade"]), CutinUse = Raw(r["cutin_use"]), CutinSec = Raw(r["cutin_sec"]), FxSec = Raw(r["fx_sec"]) };
            }
            JToken skill = t.TryGet("skill");
            if (skill != null)
                foreach (JToken r in (JArray)skill["rows"])
                    db.SkillRows.Add(new SkillRow
                    {
                        Id = JsValue.ToJsString(r["id"]), EffNo = DungeonJson.Num(r["eff_no"]), Name = TruthyStr(r["name"]), Trigger = Str(r["trigger"]),
                        TriggerValue = DungeonJson.Num(r["trigger_value"]), Target = Str(r["target"]), Effect = Str(r["effect"]), Value = DungeonJson.Num(r["value"]),
                        ValueUnit = TruthyStr(r["value_unit"]), DurationSec = DungeonJson.Num(r["duration_sec"]), Fx = DungeonJson.Num(r["fx"]), Desc = TruthyStr(r["desc"]),
                    });
            JToken skillCd = t.TryGet("cfg_skill_cd");
            if (skillCd != null)
            {
                JToken v = skillCd["value"];
                db.SkillCd = new SkillCdCfg
                {
                    S1CdSec = Raw(v["s1_cd_sec"]), S1Prefill = DungeonJson.Num(v["s1_prefill"]), S3CdSec = Raw(v["s3_cd_sec"]),
                    S3Prefill = DungeonJson.Num(v["s3_prefill"]), S3PrefillGap = DungeonJson.Num(v["s3_prefill_gap"]),
                };
            }

            // 스테이지
            foreach (JToken r in t.Rows("mon_slot"))
                db.SlotOf[Key(r["id"])] = new MonSlotRow
                {
                    Id = Key(r["id"]), Name = Str(r["name"]), Hp = Raw(r["hp"]), Atk = Raw(r["atk"]), AtkIntervalSec = Raw(r["atk_interval_sec"]),
                    BallCnt = Raw(r["ball_cnt"]), HeavyPct = Raw(r["heavy_pct"]),
                };
            JToken rt = t.Get("room_template");
            foreach (JToken r in (JArray)rt["rows"]) db.TemplateOf[Key(r["id"])] = TemplateOf(r);
            foreach (JToken r in (JArray)rt["rooms"])
            {
                string k = Key(r["template"]);
                List<RoomRow> list;
                if (!db.RoomsOf.TryGetValue(k, out list)) db.RoomsOf[k] = list = new List<RoomRow>();
                list.Add(RoomOf(r));
            }
            foreach (List<RoomRow> list in db.RoomsOf.Values) JsSort.Sort(list, (a, b) => a.Room - b.Room);
            foreach (JToken r in t.Rows("theme")) db.ThemeOf[Key(r["id"])] = new ThemeRow { Id = Str(r["id"]), Name = Str(r["name"]) };
            JToken chapter = t.Get("chapter");
            var chCols = (JArray)chapter["cols"];
            foreach (JToken row in (JArray)chapter["rows"])
            {
                JObject o = TableRows.RowObj(chCols, (JArray)row);
                var ch = new ChapterRow { Key = Key(row[0]), Name = Str(o["name"]), Theme = Str(o["theme"]) };
                foreach (var kv in o)
                    if (kv.Key.StartsWith("mon_", StringComparison.Ordinal) && DungeonJson.Truthy(kv.Value)) ch.Mon[kv.Key] = JsValue.ToJsString(kv.Value);
                db.ChapterIdx[ch.Key] = db.ChapterRows.Count;
                db.ChapterRows.Add(ch);
            }
            JToken stage = t.Get("stage");
            var stCols = (JArray)stage["cols"];
            foreach (JToken row in (JArray)stage["rows"])
            {
                JObject o = TableRows.RowObj(stCols, (JArray)row);
                var s = new StageRow
                {
                    Key = Key(row[0]), Id = Raw(o["id"]), Chapter = Raw(o["chapter"]), Stage = Raw(o["stage"]), Kind = Str(o["kind"]), Template = Str(o["template"]),
                    HpMult = Raw(o["hp_mult"]), AtkMult = Raw(o["atk_mult"]), RewardMult = Raw(o["reward_mult"]), FirstGold = Raw(o["first_gold"]),
                    FirstBoxCnt = Raw(o["first_box_cnt"]), FirstTicketCnt = Raw(o["first_ticket_cnt"]), RecCp = Raw(o["rec_cp"]), UnlockId = Raw(o["unlock_id"]),
                };
                db.StageIdx[s.Key] = db.StageRows.Count;
                db.StageRows.Add(s);
            }

            // 지속 콘텐츠의 던전
            db.DgnGold = TierTableOf(t.TryGet("dgn_gold"));
            db.DgnEquip = TierTableOf(t.TryGet("dgn_equip"));
            JToken ct = t.TryGet("content_template");
            if (ct != null)
            {
                db.ContentTemplate = new ContentTemplateTable();
                foreach (JToken r in (JArray)ct["rows"]) db.ContentTemplate.Rows.Add(TemplateOf(r));
                foreach (JToken r in (JArray)ct["rooms"]) db.ContentTemplate.Rooms.Add(RoomOf(r));
            }
            JToken tower = t.TryGet("tower");
            if (tower != null)
            {
                TierTable rows = TierTableOf(tower);
                JToken p = tower["param"];
                db.Tower = new TowerTable
                {
                    Rows = rows.Rows, RefOffset = Raw(p["ref_offset"]), RecK = Raw(p["rec_k"]), AdjFloor = Raw(p["adj_floor"]), AdjBoss = Raw(p["adj_boss"]),
                    ChapterGrowthLast = Raw(p["chapter_growth_last"]), BaseCp = Raw(p["base_cp"]),
                };
            }

            // 인벤토리와 상자, 장비
            JToken equip = t.TryGet("equip");
            if (equip != null)
                foreach (JToken r in (JArray)equip["rows"])
                {
                    var e = new EquipRow { Id = Str(r["id"]), Part = Str(r["part"]), Grade = Raw(r["grade"]), Name = Str(r["name"]) };
                    db.Equips.Add(e);
                    db.EquipOf[Key(r["id"])] = e;
                    string pk = Key(r["part"]), gk = Key(r["grade"]);
                    Dictionary<string, List<EquipRow>> byGrade;
                    if (!db.EquipBy.TryGetValue(pk, out byGrade)) db.EquipBy[pk] = byGrade = new Dictionary<string, List<EquipRow>>(StringComparer.Ordinal);
                    List<EquipRow> list;
                    if (!byGrade.TryGetValue(gk, out list)) byGrade[gk] = list = new List<EquipRow>();
                    list.Add(e);
                }
            JToken rateBox = t.TryGet("rate_box");
            if (rateBox != null)
            {
                var order = new List<string>();
                var raw = new Dictionary<string, List<WeightedGrade>>(StringComparer.Ordinal);
                foreach (JToken r in (JArray)rateBox["rows"])
                {
                    string bk = Key(r["box"]);
                    List<WeightedGrade> list;
                    if (!raw.TryGetValue(bk, out list))
                    {
                        raw[bk] = list = new List<WeightedGrade>();
                        order.Add(bk);
                    }
                    list.Add(new WeightedGrade(Raw(r["grade"]), Raw(r["rate_pct"])));
                }
                foreach (string bk in order)
                {
                    List<WeightedGrade> list = raw[bk];
                    double sum = 0;
                    foreach (WeightedGrade x in list) sum = sum + x.Rate;
                    var norm = new List<WeightedGrade>(list.Count);
                    foreach (WeightedGrade x in list) norm.Add(new WeightedGrade(x.Grade, sum > 0 ? x.Rate / sum : 0));
                    db.BoxRate[bk] = norm;
                }
            }
            var partRate = rateBox != null ? rateBox["box_part_rate"] as JArray : null;
            if (partRate != null)
                foreach (JToken r in partRate) db.BoxPartRate.Add(new WeightedBox(Str(r["box"]), Raw(r["rate"])));
            else
                foreach (string b in RulesDb.BoxIds) db.BoxPartRate.Add(new WeightedBox(b, 0.25));
            JToken sell = t.TryGet("equip_sell");
            if (sell != null)
            {
                foreach (JToken r in (JArray)sell["rows"]) db.SellOf[Key(r["grade"])] = new SellRow { Grade = Raw(r["grade"]), SellGold = Raw(r["sell_gold"]) };
                var sv = sell["value"];
                db.SellRefund = DungeonJson.Truthy(sv) ? OrZero(Raw(sv["sell_refund"])) : 0;
            }
            JToken eqStat = t.TryGet("equip_stat");
            if (eqStat != null)
                foreach (JToken r in (JArray)eqStat["rows"])
                {
                    string pk = Key(r["part"]);
                    JsDict<EqStatRow> byGrade;
                    if (!db.EqStat.TryGetValue(pk, out byGrade)) db.EqStat[pk] = byGrade = new JsDict<EqStatRow>();
                    byGrade[Key(r["grade"])] = new EqStatRow { Stat = Str(r["stat"]), Pct = Raw(r["base_pct"]) };
                }
            JToken eqEnh = t.TryGet("equip_enh");
            JToken ev = eqEnh != null && DungeonJson.Truthy(eqEnh["value"]) ? eqEnh["value"] : null;
            db.EqEnhMax = ev != null ? OrZero(Raw(ev["equip_enh_max"])) : 0;
            db.EqEnhStep = ev != null ? OrZero(Raw(ev["equip_enh_step"])) : 0;
            if (eqEnh != null)
                foreach (JToken r in (JArray)eqEnh["rows"]) db.EqCost[Key(r["grade"]) + "_" + Key(r["level"])] = Raw(r["cost_gold"]);
            return db;
        }

        /// <summary>
        /// HTML <c>buildChars(t)</c>: 밸런스의 char에 구현의 char_add(겉모습의 열, 임시 배정)를 id로 합치고,
        /// slot이 붙은 줄에 능력치가 없으면 char_slot의 그 자리 능력치를 옮긴다. 받은 표는 고치지 않는다 (줄마다 새 객체).
        /// </summary>
        static List<JObject> BuildChars(TableSet t)
        {
            JToken addT = t.TryGet("char_add"), slotT = t.TryGet("char_slot");
            Dictionary<string, JObject> addOf = addT != null ? TableRows.ByKey((JArray)addT["rows"], "id") : new Dictionary<string, JObject>(StringComparer.Ordinal);
            Dictionary<string, JObject> slotOf = slotT != null ? TableRows.ByKey((JArray)slotT["rows"], "slot") : new Dictionary<string, JObject>(StringComparer.Ordinal);
            string[] slotCols = { "grade", "role", "hp", "atk", "atk_interval_sec", "guard_mult", "basic_aoe", "heal_mult", "heal_sec" };
            var list = new List<JObject>();
            foreach (JToken rowT in t.Rows("char"))
            {
                var row = (JObject)rowT;
                var c = (JObject)row.DeepClone();
                JObject a;
                if (addOf.TryGetValue(JsValue.ToJsString(c["id"]), out a))
                {
                    foreach (var kv in a) if (kv.Key != "id" && kv.Key != "slot") c[kv.Key] = kv.Value.DeepClone();
                    double hp = Raw(row["hp"]);
                    if (DungeonJson.Truthy(a["slot"]) && !(hp > 0))
                    {
                        JObject s;
                        if (slotOf.TryGetValue(JsValue.ToJsString(a["slot"]), out s))
                        {
                            foreach (string k in slotCols)
                            {
                                JToken v = s[k];
                                if (v == null) c.Remove(k);   // JS에서 c[k] = undefined (없는 칸)
                                else c[k] = v.DeepClone();
                            }
                            string slot = JsValue.ToJsString(a["slot"]);
                            c["slot"] = slot;
                            c["sort"] = JsNum.Parse(slot.Length > 1 ? slot.Substring(1) : "");   // Number(a.slot.slice(1))
                            c["tmp"] = 1;
                        }
                    }
                }
                list.Add(c);
            }
            return list;
        }

        static CharRow CharOf(JObject c, int order)
        {
            return new CharRow
            {
                Id = Str(c["id"]), Name = Str(c["name"]), Grade = Raw(c["grade"]), Role = Str(c["role"]), Sort = Raw(c["sort"]), Use = Raw(c["use"]),
                Hp = Raw(c["hp"]), Atk = Raw(c["atk"]), AtkIntervalSec = Raw(c["atk_interval_sec"]), GuardMult = Raw(c["guard_mult"]),
                BasicAoe = Raw(c["basic_aoe"]), HealMult = Raw(c["heal_mult"]), HealSec = Raw(c["heal_sec"]), Start = Raw(c["start"]),
                AtkType = Str(c["atk_type"]), Slot = Str(c["slot"]), Tmp = Raw(c["tmp"]), Order = order,
            };
        }

        static RoomTemplateRow TemplateOf(JToken r)
        {
            return new RoomTemplateRow { Id = Str(r["id"]), BossSlot = Str(r["boss_slot"]), RoomCnt = Raw(r["room_cnt"]) };
        }

        static RoomRow RoomOf(JToken r)
        {
            return new RoomRow
            {
                Template = Str(r["template"]), Room = Raw(r["room"]), Kind = Str(r["kind"]), BossCnt = Raw(r["boss_cnt"]), ECnt = Raw(r["e_cnt"]),
                ACnt = Raw(r["a_cnt"]), BCnt = Raw(r["b_cnt"]), ExtraMaxCnt = Raw(r["extra_max_cnt"]),
            };
        }

        /// <summary>cols와 rows로 적은 단계 표 (dgn_gold, dgn_equip, tower). 없으면 null.</summary>
        static TierTable TierTableOf(JToken table)
        {
            if (table == null) return null;
            var tt = new TierTable();
            var cols = (JArray)table["cols"];
            foreach (JToken rowT in (JArray)table["rows"])
            {
                var row = (JArray)rowT;
                JObject o = TableRows.RowObj(cols, row);
                JToken tier = o["tier"] ?? o["floor"];
                tt.Rows.Add(new TierRow
                {
                    Col1 = row.Count > 1 ? Strict(row[1]) : double.NaN, Id = Raw(o["id"]), Tier = Raw(tier), Template = Str(o["template"]),
                    RefStageId = Raw(o["ref_stage_id"]), ChapterRef = Raw(o["chapter_ref"]), HpMult = Raw(o["hp_mult"]), AtkMult = Raw(o["atk_mult"]),
                    RecCp = Raw(o["rec_cp"]), UnlockId = Raw(o["unlock_id"]), Boss = Raw(o["boss"]),
                });
            }
            return tt;
        }

        // ───── 값 읽기 ─────

        /// <summary>
        /// 표의 수 칸을 HTML이 그 값을 그대로 셈에 쓸 때처럼: 수는 그대로, 글은 <c>Number(글)</c>, 참거짓은 1·0, 없음(undefined)과 null은 NaN.
        /// (null을 셈에 쓰면 JS는 0으로 보지만 규칙은 null 칸을 <c>&gt; 0</c>이나 <c>|| 기본값</c>으로만 읽어 NaN과 결과가 같다.)
        /// </summary>
        public static double Raw(JToken v)
        {
            if (v == null) return double.NaN;
            switch (v.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined: return double.NaN;
                default: return DungeonJson.Num(v);
            }
        }

        /// <summary>수일 때만 그 값 (HTML이 <c>=== 1</c>로 견주는 칸: 글 "1"은 1이 아니다).</summary>
        static double Strict(JToken v)
        {
            return v != null && (v.Type == JTokenType.Integer || v.Type == JTokenType.Float) ? JsValue.ToNumber(v) : double.NaN;
        }

        /// <summary>
        /// <c>목록.indexOf(값)</c>으로 견주는 목록 (저장의 배속, 발사 배수): 수인 칸만 그 값, 아니면 NaN (JS의 <c>===</c>는 수와 글을 같다고 보지 않는다).
        /// 배열이 아니면 빈 목록.
        /// </summary>
        static List<double> Strictly(JToken list)
        {
            var a = new List<double>();
            var arr = list as JArray;
            if (arr != null) foreach (JToken x in arr) a.Add(Strict(x));
            return a;
        }

        static double OrZero(double x)
        {
            return x != 0 && !double.IsNaN(x) ? x : 0;
        }

        /// <summary>글 칸: 없거나 null이면 null, 아니면 JS의 <c>String(값)</c>.</summary>
        static string Str(JToken v)
        {
            if (v == null || v.Type == JTokenType.Null || v.Type == JTokenType.Undefined) return null;
            return JsValue.ToJsString(v);
        }

        /// <summary>HTML이 <c>r.x || ''</c>로 읽는 글 칸: 참이면 글, 아니면 null.</summary>
        static string TruthyStr(JToken v)
        {
            return DungeonJson.Truthy(v) ? JsValue.ToJsString(v) : null;
        }

        /// <summary>JS 객체의 열쇠 (<c>String(값)</c>, 없으면 "undefined").</summary>
        static string Key(JToken v)
        {
            return JsValue.ToJsString(v);
        }
    }
}
