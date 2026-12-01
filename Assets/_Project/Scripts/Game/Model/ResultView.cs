using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>
    /// 정산 화면 (scn_result, HTML game.js의 <c>toResult</c>와 정산의 <c>renderMain</c>): 핀볼에 들어와서 떠날 때까지 얻은 것(쏜 구슬, 구슬의 값, 골드·경험치·상자·뽑기권, 남은 구슬),
    /// 이번에 받은 상자의 종류와 "상자 열기"(처음 받았을 때는 빛남), 첫 클리어 줄(던전 종료에서 못 봤으면, 연속 진행이면 합), 계정 레벨(막대가 차고 레벨이 오르면 한 줄),
    /// 덱을 키우는 길의 한 줄과 뽑기 버튼, 큰 버튼 "다음 출격"과 왼쪽 "로비". 보여 줄 것이 없으면 로비로 간다 (L-5).
    /// DOM 쓰기는 <see cref="Dom"/>으로 알린다 (HTML과 같은 글: "text", "html", "hidden", "cls", "class", "style", "attr"). 화면은 아래의 값으로 그린다.
    /// 막대의 움직임(requestAnimationFrame, setTimeout 650ms)은 <see cref="Advance"/>가 때가 된 것을 부른다.
    /// 확인: Tests/Golden/u4f_result.json.
    /// </summary>
    public sealed class ResultView
    {
        /// <summary>핀볼에 들어올 때의 재화와 레벨 (HTML <c>pinInfo</c>).</summary>
        public sealed class Before
        {
            public double Gold, Exp, Box, Ticket, Ball;
            public readonly Dictionary<string, double> Boxes = new Dictionary<string, double>();
            public LevelInfo Lv;
        }

        /// <summary>HTML goPinball의 pinInfo: 지금의 재화와 상자 종류, 레벨.</summary>
        public static Before Snapshot(RulesDb db, SaveState save)
        {
            var b = new Before { Gold = save.Cur.Gold, Exp = save.Cur.Exp, Box = save.Cur.Box, Ticket = save.Cur.Ticket, Ball = save.Cur.Ball, Lv = GameRules.LevelInfo(db, save.Cur.Exp) };
            foreach (string k in RulesDb.BoxIds) b.Boxes[k] = save.Inv.Boxes.Get(k, 0);
            return b;
        }

        /// <summary>파츠의 이름 (equip.value.part_name. 없으면 HTML의 기본값).</summary>
        public static readonly Dictionary<string, string> DefaultPartName = new Dictionary<string, string> { { "helm", "투구" }, { "armor", "갑옷" }, { "boots", "신발" }, { "weapon", "무기" } };

        public Action<string[]> Dom;
        public Dictionary<string, string> PartName = DefaultPartName;

        // 화면이 그리는 값
        public double Balls, Left, Gold, Exp, Box, Ticket, Up;
        public string Line = "", First = "", GainTxt = "";
        public readonly List<KeyValuePair<string, double>> Kinds = new List<KeyValuePair<string, double>>();
        public bool FirstBox, ShowOpen, Stuck, ShowGacha;
        public LevelInfo Lv0, Lv1;
        /// <summary>계정 레벨 칸: 지금 보이는 레벨, 글, 막대(0 ~ 100), 막대가 움직이는가(transition).</summary>
        public string LvText = "", LvMsg = "";
        public double BarPct;
        public bool BarAnimate;
        public string MainLabel = "", MainSub = "", MainClass = "";

        readonly List<Timer> _timers = new List<Timer>();
        double _now;
        int _seq;

        sealed class Timer
        {
            public double At;
            public int Seq;
            public Action Fn;
        }

        void D(params string[] e)
        {
            if (Dom != null) Dom(e);
        }

        static string Fmt(double v)
        {
            return GameRules.FmtNum(v);
        }

        static string N(double v)
        {
            return JsNum.ToString(v);
        }

        static bool T(double v)
        {
            return v != 0 && !double.IsNaN(v);
        }

        static string Mtxt(double v)
        {
            return JsNum.ToString(JsMath.Round(v * 10) / 10);
        }

        static string FirstLine(StageClearResult ci)
        {
            if (ci == null || !ci.First || ci.Rewards == null) return "";
            var parts = new List<string>();
            if (T(ci.Rewards.Gold)) parts.Add("골드 " + Fmt(ci.Rewards.Gold));
            if (T(ci.Rewards.Box)) parts.Add("상자 " + N(ci.Rewards.Box));
            if (T(ci.Rewards.Ticket)) parts.Add("뽑기권 " + N(ci.Rewards.Ticket));
            return parts.Count > 0 ? "<b>첫 클리어</b> " + string.Join(" · ", parts) + " <span class=\"tag-first\">처음</span>" : "";
        }

        static string ChainFirstLine(DungeonSession.ChainInfo chain)
        {
            if (chain == null || !T(chain.FirstN)) return "";
            var parts = new List<string>();
            if (T(chain.FirstGold)) parts.Add("골드 " + Fmt(chain.FirstGold));
            if (T(chain.FirstBox)) parts.Add("상자 " + Fmt(chain.FirstBox));
            if (T(chain.FirstTicket)) parts.Add("뽑기권 " + Fmt(chain.FirstTicket));
            return parts.Count > 0 ? "<b>첫 클리어 " + N(chain.FirstN) + "곳</b> " + string.Join(" · ", parts) : "";
        }

        void Later(double ms, Action fn)
        {
            _timers.Add(new Timer { At = _now + ms, Seq = _seq++, Fn = fn });
        }

        void Bar(string transition, double pct, string width)
        {
            D("style", "resLvBar", "transition", transition);
            D("style", "resLvBar", "width", width);
            BarAnimate = transition != "none";
            BarPct = pct;
        }

        /// <summary>
        /// 정산을 연다 (HTML toResult의 판을 치운 뒤). 보여 줄 것이 없으면 false (HTML은 로비로 간다).
        /// lastRun·chain은 방금 끝난 던전과 연속 진행 (없으면 null). 첫 클리어 줄을 보였으면 그것에 적어 둔다.
        /// </summary>
        public bool Open(RulesDb db, SaveState save, Before b, DungeonSession.LastRunInfo lastRun, DungeonSession.ChainInfo chain)
        {
            Balls = b.Ball - save.Cur.Ball;
            Left = save.Cur.Ball;
            Gold = save.Cur.Gold - b.Gold;
            Exp = save.Cur.Exp - b.Exp;
            Box = save.Cur.Box - b.Box;
            Ticket = save.Cur.Ticket - b.Ticket;
            Lv0 = b.Lv;
            Lv1 = GameRules.LevelInfo(db, save.Cur.Exp);
            Up = Lv1.Level - Lv0.Level;
            // 첫 클리어 보상: 던전 종료의 알림에서 못 봤으면 여기서. 연속 진행이었으면 그동안 받은 것의 합을 한 번 더 (구슬_보관_화면 6장)
            bool multi = chain != null && chain.Runs > 1 && !chain.SettleShown;
            First = multi ? ChainFirstLine(chain) : (lastRun != null && !lastRun.FirstShown ? FirstLine(lastRun.Clear) : "");
            if (multi) chain.SettleShown = true;
            if (First.Length > 0 && lastRun != null) lastRun.FirstShown = true;
            if (!T(Gold) && !T(Exp) && !T(Box) && !T(Ticket) && First.Length == 0 && Up <= 0) return false;
            Line = "쏜 구슬 " + Fmt(Balls) + "개 · 구슬 1개의 값 ×" + Mtxt(GameRules.BallMult(db, save));
            D("text", "resLine", Line);
            string tiles = "";
            string[] names = { "골드", "경험치", "상자", "뽑기권" }, icos = { "gold", "exp", "box", "ticket" };
            double[] vals = { Gold, Exp, Box, Ticket };
            for (int i = 0; i < 4; i++) tiles += "<div class=\"tile\"><dt>" + DungeonSession.Ico(icos[i]) + " " + names[i] + "</dt><dd>+" + Fmt(vals[i]) + "</dd></div>";
            tiles += "<div class=\"tile wide\"><dt>" + DungeonSession.Ico("ball") + " 남은 구슬</dt><dd>" + Fmt(Left) + "</dd></div>";
            D("html", "resTiles", tiles);
            // 이번에 받은 상자의 종류마다의 수와 "상자 열기" (05 X-8, X-10). 처음 받았을 때는 눈에 띄게
            Kinds.Clear();
            foreach (string bx in RulesDb.BoxIds)
            {
                double before;
                if (!b.Boxes.TryGetValue(bx, out before)) before = 0;
                double n = JsMath.Max(0, Or0(save.Inv.Boxes.Get(bx, 0)) - Or0(before));
                if (n > 0) Kinds.Add(new KeyValuePair<string, double>(bx, n));
            }
            string kindsHtml = "";
            foreach (KeyValuePair<string, double> k in Kinds) kindsHtml += "<span>" + DungeonSession.Ico(k.Key) + " " + PartOf(k.Key) + " " + Fmt(k.Value) + "</span>";
            D("html", "resBoxes", kindsHtml);
            D("hidden", "resBoxes", Kinds.Count == 0 ? "1" : "0");
            FirstBox = Kinds.Count > 0 && !T(save.Flag.Get("box_first", 0));
            ShowOpen = !(save.Cur.Box <= 0);
            D("hidden", "resOpen", ShowOpen ? "0" : "1");
            if (FirstBox) D("cls", "resOpen", "glow", "1");
            D("text", "resOpen", "상자 열기 (" + Fmt(save.Cur.Box) + ")");
            if (FirstBox) save.Flag["box_first"] = 1;
            D("hidden", "resFirst", First.Length == 0 ? "1" : "0");
            D("html", "resFirst", First);
            // 계정 레벨: 레벨이 올랐다는 알림은 정산 화면에서 한 번에. 오른 능력치를 한 줄로 (07 L-7)
            double gain = (Lv1.StatMult / Lv0.StatMult - 1) * 100;
            GainTxt = "모든 캐릭터 체력과 공격 +" + N(gain >= 10 ? JsMath.Round(gain) : JsMath.Round(gain * 100) / 100) + "%";
            Bar("none", Lv0.Ratio * 100, JsNum.ToFixed(Lv0.Ratio * 100, 1) + "%");
            LvText = N(Lv0.Level);
            D("text", "resLv", LvText);
            LvMsg = "경험치 +" + Fmt(Exp);
            D("text", "resLvMsg", LvMsg);
            Action settle = () =>
            {
                LvText = N(Lv1.Level);
                D("text", "resLv", LvText);
                LvMsg = Up > 0 ? (Up > 1 ? N(Up) + "레벨 올랐습니다 · " : "레벨이 올랐습니다 · ") + GainTxt : Fmt(Lv1.Cur) + " / " + Fmt(Lv1.Need);
                D("text", "resLvMsg", LvMsg);
                Bar(Up > 0 ? "none" : "", Lv1.Ratio * 100, JsNum.ToFixed(Lv1.Ratio * 100, 1) + "%");
            };
            if (Exp <= 0) settle();
            else if (Up > 0)
            {
                Later(16, () => { D("style", "resLvBar", "transition", ""); D("style", "resLvBar", "width", "100%"); BarAnimate = true; BarPct = 100; });
                Later(650, settle);
            }
            else Later(16, () => Later(16, settle));
            // 같은 스테이지를 깨지 못한 판이 이어지면 길을 보여 준다. 실패라고 쓰지 않는다 (화면_지도 6.1)
            double hint = T(db.RunCfg.HintFailCnt) ? db.RunCfg.HintFailCnt : 2;
            Stuck = Or0(save.Stage.FailCnt) >= hint;
            D("hidden", "resHint", Stuck ? "0" : "1");
            ShowGacha = Stuck || !(save.Cur.Ticket < 1);
            D("hidden", "resGacha", ShowGacha ? "0" : "1");
            D("text", "resGacha", "뽑기 (" + Fmt(save.Cur.Ticket) + "장)");
            D("phase", "result");
            RenderMain(db, save);
            return true;
        }

        static double Or0(double v)
        {
            return double.IsNaN(v) ? 0 : v;
        }

        string PartOf(string box)
        {
            string part = box.Substring(4), name;
            return PartName != null && PartName.TryGetValue(part, out name) ? name : part;
        }

        /// <summary>HTML renderMain의 정산 갈래: 큰 버튼 "다음 출격"과 다음 스테이지, 왼쪽 버튼 "돌아가기 · 로비".</summary>
        void RenderMain(RulesDb db, SaveState save)
        {
            bool auto = T(save.Set.AutoAdvance), done = GameRules.AllCleared(db, save);
            string nextLabel = GameRules.StageLabel(db, GameRules.NextStageId(db, save));
            string label = "다음 출격", sub = done ? "모두 깸" : nextLabel + (auto ? " ▶▶" : ""), cls = "";
            if (done) cls = "wait";
            else if (auto) cls = "auto";
            MainLabel = label;
            MainSub = sub;
            MainClass = cls;
            D("text", "fireLabel", label);
            D("text", "fireSub", sub);
            D("class", "fire", "fire" + (cls.Length > 0 ? " " + cls : "") + (label.Length > 3 ? " long" : ""));
            D("text", "sideSmall", "돌아가기");
            D("text", "sideTxt", "로비");
            D("attr", "sideBtn", "aria-label", "로비로");
        }

        /// <summary>
        /// 정산에서 상자를 연 뒤 (HTML openBox의 <c>then</c>: <c>phase === 'result'</c>이면 <c>resOpen</c>의 hidden과 글을 다시 쓴다, U4-f6).
        /// 처음 받은 상자의 반짝임(glow)은 그대로 둔다.
        /// </summary>
        public void BoxOpened(SaveState save)
        {
            ShowOpen = !(save.Cur.Box <= 0);
            D("hidden", "resOpen", ShowOpen ? "0" : "1");
            D("text", "resOpen", OpenText(save));
        }

        /// <summary>"상자 열기 (n)".</summary>
        public static string OpenText(SaveState save)
        {
            return "상자 열기 (" + Fmt(save.Cur.Box) + ")";
        }

        /// <summary>지난 때 (밀리초, 연 때부터). 때가 된 막대의 움직임을 차례로 부른다.</summary>
        public void Advance(double ms)
        {
            while (true)
            {
                Timer next = null;
                foreach (Timer t in _timers)
                    if (t.At <= ms && (next == null || t.At < next.At || (t.At == next.At && t.Seq < next.Seq))) next = t;
                if (next == null) break;
                _timers.Remove(next);
                _now = next.At;
                next.Fn();
            }
            _now = Math.Max(_now, ms);
        }

        public bool Pending
        {
            get { return _timers.Count > 0; }
        }
    }

}
