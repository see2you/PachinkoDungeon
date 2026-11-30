using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PD.Core;
using PD.Core.Rules;

namespace PD.Data
{
    /// <summary>HTML이 표를 읽다 멈추는 곳(TypeError)에서 C#도 멈춘다.</summary>
    public sealed class TableShapeException : Exception
    {
        public TableShapeException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// 표의 검사. HTML <c>js/rules.js</c>의 <c>Rules.validate(createDb(t))</c>
    /// (= <c>validate</c> + <c>validateSkills</c> + <c>validateInv</c> + <c>validateEquip</c>)와 같은 글을 같은 차례로 낸다 (01 예외 17, 18).
    /// HTML은 게임을 시작할 때 이것을 돌려 틀린 곳이 있으면 게임을 열지 않는다. 유니티는 원격에서 받은 표를 쓰기 전에도 돌린다.
    /// <para>
    /// 검사는 받은 값 그대로(null과 없는 칸, 글로 적힌 수, 엉뚱한 꼴)를 JS처럼 읽어야 같은 글이 나온다. 그래서 <see cref="RulesDb"/>가 아니라
    /// 표를 <see cref="JsNode"/>로 바꾸고 <c>createDb</c>가 만드는 것 가운데 검사가 읽는 것을 그대로 만든다 (<see cref="JsOps"/>의 비교와 더하기).
    /// <c>createDb</c>나 검사가 JS에서 멈추는 표(없는 표의 칸을 읽음, 줄이 null 등)는 <see cref="TableShapeException"/>으로 멈춘다.
    /// </para>
    /// 다르게 두는 것 (U3 기록의 가정): 열쇠나 ID가 JS 프로토타입의 이름(constructor 등)인 표, equip의 part에 정규식의 특수 문자가 있는 표.
    /// </summary>
    public static class TableCheck
    {
        static readonly string[] SkillTriggers = { "always", "cooldown", "on_room", "on_attack", "on_kill", "on_hp_below" };
        static readonly string[] SkillEffects = { "dmg", "heal", "shield", "guard", "atk_up", "spd_up", "stun", "cover", "weaken", "atk_down", "revive", "invuln", "cd_cut" };
        static readonly string[] SkillTargets = { "self", "front_ally", "weak_ally", "all_allies", "down_ally", "front_enemy", "weak_enemy", "all_enemies" };
        static readonly string[] SlotCols = { "grade", "role", "hp", "atk", "atk_interval_sec", "guard_mult", "basic_aoe", "heal_mult", "heal_sec" };
        static readonly string[] StageNeed = { "id", "chapter", "stage", "kind", "template", "hp_mult", "atk_mult", "reward_mult", "first_gold", "first_box_cnt", "first_ticket_cnt", "rec_cp", "unlock_id" };

        // ───── 부르는 곳 ─────

        /// <summary>틀린 곳의 글들 (HTML <c>Rules.validate(createDb(t))</c>). 비면 지난 것. 표의 꼴이 HTML이 멈출 만큼 틀렸으면 <see cref="TableShapeException"/>.</summary>
        public static List<string> Errors(TableSet t)
        {
            return Errors(ToNodes(t));
        }

        /// <summary>표 이름 → 표(JSON 값)로 (표를 고쳐 보는 테스트와 원격 표에서 쓴다).</summary>
        public static Dictionary<string, JsNode> ToNodes(TableSet t)
        {
            var d = new Dictionary<string, JsNode>(StringComparer.Ordinal);
            foreach (string name in t.Names) d[name] = NodeOf(t.Get(name));
            return d;
        }

        /// <summary>JToken(표를 읽은 것)을 <see cref="JsNode"/>로.</summary>
        public static JsNode NodeOf(JToken v)
        {
            if (v == null) return JsNode.Undefined;
            switch (v.Type)
            {
                case JTokenType.Null: return JsNode.Null;
                case JTokenType.Undefined: return JsNode.Undefined;
                case JTokenType.Boolean: return JsNode.Bool((bool)v);
                case JTokenType.Integer:
                case JTokenType.Float: return JsNode.Num(JsValue.ToNumber(v));
                case JTokenType.String: return JsNode.Str((string)v);
                case JTokenType.Array:
                {
                    var a = JsNode.NewArray();
                    foreach (JToken x in (JArray)v) a.Add(NodeOf(x));
                    return a;
                }
                case JTokenType.Object:
                {
                    var o = JsNode.NewObject();
                    foreach (JProperty p in ((JObject)v).Properties()) o.Set(p.Name, NodeOf(p.Value));
                    return o;
                }
                default: throw new NotSupportedException("표에 올 수 없는 값: " + v.Type);
            }
        }

        /// <summary>HTML이 멈추는 곳이면 <see cref="TableShapeException"/>.</summary>
        public static List<string> Errors(IDictionary<string, JsNode> tables)
        {
            try
            {
                var db = new Db(tables);
                var err = Validate(db);
                err.AddRange(ValidateSkills(db));
                err.AddRange(ValidateInv(db));
                err.AddRange(ValidateEquip(db));
                return err;
            }
            catch (TableShapeException)
            {
                throw;
            }
            catch (InvalidOperationException e)
            {
                throw new TableShapeException("표의 꼴이 틀렸다 (HTML은 여기서 멈춘다): " + e.Message, e);
            }
        }

        // ───── createDb (검사가 읽는 것과 HTML이 멈추는 곳) ─────

        sealed class Db
        {
            readonly IDictionary<string, JsNode> _t;
            public JsNode Pinball, Param, RunCfg, RewardCfg, GrantStart, Grades, Rate, DrawMax, EnhMax, Levels, LevelCfg, Cp, DeckRule, SkillCfg, SkillRows;
            public JsNode StageCols, StageRows, Equips, EqEnhMax;
            public JsDict<JsNode> GradeOf, RoleOf, CharOf, EnhOf, XticketOf, CutinOf, SlotOf, TemplateOf, SprMonOf, SellOf, StageIdx, StageCol, EqCost;
            public readonly JsDict<List<JsNode>> PoolByGrade = new JsDict<List<JsNode>>();
            public readonly JsDict<List<JsNode>> RoomsOf = new JsDict<List<JsNode>>();
            public readonly JsDict<JsDict<JsNode>> EqStat = new JsDict<JsDict<JsNode>>();
            public List<JsNode> Chars;
            public readonly List<JsNode> BoxPartRate = new List<JsNode>();   // [box, rate]의 rate만 (합을 낸다)

            public JsNode T(string name)
            {
                JsNode v;
                return _t.TryGetValue(name, out v) ? v : JsNode.Undefined;
            }

            public Db(IDictionary<string, JsNode> t)
            {
                _t = t;
                Pinball = T("cfg_pinball").Get("value");
                T("cfg_dungeon").Get("value");
                if (T("cfg_skill").Truthy()) T("cfg_skill").Get("value").Get("slot_hold_sec");
                Param = T("stage_param").Get("value");
                RunCfg = T("cfg_run").Truthy() ? T("cfg_run").Get("value") : Obj("ball_cap", JsNode.Num(0), "ball_mult_mode", JsNode.Str("avg"), "test_mode", JsNode.Num(0), "hint_fail_cnt", JsNode.Num(2));
                if (T("cfg_view").Truthy()) T("cfg_view").Get("value");
                RewardCfg = T("cfg_reward").Truthy() ? T("cfg_reward").Get("value") : Obj("gold", JsNode.Num(1), "exp", JsNode.Num(0), "box", JsNode.Num(0), "ticket", JsNode.Num(0));
                GrantStart = T("grant_start").Truthy() ? T("grant_start").Get("rows") : JsNode.NewArray();
                Grades = T("grade").Get("rows");
                GradeOf = ByKey(Grades, "grade");
                RoleOf = ByKey(T("role").Get("rows"), "id");
                T("cur").Get("rows");
                Chars = BuildChars();
                CharOf = ByKey(Chars, "id");
                foreach (JsNode c in Chars)
                {
                    if (!JsOps.Is(c.Get("use"), 1)) continue;   // pool: use === 1
                    string g = c.Get("grade").ToJsString();
                    List<JsNode> list;
                    if (!PoolByGrade.TryGetValue(g, out list)) PoolByGrade[g] = list = new List<JsNode>();
                    list.Add(c);
                }
                Rate = T("rate_gacha_main").Get("rows");
                DrawMax = T("rate_gacha_main").Get("draw_max_cnt");
                EnhOf = ByKey(T("enh").Get("rows"), "enh");
                EnhMax = T("enh").Get("enh_max");
                XticketOf = ByKey(T("xticket").Get("rows"), "grade");
                Levels = T("account_level").Get("rows");
                LevelCfg = JsOps.Or(T("account_level").Get("value"), JsNode.NewObject());
                foreach (JsNode r in Iter(Levels)) r.Get("need_exp");                  // lvNeed, lvCum
                Cp = T("cp").Get("value");
                DeckRule = T("deck").Get("value");
                SkillCfg = T("cfg_skill").Truthy() ? T("cfg_skill").Get("value") : JsNode.Null;
                CutinOf = T("cfg_skill").Truthy() ? ByKey(T("cfg_skill").Get("rows"), "grade") : new JsDict<JsNode>();
                SkillRows = T("skill").Truthy() ? T("skill").Get("rows") : JsNode.NewArray();
                if (T("cfg_skill_cd").Truthy()) T("cfg_skill_cd").Get("value");
                SlotOf = ByKey(T("mon_slot").Get("rows"), "id");
                TemplateOf = ByKey(T("room_template").Get("rows"), "id");
                foreach (JsNode r in Iter(T("room_template").Get("rooms")))
                {
                    string k = r.Get("template").ToJsString();
                    List<JsNode> list;
                    if (!RoomsOf.TryGetValue(k, out list)) RoomsOf[k] = list = new List<JsNode>();
                    list.Add(r);
                }
                ByKey(T("theme").Get("rows"), "id");
                T("chapter").Get("cols");
                foreach (JsNode r in ForEach(T("chapter").Get("rows"))) r.Get("0");
                StageCols = T("stage").Get("cols");
                StageRows = T("stage").Get("rows");
                StageIdx = new JsDict<JsNode>();
                int i = 0;
                foreach (JsNode r in ForEach(StageRows)) StageIdx[r.Get("0").ToJsString()] = JsNode.Num(i++);
                StageCol = new JsDict<JsNode>();
                i = 0;
                foreach (JsNode c in ForEach(StageCols)) StageCol[c.ToJsString()] = JsNode.Num(i++);
                T("spr_char").Get("value");
                ByKey(T("spr_char").Get("rows"), "id");
                SprMonOf = ByKey(T("spr_mon").Get("rows"), "id");
                ByKey(JsOps.Or(T("spr_mon").Get("species"), JsNode.NewArray()), "id");
                JsNode c16 = JsOps.Or(T("spr_mon_codex16"), JsNode.NewObject());
                c16.Get("value");
                ByKey(JsOps.Or(c16.Get("species"), JsNode.NewArray()), "id");
                ByKey(JsOps.Or(c16.Get("variants"), JsNode.NewArray()), "id");
                Equips = T("equip").Truthy() ? T("equip").Get("rows") : JsNode.NewArray();
                ByKey(Equips, "id");
                foreach (JsNode e in Iter(Equips))
                {
                    e.Get("part");
                    e.Get("grade");
                }
                if (T("rate_box").Truthy())
                    foreach (JsNode r in Iter(T("rate_box").Get("rows")))
                    {
                        r.Get("box");
                        r.Get("grade");
                    }
                JsNode bpr = T("rate_box").Truthy() ? T("rate_box").Get("box_part_rate") : JsNode.Undefined;
                if (bpr.Truthy())
                {
                    foreach (JsNode r in Map(bpr))
                    {
                        r.Get("box");
                        BoxPartRate.Add(r.Get("rate"));
                    }
                }
                else
                    for (int k = 0; k < RulesDb.BoxIds.Length; k++) BoxPartRate.Add(JsNode.Num(0.25));
                SellOf = T("equip_sell").Truthy() ? ByKey(T("equip_sell").Get("rows"), "grade") : new JsDict<JsNode>();
                if (T("equip_sell").Truthy() && T("equip_sell").Get("value").Truthy()) T("equip_sell").Get("value").Get("sell_refund");
                if (T("cfg_inventory").Truthy()) T("cfg_inventory").Get("value");
                if (T("equip_stat").Truthy())
                    foreach (JsNode r in Iter(T("equip_stat").Get("rows")))
                    {
                        string p = r.Get("part").ToJsString();
                        JsDict<JsNode> byGrade;
                        if (!EqStat.TryGetValue(p, out byGrade)) EqStat[p] = byGrade = new JsDict<JsNode>();
                        byGrade[r.Get("grade").ToJsString()] = r;   // { stat: r.stat, pct: r.base_pct }: 검사는 stat만 읽는다
                    }
                JsNode ee = T("equip_enh");
                JsNode ev = ee.Truthy() ? JsOps.Or(ee.Get("value"), JsNode.NewObject()) : JsNode.NewObject();
                EqEnhMax = JsOps.Or(ev.Get("equip_enh_max"), JsNode.Num(0));
                EqCost = new JsDict<JsNode>();
                if (ee.Truthy())
                    foreach (JsNode r in Iter(ee.Get("rows")))
                        EqCost[JsOps.Prim(r.Get("grade")).ToJsString() + "_" + JsOps.Prim(r.Get("level")).ToJsString()] = r.Get("cost_gold");
            }

            /// <summary>HTML <c>buildChars(t)</c>: char에 char_add를 id로 합치고, slot이 붙었고 체력이 없으면 char_slot의 그 자리 능력치를 옮긴다.</summary>
            List<JsNode> BuildChars()
            {
                JsDict<JsNode> addOf = T("char_add").Truthy() ? ByKey(T("char_add").Get("rows"), "id") : new JsDict<JsNode>();
                JsDict<JsNode> slotOf = T("char_slot").Truthy() ? ByKey(T("char_slot").Get("rows"), "slot") : new JsDict<JsNode>();
                var list = new List<JsNode>();
                int order = 0;
                foreach (JsNode row in Map(T("char").Get("rows")))
                {
                    JsNode c = Assign(row);
                    JsNode a;
                    if (addOf.TryGetValue(c.Get("id").ToJsString(), out a) && a.Truthy())
                    {
                        foreach (string k in a.ForInKeys())
                            if (k != "id" && k != "slot") c.Set(k, a.Get(k));
                        JsNode aslot = a.Get("slot");
                        if (aslot.Truthy() && !JsOps.Gt(row.Get("hp"), 0))
                        {
                            JsNode s;
                            if (slotOf.TryGetValue(aslot.ToJsString(), out s) && s.Truthy())
                            {
                                foreach (string k in SlotCols) c.Set(k, s.Get(k));
                                c.Set("slot", aslot);
                                c.Set("sort", JsNode.Num(SliceFrom1(aslot).ToNumber()));   // Number(a.slot.slice(1))
                                c.Set("tmp", JsNode.Num(1));
                            }
                        }
                    }
                    c.Set("order", JsNode.Num(order++));
                    list.Add(c);
                }
                return list;
            }
        }

        // ───── validate ─────

        static List<string> Validate(Db db)
        {
            var err = new List<string>();
            // 등급의 확률
            JsNode sum = JsNode.Num(0);
            foreach (JsNode g in Iter(db.Grades))
            {
                JsNode r = null;
                foreach (JsNode x in ForEach(db.Rate))   // db.rate.filter(…)[0]: 모든 줄을 본다
                    if (JsOps.StrictEquals(x.Get("grade"), g.Get("grade")) && r == null) r = x;
                if (r == null)
                {
                    err.Add("rate_gacha_main: 등급 " + S(g.Get("grade")) + "의 줄이 없다");
                    continue;
                }
                if (!JsOps.Ge(r.Get("rate_pct"), 0)) err.Add("rate_gacha_main: 등급 " + S(g.Get("grade")) + "의 확률이 수가 아니다");
                sum = JsOps.Add(sum, r.Get("rate_pct"));
                List<JsNode> pool;
                int n = db.PoolByGrade.TryGetValue(S(g.Get("grade")), out pool) ? pool.Count : 0;
                if (JsOps.Gt(r.Get("rate_pct"), 0) && n == 0)
                    err.Add("rate_gacha_main: 등급 " + S(g.Get("grade")) + "(" + S(g.Get("name")) + ")의 확률이 " + S(r.Get("rate_pct")) + "%인데 use가 1인 캐릭터가 없다");
            }
            if (Math.Abs(sum.ToNumber() - 100) > 1e-9) err.Add("rate_gacha_main: 확률의 합이 100이 아니다 (" + S(sum) + ")");
            if (!JsOps.Ge(db.DrawMax, 1)) err.Add("rate_gacha_main: draw_max_cnt가 없다");
            if (!JsOps.Ge(db.DeckRule.Get("max_cnt"), 1) || !JsOps.Ge(db.DeckRule.Get("min_cnt"), 1)) err.Add("deck: max_cnt, min_cnt가 있어야 한다");
            // 캐릭터
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int starts = 0;
            foreach (JsNode c in db.Chars)
            {
                string id = S(c.Get("id"));
                if (!IsCharId(id)) err.Add("char: ID가 규칙에 맞지 않는다 (" + id + ")");
                if (seen.Contains(id)) err.Add("char: ID가 겹친다 (" + id + ")");
                seen.Add(id);
                if (!JsOps.Is(c.Get("use"), 1)) continue;
                if (!Has(db.GradeOf, c.Get("grade"))) err.Add("char " + id + ": 등급이 1 ~ 6이 아니다");
                if (!Has(db.RoleOf, c.Get("role"))) err.Add("char " + id + ": 역할이 표에 없다 (" + S(c.Get("role")) + ")");
                if (!JsOps.Gt(c.Get("hp"), 0) || !JsOps.Gt(c.Get("atk"), 0) || !JsOps.Gt(c.Get("atk_interval_sec"), 0)) err.Add("char " + id + ": 체력, 공격, 공격 간격이 0보다 커야 한다");
                if (!JsOps.Gt(c.Get("guard_mult"), 0)) err.Add("char " + id + ": guard_mult가 0보다 커야 한다");
                if (JsOps.Is(c.Get("start"), 1))
                {
                    starts++;
                    if (!JsOps.Is(c.Get("grade"), 1)) err.Add("char " + id + ": 시작 캐릭터는 일반 등급이어야 한다 (S-1)");
                }
            }
            if (starts != 1) err.Add("char: 시작 캐릭터(start = 1)가 한 종이어야 한다 (지금 " + starts + "종)");
            // 강화
            for (int e = 1; JsOps.Ge(db.EnhMax, e); e++)   // e <= db.enhMax
            {
                JsNode r;
                if (!db.EnhOf.TryGetValue(N(e), out r) || !r.Truthy())
                {
                    err.Add("enh: " + N(e) + "강의 줄이 없다");
                    continue;
                }
                if (!JsOps.Gt(r.Get("stat_mult"), 0)) err.Add("enh " + N(e) + ": stat_mult가 0보다 커야 한다");
                foreach (JsNode g in Iter(db.Grades))
                    if (!JsOps.Ge(r.Get("cost_gold_g" + S(g.Get("grade"))), 0)) err.Add("enh " + N(e) + ": cost_gold_g" + S(g.Get("grade")) + "가 없다");
            }
            foreach (JsNode g in Iter(db.Grades))
            {
                JsNode x;
                if (!db.XticketOf.TryGetValue(S(g.Get("grade")), out x) || !x.Truthy() || !JsOps.Ge(x.Get("xticket_cnt"), 0))
                    err.Add("xticket: 등급 " + S(g.Get("grade")) + "의 줄이 없다");
            }
            // 계정 레벨 (11-29 결정은 계정 능력치를 없앴으나 Build의 검사는 stat_mult를 본다: 그대로 옮김)
            if (!db.Levels.Get("length").Truthy()) err.Add("account_level: 줄이 없다");
            int li = 0;
            foreach (JsNode r in ForEach(db.Levels))
            {
                if (!JsOps.Is(r.Get("level"), li + 1)) err.Add("account_level: " + N(li + 1) + "번째 줄의 level이 " + N(li + 1) + "이 아니다");
                if (!JsOps.Gt(r.Get("need_exp"), 0)) err.Add("account_level " + S(r.Get("level")) + ": need_exp가 0보다 커야 한다");
                if (!r.Get("stat_mult").IsUndefined && !JsOps.Ge(r.Get("stat_mult"), 1)) err.Add("account_level " + S(r.Get("level")) + ": stat_mult가 1보다 작다");
                li++;
            }
            if (!JsOps.Ge(db.LevelCfg.Get("need_exp_growth"), 1)) err.Add("account_level: need_exp_growth가 1 이상이어야 한다 (표의 마지막 줄 뒤를 잇는 값)");
            if (!JsOps.Ge(db.LevelCfg.Get("acc_stat_step"), 0)) err.Add("account_level: acc_stat_step이 없다");
            // 전투력
            foreach (string k in new[] { "k", "aoe_mult", "heal_sec", "solo_mult" })
                if (!JsOps.Gt(db.Cp.Get(k), 0)) err.Add("cp: " + k + "가 0보다 커야 한다");
            JsNode band = db.Cp.Get("band");
            if (!band.IsArray || band.Items.Count == 0) err.Add("cp: band가 없다");
            // 시작 지급, 보상 배율, 한 판의 설정
            foreach (JsNode g in Iter(db.GrantStart))
            {
                JsNode kind = g.Get("kind");
                if (JsOps.Is(kind, "cur"))
                {
                    if (!(g.Get("id").IsString && Array.IndexOf(RulesDb.CurIds, g.Get("id").StringValue) >= 0)) err.Add("grant_start: 재화 " + S(g.Get("id")) + "가 없다");
                }
                else if (JsOps.Is(kind, "char"))
                {
                    JsNode c;
                    if (!db.CharOf.TryGetValue(S(g.Get("id")), out c) || !c.Truthy() || !JsOps.Is(c.Get("use"), 1)) err.Add("grant_start: 캐릭터 " + S(g.Get("id")) + "가 없다");
                }
                else err.Add("grant_start: kind " + S(kind) + "를 모른다");
                if (!JsOps.Gt(g.Get("amount"), 0)) err.Add("grant_start: " + S(g.Get("id")) + "의 amount가 0보다 커야 한다");
            }
            foreach (string k in new[] { "gold", "exp", "box", "ticket" })
            {
                JsNode v = db.RewardCfg.Get(k);
                if (!JsOps.Is(v, 0) && !JsOps.Is(v, 1)) err.Add("cfg_reward: " + k + "는 0이나 1이어야 한다");
            }
            if (!JsOps.Ge(db.RunCfg.Get("ball_cap"), 0)) err.Add("cfg_run: ball_cap이 없다");
            JsNode mode = db.RunCfg.Get("ball_mult_mode");
            if (!JsOps.Is(mode, "avg") && !JsOps.Is(mode, "now")) err.Add("cfg_run: ball_mult_mode는 avg나 now여야 한다");
            if (!JsOps.Ge(db.Pinball.Get("fever_ball_cnt"), 1) || !JsOps.Ge(db.Pinball.Get("fever_mult"), 1)) err.Add("cfg_pinball: fever_ball_cnt, fever_mult가 있어야 한다");
            // 구현이 붙인 캐릭터의 열
            if (db.T("char_add").Truthy())
                foreach (JsNode a in Iter(db.T("char_add").Get("rows")))
                {
                    JsNode c;
                    if (!db.CharOf.TryGetValue(S(a.Get("id")), out c) || !c.Truthy())
                    {
                        err.Add("char_add: " + S(a.Get("id")) + "가 char에 없다");
                        continue;
                    }
                    JsNode at = a.Get("atk_type");
                    if (at.Truthy() && !JsOps.Is(at, "melee") && !JsOps.Is(at, "ranged")) err.Add("char_add " + S(a.Get("id")) + ": atk_type은 melee나 ranged여야 한다");
                    JsNode slot = a.Get("slot");
                    if (slot.Truthy())
                    {
                        bool found = false;
                        JsNode cs = db.T("char_slot");
                        if (cs.Truthy())
                            foreach (JsNode s in ForEach(cs.Get("rows")))   // rows.some
                                if (JsOps.StrictEquals(s.Get("slot"), slot))
                                {
                                    found = true;
                                    break;
                                }
                        if (!found) err.Add("char_add " + S(a.Get("id")) + ": 자리 " + S(slot) + "가 char_slot에 없다");
                    }
                }
            // 컷인 (03 표 5)
            if (db.SkillCfg.Truthy())
                foreach (JsNode g in Iter(db.Grades))
                {
                    JsNode r;
                    if (!db.CutinOf.TryGetValue(S(g.Get("grade")), out r) || !r.Truthy() || !JsOps.Gt(r.Get("cutin_sec"), 0)) err.Add("cfg_skill: 등급 " + S(g.Get("grade")) + "의 컷인 줄이 없다");
                }
            // 스테이지
            if (!db.StageRows.Get("length").Truthy()) err.Add("stage: 줄이 없다");
            if (!JsOps.Gt(db.Param.Get("base_cp"), 0)) err.Add("stage_param: base_cp가 없다");
            foreach (string c in StageNeed)
                if (!db.StageCol.ContainsKey(c)) err.Add("stage: " + c + " 열이 없다");
            JsNode ucol;
            if (db.StageCol.TryGetValue("unlock_id", out ucol))
                foreach (JsNode r in Iter(db.StageRows))
                {
                    JsNode u = r.Get(ucol.ToJsString());
                    if (u.Truthy() && !db.StageIdx.ContainsKey(S(u)))
                    {
                        err.Add("stage " + S(r.Get("0")) + ": unlock_id " + S(u) + "가 표에 없다");
                        break;
                    }
                }
            var tplSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsNode r in Iter(db.StageRows))
            {
                int tcol = IndexOf(db.StageCols, "template");   // 줄마다 부른다 (줄이 없으면 부르지 않는다)
                JsNode tpl = r.Get(tcol < 0 ? "-1" : N(tcol));
                string tk = S(tpl);
                if (tplSeen.Contains(tk)) continue;
                tplSeen.Add(tk);
                JsNode info;
                List<JsNode> rooms;
                bool hasInfo = db.TemplateOf.TryGetValue(tk, out info) && info.Truthy();
                if (!hasInfo || !db.RoomsOf.TryGetValue(tk, out rooms))
                {
                    err.Add("room_template: 템플릿 " + tk + "가 없다 (스테이지 " + S(r.Get("0")) + ")");
                    continue;
                }
                if (!JsOps.Is(info.Get("room_cnt"), rooms.Count)) err.Add("room_template " + tk + ": 방이 " + N(rooms.Count) + "개인데 room_cnt는 " + S(info.Get("room_cnt")) + "이다");
                if (!Has(db.SlotOf, info.Get("boss_slot"))) err.Add("room_template " + tk + ": 보스 슬롯 " + S(info.Get("boss_slot")) + "가 mon_slot에 없다");
            }
            foreach (string s in new[] { "A", "B", "E" })
                if (!Has(db.SlotOf, JsNode.Str(s))) err.Add("mon_slot: 슬롯 " + s + "가 없다");
            foreach (string id in db.SlotOf.Keys())
                if (!Has(db.SprMonOf, JsNode.Str(id))) err.Add("spr_mon: 슬롯 " + id + "의 그림 설정이 없다");
            if (!db.T("cfg_pinball").Truthy() || !db.T("cfg_dungeon").Truthy()) err.Add("cfg_pinball, cfg_dungeon이 있어야 한다");
            return err;
        }

        static List<string> ValidateSkills(Db db)
        {
            var err = new List<string>();
            foreach (JsNode r in Iter(db.SkillRows))
            {
                string id = S(r.Get("id"));
                string owner = SkillOwner(id);
                if (owner == null || !Has(db.CharOf, JsNode.Str(owner)))
                {
                    err.Add("skill: ID가 규칙에 맞지 않거나 캐릭터가 없다 (" + id + ")");
                    continue;
                }
                if (!InList(SkillTriggers, r.Get("trigger"))) err.Add("skill " + id + ": 발동 조건 " + S(r.Get("trigger")) + "가 목록에 없다");
                if (!InList(SkillEffects, r.Get("effect"))) err.Add("skill " + id + ": 효과 " + S(r.Get("effect")) + "가 목록에 없다");
                if (!InList(SkillTargets, r.Get("target"))) err.Add("skill " + id + ": 대상 " + S(r.Get("target")) + "가 목록에 없다");
                if (JsOps.Is(r.Get("trigger"), "cooldown") && !JsOps.Gt(r.Get("trigger_value"), 0)) err.Add("skill " + id + ": 쿨타임이 0보다 커야 한다");
            }
            return err;
        }

        static List<string> ValidateInv(Db db)
        {
            var err = new List<string>();
            JsNode rb = db.T("rate_box");
            if (!rb.Truthy()) return err;
            foreach (string b in RulesDb.BoxIds)
            {
                var rows = new List<JsNode>();
                foreach (JsNode r in ForEach(rb.Get("rows"))) if (JsOps.Is(r.Get("box"), b)) rows.Add(r);   // rows.filter
                if (rows.Count == 0)
                {
                    err.Add("rate_box: " + b + "의 줄이 없다");
                    continue;
                }
                JsNode sum = JsNode.Num(0);
                foreach (JsNode r in rows) sum = JsOps.Add(sum, r.Get("rate_pct"));
                if (Math.Abs(sum.ToNumber() - 100) > 1e-6) err.Add("rate_box: " + b + "의 확률 합이 100이 아니다 (" + S(sum) + ")");
            }
            JsNode ps = JsNode.Num(0);
            foreach (JsNode x in db.BoxPartRate) ps = JsOps.Add(ps, x);
            if (Math.Abs(ps.ToNumber() - 1) > 1e-6) err.Add("rate_box: box_part_rate의 합이 1이 아니다 (" + S(ps) + ")");
            foreach (JsNode e in Iter(db.Equips))
            {
                JsNode part = e.Get("part");
                if (!(part.IsString && Array.IndexOf(RulesDb.Parts, part.StringValue) >= 0)) err.Add("equip " + S(e.Get("id")) + ": 파츠가 넷 가운데 하나가 아니다");
                if (!EquipIdOk(S(part), S(e.Get("id")))) err.Add("equip " + S(e.Get("id")) + ": ID가 {파츠}_{세 자리 번호}가 아니다");
                if (!Has(db.GradeOf, e.Get("grade"))) err.Add("equip " + S(e.Get("id")) + ": 등급이 1 ~ 6이 아니다");
            }
            foreach (JsNode g in Iter(db.Grades))
            {
                JsNode s;
                if (!db.SellOf.TryGetValue(S(g.Get("grade")), out s) || !s.Truthy() || !JsOps.Ge(s.Get("sell_gold"), 0)) err.Add("equip_sell: 등급 " + S(g.Get("grade")) + "의 줄이 없다");
            }
            return err;
        }

        static List<string> ValidateEquip(Db db)
        {
            var err = new List<string>();
            if (!db.T("equip_stat").Truthy()) return err;
            foreach (string p in RulesDb.Parts)
                foreach (JsNode g in Iter(db.Grades))
                {
                    string gk = S(g.Get("grade"));
                    JsDict<JsNode> byGrade;
                    JsNode r = null;
                    if (db.EqStat.TryGetValue(p, out byGrade)) byGrade.TryGetValue(gk, out r);
                    if (r == null || !r.Truthy()) err.Add("equip_stat: " + p + " 등급 " + gk + "의 줄이 없다");
                    else if (!JsOps.Is(r.Get("stat"), "hp") && !JsOps.Is(r.Get("stat"), "atk")) err.Add("equip_stat: " + p + "의 stat이 hp나 atk가 아니다");
                    for (int l = 0; JsOps.Gt(db.EqEnhMax, l); l++)   // l < db.eqEnhMax
                    {
                        JsNode v;
                        bool ok = db.EqCost.TryGetValue(JsOps.Prim(g.Get("grade")).ToJsString() + "_" + N(l), out v) && JsOps.Gt(v, 0);   // eqEnhCost(...) > 0
                        if (!ok)
                        {
                            if (p == "helm") err.Add("equip_enh: 등급 " + gk + " 단계 " + N(l) + "의 줄이 없다");
                            break;
                        }
                    }
                }
            return err;
        }

        // ───── JS처럼 ─────

        static string S(JsNode v)
        {
            return JsOps.Prim(v).ToJsString();
        }

        static string N(double x)
        {
            return JsNum.ToString(x);
        }

        /// <summary><c>m[v]</c>가 참인가 (byKey의 값은 표의 줄이라 거의 늘 참이다).</summary>
        static bool Has(JsDict<JsNode> m, JsNode key)
        {
            JsNode v;
            return m.TryGetValue(S(key), out v) && v.Truthy();
        }

        static bool InList(string[] list, JsNode v)
        {
            return v.IsString && Array.IndexOf(list, v.StringValue) >= 0;
        }

        static int IndexOf(JsNode arr, string s)
        {
            if (!arr.IsArray) throw new InvalidOperationException("TypeError: indexOf가 없다");
            for (int i = 0; i < arr.Items.Count; i++) if (JsOps.Is(arr.Items[i], s)) return i;
            return -1;
        }

        static JsNode Obj(params object[] kv)
        {
            var o = JsNode.NewObject();
            for (int i = 0; i < kv.Length; i += 2) o.Set((string)kv[i], (JsNode)kv[i + 1]);
            return o;
        }

        /// <summary><c>Object.assign({}, v)</c>: 객체는 칸을 베끼고, 배열과 글은 번호의 칸, 나머지(null 포함)는 빈 객체.</summary>
        static JsNode Assign(JsNode v)
        {
            var o = JsNode.NewObject();
            if (v.IsObject || v.IsArray || v.IsString)
                foreach (string k in v.ForInKeys()) o.Set(k, v.Get(k));
            return o;
        }

        /// <summary><c>v.slice(1)</c> (글과 배열만, 아니면 TypeError).</summary>
        static JsNode SliceFrom1(JsNode v)
        {
            if (v.IsString) return JsNode.Str(v.StringValue.Length > 1 ? v.StringValue.Substring(1) : "");
            if (v.IsArray)
            {
                var a = JsNode.NewArray();
                for (int i = 1; i < v.Items.Count; i++) a.Add(v.Items[i]);
                return a;
            }
            throw new InvalidOperationException("TypeError: slice가 없다 (" + v.Kind + ")");
        }

        /// <summary><c>for (const x of v)</c>: 배열은 값들, 글은 코드 포인트들, 나머지는 TypeError.</summary>
        static IEnumerable<JsNode> Iter(JsNode v)
        {
            if (v.IsArray) return v.Items.ToArray();
            if (v.IsString)
            {
                var list = new List<JsNode>();
                string s = v.StringValue;
                for (int i = 0; i < s.Length; i++)
                {
                    if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    {
                        list.Add(JsNode.Str(s.Substring(i, 2)));
                        i++;
                    }
                    else list.Add(JsNode.Str(s[i].ToString()));
                }
                return list;
            }
            throw new InvalidOperationException("TypeError: 돌 수 없는 값 (" + v.Kind + ")");
        }

        /// <summary><c>v.map</c>, <c>v.forEach</c>, <c>v.filter</c>, <c>v.some</c>: 배열만 (글에는 없다), 나머지는 TypeError.</summary>
        static IEnumerable<JsNode> ForEach(JsNode v)
        {
            if (v.IsArray) return v.Items.ToArray();
            throw new InvalidOperationException("TypeError: 배열이 아니다 (" + v.Kind + ")");
        }

        static IEnumerable<JsNode> Map(JsNode v)
        {
            return ForEach(v);
        }

        /// <summary>HTML <c>byKey(rows, key)</c>: <c>m[r[key]] = r</c> (같은 열쇠면 뒤의 줄).</summary>
        static JsDict<JsNode> ByKey(JsNode rows, string key)
        {
            var m = new JsDict<JsNode>();
            foreach (JsNode r in Iter(rows)) m[S(r.Get(key))] = r;
            return m;
        }

        static JsDict<JsNode> ByKey(List<JsNode> rows, string key)
        {
            var m = new JsDict<JsNode>();
            foreach (JsNode r in rows) m[S(r.Get(key))] = r;
            return m;
        }

        /// <summary><c>/^[a-z][a-z0-9_]*$/</c></summary>
        static bool IsCharId(string s)
        {
            if (s.Length == 0 || s[0] < 'a' || s[0] > 'z') return false;
            foreach (char c in s)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }

        /// <summary>
        /// <c>/^(.+)_s([123])$/.exec(id)</c>의 앞 무리 (안 맞으면 null). <c>.</c>은 줄바꿈(\n, \r, U+2028, U+2029)을 넘지 않고, <c>$</c>는 글의 끝이다.
        /// </summary>
        static string SkillOwner(string id)
        {
            int n = id.Length;
            if (n < 4 || id[n - 3] != '_' || id[n - 2] != 's' || id[n - 1] < '1' || id[n - 1] > '3') return null;
            string head = id.Substring(0, n - 3);
            foreach (char c in head)
                if (c == '\n' || c == '\r' || c == '\u2028' || c == '\u2029') return null;
            return head;
        }

        /// <summary>
        /// <c>new RegExp('^' + part + '_\\d{3}$').test(id)</c>. part는 글자·숫자·밑줄만 다룬다 (특수 문자가 있으면 HTML은 다른 정규식이 된다: U3 기록의 가정).
        /// <c>\d</c>는 ASCII 숫자, <c>$</c>는 글의 끝.
        /// </summary>
        static bool EquipIdOk(string part, string id)
        {
            foreach (char c in part)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_'))
                    throw new NotSupportedException("equip의 part에 정규식의 특수 문자가 있다: " + part);
            if (id.Length != part.Length + 4 || string.CompareOrdinal(id, 0, part, 0, part.Length) != 0 || id[part.Length] != '_') return false;
            for (int i = part.Length + 1; i < id.Length; i++)
                if (id[i] < '0' || id[i] > '9') return false;
            return true;
        }
    }
}
