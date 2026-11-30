using System.Collections.Generic;

namespace PD.Core.Dungeon
{
    /// <summary>한 판의 단계. HTML <c>run.phase</c>의 'walk', 'enter', 'fight', 'roulette', 'done'.</summary>
    public enum DungeonPhase
    {
        Walk,
        Enter,
        Fight,
        Roulette,
        Done,
    }

    /// <summary>걸린 효과 하나 (HTML <c>u.buffs[k]</c>). <c>Left</c>가 무한이면 끝없다.</summary>
    public sealed class Buff
    {
        public double V;
        public double Left;
    }

    /// <summary>
    /// 캐릭터와 적의 같은 몫. HTML에서는 둘 다 그냥 객체라 스킬의 대상이 어느 쪽이든 같은 칸을 고친다.
    /// 시각(<c>Hit</c>, <c>Act</c> 등)은 화면이 쓰는 것이고 처음 값은 -9다 (HTML과 같다).
    /// </summary>
    public abstract class DungeonUnit
    {
        public int Idx;
        public double Hp;
        public double MaxHp;
        public bool Alive = true;
        public double Hit = -9;
        public double Act = -9;
        public double Died = -9;
        public double Healed = -9;
        public readonly Dictionary<string, Buff> Buffs = new Dictionary<string, Buff>(System.StringComparer.Ordinal);
        public double Shield;
        public double ShieldLeft;
        public double ShieldMax;
        public string ShieldBy = "";
        public double ShieldHitAt = -9;
        public double ShieldBreakAt = -9;

        public abstract bool IsHero { get; }
    }

    /// <summary>덱의 캐릭터 한 명 (HTML <c>run.heroes[i]</c>).</summary>
    public sealed class HeroUnit : DungeonUnit
    {
        public PartyMemberDef Def;
        public double Cd;
        public double HealCd;
        public double Lead;
        public bool Wound;             // 공격 동작을 시작했는지 (겉모습)
        public double WindB = -9;      // 공격 동작을 시작한 전투 시계
        public double ActB = -9;       // 공격한 전투 시계
        public double AtkN;
        public double KillN;
        public double Cutins;
        public readonly HashSet<string> LowDone = new HashSet<string>(System.StringComparer.Ordinal);
        public readonly List<SkillState> Skills = new List<SkillState>();

        public override bool IsHero
        {
            get { return true; }
        }
    }

    /// <summary>방의 적 하나 (HTML <c>run.mobs[i]</c>).</summary>
    public sealed class MobUnit : DungeonUnit
    {
        public string Type = "";
        public MobDef Def;
        public double Atk;
        public double Cd;

        public override bool IsHero
        {
            get { return false; }
        }
    }

    /// <summary>캐릭터가 가진 스킬 하나와 남은 쿨타임.</summary>
    public sealed class SkillState
    {
        public SkillDef Def;
        public double Left;
    }

    /// <summary>슬롯 배수 (HTML <c>run.slot</c>).</summary>
    public sealed class SlotState
    {
        public bool On;
        public bool Spinning;
        public double Mult;
        public double Left;
        public double SpinLeft;
        public double Count;
    }

    /// <summary>클리어 룰렛 (HTML <c>run.roulette</c>). 마지막 적을 잡은 순간에 정해진다.</summary>
    public sealed class RouletteResult
    {
        public int Idx;
        public double Mult;
        public double Before;
        public double After;
    }

    /// <summary>컷인으로 멈춘 동안 (HTML <c>run.cut</c>).</summary>
    public sealed class CutState
    {
        public HeroUnit Hero;
        public SkillState Skill;
        public double Left;
        public double Sec;
    }
}
