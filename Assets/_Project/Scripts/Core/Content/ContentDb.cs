using System;
using System.Collections.Generic;
using PD.Core.Rules;

namespace PD.Core.Content
{
    /// <summary>
    /// 지속 콘텐츠의 규칙(<see cref="ContentRules"/>)이 읽는 표. HTML <c>js/content.js</c>는 <c>db.tables.이름</c>을 바로 읽는다.
    /// 여기에는 그 표들의 값을 그대로 담는다 (만드는 일은 PD.Data의 <c>ContentJson.DbFromTables</c>).
    /// 수의 칸은 표에 없거나 null이면 NaN, 글의 칸은 null (<see cref="RulesDb"/>와 같은 약속).
    /// <para>
    /// <see cref="Zone"/>: HTML은 기기의 시간대로 날을 나눈다 (<c>new Date(ts).getTimezoneOffset()</c>, 잭팟 타임의 <c>new Date(년, 월, 일)</c>).
    /// 게임은 기기의 시간대(<see cref="TimeZoneInfo.Local"/>), 테스트는 정한 시간대를 넣는다.
    /// </para>
    /// </summary>
    public sealed class ContentDb
    {
        public RulesDb Rules;
        public TimeZoneInfo Zone = TimeZoneInfo.Local;

        /// <summary>cfg_daily.value. 표가 없으면 null (HTML의 기본값 <c>{ day_reset_hour: 5, week_reset_wday: 1, mission_spec: [] }</c>을 쓴다).</summary>
        public DailyCfg Daily;
        /// <summary>cfg_idle.value (HTML은 없으면 멈춘다).</summary>
        public IdleCfg Idle = new IdleCfg();
        /// <summary>content.rows (표 1). 표가 없으면 null (아무것도 열리지 않는다).</summary>
        public List<ContentRow> Content;
        /// <summary>mission.rows의 goal_cnt (id → 값. 같은 id가 또 있으면 뒤의 것).</summary>
        public JsDict<double> MissionGoal = new JsDict<double>();
        public List<ContentRewardRow> MissionTier = new List<ContentRewardRow>();
        public List<ContentRewardRow> AttendReward = new List<ContentRewardRow>();
        /// <summary>rd_reward. 표가 없으면 null.</summary>
        public List<ContentRewardRow> RdReward;
        /// <summary>rd_reward.value.base_gold_run (없으면 NaN → 10965).</summary>
        public double RdBaseGoldRun = double.NaN;
        public List<ContentRewardRow> TowerReward = new List<ContentRewardRow>();
        /// <summary>tower_reward.value.tower_gold_step (없으면 NaN → 0).</summary>
        public double TowerGoldStep = double.NaN;
        /// <summary>cfg_jackpot.value를 HTML의 기본값 위에 덮은 것 (<c>jpCfg</c>).</summary>
        public JackpotCfg Jackpot = new JackpotCfg();
        /// <summary>achieve.rows. 표가 없으면 빈 목록.</summary>
        public List<AchieveRow> Achieve = new List<AchieveRow>();
        public List<ContentRewardRow> AchieveTier = new List<ContentRewardRow>();
        /// <summary>achieve_tier.value.endless (끝없는 업적의 id들).</summary>
        public List<string> AchEndless = new List<string>();
        /// <summary>achieve_tier.value.endless_mult (없으면 NaN → 2).</summary>
        public double AchEndlessMult = double.NaN;
        /// <summary>room_template의 final_ball_avg_cnt (<c>db.templateOf[템플릿].final_ball_avg_cnt</c>). 템플릿이 없으면 칸이 없다.</summary>
        public JsDict<double> TemplateBallAvg = new JsDict<double>();
    }

    public sealed class DailyCfg
    {
        public double DayResetHour = double.NaN;
        public double WeekResetWday = double.NaN;
        public double BaseExpRun = double.NaN;
        public double RunBallScale = double.NaN;
        public double RdEntryPerDay = double.NaN;
        /// <summary>jackpot_hours: [시작 시, 끝 시]의 목록. 없으면 null.</summary>
        public List<double[]> JackpotHours;
        public double JackpotNoticeSec = double.NaN;
        /// <summary>mission_spec (명세 표 3). 없으면 null.</summary>
        public List<MissionSpecRow> MissionSpec;

        /// <summary>cfg_daily가 없을 때의 값.</summary>
        public static DailyCfg Fallback()
        {
            return new DailyCfg { DayResetHour = 5, WeekResetWday = 1, MissionSpec = new List<MissionSpecRow>() };
        }
    }

    public sealed class IdleCfg
    {
        public double MaxSec = double.NaN;         // idle_max_sec
        public double MinClaimSec = double.NaN;    // idle_min_claim_sec
        public double DotSec = double.NaN;         // idle_dot_sec
        public double FastSec = double.NaN;        // idle_fast_sec
        public double FastPerDay = double.NaN;     // idle_fast_per_day
        public double RunPerHr = double.NaN;       // idle_run_per_hr
        public double BallRunPerHr = double.NaN;   // idle_ball_run_per_hr
        public double GoldPerBall = double.NaN;    // idle_gold_per_ball
        public double ExpPerBall = double.NaN;     // idle_exp_per_ball
    }

    public sealed class JackpotCfg
    {
        public double Mult = 1.5;           // jackpot_mult
        public double GiftBallRun = 0.25;   // jackpot_gift_ball_run
        public double BallCap = 0;          // jackpot_ball_cap
    }

    public sealed class ContentRow
    {
        public string Id;
        public string Name;
        public double UnlockStage = double.NaN;
        public double Use = double.NaN;
    }

    /// <summary>미션 한 줄 (명세 표 3의 줄 + 목표 n). HTML <c>missionRows</c>의 <c>Object.assign({}, r, { n })</c>.</summary>
    public sealed class MissionSpecRow
    {
        public string Id;
        public string Period;
        public string Type;
        public double Point = double.NaN;
        public double UnlockStage = double.NaN;
        public string AltId;
        public string Name;
        public double AltOnly = double.NaN;
        /// <summary>n: mission.goal_cnt || 1 (<see cref="ContentRules"/>가 채운다).</summary>
        public double N = double.NaN;
    }

    /// <summary>보상 줄이 있는 표의 한 줄 (mission_tier, attend_reward, rd_reward, tower_reward, achieve_tier). 그 표에 없는 칸은 NaN·null.</summary>
    public sealed class ContentRewardRow
    {
        public string Period;               // mission_tier
        public double Point = double.NaN;   // mission_tier
        public double Day = double.NaN;     // attend_reward
        public string Dungeon;              // rd_reward
        public double Tier = double.NaN;    // rd_reward, achieve_tier
        public double Floor = double.NaN;   // tower_reward
        public double RefStageId = double.NaN;
        public string Achieve;              // achieve_tier
        public double Goal = double.NaN;    // achieve_tier
        public string Kind;
        public string Id;
        public double Amount = double.NaN;
        public string Unit;
    }

    public sealed class AchieveRow
    {
        public string Id;
        public double Sort = double.NaN;
        public string Group;
        public string Name;
        public string Measure;
        public double Use = double.NaN;
    }
}
