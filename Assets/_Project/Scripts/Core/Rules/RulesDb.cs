using System.Collections.Generic;

namespace PD.Core.Rules
{
    /// <summary>
    /// 판 사이의 규칙이 읽는 표. HTML <c>js/rules.js</c>의 <c>createDb(t)</c>가 만드는 <c>db</c>와 같은 것을 담는다.
    /// 만드는 일은 PD.Data의 <c>RulesJson.DbFromTables</c>가 한다 (표의 JSON을 이 모양으로). 값을 코드에 쓰지 않는다.
    /// <para>
    /// 수의 칸: 표에 없거나 null이면 NaN으로 둔다. HTML에서 undefined와 null은 비교(<c>&gt; 0</c> 등)에서 거짓이고,
    /// <c>x || 기본값</c>에서 기본값이 되며, NaN도 같다. 표의 검사(<c>validate</c>)를 지난 표에서는 결과가 같다.
    /// 글의 칸: 없으면 null.
    /// </para>
    /// </summary>
    public sealed class RulesDb
    {
        public static readonly string[] Parts = { "helm", "armor", "boots", "weapon" };                  // PARTS (이 차례로 놓는다)
        public static readonly string[] BoxIds = { "box_helm", "box_armor", "box_boots", "box_weapon" };  // BOX_IDS
        public static readonly string[] CurIds = { "gold", "exp", "box", "ticket", "xticket", "ball" };   // CUR_IDS
        public const double SaveVersion = 1;

        // ───── 한 판, 보상, 시작 지급 ─────
        public List<double> PinballBursts = new List<double>();   // db.pinball.bursts
        /// <summary>db.pinball.shot_mults (핀볼 발사 배수의 목록). 표에 없으면 null (HTML은 <c>|| [1]</c>로 읽는다).</summary>
        public List<double> PinballShotMults;
        /// <summary>db.dungeon.speeds (배속의 목록). 표에 없으면 null.</summary>
        public List<double> DungeonSpeeds;
        public StageParam Param = new StageParam();               // db.param (stage_param.value)
        public RunCfg RunCfg = new RunCfg();                       // db.runCfg
        public JsDict<double> RewardCfg = new JsDict<double>();   // db.rewardCfg (gold, exp, box, ticket: 1이면 보상 배율을 곱한다)
        public List<GrantRow> GrantStart = new List<GrantRow>();  // db.grantStart

        // ───── 등급, 캐릭터, 뽑기, 강화 ─────
        public List<GradeRow> Grades = new List<GradeRow>();
        public Dictionary<string, GradeRow> GradeOf = new Dictionary<string, GradeRow>(System.StringComparer.Ordinal);
        public List<CharRow> Chars = new List<CharRow>();          // buildChars (char + char_add + char_slot)
        public Dictionary<string, CharRow> CharOf = new Dictionary<string, CharRow>(System.StringComparer.Ordinal);
        public List<CharRow> Pool = new List<CharRow>();           // use가 1인 캐릭터 (G-2)
        public Dictionary<string, List<CharRow>> PoolByGrade = new Dictionary<string, List<CharRow>>(System.StringComparer.Ordinal);
        public List<RateRow> Rate = new List<RateRow>();           // rate_gacha_main.rows
        public double DrawMax;                                     // rate_gacha_main.draw_max_cnt
        public List<EnhRow> EnhRows = new List<EnhRow>();
        public Dictionary<string, EnhRow> EnhOf = new Dictionary<string, EnhRow>(System.StringComparer.Ordinal);
        public double EnhMax;                                      // enh.enh_max
        public Dictionary<string, XticketRow> XticketOf = new Dictionary<string, XticketRow>(System.StringComparer.Ordinal);

        // ───── 계정 레벨 ─────
        public List<LevelRow> Levels = new List<LevelRow>();
        public LevelCfg LevelCfg = new LevelCfg();
        /// <summary>lvNeed[L]: 레벨 L에서 다음까지. 표의 마지막 줄 뒤는 쓰면서 늘어난다 (levelExtend).</summary>
        public List<double> LvNeed = new List<double>();
        /// <summary>lvCum[L]: 레벨 L이 되는 누적 경험치.</summary>
        public List<double> LvCum = new List<double>();

        // ───── 전투력, 덱 ─────
        public CpCfg Cp = new CpCfg();
        public DeckRule DeckRule = new DeckRule();

        // ───── 스킬 ─────
        public SkillCfg SkillCfg;                                  // 없으면 null (cfg_skill.value)
        public Dictionary<string, CutinRow> CutinOf = new Dictionary<string, CutinRow>(System.StringComparer.Ordinal);
        public List<SkillRow> SkillRows = new List<SkillRow>();
        public SkillCdCfg SkillCd;                                 // 없으면 null (cfg_skill_cd.value)

        // ───── 스테이지 ─────
        public JsDict<MonSlotRow> SlotOf = new JsDict<MonSlotRow>();                 // mon_slot (id의 차례)
        public Dictionary<string, RoomTemplateRow> TemplateOf = new Dictionary<string, RoomTemplateRow>(System.StringComparer.Ordinal);
        public Dictionary<string, List<RoomRow>> RoomsOf = new Dictionary<string, List<RoomRow>>(System.StringComparer.Ordinal);
        public Dictionary<string, ThemeRow> ThemeOf = new Dictionary<string, ThemeRow>(System.StringComparer.Ordinal);
        public List<ChapterRow> ChapterRows = new List<ChapterRow>();
        public Dictionary<string, int> ChapterIdx = new Dictionary<string, int>(System.StringComparer.Ordinal);
        public List<StageRow> StageRows = new List<StageRow>();
        public Dictionary<string, int> StageIdx = new Dictionary<string, int>(System.StringComparer.Ordinal);

        // ───── 지속 콘텐츠의 던전 (반복 던전, 탑) ─────
        public TierTable DgnGold;                                  // 없으면 null
        public TierTable DgnEquip;
        public ContentTemplateTable ContentTemplate;               // 없으면 null
        public TowerTable Tower;                                   // 없으면 null

        // ───── 인벤토리, 장비 ─────
        public List<EquipRow> Equips = new List<EquipRow>();
        public Dictionary<string, EquipRow> EquipOf = new Dictionary<string, EquipRow>(System.StringComparer.Ordinal);
        /// <summary>equipBy[파츠][등급]: 그 파츠와 등급의 장비들 (X-2).</summary>
        public Dictionary<string, Dictionary<string, List<EquipRow>>> EquipBy = new Dictionary<string, Dictionary<string, List<EquipRow>>>(System.StringComparer.Ordinal);
        /// <summary>boxRate[상자]: [등급, 확률(합으로 나눈 값)] (예외 21).</summary>
        public Dictionary<string, List<WeightedGrade>> BoxRate = new Dictionary<string, List<WeightedGrade>>(System.StringComparer.Ordinal);
        public List<WeightedBox> BoxPartRate = new List<WeightedBox>();
        public Dictionary<string, SellRow> SellOf = new Dictionary<string, SellRow>(System.StringComparer.Ordinal);
        public double SellRefund;
        /// <summary>eqStat[파츠][등급] (등급은 JS 객체의 열쇠라 작은 수부터 돈다).</summary>
        public Dictionary<string, JsDict<EqStatRow>> EqStat = new Dictionary<string, JsDict<EqStatRow>>(System.StringComparer.Ordinal);
        public double EqEnhMax;
        public double EqEnhStep;
        /// <summary>eqCost["등급_단계"] = cost_gold</summary>
        public Dictionary<string, double> EqCost = new Dictionary<string, double>(System.StringComparer.Ordinal);
    }

    public sealed class StageParam
    {
        public double BaseCp = double.NaN;
        public double RoomScale = double.NaN;
    }

    public sealed class RunCfg
    {
        public double BallCap;              // 0이면 한도 없음
        public string BallMultMode = "avg"; // avg, now
        public double HintFailCnt = double.NaN;
    }

    public sealed class GrantRow
    {
        public string Kind;                 // cur, char
        public string Id;
        public double Amount = double.NaN;
    }

    public sealed class GradeRow
    {
        public double Grade = double.NaN;
        public string Id;
        public string Name;
    }

    public sealed class CharRow
    {
        public string Id;
        public string Name;
        public double Grade = double.NaN;
        public string Role;
        public double Sort = double.NaN;
        public double Use = double.NaN;
        public double Hp = double.NaN;
        public double Atk = double.NaN;
        public double AtkIntervalSec = double.NaN;
        public double GuardMult = double.NaN;
        public double BasicAoe = double.NaN;
        public double HealMult = double.NaN;
        public double HealSec = double.NaN;
        public double Start = double.NaN;
        public string AtkType;              // melee, ranged (char_add)
        public string Slot;                 // char_slot의 자리를 받았으면 그 자리
        public double Tmp = double.NaN;     // char_slot의 능력치를 받았으면 1
        public int Order;                   // 표의 차례
    }

    public sealed class RateRow
    {
        public double Grade = double.NaN;
        public double RatePct = double.NaN;
    }

    public sealed class EnhRow
    {
        public double Enh = double.NaN;
        public double StatMult = double.NaN;
        /// <summary>줄의 수 칸 전부 (열 이름 → 값). <c>cost_gold_g{등급}</c>을 여기서 읽는다.</summary>
        public Dictionary<string, double> Cols = new Dictionary<string, double>(System.StringComparer.Ordinal);
    }

    public sealed class XticketRow
    {
        public double Grade = double.NaN;
        public double XticketCnt = double.NaN;
    }

    public sealed class LevelRow
    {
        public double Level = double.NaN;
        public double NeedExp = double.NaN;
        public double StatMult = double.NaN;
    }

    public sealed class LevelCfg
    {
        public double NeedExpGrowth = double.NaN;  // need_exp_growth (없으면 1로 쓴다)
        public double AccStatStep = double.NaN;    // acc_stat_step (없으면 0으로 쓴다)
    }

    public sealed class CpCfg
    {
        public double K = double.NaN;
        public double AoeMult = double.NaN;
        public double HealSec = double.NaN;
        public double SoloMult = double.NaN;
        public List<CpBandRow> Band = new List<CpBandRow>();
    }

    public sealed class CpBandRow
    {
        public string Id;
        public string Name;
        public bool MaxRatioIsNull;          // max_ratio가 null이면 그 띠가 끝이다
        public double MaxRatio = double.NaN;
    }

    public sealed class DeckRule
    {
        public double MaxCnt = double.NaN;
        public double MinCnt = double.NaN;
        public double AutoTop = double.NaN;
    }

    public sealed class SkillCfg
    {
        public double SkillUse = double.NaN;
        public double CutinPerRun = double.NaN;
        public double CutinGapSec = double.NaN;
    }

    public sealed class CutinRow
    {
        public double Grade = double.NaN;
        public double CutinUse = double.NaN;
        public double CutinSec = double.NaN;
        public double FxSec = double.NaN;
    }

    /// <summary>스킬 표의 한 줄. HTML이 <c>Number(…)</c>로 읽는 칸은 읽을 때 바꿔 둔다 (undefined는 NaN).</summary>
    public sealed class SkillRow
    {
        public string Id = "";               // String(r.id)
        public double EffNo = double.NaN;    // Number(r.eff_no)
        public string Name;                  // r.name (거짓이면 null)
        public string Trigger;
        public double TriggerValue = double.NaN;  // Number(r.trigger_value)
        public string Target;
        public string Effect;
        public double Value = double.NaN;    // Number(r.value)
        public string ValueUnit;             // r.value_unit (거짓이면 null)
        public double DurationSec = double.NaN;   // Number(r.duration_sec)
        public double Fx = double.NaN;       // Number(r.fx)
        public string Desc;                  // r.desc (거짓이면 null)
    }

    public sealed class SkillCdCfg
    {
        public double S1CdSec = double.NaN;
        public double S1Prefill = double.NaN;     // Number(…)로 읽는다
        public double S3CdSec = double.NaN;
        public double S3Prefill = double.NaN;
        public double S3PrefillGap = double.NaN;
    }

    public sealed class MonSlotRow
    {
        public string Id;
        public string Name;
        public double Hp = double.NaN;
        public double Atk = double.NaN;
        public double AtkIntervalSec = double.NaN;
        public double BallCnt = double.NaN;
        public double HeavyPct = double.NaN;
    }

    public sealed class RoomTemplateRow
    {
        public string Id;
        public string BossSlot;
        public double RoomCnt = double.NaN;
    }

    public sealed class RoomRow
    {
        public string Template;
        public double Room = double.NaN;
        public string Kind;
        public double BossCnt = double.NaN;
        public double ECnt = double.NaN;
        public double ACnt = double.NaN;
        public double BCnt = double.NaN;
        public double ExtraMaxCnt = double.NaN;
    }

    public sealed class ThemeRow
    {
        public string Id;
        public string Name;
    }

    /// <summary>챕터 표의 한 줄. 몬스터 칸(mon_a, mon_a_name …)은 값이 참일 때만 글로 담는다.</summary>
    public sealed class ChapterRow
    {
        public string Key;                   // row[0] (표의 찾기에 쓴다)
        public string Name;                  // 글로 바꾼 값 (없으면 null)
        public string Theme;
        public Dictionary<string, string> Mon = new Dictionary<string, string>(System.StringComparer.Ordinal);
    }

    public sealed class StageRow
    {
        public string Key;                   // row[0]
        public double Id = double.NaN;
        public double Chapter = double.NaN;
        public double Stage = double.NaN;
        public string Kind;
        public string Template;
        public double HpMult = double.NaN;
        public double AtkMult = double.NaN;
        public double RewardMult = double.NaN;
        public double FirstGold = double.NaN;
        public double FirstBoxCnt = double.NaN;
        public double FirstTicketCnt = double.NaN;
        public double RecCp = double.NaN;
        public double UnlockId = double.NaN;
    }

    /// <summary>단계가 있는 표 (dgn_gold, dgn_equip, tower). 열 1이 단계다.</summary>
    public sealed class TierTable
    {
        public List<TierRow> Rows = new List<TierRow>();
    }

    public sealed class TierRow
    {
        public double Col1 = double.NaN;     // row[1] (tier, floor)
        public double Id = double.NaN;
        public double Tier = double.NaN;     // dgn: tier, tower: floor
        public string Template;
        public double RefStageId = double.NaN;
        public double ChapterRef = double.NaN;
        public double HpMult = double.NaN;
        public double AtkMult = double.NaN;
        public double RecCp = double.NaN;
        public double UnlockId = double.NaN;
        public double Boss = double.NaN;     // tower
    }

    public sealed class ContentTemplateTable
    {
        public List<RoomTemplateRow> Rows = new List<RoomTemplateRow>();
        public List<RoomRow> Rooms = new List<RoomRow>();
    }

    public sealed class TowerTable
    {
        public List<TierRow> Rows = new List<TierRow>();
        public double RefOffset = double.NaN;
        public double RecK = double.NaN;
        public double AdjFloor = double.NaN;
        public double AdjBoss = double.NaN;
        public double ChapterGrowthLast = double.NaN;
        public double BaseCp = double.NaN;
    }

    public sealed class EquipRow
    {
        public string Id;
        public string Part;
        public double Grade = double.NaN;
        public string Name;
    }

    public struct WeightedGrade
    {
        public double Grade;
        public double Rate;

        public WeightedGrade(double grade, double rate)
        {
            Grade = grade;
            Rate = rate;
        }
    }

    public struct WeightedBox
    {
        public string Box;
        public double Rate;

        public WeightedBox(string box, double rate)
        {
            Box = box;
            Rate = rate;
        }
    }

    public sealed class SellRow
    {
        public double Grade = double.NaN;
        public double SellGold = double.NaN;
    }

    public sealed class EqStatRow
    {
        public string Stat;                  // hp, atk
        public double Pct = double.NaN;      // base_pct
    }
}
