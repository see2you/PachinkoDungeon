using System.Collections.Generic;

namespace PD.Core.Dungeon
{
    /// <summary>
    /// 던전 한 판의 설정. HTML의 <c>db.dungeon</c> (= <c>cfg_dungeon.value</c>에 <c>cfg_skill.value.slot_hold_sec</c>를 더한 것).
    /// 값은 표에서 온다 (PD.Data의 <c>DungeonJson</c>). 이름은 표의 열과 같게 두고 C# 꼴로만 바꿨다.
    /// </summary>
    public sealed class DungeonCfg
    {
        public double CritChance;      // crit.chance
        public double CritMult;        // crit.mult
        public double AtkSpread;       // atkSpread
        public double HeavyMult;       // heavyMult
        public double MobSpread;       // mobSpread
        public double WalkSec;         // walkSec
        public double EnterSec;        // enterSec
        public double GaugeMax;        // gauge.max
        public double GaugePerHit;     // gauge.perHit
        public double GaugePerKill;    // gauge.perKill
        public double SlotSec;         // slot.sec
        public double SlotSpinSec;     // slot.spinSec
        public List<WeightedValue> MultTable = new List<WeightedValue>();   // multTable [[배수, 무게], …]
        public List<double> RouletteSegs = new List<double>();              // roulette.segs
        public double RouletteSpinSec; // roulette.spinSec
        public double MultSumCap;      // mult_sum_cap (0이나 없으면 상한 없음)
        public double SlotHoldSec;     // slotHoldSec
    }

    /// <summary>무게가 있는 값 하나 (HTML의 <c>[값, 무게]</c>).</summary>
    public struct WeightedValue
    {
        public double Value;
        public double Weight;

        public WeightedValue(double value, double weight)
        {
            Value = value;
            Weight = weight;
        }
    }

    /// <summary>덱의 한 자리. HTML <c>PD_Rules.partyOf()</c>의 한 줄 (강화, 계정 보너스, 장비가 들어간 능력치).</summary>
    public sealed class PartyMemberDef
    {
        public string Id = "";
        public double Grade;
        public double Hp;
        public double Atk;
        public double Cd;              // 기본 공격 간격 (초)
        public double Heal;            // 기본 회복량 (0이면 회복하지 않는다)
        public double HealCd;
        public double Guard;           // 받는 피해 배율 (0이나 없으면 1)
        public double Lead;            // 공격 동작을 미리 시작하는 시간 (겉모습. 계산을 바꾸지 않는다)
        public List<SkillDef> Skills = new List<SkillDef>();
        public CutinDef Cutin;         // 없으면 null
    }

    /// <summary>스킬 하나 (HTML <c>skillsOf()</c>의 한 줄). <c>Kind</c> 1 스킬, 2 특성, 3 큰 스킬.</summary>
    public sealed class SkillDef
    {
        public string Id = "";
        public int Kind;
        public string Trigger = "";    // always, cooldown, on_room, on_attack, on_kill, on_hp_below
        public double TriggerValue;
        public double Prefill;
        public double PrefillGap;
        public List<SkillEffectDef> Effects = new List<SkillEffectDef>();
    }

    public sealed class SkillEffectDef
    {
        public string Target = "";     // self, front_ally, weak_ally, all_allies, down_ally, front_enemy, weak_enemy, all_enemies
        public string Effect = "";     // dmg, heal, shield, guard, atk_up, spd_up, stun, cover, weaken, atk_down, revive, invuln, cd_cut
        public double Value;
        public string Unit = "";       // atk, maxhp, …
        public double Dur;             // 0이면 끝없이
    }

    /// <summary>큰 스킬의 컷인 (HTML <c>cutinOf()</c>).</summary>
    public sealed class CutinDef
    {
        public bool Use;
        public double Sec;
        public double FxSec;
        public double PerRun;
        public double Gap;
    }

    /// <summary>스테이지 한 판의 구성. HTML <c>PD_Rules.stageDef()</c>(반복 던전은 <c>contentStage()</c>)에서 던전 규칙이 쓰는 것.</summary>
    public sealed class StageDef
    {
        public string Id = "";
        public List<RoomDef> Rooms = new List<RoomDef>();
        public Dictionary<string, MobDef> Mobs = new Dictionary<string, MobDef>(System.StringComparer.Ordinal);
        public List<string> ExtraSlots = new List<string>();   // [졸개A, 졸개B]
        public double RoomScale;
        public double HpMult;          // 0이나 없으면 1
        public double AtkMult;         // 0이나 없으면 1
        public bool NoBalls;           // 반복 던전·탑: 구슬, 슬롯, 배수 방, 클리어 룰렛이 없다
    }

    public sealed class RoomDef
    {
        public string Kind = "";       // normal, mult, elite, boss
        public List<string> Mobs = new List<string>();
        public double Extra;           // 무작위로 더 나오는 졸개의 최대 수
    }

    public sealed class MobDef
    {
        public string Id = "";
        public double Hp;
        public double Atk;
        public double Cd;
        public double Balls;
        public double Heavy;           // 강한 공격의 확률
    }
}
