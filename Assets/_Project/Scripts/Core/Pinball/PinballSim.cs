using System;
using System.Collections.Generic;

namespace PD.Core.Pinball
{
    /// <summary>판 위의 점 (판 좌표).</summary>
    public struct PinPoint
    {
        public double X, Y;

        public PinPoint(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>구슬 하나. HTML <c>spawn()</c>이 만드는 객체와 같은 칸이다.</summary>
    public sealed class PinBall
    {
        public int Id;
        public double X, Y, Vx, Vy, R;
        public double Shot, Born;
        /// <summary>못 움직였는지 재는 기준 자리와 그때.</summary>
        public double Ax, Ay, At;
        public int Nudges;
        /// <summary>천장 레일을 타는 중이면 그 각도. 아니면 <c>null</c>.</summary>
        public BallRail Rail;
        /// <summary>발사 배수 (판 규칙이 넣는다. 넣기 전에는 NaN = JS의 undefined).</summary>
        public double K = double.NaN;
        /// <summary>잭팟 배수 (0이면 잭팟이 아니다. 넣기 전에는 NaN).</summary>
        public double Jp = double.NaN;
    }

    public sealed class BallRail
    {
        public double Th, End;
    }

    public sealed class PinballPin
    {
        public double X, Y, Hit = -9;
    }

    public sealed class PinballSeg
    {
        public double X1, Y1, X2, Y2, R, Rest;
    }

    /// <summary>상자 표적 (HTML의 bumper).</summary>
    public sealed class PinballBumper
    {
        public double X, Y, Hp, DownUntil, Hit = -9;
    }

    public sealed class PinballSwing
    {
        public double X1, Y1, X2, Y2, Angle, Hit = -9;
    }

    /// <summary>판이 알리는 것 (HTML <c>createSim</c>의 <c>hooks</c>). 화면과 보상(판 규칙)이 받는다.</summary>
    public interface IPinballSimHooks
    {
        void OnPin(PinballPin pin, double imp);
        void OnSwing(double imp, PinBall ball);
        void OnBumper(int k, double imp, bool broke, PinBall ball);
        /// <summary>구슬이 고리에 들어갔다. 구슬은 이미 판에서 빠졌다.</summary>
        void OnRing(PinBall ball);
        /// <summary>구슬이 바닥 칸에 닿았다. 구슬은 이미 판에서 빠졌다.</summary>
        void OnSlot(int idx, PinBall ball);
    }

    /// <summary>
    /// 핀볼 판의 물리. HTML <c>js/sim_core.js</c>의 <c>createSim</c>을 그대로 옮겼다 (셈의 차례까지 같게).
    /// 유니티의 물리(Box2D)를 쓰지 않는다: 밸런스가 잰 칸의 비율과 구슬 1개의 기대값을 지키려고 HTML과 같은 판정을 한다.
    /// 화면의 구슬은 <see cref="Balls"/>를 따라 그린다.
    /// sin, cos, asin, acos, hypot은 <see cref="JsMath"/>(V8과 같은 비트)만 쓴다.
    /// 확인: Tests/Golden/u2c_pinball.json.
    /// </summary>
    public sealed class PinballSim
    {
        readonly PinballCfg _cfg;
        readonly IRandom _rand;
        readonly IPinballSimHooks _hooks;
        readonly double _w, _r, _cx, _cy, _slotW, _guideGap;
        readonly int _nSlots;
        int _nextId = 1;

        public readonly List<PinBall> Balls = new List<PinBall>();
        public readonly List<PinballPin> Pins = new List<PinballPin>();
        public readonly List<PinballSeg> Segs = new List<PinballSeg>();
        public readonly PinballBumper[] Bumpers;
        public readonly PinballSwing Swing = new PinballSwing();
        public readonly List<PinPoint> RoofPts;
        public readonly List<PinPoint> BowlPts;
        public readonly List<List<PinPoint>> LedgePts = new List<List<PinPoint>>();
        public readonly List<List<PinPoint>> WallPts = new List<List<PinPoint>>();

        /// <summary>판의 시계 (초). <see cref="Step"/>마다 dt만큼 간다.</summary>
        public double T { get; private set; }

        public PinballSim(PinballCfg cfg, IRandom rand, IPinballSimHooks hooks)
        {
            _cfg = cfg;
            _rand = rand;
            _hooks = hooks;
            _w = cfg.W;
            _r = cfg.DomeR;
            _cx = _w / 2;
            _cy = _r;
            _nSlots = cfg.Slots.Count;
            _slotW = _w / _nSlots;

            Bumpers = new PinballBumper[cfg.Bumpers.Count];
            for (int i = 0; i < Bumpers.Length; i++)
                Bumpers[i] = new PinballBumper { X = cfg.Bumpers[i][0], Y = cfg.Bumpers[i][1], Hp = cfg.BumperHP, DownUntil = 0, Hit = -9 };

            foreach (double[] l in cfg.Ledges)
            {
                LedgePts.Add(new List<PinPoint> { new PinPoint(l[0], l[1]), new PinPoint(l[2], l[3]) });
                LedgePts.Add(new List<PinPoint> { new PinPoint(_w - l[0], l[1]), new PinPoint(_w - l[2], l[3]) });
            }
            // 발사 관의 벽 (11/29): 떨어지는 구슬이 관에 들어오지 않게 관의 안쪽 가장자리를 따라 벽을 세우고 출구도 막는다.
            if (cfg.Launch != null && cfg.Launch.Wall != null)
            {
                double[][] r = cfg.Launch.Rail;
                double g = cfg.Launch.Wall.Gap, n = cfg.Launch.Wall.N;
                var pts = new List<PinPoint>();
                pts.Add(Side(r[0][0], r[0][1], r[1][0] - r[0][0], r[1][1] - r[0][1], g));
                for (int i = 0; i <= n; i++)
                {
                    double u = i / n;
                    double ax = r[1][0] + (r[2][0] - r[1][0]) * u, ay = r[1][1] + (r[2][1] - r[1][1]) * u;
                    double bx = r[2][0] + (r[3][0] - r[2][0]) * u, by = r[2][1] + (r[3][1] - r[2][1]) * u;
                    pts.Add(Side(ax + (bx - ax) * u, ay + (by - ay) * u, bx - ax, by - ay, g));
                }
                double ex = r[3][0] - r[2][0], ey = r[3][1] - r[2][1], el = Or1(JsMath.Hypot(ex, ey)), cap = g + cfg.Launch.Wall.Cap;
                pts.Add(new PinPoint(r[3][0] - cap * ey / el, r[3][1] + cap * ex / el));
                WallPts.Add(pts);
            }
            RoofPts = ArcPoints(cfg.Roof.Y0, cfg.Roof.HalfW, cfg.Roof.Sag, true);
            BowlPts = ArcPoints(cfg.Bowl.Y0, cfg.Bowl.HalfW, cfg.Bowl.Sag, false);
            // 격자 핀을 비울 자리: 틈이 구슬 지름보다 좁으면 구슬이 핀과 가이드에 걸터앉아 멈춘다.
            _guideGap = cfg.PinR + cfg.GuideR + cfg.BallR * 2 + 4;

            for (int i = 0; i < cfg.Pin.Rows; i++)
            {
                double y = cfg.Pin.Y0 + i * cfg.Pin.Dy;
                for (double x = i % 2 == 0 ? cfg.Pin.OffA : cfg.Pin.OffB; x <= _w - 20; x += cfg.Pin.Dx)
                {
                    if (y < _cy && JsMath.Hypot(x - _cx, y - _cy) > _r - 26) continue;
                    if (x > _w - 34 && y < 250) continue;
                    bool skip = false;
                    foreach (double[] b in cfg.Bumpers) if (JsMath.Hypot(x - b[0], y - b[1]) < cfg.BumperR + 18) skip = true;
                    if (JsMath.Hypot(x - cfg.Swing.X, y - cfg.Swing.Y) < cfg.Swing.Half + 20) skip = true;
                    if (InGuideZone(x, y)) skip = true;
                    if (!skip) Pins.Add(new PinballPin { X = x, Y = y, Hit = -9 });
                }
            }
            foreach (double[] e in cfg.ExtraPins)
            {
                Pins.Add(new PinballPin { X = _cx - e[0], Y = e[1], Hit = -9 });
                if (e[0] != 0) Pins.Add(new PinballPin { X = _cx + e[0], Y = e[1], Hit = -9 });
            }
            // 칸막이, 지붕, 그릇, 턱, 관의 벽
            for (int k = 1; k < _nSlots; k++)
                Segs.Add(new PinballSeg { X1 = k * _slotW, Y1 = cfg.SlotTop + 4, X2 = k * _slotW, Y2 = cfg.H, R = 3, Rest = cfg.RestDivider });
            var guides = new List<List<PinPoint>> { RoofPts, BowlPts };
            guides.AddRange(LedgePts);
            guides.AddRange(WallPts);
            foreach (List<PinPoint> pts in guides)
                for (int i = 0; i < pts.Count - 1; i++)
                    Segs.Add(new PinballSeg { X1 = pts[i].X, Y1 = pts[i].Y, X2 = pts[i + 1].X, Y2 = pts[i + 1].Y, R = cfg.GuideR, Rest = cfg.RestGuide });

            PlaceSwing();
        }

        static double Or1(double x)
        {
            return x == 0 || double.IsNaN(x) ? 1 : x;   // JS의 x || 1
        }

        // 올라가는 방향의 왼쪽(판 안쪽)으로 g만큼
        static PinPoint Side(double x, double y, double tx, double ty, double g)
        {
            double l = Or1(JsMath.Hypot(tx, ty));
            return new PinPoint(x + g * ty / l, y - g * tx / l);
        }

        // 곡선 가이드를 짧은 선분으로 잇는다. up이면 가운데가 높은 지붕(y0는 꼭대기), 아니면 가운데가 낮은 그릇(y0는 양끝 높이).
        List<PinPoint> ArcPoints(double y0, double halfW, double sag, bool up)
        {
            double rad = (halfW * halfW + sag * sag) / (2 * sag), half = JsMath.Asin(halfW / rad);
            double cyc = up ? y0 + rad : y0 + sag - rad;
            var pts = new List<PinPoint>();
            for (int i = 0; i <= _cfg.GuideN; i++)
            {
                double a = -half + (2 * half * i) / _cfg.GuideN;
                pts.Add(new PinPoint(_cx + rad * JsMath.Sin(a), up ? cyc - rad * JsMath.Cos(a) : cyc + rad * JsMath.Cos(a)));
            }
            return pts;
        }

        static double DistToPts(double x, double y, List<PinPoint> pts)
        {
            double best = double.PositiveInfinity;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double ex = pts[i + 1].X - pts[i].X, ey = pts[i + 1].Y - pts[i].Y;
                double u = ((x - pts[i].X) * ex + (y - pts[i].Y) * ey) / (ex * ex + ey * ey);
                u = u < 0 ? 0 : u > 1 ? 1 : u;
                best = JsMath.Min(best, JsMath.Hypot(x - pts[i].X - ex * u, y - pts[i].Y - ey * u));
            }
            return best;
        }

        bool InGuideZone(double x, double y)
        {
            PinballCfg c = _cfg;
            if (Math.Abs(x - _cx) < JsMath.Max(c.Roof.HalfW, c.Bowl.HalfW) && y > c.Roof.Y0 && y < c.Bowl.Y0 + c.Bowl.Sag) return true;
            foreach (List<PinPoint> lp in LedgePts) if (DistToPts(x, y, lp) < _guideGap) return true;
            foreach (List<PinPoint> wp in WallPts) if (DistToPts(x, y, wp) < _guideGap) return true;   // 관의 벽에 붙은 핀은 비운다
            return DistToPts(x, y, RoofPts) < _guideGap || DistToPts(x, y, BowlPts) < _guideGap;
        }

        /// <summary>그때(<paramref name="at"/>, 초)의 흔들 날개의 각도.</summary>
        public double SwingAngle(double at)
        {
            return _cfg.Swing.Amp * JsMath.Sin((2 * Math.PI * at) / _cfg.Swing.Period);
        }

        void PlaceSwing()
        {
            double a = SwingAngle(T), c = JsMath.Cos(a) * _cfg.Swing.Half, s = JsMath.Sin(a) * _cfg.Swing.Half;
            Swing.Angle = a;
            Swing.X1 = _cfg.Swing.X - c;
            Swing.Y1 = _cfg.Swing.Y - s;
            Swing.X2 = _cfg.Swing.X + c;
            Swing.Y2 = _cfg.Swing.Y + s;
        }

        static double HitCircle(PinBall b, double px, double py, double pr, double e, double kick)
        {
            double dx = b.X - px, dy = b.Y - py, rr = pr + b.R, d2 = dx * dx + dy * dy;
            if (d2 >= rr * rr) return 0;
            double d = Math.Sqrt(d2);
            if (d == 0 || double.IsNaN(d)) d = 0.0001;   // JS의 Math.sqrt(d2) || 0.0001
            double nx = dx / d, ny = dy / d;
            b.X = px + nx * rr;
            b.Y = py + ny * rr;
            double vn = b.Vx * nx + b.Vy * ny;
            if (vn >= 0) return 0;
            double outV = -vn * e;
            if (kick != 0 && !double.IsNaN(kick) && outV < kick) outV = kick;
            b.Vx += (outV - vn) * nx;
            b.Vy += (outV - vn) * ny;
            return -vn;
        }

        static double HitSeg(PinBall b, double x1, double y1, double x2, double y2, double r, double e)
        {
            double ex = x2 - x1, ey = y2 - y1;
            double u = ((b.X - x1) * ex + (b.Y - y1) * ey) / (ex * ex + ey * ey);
            u = u < 0 ? 0 : u > 1 ? 1 : u;
            return HitCircle(b, x1 + ex * u, y1 + ey * u, r, e, 0);
        }

        void Bounds(PinBall b)
        {
            if (b.Y < _cy)
            {
                double dx = b.X - _cx, dy = b.Y - _cy, d = JsMath.Hypot(dx, dy), lim = _r - b.R;
                if (d > lim)
                {
                    double nx = dx / d, ny = dy / d;
                    b.X = _cx + nx * lim;
                    b.Y = _cy + ny * lim;
                    double vn = b.Vx * nx + b.Vy * ny;
                    if (vn > 0)
                    {
                        double e = vn > 90 ? _cfg.RestWall : 0;
                        b.Vx -= (1 + e) * vn * nx;
                        b.Vy -= (1 + e) * vn * ny;
                    }
                }
            }
            else
            {
                if (b.X < b.R)
                {
                    b.X = b.R;
                    if (b.Vx < 0) b.Vx = -b.Vx * _cfg.RestWall;
                }
                if (b.X > _w - b.R)
                {
                    b.X = _w - b.R;
                    if (b.Vx > 0) b.Vx = -b.Vx * _cfg.RestWall;
                }
            }
        }

        /// <summary>
        /// 구슬 하나를 판에 넣는다: 오른쪽 아래에서 천장 레일을 타고 올라가 가운데 입구에서 떨어진다 (HTML <c>spawn</c>).
        /// 떨어질 자리를 정하려고 난수를 하나 쓴다. 게임은 이 구슬을 바로 범퍼에 튕겨 넣는다 (<see cref="PinballBoard"/>).
        /// </summary>
        public PinBall Spawn(double shot)
        {
            double dropX = _cfg.Entry.X + (_rand.Next() * 2 - 1) * _cfg.Entry.Jitter;
            double end = JsMath.Acos(JsMath.Max(-1, JsMath.Min(1, (dropX - _cx) / (_r - _cfg.BallR))));
            var b = new PinBall
            {
                Id = _nextId++, X = _w - _cfg.BallR, Y = _cy, Vx = 0, Vy = 0, R = _cfg.BallR, Shot = shot, Born = T,
                Ax = 0, Ay = 0, At = T, Nudges = 0, Rail = new BallRail { Th = 0, End = end },
            };
            Balls.Add(b);
            return b;
        }

        /// <summary>판의 구슬을 모두 치운다.</summary>
        public void Clear()
        {
            Balls.Clear();
        }

        /// <summary>판을 dt초 흘린다 (HTML <c>step</c>). 게임은 1/240초씩 부른다.</summary>
        public void Step(double dt)
        {
            PinballCfg cfg = _cfg;
            T += dt;
            double t = T;
            PlaceSwing();
            foreach (PinballBumper bp in Bumpers) if (bp.Hp <= 0 && t >= bp.DownUntil) bp.Hp = cfg.BumperHP;
            RingDef rg = cfg.Ring;
            double catch2 = rg.CatchR * rg.CatchR;
            for (int i = Balls.Count - 1; i >= 0; i--)
            {
                PinBall b = Balls[i];
                if (b.Rail != null)
                {
                    BallRail rl = b.Rail;
                    double lim = _r - b.R;
                    rl.Th += cfg.RailSpeed * Math.Sqrt(JsMath.Max(0.05, 1 - rl.Th / rl.End)) * dt;
                    if (rl.Th >= rl.End)
                    {
                        rl.Th = rl.End;
                        b.Vx = (_rand.Next() * 2 - 1) * cfg.Entry.Vx;
                        b.Vy = cfg.Entry.Vy;
                        b.Rail = null;
                    }
                    b.X = _cx + lim * JsMath.Cos(rl.Th);
                    b.Y = _cy - lim * JsMath.Sin(rl.Th);
                    continue;
                }
                b.Vy += cfg.Gravity * dt;
                if (cfg.Drag != 0 && !double.IsNaN(cfg.Drag))
                {
                    double k = 1 - cfg.Drag * dt;
                    b.Vx *= k;
                    b.Vy *= k;
                }
                double sp = JsMath.Hypot(b.Vx, b.Vy);
                if (sp > 1500)
                {
                    b.Vx *= 1500 / sp;
                    b.Vy *= 1500 / sp;
                }
                b.X += b.Vx * dt;
                b.Y += b.Vy * dt;
                Bounds(b);
                if (b.Y < cfg.Swing.Y + cfg.Swing.Half + 12)
                {
                    double imp = HitSeg(b, Swing.X1, Swing.Y1, Swing.X2, Swing.Y2, cfg.Swing.R, cfg.Swing.Rest);
                    if (imp > 0)
                    {
                        Swing.Hit = t;
                        b.Vx += (_rand.Next() - 0.5) * 14;
                        if (_hooks != null) _hooks.OnSwing(imp, b);
                    }
                }
                foreach (PinballPin p in Pins)
                {
                    double imp = HitCircle(b, p.X, p.Y, cfg.PinR, cfg.RestPin, 0);
                    if (imp > 0)
                    {
                        p.Hit = t;
                        b.Vx += (_rand.Next() - 0.5) * 14;
                        if (_hooks != null) _hooks.OnPin(p, imp);
                    }
                }
                for (int k = 0; k < Bumpers.Length; k++)
                {
                    PinballBumper bp = Bumpers[k];
                    if (bp.Hp <= 0) continue;
                    double imp = HitCircle(b, bp.X, bp.Y, cfg.BumperR, 0.9, cfg.BumperKick);
                    if (imp > 0)
                    {
                        bp.Hp--;
                        bp.Hit = t;
                        bool broke = bp.Hp <= 0;
                        if (broke) bp.DownUntil = t + cfg.BumperRespawn;
                        if (_hooks != null) _hooks.OnBumper(k, imp, broke, b);
                    }
                }
                foreach (PinballSeg s in Segs) HitSeg(b, s.X1, s.Y1, s.X2, s.Y2, s.R, s.Rest);
                double rdx = b.X - rg.X, rdy = b.Y - rg.Y;
                if (rdx * rdx + rdy * rdy < catch2)
                {
                    Balls.RemoveAt(i);
                    if (_hooks != null) _hooks.OnRing(b);
                    continue;
                }
                if (b.Y > cfg.SlotLine)
                {
                    int idx = (int)JsMath.Min(_nSlots - 1, JsMath.Max(0, Math.Floor(b.X / _slotW)));
                    Balls.RemoveAt(i);
                    if (_hooks != null) _hooks.OnSlot(idx, b);
                    continue;
                }
                // 0.9초 동안 구슬 반지름만큼도 못 움직였으면 툭 쳐 준다.
                double mx = b.X - b.Ax, my = b.Y - b.Ay;
                if (mx * mx + my * my > 36)
                {
                    b.Ax = b.X;
                    b.Ay = b.Y;
                    b.At = t;
                }
                else if (t - b.At > 0.9)
                {
                    b.Vx += (_rand.Next() - 0.5) * 160;
                    b.Vy -= 60 + _rand.Next() * 60;
                    b.At = t;
                    b.Nudges++;
                }
            }
            for (int i = 0; i < Balls.Count; i++)
            {
                for (int j = i + 1; j < Balls.Count; j++)
                {
                    PinBall a = Balls[i], b = Balls[j];
                    if (a.Rail != null || b.Rail != null) continue;
                    double dx = b.X - a.X, dy = b.Y - a.Y, rr = a.R + b.R, d2 = dx * dx + dy * dy;
                    if (d2 >= rr * rr || d2 == 0) continue;
                    double d = Math.Sqrt(d2), nx = dx / d, ny = dy / d, ov = (rr - d) / 2;
                    a.X -= nx * ov;
                    a.Y -= ny * ov;
                    b.X += nx * ov;
                    b.Y += ny * ov;
                    double rv = (b.Vx - a.Vx) * nx + (b.Vy - a.Vy) * ny;
                    if (rv < 0)
                    {
                        double imp = (-(1 + _cfg.RestBall) * rv) / 2;
                        a.Vx -= imp * nx;
                        a.Vy -= imp * ny;
                        b.Vx += imp * nx;
                        b.Vy += imp * ny;
                    }
                }
            }
        }
    }
}
