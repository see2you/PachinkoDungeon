namespace PD.Core.Pinball
{
    /// <summary>
    /// 핀볼 판 규칙(<see cref="PinballBoard"/>)이 저장과 지속 콘텐츠에 닿는 창구. HTML game.js에서 <c>save</c>, <c>Rules</c>, <c>Content</c>를 부르던 곳이다.
    /// 게임(PD.Game)이 저장을 들고 이것을 만든다. 규칙(<c>rules.js</c>, <c>content.js</c>)의 계산은 U2-d와 U5에서 옮긴다.
    /// </summary>
    public interface IPinballWallet
    {
        /// <summary>가진 구슬 (<c>save.cur.ball</c>). 판 위의 구슬은 닿아야 여기서 빠진다.</summary>
        double Balls { get; }

        /// <summary>고른 발사 배수 (<c>save.set.shot_mult</c>). 0이나 없음이면 판 규칙이 1로 본다.</summary>
        double ShotMult { get; }

        /// <summary>구슬 하나의 값 (<c>Rules.ballMult</c>). 보상을 줄 때마다 묻는다.</summary>
        double BallMult();

        /// <summary>
        /// 번 것을 넣는다 (HTML <c>state.wallet[kind] += amount</c>). kind: "gold", "exp", "ticket"이면 그 재화에 더하고,
        /// "box"면 <c>Rules.addBoxes</c>로 받는다 (받을 때 종류가 정해진다. 게임은 판과 같은 난수를 넘긴다).
        /// </summary>
        void Add(string kind, double amount);

        /// <summary>닿은 구슬을 쓴다 (<c>Rules.ballUse</c>). 발사 배수 k인 구슬은 k개.</summary>
        void BallUse(double k);

        /// <summary>쏘는 순간 잭팟인가 (<c>Content.jackpotShot</c>, 기기 시각). 아니면 0, 맞으면 잭팟 배수.</summary>
        double JackpotShot(double k);

        /// <summary>업적 수를 더한다 (<c>Content.achAdd</c>).</summary>
        void Achieve(string id, double n);

        /// <summary>미션 진행을 더한다 (<c>Content.bump</c>).</summary>
        void Mission(string type, double n);
    }

    /// <summary>
    /// 판에서 일어난 일을 화면에 알린다 (소리, 파편, 떠오르는 글, 전광판). 화면(PD.Game)은 이것을 물려받아 필요한 것만 덮어쓴다.
    /// 규칙은 알리기만 하고 답을 받지 않는다. 규칙의 일(보상, 구슬 쓰기)을 마친 뒤에 알린다.
    /// </summary>
    public abstract class PinballHooks
    {
        /// <summary>못에 맞았다 (HTML은 소리만).</summary>
        public virtual void OnPin(PinballPin pin, double imp) { }
        public virtual void OnSwing(double imp, PinBall ball) { }
        /// <summary>상자 표적에 맞았다. 깨졌으면 <paramref name="boxes"/>는 준 상자 수, 아니면 0.</summary>
        public virtual void OnBumper(int k, double imp, bool broke, PinBall ball, double boxes) { }
        /// <summary>고리에 들어갔다. <paramref name="queued"/>: 추첨을 하나 받았는가 (아니면 넘친 골드를 받았다).</summary>
        public virtual void OnRing(PinBall ball, bool queued) { }
        /// <summary>바닥 칸에 닿았다. kind와 amount는 실제로 준 것 (물음표 칸은 뽑힌 것).</summary>
        public virtual void OnSlot(int idx, PinBall ball, string kind, double amount) { }
        /// <summary>보상을 줬다 (<c>grant</c>). amountIn은 배수를 곱하기 전, given은 실제로 준 수.</summary>
        public virtual void OnGrant(string kind, double amountIn, double k, double jp, double given) { }
        /// <summary>한 발을 쐈다 (줄에 섰다). 관을 지나 <see cref="OnLaunch"/>에서 판에 들어간다.</summary>
        public virtual void OnFire(PinballShot shot) { }
        /// <summary>관을 지나 반원 범퍼에 튕겨 판에 들어갔다.</summary>
        public virtual void OnLaunch(PinBall ball) { }
        /// <summary>추첨이 돌기 시작했다 (<see cref="PinballLed.Result"/>, <see cref="PinballLed.Final"/>가 정해졌다).</summary>
        public virtual void OnSpinStart(PinballLed led) { }
        /// <summary>추첨이 멈췄다. 상을 줬다.</summary>
        public virtual void OnSpinEnd(PinballLed led) { }
        /// <summary>오래 머문 구슬을 치웠다 (가진 구슬로 돌아간다).</summary>
        public virtual void OnSweep(PinBall ball) { }
        /// <summary>구슬이 다 떨어져 판이 끝났다 (HTML <c>toResult</c>). 정산 화면을 띄운다. feverKeep은 저장에 남길 피버 발 수.</summary>
        public virtual void OnSettle(double feverKeep) { }
        /// <summary>1/240초 한 걸음을 흘렸다 (n은 이 판에서 흘린 걸음 수).</summary>
        public virtual void OnStep(long n) { }
    }

    /// <summary>한 발. 줄에 서 있다가 관을 지나(<c>launch.t_hit</c>초) 판에 들어간다.</summary>
    public sealed class PinballShot
    {
        public double At, Shot, K, Jp, Nx, Ny;
    }

    /// <summary>전광판의 추첨 (HTML <c>led</c>).</summary>
    public sealed class PinballLed
    {
        public readonly System.Collections.Generic.List<double[]> Ks = new System.Collections.Generic.List<double[]>();
        /// <summary>지금 도는 추첨의 발사 배수와 잭팟 배수 (고리에 넣은 구슬의 것).</summary>
        public double K = 1, Jp = double.NaN;
        public double Pending;
        public bool Spinning;
        public double Start;
        public double[] Stops = { 0.7, 1.1, 1.5 };
        public string[] Final = { "7", "★", "G" };
        /// <summary>"ticket", "fever", "gold", "miss". 처음에는 <c>null</c>.</summary>
        public string Result;
        public double DoneAt;
        public bool Win;
    }

    /// <summary>핀볼에 들어와서 쌓인 수 (HTML <c>state.stats</c>).</summary>
    public sealed class PinballStats
    {
        public double Fired, Resolved, Ring, Gold, Exp, Box, Ticket, BumperHits;
        public double[] Slot;
    }
}
