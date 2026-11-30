using System.Collections.Generic;

namespace PD.Core.Rules
{
    // 규칙 함수가 돌려주는 것. HTML의 같은 이름 함수가 돌려주는 객체와 칸이 같다 (이름만 C# 꼴).
    // HTML이 칸을 넣지 않는 경우(실패 때 등)는 그 칸을 기본값으로 둔다.

    /// <summary>levelInfo(): 레벨, 지금 레벨에서 모은 경험치, 다음까지, 비율, 계정 보너스.</summary>
    public sealed class LevelInfo
    {
        public double Level;
        public double Cur;
        public double Need;
        public bool Max;                     // 최대 레벨이 없어 늘 거짓
        public double Ratio;
        public double StatMult;
    }

    /// <summary>charStats(): 강화, 계정 보너스, 장비가 들어간 능력치.</summary>
    public sealed class CharStats
    {
        public string Id;
        public string Name;
        public double Grade;
        public string Role;
        public double Enh;
        public string AtkType = "";
        public double Hp;
        public double Atk;
        public double Cd;
        public double Guard;
        public bool Aoe;
        public double Heal;
        public double HealCd;
        public double HealPs;
    }

    /// <summary>장비의 배율 (eqMult). 체력, 공격.</summary>
    public sealed class EqMultiplier
    {
        public double Hp = 1;
        public double Atk = 1;
    }

    /// <summary>전투력의 재료 (cpPart): 체력, guard_mult, 초당 공격, 초당 회복.</summary>
    public struct CpPart
    {
        public double Hp;
        public double G;
        public double D;
        public double H;
    }

    public sealed class OkReason
    {
        public bool Ok;
        public string Reason = "";

        public OkReason(bool ok, string reason)
        {
            Ok = ok;
            Reason = reason;
        }
    }

    public sealed class OkChanged
    {
        public bool Ok;
        public List<string> Changed = new List<string>();
    }

    // ───── 인벤토리 ─────

    public sealed class OpenedItem
    {
        public string Box;
        public string Id;
        public string Part;
        public double Grade;
        public bool Sold;
    }

    public sealed class OpenBoxesResult
    {
        public bool Ok;
        public string Reason = "";
        public List<OpenedItem> Items = new List<OpenedItem>();
        public double Sold;
        public double Gold;
    }

    /// <summary>sellEquip(), sellItem().</summary>
    public sealed class SellResult
    {
        public bool Ok;
        public string Reason = "";
        public double Gold;
        public double N;
    }

    public sealed class BulkSellPlan
    {
        public double N;
        public double Gold;
        public double Skipped;
        public double High;                  // 영웅 이상의 수
        public List<string> Ids = new List<string>();
        public List<string> Uids = new List<string>();
    }

    public sealed class BulkSellResult
    {
        public bool Ok;
        public string Reason = "";
        public double N;
        public double Gold;
        public double Skipped;
    }

    /// <summary>invList()의 한 칸. 쌓인 칸(<c>s:</c>)은 Uid가 null이다 (HTML에는 그 칸이 없다).</summary>
    public sealed class InvEntry
    {
        public string Key;
        public string Uid;
        public string Id;
        public string Part;
        public double Grade;
        public double N;
        public double Lock;
        public double Fresh;
        public double Got;
        public double Enh;
        public string By = "";
        public string Name;
    }

    // ───── 장비 ─────

    /// <summary>keyItem(): 장비를 가리키는 열쇠('u:uid' 또는 's:장비 ID')가 가리키는 것.</summary>
    public sealed class ItemRef
    {
        public string Key;
        public string Uid = "";
        public string Id;
        public string Part;
        public double Grade;
        public double Enh;
        public string By = "";
        public double Lock;
        public double N;
    }

    public sealed class EquipOption
    {
        public string Key;
        public string Uid = "";
        public string Id;
        public string Part;
        public double Grade;
        public double Enh;
        public string By = "";
        public double Lock;
        public double N;
        public double Ratio;
        public bool Cur;
        public string Name;
    }

    public sealed class EquipOnResult
    {
        public bool Ok;
        public string Reason = "";
        public string Uid;                   // 성공 때만
        public string From;                  // 성공 때만: 원래 끼고 있던 캐릭터 ("" 없음)
        public string Part;                  // 성공 때만
    }

    public sealed class EqEnhPlan
    {
        public bool Ok;
        public string Reason = "";
        public double Steps;
        public double Gold;
        public double From;
        public double To;
        public double Lack;
        public double Next;
    }

    public sealed class EquipEnhanceResult
    {
        public bool Ok;
        public string Reason = "";
        public double Lack;                  // 실패 때만
        public string Uid;                   // 성공 때만
        public string Key;                   // 성공 때만
        public double Steps;
        public double Gold;
        public double From;                  // 성공 때만
        public double To;                    // 성공 때만
    }

    /// <summary>freeUnits()의 한 칸 (추천 장착이 쓴다).</summary>
    public sealed class FreeUnit
    {
        public string Key;
        public string Uid = "";
        public string Id;
        public double Grade;
        public double Enh;
        public string By = "";
        public double Ratio;
    }

    // ───── 스테이지 ─────

    public sealed class SortieResult
    {
        public bool Ok;
        public string Reason = "";
        public bool HasId;                   // 거짓이면 HTML의 id: null
        public double Id = double.NaN;
    }

    public sealed class StageRewards
    {
        public double Gold;
        public double Box;
        public double Ticket;
        public JsDict<double> Boxes;         // 상자 종류마다 받은 수
    }

    public sealed class StageClearResult
    {
        public bool First;
        public StageRewards Rewards;         // 처음 깬 것이 아니면 null
        public bool HasUnlocked;             // 거짓이면 HTML의 unlocked: null
        public double Unlocked = double.NaN;
    }

    // ───── 뽑기, 강화 ─────

    public sealed class RateChar
    {
        public string Id;
        public string Name;
        public double RatePct;
    }

    public sealed class RateTableRow
    {
        public double Grade;
        public string Name;
        public double RatePct;
        public List<RateChar> Chars = new List<RateChar>();
        public double XticketCnt;
    }

    /// <summary>grantChar(): 뽑은 캐릭터 하나의 처리. Kind는 new, dupe, max.</summary>
    public sealed class GrantResult
    {
        public string Id;
        public double Grade;
        public string Kind;
        public double DupeCnt;
        public double XticketCnt;
        public bool Joined;
    }

    public sealed class GachaResult
    {
        public bool Ok;
        public string Reason = "";
        public List<GrantResult> Results = new List<GrantResult>();
    }

    /// <summary>enhCheck(), enhOnce(). enhOnce가 성공하면 Lack 대신 Enh가 있다 (HasEnh).</summary>
    public sealed class EnhResult
    {
        public bool Ok;
        public string Reason = "";
        public double Cost;
        public double Lack;
        public bool HasEnh;
        public double Enh;
    }

    /// <summary>enhBulkPlan(), enhBulk() (enhBulk는 Ok가 있다).</summary>
    public sealed class EnhBulkPlan
    {
        public bool Ok;
        public double Steps;
        public double Gold;
        public double From;
        public double To;
    }
}
