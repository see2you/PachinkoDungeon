using System.Collections.Generic;

namespace PD.Core.Content
{
    // HTML js/content.js의 함수들이 돌려주는 객체와 같은 칸. 저장에서 온 값(미션의 진행, 반복 던전의 남은 횟수 등)은 JS처럼
    // 어떤 꼴이든 될 수 있어 JsNode로 둔다 (규칙이 쓴 저장에서는 늘 수다).

    /// <summary>보상 한 줄 {kind, id, amount} (<c>rowGrant</c>).</summary>
    public sealed class ContentGrant
    {
        public string Kind;     // cur, box
        public string Id;
        public double Amount;

        public ContentGrant(string kind, string id, double amount)
        {
            Kind = kind;
            Id = id;
            Amount = amount;
        }
    }

    /// <summary><c>tick</c>: 날·주가 바뀌었는가, 출석을 보일 것인가, 지난 미션의 받지 않은 단계 상자.</summary>
    public sealed class TickResult
    {
        public bool NewDay;
        public bool NewWeek;
        /// <summary>pending의 복사 (없으면 null).</summary>
        public List<JsNode> Pending;
        public bool Attend;
    }

    /// <summary><c>idleAmount</c>.</summary>
    public sealed class IdleAmount
    {
        public double Ball;
        public double Gold;
        public double Exp;
        public double Mult = 1;
        public string Label = "";
    }

    /// <summary><c>idleInfo</c>.</summary>
    public sealed class IdleInfo
    {
        public double Sec;
        public double Max;
        public bool Full;
        public IdleAmount Amount;
        public IdleAmount Fast;
        public double FastLeft;
        public bool CanClaim;
        public bool HasStage;
        public bool Dot;
    }

    /// <summary><c>missionView</c>의 미션 한 줄.</summary>
    public sealed class MissionItem
    {
        public JsNode IdNode;
        /// <summary>String(id) (화면의 data-claim에 쓰는 글).</summary>
        public string Id;
        public string Name;
        public string Type;
        public double N;
        public JsNode Prog;
        public bool Done;
        public bool Claimed;
        public double Point;
    }

    /// <summary><c>missionView</c>의 단계 상자 하나.</summary>
    public sealed class MissionTierItem
    {
        public double Pt;
        public bool Open;
        public bool Claimed;
        public List<ContentGrant> Reward;
    }

    public sealed class MissionView
    {
        public List<MissionItem> Daily;
        public List<MissionItem> Weekly;
        public List<MissionTierItem> TierD;
        public List<MissionTierItem> TierW;
        public double PointD;
        public double PointW;
        public double MaxPt;
        public bool DotD;
        public bool DotW;
    }

    public sealed class MissionClaimAllResult
    {
        public double Points;
        public JsDict<double> Got;
    }

    public sealed class AttendDay
    {
        public double Day;
        public List<ContentGrant> Reward;
    }

    public sealed class AttendView
    {
        public double Idx;
        public List<AttendDay> Rows;
    }

    public sealed class AttendClaimResult
    {
        public double Day;
        public JsDict<double> Got;
    }

    /// <summary><c>rdInfo</c>.</summary>
    public sealed class RdInfo
    {
        public bool Open;
        /// <summary>오늘 남은 횟수 (저장의 값 그대로, 없으면 하루 횟수).</summary>
        public JsNode Left;
        public double Max;
        /// <summary>깬 가장 높은 단계 (<c>best[던전] || 0</c>).</summary>
        public JsNode Best;
        public double Top;
        public double Cnt;
        public string Part;
    }

    public sealed class RdSweepResult
    {
        public JsNode N;
        public JsDict<double> Got;
    }

    public sealed class TowerInfo
    {
        public bool Open;
        public double Best;
        public double Next;
    }

    /// <summary><c>jackpotState</c>. Slot은 켜졌거나 곧일 때만 (아니면 NaN), Key와 Mult는 켜졌을 때만.</summary>
    public sealed class JackpotState
    {
        public bool On;
        public bool Soon;
        public double Slot = double.NaN;
        public string Key;
        public double Left = double.NaN;
        public double Mult = double.NaN;
    }

    public sealed class JackpotGiftInfo
    {
        public bool Taken;
        public string Key;
        /// <summary>받지 않았을 때만 (받았으면 NaN).</summary>
        public double Ball = double.NaN;
    }

    /// <summary>업적 한 단계 (<c>achTier</c>).</summary>
    public sealed class AchTier
    {
        public double Tier;
        public double Goal;
        public List<ContentRewardRow> Rows;
    }

    /// <summary><c>achView</c>의 한 줄.</summary>
    public sealed class AchItem
    {
        public string Id;
        public string Name;
        public string Group;
        public JsNode Value;
        public JsNode Claimed;
        public double Next;
        public double Goal;
        public bool Done;
        public bool Can;
        public List<ContentGrant> Reward;
        public double Total;
        public bool Endless;
    }

    public sealed class ContentDots
    {
        public bool Idle;
        public bool Mission;
        public bool Challenge;
        public bool Achieve;
    }
}
