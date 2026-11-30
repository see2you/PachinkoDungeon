using System.Collections.Generic;

namespace PD.Core.Pinball
{
    /// <summary>
    /// 핀볼 판의 설정. HTML의 <c>db.pinball</c>(<c>data/cfg_pinball.json</c>의 <c>value</c>)과 같은 값이다.
    /// 이름은 표의 키를 C# 식으로 쓴 것이다 (<c>domeR</c> → <see cref="DomeR"/>, <c>fever_ball_cnt</c> → <see cref="FeverBallCnt"/>).
    /// HTML이 <c>x || 기본값</c>으로 읽는 칸의 기본값은 JSON에서 만들 때(PD.Data <c>PinballJson</c>) 넣는다.
    /// 값을 코드에 쓰지 않는다. 표에서만 온다.
    /// </summary>
    public sealed class PinballCfg
    {
        public double W, H, DomeR, Gravity;
        /// <summary>0이면 끌림이 없다 (HTML <c>if (cfg.drag)</c>).</summary>
        public double Drag;
        public PinGridDef Pin = new PinGridDef();
        public double BallR, PinR, RestPin, RestWall, RestBall, RestDivider, RestGuide;
        public EntryDef Entry = new EntryDef();
        public double RailSpeed;
        public SwingDef Swing = new SwingDef();
        public ArcDef Roof = new ArcDef();
        public ArcDef Bowl = new ArcDef();
        public double GuideR, GuideN;
        /// <summary>[가운데에서 떨어진 x, y]. 0이 아니면 좌우 둘.</summary>
        public List<double[]> ExtraPins = new List<double[]>();
        /// <summary>[x1, y1, x2, y2]. 왼쪽 것이고 오른쪽은 거울로 놓인다.</summary>
        public List<double[]> Ledges = new List<double[]>();
        public RingDef Ring = new RingDef();
        public double SlotTop, SlotLine;
        public List<SlotDef> Slots = new List<SlotDef>();
        public MysteryDef Mystery = new MysteryDef();
        public List<double[]> Bumpers = new List<double[]>();
        public double BumperR, BumperHP, BumperRespawn, BumperHitGold, BumperKick;
        public LedDef Led = new LedDef();
        public List<double> ShotMults = new List<double>();
        public double FeverBallCnt, FeverMult;
        /// <summary>핀볼이 끝날 때 남은 피버를 저장해 잇는가 (HTML <c>CFG.fever_keep ? … : 0</c>).</summary>
        public bool FeverKeep;
        /// <summary><c>ball_stuck_sec || 0</c>. 0이면 치우지 않는다.</summary>
        public double BallStuckSec;
        /// <summary><c>leave_show_sec || 0</c>.</summary>
        public double LeaveShowSec;
        /// <summary><c>!!fire_lock</c>.</summary>
        public bool FireLock;
        /// <summary>관과 반원 범퍼로 넣기. 없으면(<c>null</c>) 관의 벽도 없다.</summary>
        public LaunchDef Launch;
        /// <summary><c>hold_gap_sec || 0.145</c>.</summary>
        public double HoldGapSec = 0.145;
        /// <summary><c>hold_limit || 30</c>.</summary>
        public double HoldLimit = 30;
        /// <summary>판의 배경으로 도는 사제 그림의 컷 수 (<c>bg_frames || 0</c>, sprites/pinball/frame_001 ~). 인트로와 로딩의 배경도 같은 컷이다.</summary>
        public double BgFrames;
        /// <summary>배경 컷의 1초 컷 수 (<c>bg_fps || 15</c>).</summary>
        public double BgFps = 15;
        /// <summary>사제 배경 위의 어둡게 하기 (cfg_pinball.bg_dim, 없으면 0.3). 그리기만 쓴다.</summary>
        public double BgDim = 0.3;
        /// <summary>
        /// 핀볼에서 번 것에 구슬의 값(보상 배율)을 곱하는가. HTML <c>db.rewardCfg</c> (<c>cfg_reward.value</c>, 없으면 gold 1, exp 0, box 0, ticket 0).
        /// 1이면 곱하고 반올림한다 (<c>Rules.scaleReward</c>).
        /// </summary>
        public Dictionary<string, double> Reward = new Dictionary<string, double>();
    }

    public sealed class PinGridDef
    {
        public double Y0, Dy, Rows, Dx, OffA, OffB;
    }

    public sealed class EntryDef
    {
        public double X, Jitter, Vx, Vy;
    }

    public sealed class SwingDef
    {
        public double X, Y, Half, R, Amp, Period, Rest;
    }

    /// <summary>지붕(<c>apexY</c>)과 그릇(<c>endY</c>)의 곡선. <see cref="Y0"/>는 지붕이면 꼭대기, 그릇이면 양끝 높이.</summary>
    public sealed class ArcDef
    {
        public double Y0, HalfW, Sag;
    }

    public sealed class RingDef
    {
        public double X, Y, R, CatchR, EntryGold, OverflowGold;
    }

    /// <summary>바닥 칸. <see cref="Kind"/>: "gold", "exp", "mystery"(물음표, <see cref="Amount"/>는 NaN).</summary>
    public sealed class SlotDef
    {
        public string Kind;
        public double Amount = double.NaN;
    }

    public sealed class MysteryDef
    {
        public double BoxChance, Min, Max, Step;
    }

    public sealed class LedDef
    {
        public double Ticket, Fever, Gold, GoldAmount, MaxPending;
    }

    public sealed class LaunchDef
    {
        /// <summary>관: 아래 → 꺾임 → 곡선의 조절점 → 출구 (판 좌표 넷).</summary>
        public double[][] Rail = new double[4][];
        /// <summary>관의 굵기 (tube). 그리기만 쓴다.</summary>
        public double Tube;
        public double TBend, TExit, THit;
        public DeflectorDef Deflector = new DeflectorDef();
        /// <summary>관의 벽. 없으면 <c>null</c>.</summary>
        public LaunchWallDef Wall;
    }

    public sealed class DeflectorDef
    {
        public double X, Y, R, Gap, AngleMin, AngleMax, Bounce, Keep;
    }

    public sealed class LaunchWallDef
    {
        public double Gap;
        /// <summary><c>n || 8</c>.</summary>
        public double N = 8;
        /// <summary><c>cap || 6</c>.</summary>
        public double Cap = 6;
    }
}
