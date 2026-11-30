using System;
using System.Collections.Generic;
using PD.Core.Dungeon;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 스테이지 ─────

        public static StageRow StageRow(RulesDb db, double id)
        {
            int i;
            return db.StageIdx.TryGetValue(K(id), out i) ? db.StageRows[i] : null;
        }

        public static ChapterRow ChapterRow(RulesDb db, double id)
        {
            int i;
            return db.ChapterIdx.TryGetValue(K(id), out i) ? db.ChapterRows[i] : null;
        }

        /// <summary>"1-1" 꼴. 없으면 "".</summary>
        public static string StageLabel(RulesDb db, double id)
        {
            StageRow s = StageRow(db, id);
            return s != null ? K(s.Chapter) + "-" + K(s.Stage) : "";
        }

        public static double ClearedCount(RulesDb db, SaveState save)
        {
            int i;
            return db.StageIdx.TryGetValue(K(save.Stage.ClearId), out i) ? i + 1 : 0;
        }

        public static bool StageCleared(RulesDb db, SaveState save, double id)
        {
            int i;
            return db.StageIdx.TryGetValue(K(id), out i) && i < ClearedCount(db, save);
        }

        /// <summary>해금: 스테이지 표의 unlock_id. 0이면 처음부터 열려 있고, 아니면 그 스테이지를 깬 적이 있어야 열린다.</summary>
        public static double UnlockNeed(RulesDb db, double id)
        {
            int i;
            return db.StageIdx.TryGetValue(K(id), out i) ? Or(db.StageRows[i].UnlockId, 0) : 0;
        }

        public static bool StageUnlocked(RulesDb db, SaveState save, double id)
        {
            if (!db.StageIdx.ContainsKey(K(id))) return false;
            double u = UnlockNeed(db, id);
            return !T(u) || StageCleared(db, save, u);
        }

        static double StageKey(RulesDb db, int i)
        {
            return db.StageRows[i].Id;
        }

        /// <summary>다음에 깰 스테이지: 아직 깨지 않은 첫 스테이지 (09 R-2). 전부 깼으면 마지막 스테이지.</summary>
        public static double NextStageId(RulesDb db, SaveState save)
        {
            double n = ClearedCount(db, save);
            return StageKey(db, (int)Min(n, db.StageRows.Count - 1));
        }

        public static bool AllCleared(RulesDb db, SaveState save)
        {
            return ClearedCount(db, save) >= db.StageRows.Count;
        }

        /// <summary>출격할 수 있는가. 마지막 스테이지까지 깼으면 잠근다 (09 예외 12). 다음 스테이지가 잠겨 있어도 못 간다.</summary>
        public static SortieResult SortieCheck(RulesDb db, SaveState save)
        {
            if (AllCleared(db, save)) return new SortieResult { Ok = false, Reason = "all_clear", HasId = false };
            double id = NextStageId(db, save);
            if (!StageUnlocked(db, save, id)) return new SortieResult { Ok = false, Reason = "locked", HasId = true, Id = id };
            return new SortieResult { Ok = true, Reason = "", HasId = true, Id = id };
        }

        /// <summary>연속 진행 (09 C-1 ~ C-9): 방금 클리어한 뒤 다음 스테이지로 이어 갈 수 있는가. 구슬이 한도에 닿으면 멈춘다 (C-5).</summary>
        public static SortieResult AutoNext(RulesDb db, SaveState save)
        {
            double cap = db.RunCfg.BallCap;
            if (cap > 0 && save.Cur.Ball >= cap) return new SortieResult { Ok = false, Reason = "cap", HasId = false };
            return SortieCheck(db, save);
        }

        /// <summary>표의 index번째 스테이지 ID. 없으면 NaN (HTML의 null).</summary>
        public static double StageAt(RulesDb db, double index)
        {
            return index >= 0 && index < db.StageRows.Count ? StageKey(db, (int)index) : double.NaN;
        }

        static RoomDef RoomOf(RoomRow r, string bossSlot)
        {
            var room = new RoomDef { Kind = r.Kind, Extra = Or(r.ExtraMaxCnt, 0) };
            for (int i = 0; i < r.BossCnt; i++) room.Mobs.Add(bossSlot);
            for (int i = 0; i < r.ECnt; i++) room.Mobs.Add("E");
            for (int i = 0; i < r.ACnt; i++) room.Mobs.Add("A");
            for (int i = 0; i < r.BCnt; i++) room.Mobs.Add("B");
            return room;
        }

        /// <summary>몬스터 자리(mon_slot)마다의 적. 이름과 종은 챕터 표(mon_a ~ mon_g, mon_*_name)에서 온다.</summary>
        static void MobsOf(RulesDb db, StageDef d, ChapterRow ch, bool noBalls)
        {
            foreach (string k in db.SlotOf.Keys())
            {
                MonSlotRow m = db.SlotOf[k];
                string key = "mon_" + k.ToLowerInvariant();
                string name, species;
                if (ch == null || !ch.Mon.TryGetValue(key + "_name", out name)) name = m.Name;
                if (ch == null || !ch.Mon.TryGetValue(key, out species)) species = "";
                d.Mobs[k] = new MobDef
                {
                    Id = k, Name = name, Species = species, Hp = m.Hp, Atk = m.Atk, Cd = m.AtkIntervalSec,
                    Balls = noBalls ? 0 : m.BallCnt, Heavy = Or(m.HeavyPct / 100, 0),
                };
            }
            d.ExtraSlots.Add("A");
            d.ExtraSlots.Add("B");
        }

        /// <summary>
        /// 스테이지 한 판의 구성 (던전 규칙 <see cref="DungeonRun"/>이 받는다). 방 안의 적은 보스, 정예, 졸개A, 졸개B의 차례로 선다.
        /// 표에 없으면 null.
        /// </summary>
        public static StageDef StageDef(RulesDb db, double id)
        {
            StageRow s = StageRow(db, id);
            if (s == null) return null;
            RoomTemplateRow tpl = db.TemplateOf[s.Template];
            ChapterRow ch = ChapterRow(db, s.Chapter);
            var d = new StageDef
            {
                Id = K(s.Id), Label = K(s.Chapter) + "-" + K(s.Stage), Chapter = s.Chapter, Stage = s.Stage, Kind = s.Kind, Template = s.Template,
                ChapterName = ch != null ? ch.Name : "", Theme = ch != null ? ch.Theme : "",
                RoomScale = db.Param.RoomScale, HpMult = Or(s.HpMult, 1), AtkMult = Or(s.AtkMult, 1),
                RewardMult = s.RewardMult, RecCp = s.RecCp, UnlockId = Or(s.UnlockId, 0),
                HasFirst = true, FirstGold = s.FirstGold, FirstBox = s.FirstBoxCnt, FirstTicket = s.FirstTicketCnt,
            };
            ThemeRow theme = null;
            if (ch != null && ch.Theme != null) db.ThemeOf.TryGetValue(ch.Theme, out theme);
            d.ThemeName = theme != null ? theme.Name : "";
            foreach (RoomRow r in db.RoomsOf[s.Template]) d.Rooms.Add(RoomOf(r, tpl.BossSlot));
            MobsOf(db, d, ch, false);
            return d;
        }

        // ───── 반복 던전 (System/10 RD-5 ~ RD-8) ─────

        static TierTable RdTable(RulesDb db, string dungeon)
        {
            return dungeon == "equip" ? db.DgnEquip : db.DgnGold;
        }

        /// <summary>반복 던전 한 단계의 줄 (dgn_gold, dgn_equip). 없으면 null.</summary>
        public static TierRow RdTierRow(RulesDb db, string dungeon, double tier)
        {
            TierTable t = RdTable(db, dungeon);
            if (t == null) return null;
            TierRow r = RowAt(t.Rows, tier - 1);
            if (r != null && r.Col1 == tier) return r;
            foreach (TierRow x in t.Rows) if (x.Col1 == tier) return x;
            return null;
        }

        public static double RdTierCnt(RulesDb db, string dungeon)
        {
            TierTable t = RdTable(db, dungeon);
            return t != null ? t.Rows.Count : 0;
        }

        static RoomTemplateRow FindTemplate(ContentTemplateTable ct, string id)
        {
            foreach (RoomTemplateRow x in ct.Rows) if (x.Id == id) return x;
            return null;
        }

        /// <summary>
        /// 반복 던전 한 단계의 구성: 방 셋, 적은 chapter_ref 챕터의 몬스터, 능력치는 본 진행과 같은 식.
        /// 구슬, 슬롯, 배수 방, 클리어 룰렛이 없다 (NoBalls). 없으면 null.
        /// </summary>
        public static StageDef ContentStage(RulesDb db, string dungeon, double tier)
        {
            TierRow r = RdTierRow(db, dungeon, tier);
            ContentTemplateTable ct = db.ContentTemplate;
            if (r == null || ct == null) return null;
            RoomTemplateRow tpl = FindTemplate(ct, r.Template);
            var rooms = new List<RoomRow>();
            foreach (RoomRow x in ct.Rooms) if (x.Template == r.Template) rooms.Add(x);
            JsSort.Sort(rooms, (a, b) => a.Room - b.Room);
            ChapterRow ch = ChapterRow(db, r.ChapterRef);
            StageRow refRow = StageRow(db, r.RefStageId);
            var d = new StageDef
            {
                Id = "rd_" + dungeon + "_" + K(tier), Label = (dungeon == "equip" ? "장비 던전" : "골드 던전") + " " + K(tier) + "단계",
                Dungeon = dungeon, Tier = tier, NoBalls = true, Chapter = r.ChapterRef, Theme = ch != null ? ch.Theme : "",
                RoomScale = db.Param.RoomScale, HpMult = Or(r.HpMult, 1), AtkMult = Or(r.AtkMult, 1),
                RewardMult = refRow != null ? refRow.RewardMult : 1, RecCp = r.RecCp, RefStageId = r.RefStageId,
            };
            foreach (RoomRow x in rooms) d.Rooms.Add(RoomOf(x, tpl.BossSlot));
            MobsOf(db, d, ch, true);
            return d;
        }

        // ───── 끝없는 탑 (System/10 TW-1, TW-4, TW-8, 스테이지 표 tower) ─────

        /// <summary>
        /// 탑의 한 층. 1 ~ 100층은 표, 101층부터는 표의 식: i = ref_offset + f, 챕터 c, 번호 s. (hm, am)은 stage의 c×100+s 행
        /// (500챕터 뒤는 chapter_growth_last를 곱함). rec_cp = base_cp × √(hm × am) × rec_k,
        /// 적의 배율 = (hm, am) × rec_k ÷ (보스 층이면 adj_boss, 아니면 adj_floor). 몬스터는 그 챕터 (mon_chapter는 100층마다 되풀이). 없으면 null.
        /// </summary>
        public static TierRow TowerFloorRow(RulesDb db, double f)
        {
            TowerTable t = db.Tower;
            if (t == null || f < 1) return null;
            foreach (TierRow r in t.Rows) if (r.Col1 == f) return r;
            double i = Or(t.RefOffset, 20) + f, c = Floor((i - 1) / 10) + 1, sn = JsMod(i - 1, 10) + 1;
            bool boss = JsMod(f, 10) == 0;
            StageRow row = StageRow(db, c * 100 + sn);
            double g = 1;
            if (row == null)
            {
                row = StageRow(db, 500 * 100 + sn);
                g = JsMath.Pow(Or(t.ChapterGrowthLast, 1), Max(0, c - 500));
            }
            if (row == null) return null;
            double hm = row.HpMult * g, am = row.AtkMult * g, a = boss ? t.AdjBoss : t.AdjFloor;
            TierRow baseRow = TowerFloorRow(db, JsMod(f - 1, 100) + 1);
            return new TierRow
            {
                Col1 = f, Id = f, Tier = f, Template = boss ? "TWB" : "TW", RefStageId = c * 100 + sn, ChapterRef = baseRow != null ? baseRow.ChapterRef : c,
                HpMult = hm * t.RecK / a, AtkMult = am * t.RecK / a, RecCp = JsMath.Round(t.BaseCp * Math.Sqrt(hm * am) * t.RecK), Boss = boss ? 1 : 0,
            };
        }

        /// <summary>JS의 <c>a % b</c> (나머지의 부호는 a를 따른다. C#의 %와 같다).</summary>
        static double JsMod(double a, double b)
        {
            return a % b;
        }

        public static StageDef TowerStage(RulesDb db, double f)
        {
            TierRow r = TowerFloorRow(db, f);
            ContentTemplateTable ct = db.ContentTemplate;
            if (r == null || ct == null) return null;
            RoomTemplateRow tpl = FindTemplate(ct, r.Template);
            ChapterRow ch = ChapterRow(db, r.ChapterRef);
            StageRow refRow = StageRow(db, r.RefStageId);
            var d = new StageDef
            {
                Id = "tower_" + K(f), Label = "탑 " + K(f) + "층", Tower = true, Floor = f, NoBalls = true, Chapter = r.ChapterRef, Theme = ch != null ? ch.Theme : "",
                RoomScale = db.Param.RoomScale, HpMult = Or(r.HpMult, 1), AtkMult = Or(r.AtkMult, 1),
                RewardMult = refRow != null ? refRow.RewardMult : 1, RecCp = r.RecCp, RefStageId = r.RefStageId, Boss = T(r.Boss),
            };
            string bossSlot = T(tpl.BossSlot) ? tpl.BossSlot : "G";
            foreach (RoomRow x in ct.Rooms) if (x.Template == r.Template) d.Rooms.Add(RoomOf(x, bossSlot));   // 탑은 방을 정렬하지 않는다 (HTML과 같다)
            MobsOf(db, d, ch, true);
            return d;
        }

        // ───── 보상과 진행 ─────

        /// <summary>핀볼에서 번 것에 보상 배율을 곱하는가는 cfg_reward가 정한다 (지금은 골드만). mult는 쏘는 구슬의 값이다.</summary>
        public static double ScaleReward(RulesDb db, string kind, double amount, double mult)
        {
            return db.RewardCfg.Get(kind, double.NaN) == 1 ? JsMath.Round(amount * (mult > 0 ? mult : 1)) : amount;
        }

        /// <summary>
        /// 마지막 방의 마지막 적을 잡은 순간에 부른다 (09 R-4). 처음 깬 것이면 첫 클리어 보상을 주고 다음 스테이지를 연다 (R-5).
        /// 첫 클리어의 상자도 받을 때 종류가 정해진다 (X-10): <paramref name="rand"/>를 쓴다.
        /// </summary>
        public static StageClearResult StageClear(RulesDb db, SaveState save, double id, IRandom rand)
        {
            int i;
            if (!db.StageIdx.TryGetValue(K(id), out i)) return new StageClearResult { First = false };
            save.Stage.FailCnt = 0;
            if (i < ClearedCount(db, save)) return new StageClearResult { First = false };
            StageRow s = StageRow(db, id);
            var rewards = new StageRewards { Gold = s.FirstGold, Box = s.FirstBoxCnt, Ticket = s.FirstTicketCnt };
            save.Cur.Gold += rewards.Gold;
            save.Cur.Ticket += rewards.Ticket;
            rewards.Boxes = AddBoxes(db, save, rewards.Box, rand);
            save.Stage.ClearId = id;
            double next = StageAt(db, i + 1);
            return new StageClearResult { First = true, Rewards = rewards, HasUnlocked = !double.IsNaN(next), Unlocked = next };
        }

        /// <summary>깨지 못하고 끝난 판 (전멸, 던전 끝내기). 이어진 수만 센다.</summary>
        public static double StageFail(RulesDb db, SaveState save)
        {
            save.Stage.FailCnt = Or(save.Stage.FailCnt, 0) + 1;
            return save.Stage.FailCnt;
        }

        // ───── 구슬의 보관 (09 B-1 ~ B-7) ─────

        /// <summary>
        /// 던전에서 번 구슬을 가진 구슬에 더한다. 값(ball_mult)은 번 스테이지의 보상 배율이고, 값이 다른 구슬이 섞이면 개수로 잰 평균이 된다 (B-4).
        /// 한도(ball_cap)가 0이면 한도가 없다. 실제로 더한 수.
        /// </summary>
        public static double BallGain(RulesDb db, SaveState save, double n, double mult)
        {
            n = Max(0, Floor(Or(n, 0)));
            double have = save.Cur.Ball, cap = db.RunCfg.BallCap;
            if (cap > 0) n = Max(0, Min(n, cap - have));
            if (n <= 0) return 0;
            double m = mult > 0 ? mult : 1;
            save.BallMult = have > 0 ? (have * (save.BallMult > 0 ? save.BallMult : 1) + n * m) / (have + n) : m;
            save.Cur.Ball = have + n;
            return n;
        }

        public static double BallUse(RulesDb db, SaveState save, double n)
        {
            n = Max(0, Min(Floor(Or(n, 0)), save.Cur.Ball));
            save.Cur.Ball -= n;
            return n;
        }

        /// <summary>지금 쏘는 구슬 한 개의 값. ball_mult_mode가 now면 다음에 깰 스테이지의 값을 쓴다.</summary>
        public static double BallMult(RulesDb db, SaveState save)
        {
            if (db.RunCfg.BallMultMode == "now")
            {
                StageRow s = StageRow(db, NextStageId(db, save));
                return s != null ? s.RewardMult : 1;
            }
            return save.BallMult > 0 ? save.BallMult : 1;
        }
    }
}
