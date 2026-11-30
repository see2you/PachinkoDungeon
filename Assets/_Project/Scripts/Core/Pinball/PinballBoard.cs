using System;
using System.Collections.Generic;

namespace PD.Core.Pinball
{
    /// <summary>
    /// 핀볼 한 판의 규칙. HTML <c>js/game.js</c>의 핀볼 부분에서 화면을 뺀 것을 그대로 옮겼다:
    /// 발사(<c>fire</c>, 누르고 있으면 <c>hold_gap_sec</c>마다 한 발, 한 묶음 <c>hold_limit</c>발과 잠금), 발사 배수(W-1 ~ W-7),
    /// 관과 반원 범퍼로 넣기(<c>launchInto</c>), 보상(<c>grant</c>: 잭팟, 발사 배수, 구슬의 값), 닿은 구슬 쓰기(<c>resolve</c>),
    /// 상자 표적·고리·바닥 칸(물음표 포함)의 보상, 추첨(<c>startSpin</c>, <c>finishSpin</c>)과 피버(구슬 수로 센다),
    /// 오래 머문 구슬 치우기(<c>sweepStuck</c>), 판에 들어오기(<c>goPinball</c>), 다 쓰면 끝내기(<c>updateLeave</c>, <c>toResult</c>).
    /// 판의 물리는 <see cref="PinballSim"/>. 난수는 하나(<see cref="IRandom"/>)를 물리와 같이 쓴다 (HTML의 Math.random 하나와 같은 차례).
    /// 시간: 화면 한 장마다 <see cref="Frame"/>을 부른다. el은 화면 한 장의 초(HTML은 0.05초에서 자른다), nowMs는 화면 시각(밀리초).
    /// 확인: Tests/Golden/u2c_pinball.json.
    /// </summary>
    public sealed class PinballBoard : IPinballSimHooks
    {
        /// <summary>판의 한 걸음 (HTML <c>DT = 1 / 240</c>).</summary>
        public const double DT = 1.0 / 240;
        /// <summary>전광판의 그림 다섯 (HTML <c>SYMBOLS</c>). 추첨이 빗나갈 때 이 가운데서 고른다.</summary>
        public static readonly string[] Symbols = { "7", "★", "G", "◆", "▲" };
        static readonly double[] StopsNear = { 0.7, 1.1, 1.9 };
        static readonly double[] StopsFar = { 0.7, 1.1, 1.5 };

        readonly PinballCfg _cfg;
        readonly IRandom _rand;
        readonly IPinballWallet _wallet;
        readonly PinballHooks _hooks;
        readonly double _holdLimit, _holdGap;

        public PinballSim Sim { get; private set; }
        public readonly PinballLed Led = new PinballLed();
        public readonly PinballStats Stats;
        /// <summary>쏘았지만 아직 관 안에 있는 발 (HTML <c>queue</c>).</summary>
        public readonly List<PinballShot> Queue = new List<PinballShot>();

        /// <summary>피버의 남은 발 수. 시간이 아니라 바닥 칸에 닿는 구슬 수로 센다 (09 F-1).</summary>
        public double FeverLeft { get; private set; }
        /// <summary>쏘아서 판 위에 있거나 줄을 선 구슬 (배수만큼). 바닥 칸이나 고리에 닿아야 가진 구슬에서 빠진다.</summary>
        public double InFlight { get; private set; }
        /// <summary>이번 묶음에 쏜 발 수.</summary>
        public double BatchN { get; private set; }
        /// <summary>누르고 있는 손가락(포인터)의 번호. 없으면 <c>null</c>.</summary>
        public int? HoldKey { get; private set; }
        public double HoldNext { get; private set; }
        public double LockTotal { get; private set; }
        /// <summary>판이 조용해진 화면 시각. 진행 중이면 -1, 들어와서 아직 쏘지 않았으면 0.</summary>
        public double QuietAt { get; private set; }
        /// <summary>구슬을 다 써서 정산으로 갈 화면 시각. 없으면 0.</summary>
        public double SettleAt { get; private set; }
        /// <summary>판의 시간에 아직 흘리지 않은 몫 (초).</summary>
        public double Acc { get; private set; }
        /// <summary>"로비로" 버튼이 보이는가 (L-8).</summary>
        public bool LeaveShown { get; private set; }
        /// <summary>판이 끝나 정산으로 갔다 (<see cref="Leave"/>를 부른 뒤). 다시 <see cref="Enter"/>할 때까지 <see cref="Frame"/>은 아무것도 하지 않는다.</summary>
        public bool Settled { get; private set; }
        public long StepCount { get; private set; }

        public PinballBoard(PinballCfg cfg, IRandom rand, IPinballWallet wallet, PinballHooks hooks)
        {
            _cfg = cfg;
            _rand = rand;
            _wallet = wallet;
            _hooks = hooks;
            _holdLimit = cfg.HoldLimit;
            _holdGap = cfg.HoldGapSec * 1000;
            Stats = new PinballStats { Slot = new double[cfg.Slots.Count] };
            Sim = new PinballSim(cfg, rand, this);
            QuietAt = -9;
            Settled = true;
        }

        static double Or1(double x)
        {
            return x == 0 || double.IsNaN(x) ? 1 : x;   // JS의 x || 1
        }

        static double Or0(double x)
        {
            return double.IsNaN(x) ? 0 : x;              // JS의 x || 0
        }

        /// <summary>쏠 수 있는 구슬: 가진 구슬에서 판 위(줄 선 것 포함)의 구슬을 뺀 수.</summary>
        public double BallsLeft
        {
            get { return _wallet.Balls - InFlight; }
        }

        double ShotMult
        {
            get { return Or1(_wallet.ShotMult); }
        }

        // ───── 보상 ─────

        /// <summary>
        /// 핀볼에서 번 것은 전부 여기를 지난다 (HTML <c>grant</c>). k: 그 보상을 일으킨 구슬의 발사 배수 (모든 보상에 곱한다, W-3).
        /// jp: 잭팟 타임에 쏜 구슬이면 골드와 경험치에 곱한다 (JT-1, JT-2). 구슬의 값은 cfg_reward가 1인 것에만 곱하고 반올림한다.
        /// </summary>
        double Grant(string kind, double amount, double k, double jp)
        {
            double amountIn = amount;
            if (jp > 1 && (kind == "gold" || kind == "exp")) amount *= jp;
            amount = ScaleReward(kind, amount * Or1(k), _wallet.BallMult());
            _wallet.Add(kind, amount);
            switch (kind)
            {
                case "gold": Stats.Gold += amount; break;
                case "exp": Stats.Exp += amount; break;
                case "box": Stats.Box += amount; break;
                case "ticket": Stats.Ticket += amount; break;
            }
            if (_hooks != null) _hooks.OnGrant(kind, amountIn, k, jp, amount);
            return amount;
        }

        /// <summary>HTML <c>Rules.scaleReward</c>.</summary>
        double ScaleReward(string kind, double amount, double mult)
        {
            double on;
            if (_cfg.Reward.TryGetValue(kind, out on) && on == 1) return JsMath.Round(amount * (mult > 0 ? mult : 1));
            return amount;
        }

        // 닿은 구슬만 쓴 것이다. 배수 k인 구슬은 k개 (W-2)
        void Resolve(PinBall ball)
        {
            Stats.Resolved++;
            double k = Or1(ball.K);
            InFlight = JsMath.Max(0, InFlight - k);
            _wallet.BallUse(k);
        }

        // 깨뜨린 표적의 상자 수: 깨뜨린 구슬의 배수만큼 (W-4)
        static double TargetBoxes(PinBall b)
        {
            return b != null ? Or1(b.K) : 1;
        }

        void IPinballSimHooks.OnPin(PinballPin pin, double imp)
        {
            if (_hooks != null) _hooks.OnPin(pin, imp);
        }

        void IPinballSimHooks.OnSwing(double imp, PinBall ball)
        {
            if (_hooks != null) _hooks.OnSwing(imp, ball);
        }

        void IPinballSimHooks.OnBumper(int k, double imp, bool broke, PinBall b)
        {
            Stats.BumperHits++;
            Grant("gold", _cfg.BumperHitGold, b.K, b.Jp);
            double nb = 0;
            if (broke) nb = Grant("box", TargetBoxes(b), double.NaN, double.NaN);
            if (_hooks != null) _hooks.OnBumper(k, imp, broke, b, nb);
        }

        void IPinballSimHooks.OnRing(PinBall b)
        {
            Stats.Ring++;
            Grant("gold", _cfg.Ring.EntryGold, b.K, b.Jp);
            _wallet.Achieve("ach_ring", 1);
            bool queued = Led.Pending < _cfg.Led.MaxPending;
            if (queued)
            {
                Led.Pending++;   // 추첨은 그 구슬의 배수와 잭팟을 가진다 (W-3, JT-1)
                Led.Ks.Add(new[] { Or1(b.K), Or0(b.Jp) });
            }
            else Grant("gold", _cfg.Ring.OverflowGold, b.K, b.Jp);
            Resolve(b);
            if (_hooks != null) _hooks.OnRing(b, queued);
        }

        void IPinballSimHooks.OnSlot(int idx, PinBall b)
        {
            // 피버: 바닥 칸에 닿는 구슬마다 배수를 받고 남은 발 수가 1 준다. 이미 날고 있던 구슬도 센다 (F-2)
            SlotDef def = _cfg.Slots[idx];
            bool fever = FeverLeft > 0;
            double mult = fever ? _cfg.FeverMult : 1, k = Or1(b.K);   // 피버 중에는 피버 배수 × 발사 배수 (W-5)
            if (fever) FeverLeft--;
            string kind = def.Kind;
            double amount = def.Amount;
            if (kind == "mystery")
            {
                MysteryDef m = _cfg.Mystery;
                if (_rand.Next() < m.BoxChance)
                {
                    kind = "box";
                    amount = 1;
                }
                else
                {
                    kind = _rand.Next() < 0.5 ? "gold" : "exp";
                    amount = m.Min + Math.Floor(_rand.Next() * ((m.Max - m.Min) / m.Step + 1)) * m.Step;
                }
            }
            if (kind != "box") amount *= mult;
            amount = Grant(kind, amount, k, b.Jp);
            Stats.Slot[idx]++;
            Resolve(b);
            if (_hooks != null) _hooks.OnSlot(idx, b, kind, amount);
        }

        // ───── 발사 ─────

        /// <summary>판 위에 구슬이 있거나, 줄 선 발이 있거나, 추첨이 돌거나 기다린다.</summary>
        public bool BoardBusy
        {
            get { return Sim.Balls.Count > 0 || Queue.Count > 0 || Led.Spinning || Led.Pending > 0; }
        }

        /// <summary>한 묶음을 다 쏘고 그 구슬과 추첨이 남아 있어 발사가 잠겼다 (M-1, 11/29의 30발 잠금).</summary>
        public bool FireLocked
        {
            get { return _cfg.FireLock && BatchN >= _holdLimit && BoardBusy; }
        }

        /// <summary>판 위와 줄의 구슬 수 (잠금 고리의 몫).</summary>
        public int OnBoard
        {
            get { return Sim.Balls.Count + Queue.Count; }
        }

        /// <summary>발사 배수를 바꿀 수 있는가: 판이 쉴 때만 (W-6).</summary>
        public bool CanChangeMult
        {
            get { return !BoardBusy; }
        }

        /// <summary>파친코가 진행 중인가 (09 L-1): 판, 줄, 추첨, 피버. 진행 중에는 "로비로"를 보이지 않는다.</summary>
        public bool PinBusy
        {
            get { return BoardBusy || FeverLeft > 0; }
        }

        /// <summary>쏠 구슬이 없고 판과 추첨이 다 끝났다. 잠깐 뒤 정산으로 간다 (L-4).</summary>
        public bool PinEmpty
        {
            get { return BallsLeft <= 0 && Queue.Count == 0 && Sim.Balls.Count == 0 && !Led.Spinning && Led.Pending == 0; }
        }

        /// <summary>한 발의 배수: 고른 배수. 가진 구슬이 배수보다 적으면 그 한 발만 배수 = 가진 수 (W-7).</summary>
        public double ShotK()
        {
            double have = JsMath.Max(0, BallsLeft);
            return have <= 0 ? 0 : JsMath.Min(ShotMult, have);
        }

        /// <summary>한 발을 쏜다 (HTML <c>fire</c>). 잠겼거나 구슬이 없으면 false.</summary>
        public bool Fire()
        {
            if (FireLocked || BatchN >= _holdLimit) return false;     // 잠긴 동안 누르면 아무 일도 없다 (M-4)
            double k = ShotK();
            if (k == 0 || double.IsNaN(k)) return false;
            InFlight += k;
            Stats.Fired += 1;
            BatchN++;
            LockTotal = _holdLimit;
            _wallet.Mission("ball_shot", k);                          // 미션: 쓴 구슬 (MS-3. 배수만큼 센다)
            _wallet.Achieve("ach_ball_shot", k);
            if (BatchN == _holdLimit) _wallet.Achieve("ach_bulk", 1);  // 한 묶음을 끝까지 쏜 번 수
            DeflectorDef d = _cfg.Launch.Deflector;
            double a = d.AngleMin + _rand.Next() * (d.AngleMax - d.AngleMin);
            var shot = new PinballShot { At = Sim.T, Shot = 0, K = k, Nx = JsMath.Cos(a), Ny = JsMath.Sin(a) };
            shot.Jp = _wallet.JackpotShot(k);                          // 잭팟인지는 나가는 순간에 정한다 (JT-4)
            Queue.Add(shot);
            if (_hooks != null) _hooks.OnFire(shot);
            return true;
        }

        /// <summary>관 안에서의 자리 (판 좌표, 그리기용): 아래 → 꺾임(곧게) → 출구(곡선) → 범퍼에 닿는 자리(곧게).</summary>
        public PinPoint LaunchPos(PinballShot q, double now)
        {
            LaunchDef l = _cfg.Launch;
            double[][] r = l.Rail;
            DeflectorDef d = l.Deflector;
            double s = now - q.At;
            if (s < l.TBend) return Mix(r[0][0], r[0][1], r[1][0], r[1][1], JsMath.Max(0, s) / l.TBend);
            if (s < l.TExit)
            {
                double u = (s - l.TBend) / (l.TExit - l.TBend);
                PinPoint p = Mix(r[1][0], r[1][1], r[2][0], r[2][1], u), p2 = Mix(r[2][0], r[2][1], r[3][0], r[3][1], u);
                return Mix(p.X, p.Y, p2.X, p2.Y, u);
            }
            return Mix(r[3][0], r[3][1], d.X + d.Gap * q.Nx, d.Y + d.Gap * q.Ny, JsMath.Min(1, (s - l.TExit) / (l.THit - l.TExit)));
        }

        static PinPoint Mix(double ax, double ay, double bx, double by, double u)
        {
            return new PinPoint(ax + (bx - ax) * u, ay + (by - ay) * u);
        }

        // 범퍼에 닿는 순간 물리에 넘긴다: 들어오던 빠르기를 범퍼의 바깥 방향으로 되튕기고 일부만 남긴다
        void LaunchInto(PinBall b, PinballShot q)
        {
            LaunchDef l = _cfg.Launch;
            DeflectorDef d = l.Deflector;
            double[] ex = l.Rail[3];
            double dt = l.THit - l.TExit;
            double ix = d.X + d.Gap * q.Nx, iy = d.Y + d.Gap * q.Ny, vx = (ix - ex[0]) / dt, vy = (iy - ex[1]) / dt, dot = vx * q.Nx + vy * q.Ny;
            b.Rail = null;
            b.X = ix;
            b.Y = iy;
            b.Vx = (vx - d.Bounce * dot * q.Nx) * d.Keep;
            b.Vy = (vy - d.Bounce * dot * q.Ny) * d.Keep;
        }

        /// <summary>
        /// 발사 버튼을 눌렀다 (HTML <c>holdStart</c>). 한 발을 쏘고, 누르고 있으면 <see cref="Frame"/>이 이어 쏜다.
        /// key: 누른 손가락(포인터)의 번호, nowMs: 누른 화면 시각, paused: 팝업이 떠 있으면 아무 일도 없다.
        /// </summary>
        public void HoldStart(int key, double nowMs, bool paused)
        {
            if (HoldKey != null) return;
            if (paused || Settled) return;
            if (Fire())
            {
                HoldKey = key;
                HoldNext = nowMs + _holdGap;
            }
        }

        /// <summary>발사 버튼을 뗐다 (HTML <c>holdEnd</c>).</summary>
        public void HoldEnd(int key)
        {
            if (HoldKey == key) HoldKey = null;
        }

        // ───── 추첨 ─────

        void StartSpin()
        {
            Led.Pending--;
            double[] lk0;
            if (Led.Ks.Count > 0)
            {
                lk0 = Led.Ks[0];
                Led.Ks.RemoveAt(0);
            }
            else lk0 = new double[] { 1, 0 };
            Led.K = lk0[0];
            Led.Jp = lk0[1];
            Led.Spinning = true;
            Led.Start = Sim.T;
            Led.Win = false;
            double r = _rand.Next();
            LedDef c = _cfg.Led;
            if (r < c.Ticket)
            {
                Led.Result = "ticket";
                Led.Final = new[] { "7", "7", "7" };
            }
            else if (r < c.Ticket + c.Fever)
            {
                Led.Result = "fever";
                Led.Final = new[] { "★", "★", "★" };
            }
            else if (r < c.Ticket + c.Fever + c.Gold)
            {
                Led.Result = "gold";
                Led.Final = new[] { "G", "G", "G" };
            }
            else
            {
                Led.Result = "miss";
                string a = Symbols[(int)Math.Floor(_rand.Next() * 3)];
                bool near = _rand.Next() < 0.4;
                string b = near ? a : Symbols[(int)Math.Floor(_rand.Next() * Symbols.Length)];
                string c3 = Symbols[(int)Math.Floor(_rand.Next() * Symbols.Length)];
                if (a == b && c3 == a) c3 = Symbols[(Array.IndexOf(Symbols, a) + 3) % Symbols.Length];
                Led.Final = new[] { a, b, c3 };
            }
            Led.Stops = Led.Final[0] == Led.Final[1] ? (double[])StopsNear.Clone() : (double[])StopsFar.Clone();
            if (_hooks != null) _hooks.OnSpinStart(Led);
        }

        void FinishSpin()
        {
            Led.Spinning = false;
            Led.DoneAt = Sim.T;
            if (Led.Result == "ticket")
            {
                double nt = Grant("ticket", 1, Led.K, double.NaN);
                _wallet.Achieve("ach_pinball_ticket", nt);
                Led.Win = true;
            }
            else if (Led.Result == "fever")
            {
                _wallet.Achieve("ach_fever", 1);
                FeverLeft += _cfg.FeverBallCnt;   // 켜져 있는 동안 다시 나오면 더한다 (F-3)
                Led.Win = true;
            }
            else if (Led.Result == "gold")
            {
                Grant("gold", _cfg.Led.GoldAmount, Led.K, Led.Jp);
                Led.Win = true;
            }
            if (_hooks != null) _hooks.OnSpinEnd(Led);
        }

        /// <summary>
        /// 전광판 (HTML <c>updateLed</c>의 규칙 부분): 기다리는 추첨이 있고 지난 추첨이 끝난 지 0.5초가 지났으면 돌리고, 셋째 릴이 멈출 때 상을 준다.
        /// 팝업으로 판이 멈춘 동안에도 화면마다 부른다 (<see cref="Frame"/>이 부른다).
        /// </summary>
        void UpdateLed()
        {
            if (!Led.Spinning && Led.Pending > 0 && Sim.T - Led.DoneAt > 0.5) StartSpin();
            double el = Sim.T - Led.Start;
            if (Led.Spinning && el >= Led.Stops[2]) FinishSpin();
        }

        // ───── 판에 들어오기, 끝내기 ─────

        /// <summary>
        /// 핀볼에 들어온다 (HTML <c>goPinball</c>의 규칙 부분). 가진 구슬이 0개면 들어가지 않고 false (09 예외 1).
        /// savedFeverLeft: 저장의 <c>fever_left</c> (<c>fever_keep</c>이 켜져 있을 때만 잇는다).
        /// </summary>
        public bool Enter(double savedFeverLeft)
        {
            if (_wallet.Balls <= 0) return false;
            Sim.Clear();
            Queue.Clear();
            BatchN = 0;
            HoldKey = null;
            Acc = 0;
            InFlight = 0;
            SettleAt = 0;
            FeverLeft = _cfg.FeverKeep ? Or0(savedFeverLeft) : 0;
            QuietAt = 0;                       // 처음 들어와 아직 쏘지 않았을 때는 "로비로"가 바로 보인다
            Led.Pending = 0;
            Led.Spinning = false;
            Led.Win = false;
            Led.Final = new[] { "7", "★", "G" };
            Led.DoneAt = Sim.T - 9;
            foreach (PinballBumper bp in Sim.Bumpers)
            {
                bp.Hp = _cfg.BumperHP;         // 표적을 맞혀 둔 횟수는 떠날 때 지워진다 (L-3)
                bp.DownUntil = 0;
            }
            Settled = false;
            LeaveShown = false;
            return true;
        }

        /// <summary>
        /// 판을 끝낸다 (HTML <c>toResult</c>의 규칙 부분): 판 위에 남은 구슬은 가진 구슬로 돌아온다(닿은 구슬만 쓴 것이다).
        /// 남은 피버는 <c>fever_keep</c>이면 돌려주는 수(저장의 <c>fever_left</c>)로, 아니면 사라진다 (F-5).
        /// "로비로" 버튼(<see cref="LeaveShown"/>이고 <see cref="PinBusy"/>가 아닐 때)과 구슬을 다 쓴 때(<see cref="Frame"/>)가 부른다.
        /// </summary>
        public double Leave()
        {
            Sim.Clear();
            Queue.Clear();
            BatchN = 0;
            HoldKey = null;
            InFlight = 0;
            SettleAt = 0;
            double keep = _cfg.FeverKeep ? FeverLeft : 0;
            FeverLeft = 0;
            Settled = true;
            return keep;
        }

        void SweepStuck()
        {
            double lim = _cfg.BallStuckSec;
            if (!(lim > 0)) return;
            for (int i = Sim.Balls.Count - 1; i >= 0; i--)
            {
                PinBall b = Sim.Balls[i];
                if (Sim.T - b.Born > lim)
                {
                    InFlight = JsMath.Max(0, InFlight - Or1(b.K));
                    Sim.Balls.RemoveAt(i);
                    if (_hooks != null) _hooks.OnSweep(b);
                }
            }
        }

        void UpdateLeave(double nowMs)
        {
            bool busy = PinBusy;
            if (busy) QuietAt = -1;
            else if (QuietAt < 0) QuietAt = nowMs;
            // 진행 중이 끝나고 잠깐 뒤에 다시 보인다 (L-8)
            LeaveShown = !busy && (QuietAt == 0 || nowMs - QuietAt >= _cfg.LeaveShowSec * 1000);
            // 구슬이 0개이고 판과 추첨이 끝나면 자동으로 정산으로 간다. 남은 피버는 사라진다 (L-4, F-5)
            if (PinEmpty)
            {
                if (SettleAt == 0) SettleAt = nowMs + 700;
                else if (nowMs >= SettleAt)
                {
                    double keep = Leave();
                    if (_hooks != null) _hooks.OnSettle(keep);
                    return;
                }
            }
            else SettleAt = 0;
            if (!BoardBusy && HoldKey == null && BatchN != 0) BatchN = 0;   // 판과 추첨이 다 끝나면 묶음을 새로 센다
        }

        /// <summary>
        /// 화면 한 장 (HTML <c>frame()</c>의 핀볼 부분). el: 이 화면의 초 (HTML은 <c>Math.min(0.05, …)</c>), nowMs: 화면 시각,
        /// speed: 배속, paused: 팝업이 떠 있다 (판 전체가 멈추고 전광판만 본다, 09 L-10).
        /// </summary>
        public void Frame(double el, double nowMs, double speed, bool paused)
        {
            if (Settled) return;
            if (!paused)
            {
                if (HoldKey != null && nowMs >= HoldNext)               // 누르고 있는 동안 한 발씩
                {
                    if (Fire()) HoldNext = JsMath.Max(HoldNext + _holdGap, nowMs - _holdGap);
                    else HoldKey = null;
                }
                Acc += el * speed;
                while (Acc >= DT)
                {
                    for (int i = Queue.Count - 1; i >= 0; i--)
                    {
                        PinballShot q = Queue[i];
                        if (Sim.T - q.At >= _cfg.Launch.THit)
                        {
                            PinBall nb = Sim.Spawn(q.Shot);
                            LaunchInto(nb, q);
                            nb.K = Or1(q.K);
                            nb.Jp = Or0(q.Jp);
                            Queue.RemoveAt(i);
                            if (_hooks != null) _hooks.OnLaunch(nb);
                        }
                    }
                    Sim.Step(DT);
                    StepCount++;
                    if (_hooks != null) _hooks.OnStep(StepCount);
                    Acc -= DT;
                }
                SweepStuck();
            }
            UpdateLed();
            if (!paused) UpdateLeave(nowMs);
        }
    }
}
