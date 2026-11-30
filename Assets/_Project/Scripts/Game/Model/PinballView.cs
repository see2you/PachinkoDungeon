using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Pinball;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>
    /// 핀볼 화면 (HTML game.js의 핀볼 화면 부분). 판의 규칙은 <see cref="PinballBoard"/>(U2-c)가 맡고, 이것은 판이 알린 일(hooks)로
    /// 화면의 연출 상태를 만들고(<c>addFloater</c>, <c>burst</c>, <c>showBanner</c>, <c>fx</c>, 전광판의 알림 <c>led.msg</c>, 소리의 높이),
    /// 판을 그리고(<c>draw()</c>, DrawBoard), 글자 칸을 고친다(<c>updateLed</c>, <c>updateLeave</c>, <c>renderMain</c>, <c>renderHud</c>의 DOM 쓰기).
    /// DOM 쓰기는 <see cref="Dom"/>으로 알린다: ("text", id, 글), ("cls", id, 이름, "0"/"1"), ("class", id, 글), ("disabled", id, "0"/"1"),
    /// ("attr", id, 이름, 값), ("style", id, 이름, 값), ("pop", id). HTML이 바뀐 때만 쓰는 곳은 같이 바뀐 때만 쓴다.
    /// 화면만 쓰는 난수(소리의 높이, 불티)는 판의 난수와 다른 <c>fxRand</c>다 (HTML은 Math.random 하나. 기준 결과는 둘로 나눴다).
    /// 확인: Tests/Golden/u4e_pinball_view.json (game.js의 같은 함수를 node로 돌린 것).
    /// </summary>
    public sealed partial class PinballView : PinballHooks
    {
        // HTML의 색 (index.html :root, getComputedStyle로 읽는 COL)
        public const string Ink = "#0b1024", Cave = "#121a3a", Cave2 = "#22306a", Stone = "#e6c272", Shade = "#b88a3a", Torch = "#e6c272",
            Ember = "#ff5b45", Aqua = "#59e3d0", Rose = "#ff6fb5", Cream = "#f6ecd6", Dim = "#9aa6cf";
        /// <summary>글꼴: 본문(Noto Sans KR)과 제목(Black Han Sans). 화면이 이 이름을 글꼴로 바꾼다.</summary>
        public const string FontBody = "body", FontDisp = "disp";
        public static readonly string[] Symbols = PinballBoard.Symbols;
        const double TAU = Math.PI * 2;
        /// <summary>HTML <c>FP = 16, TOP = FP + 6, BASE = 12</c>: 아치 돌 두께, 위 여백, 받침 높이.</summary>
        public const double FP = 16, TOP = FP + 6, BASE = 12;
        const int ARCH_N = 13, WALL_N = 8;

        readonly RulesDb _db;
        readonly SaveState _save;
        readonly PinballCfg _cfg;
        readonly IRandom _fxRand;
        public PinballBoard Board { get; private set; }
        public readonly Canvas2D Canvas = new Canvas2D();

        /// <summary>캔버스의 기기 픽셀 크기 (HTML <c>canvas.width</c>, <c>canvas.height</c>). 판 좌표 VW × VH를 가로세로 따로 늘린다.</summary>
        public double CanvasW = 352, CanvasH = 447;
        /// <summary>사제 배경: 컷 수(그림이 있는 것)와 한 컷의 크기. 0이면 HTML에서 그림을 못 받은 것과 같다.</summary>
        public int BgCount;
        public double BgW = 496, BgH = 640;

        /// <summary>DOM 쓰기 (화면과 테스트가 받는다).</summary>
        public Action<string[]> Dom;
        /// <summary>한 줄 알림 (HTML toast).</summary>
        public Action<string> Toast;
        /// <summary>판을 끝냈다 (구슬을 다 써서 정산, HTML toResult). 값은 저장에 남길 피버.</summary>
        public Action<double> Settled;

        public readonly double VW, VH, W, H, R, CX;

        public PinballView(RulesDb db, SaveState save, PinballCfg cfg, IRandom rand, IRandom fxRand, Func<double, double> jackpot)
        {
            _db = db;
            _save = save;
            _cfg = cfg;
            _fxRand = fxRand;
            W = cfg.W;
            H = cfg.H;
            R = cfg.DomeR;
            CX = W / 2;
            VW = W + FP * 2;
            VH = H + TOP + BASE;
            Wallet = new SaveWallet(db, save, rand) { Jackpot = jackpot };
            Board = new PinballBoard(cfg, rand, Wallet, this);
            Fx = new FxState();
            BuildLamps();
        }

        public SaveWallet Wallet { get; private set; }

        // ───── 연출 상태 (HTML fx, floaters, particles, led.msg) ─────

        public sealed class Banner
        {
            public string Text, Color;
            public double Born;
        }

        public sealed class FxState
        {
            public readonly double[] SlotHit = { -9, -9, -9, -9, -9 };
            public double RingHit = -9, SpawnAt = -9, DeflAt = -9, WinUntil;
            public Banner Banner;
        }

        public sealed class Floater
        {
            public double X, Y, Born;
            public string Text, Color;
        }

        public sealed class Particle
        {
            public double X, Y, Vx, Vy, Born, Life, R;
            public string Color;
        }

        public readonly FxState Fx;
        public readonly List<Floater> Floaters = new List<Floater>();
        public readonly List<Particle> Particles = new List<Particle>();
        /// <summary>전광판의 알림 (HTML <c>led.msg</c>).</summary>
        public string LedMsg = "고리에 넣으면 추첨";
        double _lastTickAt, _lastGrant, _lastFrame;
        bool _paused;

        double T
        {
            get { return Board.Sim.T; }
        }

        void AddFloater(double x, double y, string text, string color)
        {
            Floaters.Add(new Floater { X = x, Y = y, Text = text, Color = color, Born = T });
            if (Floaters.Count > 40) Floaters.RemoveAt(0);
        }

        void Burst(double x, double y, int n, string color, double speed)
        {
            for (int i = 0; i < n; i++)
            {
                double a = _fxRand.Next() * TAU, v = speed * (0.4 + _fxRand.Next() * 0.6);
                var p = new Particle { X = x, Y = y, Vx = JsMath.Cos(a) * v, Vy = JsMath.Sin(a) * v - speed * 0.3, Born = T, Color = color };
                p.Life = 0.4 + _fxRand.Next() * 0.3;
                p.R = 1.5 + _fxRand.Next() * 2;
                Particles.Add(p);
            }
            if (Particles.Count > 160) Particles.RemoveRange(0, Particles.Count - 160);
        }

        void ShowBanner(string text, string color)
        {
            Fx.Banner = new Banner { Text = text, Color = color, Born = T };
        }

        // ───── 판이 알린 일 (game.js createSim의 hooks, fire, launchInto, finishSpin의 화면 쪽) ─────

        public override void OnPin(PinballPin pin, double imp)
        {
            if (imp > 70 && T - _lastTickAt > 0.03)
            {
                _lastTickAt = T;
                _fxRand.Next();                                     // blip(1500 + Math.random() * 900, …)의 높이
            }
        }

        public override void OnSwing(double imp, PinBall ball)
        {
            if (imp > 60 && T - _lastTickAt > 0.03) _lastTickAt = T;
        }

        public override void OnBumper(int k, double imp, bool broke, PinBall b, double boxes)
        {
            PinballBumper bp = Board.Sim.Bumpers[k];
            if (broke)
            {
                AddFloater(bp.X, bp.Y - 30, "상자 +" + JsNum.ToString(boxes), Torch);
                Burst(bp.X, bp.Y, 16, Torch, 230);
            }
            else Burst(b.X, b.Y, 3, Cream, 90);
        }

        public override void OnRing(PinBall b, bool queued)
        {
            Fx.RingHit = T;
            AddFloater(b.X, b.Y - 20, "추첨 +1", Rose);
            Burst(b.X, b.Y, 10, Rose, 160);
        }

        public override void OnSlot(int idx, PinBall b, string kind, double amount)
        {
            if (idx < Fx.SlotHit.Length) Fx.SlotHit[idx] = T;
            double x = (idx + 0.5) * (W / _cfg.Slots.Count);
            AddFloater(x, _cfg.SlotTop - 8, kind == "box" ? "상자 +" + JsNum.ToString(amount) : "+" + GameRules.FmtNum(amount), kind == "exp" ? Aqua : kind == "box" ? Rose : Torch);
            if (kind == "box") Burst(x, _cfg.SlotTop + 10, 12, Rose, 200);
        }

        public override void OnGrant(string kind, double amountIn, double k, double jp, double given)
        {
            _lastGrant = given;
        }

        public override void OnFire(PinballShot shot)
        {
            Fx.SpawnAt = T;
        }

        public override void OnLaunch(PinBall ball)
        {
            Fx.DeflAt = T;
        }

        public override void OnSpinStart(PinballLed led)
        {
            LedMsg = "추첨 중";
        }

        public override void OnSpinEnd(PinballLed led)
        {
            if (led.Result == "ticket")
            {
                LedMsg = "뽑기권 " + JsNum.ToString(_lastGrant) + "장 획득";
                ShowBanner("뽑기권", Rose);
                Burst(CX, 300, 28, Rose, 320);
            }
            else if (led.Result == "fever")
            {
                LedMsg = "피버 " + JsNum.ToString(Board.FeverLeft) + "발";
                ShowBanner("피버 ×" + JsNum.ToString(_cfg.FeverMult), Ember);
            }
            else if (led.Result == "gold")
            {
                LedMsg = "골드 " + GameRules.FmtNum(_lastGrant) + " 획득";
                ShowBanner("골드 " + GameRules.FmtNum(_lastGrant), Torch);
                Burst(CX, 300, 20, Torch, 280);
            }
            else LedMsg = "불일치";
            if (led.Win) Fx.WinUntil = T + 1.2;
        }

        public override void OnSettle(double feverKeep)
        {
            _save.FeverLeft = feverKeep;
            if (Settled != null) Settled(feverKeep);
        }

        // ───── 들어오기와 화면 한 장 ─────

        /// <summary>
        /// 핀볼에 들어온다 (HTML <c>goPinball</c>). 가진 구슬이 없으면 들어가지 않고 알림 (false).
        /// </summary>
        public bool Enter()
        {
            if (_save.Cur.Ball <= 0)
            {
                if (Toast != null) Toast("던전에서 구슬을 벌어 오자");
                return false;
            }
            Floaters.Clear();
            Particles.Clear();
            Fx.Banner = null;
            Fx.WinUntil = 0;
            Board.Enter(_save.FeverLeft);
            LedMsg = "고리에 넣으면 추첨";
            _leaveShown = null;
            _ledShown[0] = _ledShown[1] = _ledShown[2] = "";
            _ledMsgShown = "";
            _ledClass = "";
            _pipShown = -1;
            _mainShown = "";
            return true;
        }

        /// <summary>이전 화면의 시각 (HTML <c>lastFrame</c>). 처음 화면의 el을 정한다.</summary>
        public double LastFrame
        {
            get { return _lastFrame; }
            set { _lastFrame = value; }
        }

        public bool Paused
        {
            get { return _paused; }
            set { _paused = value; }
        }

        /// <summary>
        /// 화면 한 장 (HTML <c>frame()</c>의 핀볼 갈래와 그 뒤의 renderMain, renderHud). nowMs: 화면 시각(밀리초).
        /// 판이 정산하면 <see cref="Settled"/>를 부르고 그리지 않는다 (그 화면은 정산 화면으로 바뀐다).
        /// </summary>
        public void Frame(double nowMs)
        {
            double el = (nowMs - _lastFrame) / 1000;
            if (double.IsNaN(el) || el == 0) el = 0;
            el = JsMath.Min(0.05, el);
            _lastFrame = nowMs;
            if (Board.Settled) return;
            Board.Frame(el, nowMs, _save.Set.Speed, _paused);
            if (Board.Settled) return;
            UpdateLedDom();
            DrawBoard(nowMs);
            if (!_paused) UpdateLeaveDom();
            RenderMain();
            RenderHud();
        }

        /// <summary>발사 버튼을 눌렀다·뗐다 (HTML holdStart, holdEnd). key: 손가락 번호.</summary>
        public void HoldStart(int key, double nowMs)
        {
            Board.HoldStart(key, nowMs, _paused);
        }

        public void HoldEnd(int key)
        {
            Board.HoldEnd(key);
        }

        /// <summary>"로비로" (판이 쉴 때만 보인다). 판에 남은 구슬은 가진 구슬로 돌아온다 (HTML toResult의 규칙 부분).</summary>
        public void Leave()
        {
            double keep = Board.Leave();
            _save.FeverLeft = keep;
        }

        /// <summary>발사 배수를 다음 것으로 (HTML #multCycle: 판이 쉴 때만, W-6).</summary>
        public bool CycleMult()
        {
            if (!Board.CanChangeMult) return false;
            List<double> mks = _cfg.ShotMults.Count > 0 ? _cfg.ShotMults : new List<double> { 1 };
            double cur = ShotMultNow;
            int i = mks.IndexOf(cur);
            _save.Set.ShotMult = mks[(i + 1) % mks.Count];
            return true;
        }

        /// <summary>HTML <c>state.shotMult</c> (save.set.shot_mult || 1).</summary>
        public double ShotMultNow
        {
            get { double v = _save.Set.ShotMult; return v == 0 || double.IsNaN(v) ? 1 : v; }
        }

        // ───── DOM 쓰기 ─────

        readonly Dictionary<string, HashSet<string>> _cls = new Dictionary<string, HashSet<string>>();
        readonly Dictionary<string, string> _text = new Dictionary<string, string>();

        void D(params string[] e)
        {
            if (Dom != null) Dom(e);
        }

        void Text(string id, string v)
        {
            _text[id] = v;
            D("text", id, v);
        }

        void Cls(string id, string c, bool on)
        {
            HashSet<string> set;
            if (!_cls.TryGetValue(id, out set)) _cls[id] = set = new HashSet<string>();
            if (set.Contains(c) == on) return;                     // 이미 그런 것은 바뀐 것이 아니다 (DOM classList.toggle)
            if (on) set.Add(c);
            else set.Remove(c);
            D("cls", id, c, on ? "1" : "0");
        }

        public bool HasClass(string id, string c)
        {
            HashSet<string> set;
            return _cls.TryGetValue(id, out set) && set.Contains(c);
        }

        public string TextOf(string id)
        {
            string v;
            return _text.TryGetValue(id, out v) ? v : null;
        }

        readonly string[] _ledShown = { "", "", "" };
        string _ledMsgShown = "", _ledClass = "", _mainShown = "", _feverShown;
        double _pipShown = -1, _lockRingShown = -1;
        bool? _leaveShown, _shotLockShown;

        // HTML updateLed의 화면 쪽 (규칙 쪽 startSpin·finishSpin은 판이 먼저 했다)
        void UpdateLedDom()
        {
            PinballLed led = Board.Led;
            double el = T - led.Start;
            for (int i = 0; i < 3; i++)
            {
                bool rolling = led.Spinning && el < led.Stops[i];
                string sym = rolling ? Symbols[(int)((Math.Floor(T * 16) + i * 2) % Symbols.Length)] : led.Final[i];
                Cls("reel" + i, "rolling", rolling);
                if (sym != _ledShown[i])
                {
                    Text("reel" + i, sym);
                    _ledShown[i] = sym;
                }
            }
            string msg = LedMsg;
            bool fever = Board.FeverLeft > 0;
            if (fever && !led.Spinning && T - led.DoneAt > 1.2) msg = "피버 ×" + JsNum.ToString(_cfg.FeverMult) + " · " + JsNum.ToString(Board.FeverLeft) + "발 남음";
            if (!fever && !led.Spinning && led.Pending == 0 && T - led.DoneAt > 2.5) msg = "고리에 넣으면 추첨";
            if (msg != _ledMsgShown)
            {
                Text("signMsg", msg);
                _ledMsgShown = msg;
            }
            Cls("viewBoard", "is-spinning", led.Spinning);
            Cls("viewBoard", "is-fever", fever);
            if (led.Spinning) D("style", "sign", "--spin-progress", JsNum.ToString(JsMath.Min(1, el / led.Stops[2])));
            string cls = "sign" + (led.Spinning ? " spinning" : "") + (fever ? " fever" : "") + (led.Win && !led.Spinning && T - led.DoneAt < 1.2 ? " win" : "");
            if (cls != _ledClass)
            {
                D("class", "sign", cls);
                _ledClass = cls;
            }
            if (led.Pending != _pipShown)
            {
                for (int i = 0; i < 4; i++) Cls("pip" + i, "on", i < led.Pending);
                _pipShown = led.Pending;
            }
        }

        static string Mtxt(double v)
        {
            return JsNum.ToString(JsMath.Round(v * 10) / 10);
        }

        double BallMult()
        {
            return Wallet.BallMult();
        }

        // HTML updateLeave의 화면 쪽 (규칙 쪽 quietAt, settleAt, 정산, 묶음 새로 세기는 판이 먼저 했다)
        void UpdateLeaveDom()
        {
            bool lk = Board.FireLocked;
            double ring = lk ? JsMath.Round(JsMath.Min(1, Board.OnBoard / JsMath.Max(1, Board.LockTotal)) * 100) / 100 : -1;   // 둘레 고리: 판에 남은 구슬의 몫
            if (ring != _lockRingShown)
            {
                _lockRingShown = ring;
                D("style", "fire", "--lockp", JsNum.ToString(JsMath.Max(0, ring)));
            }
            bool show = Board.LeaveShown;
            if (show != _leaveShown)
            {
                _leaveShown = show;
                Cls("leaveBtn", "off", !show);
                D("disabled", "leaveBtn", show ? "0" : "1");
                D("attr", "leaveBtn", "aria-hidden", show ? "false" : "true");
            }
            string multText = "×" + Mtxt(BallMult() * (Board.FeverLeft > 0 ? _cfg.FeverMult : 1) * ShotMultNow);   // 판 머리: 합친 배수
            bool multLock = Board.BoardBusy;                                      // 발사 배수는 판이 쉴 때만 바꾼다 (W-6)
            if (multLock != _shotLockShown)
            {
                _shotLockShown = multLock;
                D("disabled", "multCycle", multLock ? "1" : "0");
            }
            if (TextOf("pinMult") != multText) Text("pinMult", multText);
            string fs = Board.FeverLeft > 0 ? "피버 ×" + JsNum.ToString(_cfg.FeverMult) + (ShotMultNow > 1 ? " · 발사 ×" + JsNum.ToString(ShotMultNow) : "") + " · " + JsNum.ToString(Board.FeverLeft) + "발 남음" : "";
            if (fs != _feverShown)
            {
                _feverShown = fs;
                Text("feverStrip", fs);
                Cls("feverStrip", "on", fs.Length > 0);
            }
        }

        /// <summary>HTML renderMain의 핀볼 갈래: 가운데 큰 버튼의 글과 모양.</summary>
        void RenderMain()
        {
            string label, sub, cls;
            double holdLimit = _cfg.HoldLimit;
            if (Board.FireLocked)
            {
                label = "결과";
                sub = "정산 중";
                cls = "wait lock";                                                // 30발에 닿으면 마지막 구슬과 추첨이 끝날 때까지
            }
            else if (Board.BallsLeft <= 0)
            {
                label = "발사";
                sub = Board.BatchN != 0 ? JsNum.ToString(Board.BatchN) + "/" + JsNum.ToString(holdLimit) + "발 · 남은 0개" : "구슬 없음";
                cls = "wait";
            }
            else
            {
                label = "발사";
                sub = Board.BatchN != 0 ? JsNum.ToString(Board.BatchN) + "/" + JsNum.ToString(holdLimit) + "발 · 남은 " + GameRules.FmtNum(Board.BallsLeft) + "개" : "한 발 " + JsNum.ToString(Board.ShotK()) + "개";
                cls = "shot";
            }
            string key = label + "|" + sub + "|" + cls;
            if (key != _mainShown)
            {
                Text("fireLabel", label);
                Text("fireSub", sub);
                D("class", "fire", "fire" + (cls.Length > 0 ? " " + cls : "") + (label.Length > 3 ? " long" : ""));
                _mainShown = key;
            }
        }

        static readonly string[][] HUD = { new[] { "gold", "wGold", "chipGold" }, new[] { "exp", "wExp", "chipExp" }, new[] { "box", "wBox", "chipBox" }, new[] { "ticket", "wTicket", "chipTicket" }, new[] { "balls", "wBalls", "ballPill" } };
        readonly Dictionary<string, double> _shown = new Dictionary<string, double> { { "gold", -1 }, { "exp", -1 }, { "box", -1 }, { "ticket", -1 }, { "balls", -1 } };

        double WalletValue(string k)
        {
            switch (k)
            {
                case "gold": return _save.Cur.Gold;
                case "exp": return _save.Cur.Exp;
                case "box": return _save.Cur.Box;
                case "ticket": return _save.Cur.Ticket;
                default: return Board.BallsLeft;                                  // 구슬은 가진 구슬(쏠 수 있는 수)이다
            }
        }

        /// <summary>HTML renderHud: 재화 줄의 숫자가 따라 올라가고, 다 오르면 한 번 튄다.</summary>
        void RenderHud()
        {
            foreach (string[] h in HUD)
            {
                double target = WalletValue(h[0]), cur = _shown[h[0]];
                if (cur == target) continue;
                bool first = cur < 0, up = target > cur;
                double gap = Math.Abs(target - cur);
                if (first || gap < 3) cur = target;
                else cur += (up ? 1 : -1) * Math.Ceiling(gap * 0.22);
                _shown[h[0]] = cur;
                string txt = GameRules.FmtNum(cur);
                Text(h[1], txt);
                Cls(h[1], "tight", txt.Length >= 6);
                if (up && !first && cur == target) D("pop", h[2]);
            }
        }
    }

    /// <summary>
    /// 핀볼 판이 저장에 닿는 창구 (<see cref="IPinballWallet"/>): HTML <c>state.wallet</c>(재화는 저장을 그대로 가리킨다), <c>Rules.ballUse</c>, <c>Rules.ballMult</c>,
    /// 상자는 받을 때 종류를 정한다(<c>Rules.addBoxes</c>, 판과 같은 난수). 잭팟 타임(<c>Content.jackpotShot</c>)과 업적·미션은 U5에서 붙인다 (지금은 잭팟 없음).
    /// </summary>
    public sealed class SaveWallet : IPinballWallet
    {
        readonly RulesDb _db;
        readonly SaveState _save;
        readonly IRandom _rand;
        /// <summary>쏘는 순간의 잭팟 배수 (발사 배수 k → 0이면 아님). 없으면 0.</summary>
        public Func<double, double> Jackpot;
        public Action<string, double> OnAchieve, OnMission;

        public SaveWallet(RulesDb db, SaveState save, IRandom rand)
        {
            _db = db;
            _save = save;
            _rand = rand;
        }

        public double Balls
        {
            get { return _save.Cur.Ball; }
        }

        public double ShotMult
        {
            get { return _save.Set.ShotMult; }
        }

        public double BallMult()
        {
            return GameRules.BallMult(_db, _save);
        }

        public void Add(string kind, double amount)
        {
            switch (kind)
            {
                case "gold": _save.Cur.Gold += amount; break;
                case "exp": _save.Cur.Exp += amount; break;
                case "ticket": _save.Cur.Ticket += amount; break;
                case "box":
                {
                    double v = _save.Cur.Box + amount;
                    if (v > _save.Cur.Box) GameRules.AddBoxes(_db, _save, v - _save.Cur.Box, _rand);   // 핀볼에서 받은 상자는 받을 때 종류가 정해진다 (05 X-10)
                    break;
                }
                default: throw new ArgumentException(kind);
            }
        }

        public void BallUse(double k)
        {
            GameRules.BallUse(_db, _save, k);
        }

        public double JackpotShot(double k)
        {
            return Jackpot != null ? Jackpot(k) : 0;
        }

        public void Achieve(string id, double n)
        {
            if (OnAchieve != null) OnAchieve(id, n);
        }

        public void Mission(string type, double n)
        {
            if (OnMission != null) OnMission(type, n);
        }
    }
}
