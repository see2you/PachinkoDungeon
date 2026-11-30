using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>팝업의 버튼 하나 (HTML <c>openPop</c>의 buttons).</summary>
    public sealed class PopButton
    {
        public string Label;
        public bool Main;
        public bool Disabled;
        public Action Fn;
    }

    /// <summary>던전 화면의 캐릭터와 적의 자리 (판 좌표). HTML <c>heroX</c>, <c>heroTopY</c>, <c>mobXs</c>, <c>mobTopY</c>: 피해 글자와 날아가는 구슬의 자리.</summary>
    public interface IDungeonGeometry
    {
        double HeroX(int i);
        double HeroTopY(int i);
        double MobX(DungeonRun run, int idx);
        double MobTopY(MobUnit m);
    }

    /// <summary>
    /// 던전 한 판과 그 앞뒤 (HTML game.js의 <c>sortie</c>, <c>startRun</c>과 hooks, <c>creditBalls</c>, <c>openDungeonEnd</c>, 연속 진행의 <c>tryAutoNote</c>·<c>endAutoNote</c>,
    /// <c>setAuto</c>, <c>openPause</c>, <c>frame()</c>의 던전 갈래). 규칙은 <see cref="DungeonRun"/>과 <see cref="GameRules"/>(stageClear, stageFail, ballGain)가 맡고,
    /// 이것은 HTML과 같은 차례로 부르고 저장을 쓸 때를 알린다. 화면(DungeonScreen)은 이것이 정한 것을 그린다 (그리는 것은 DungeonSession.Draw.cs).
    /// 확인: Tests/Golden/u4d_dungeon.json (game.js의 같은 함수를 node로 돌린 것).
    /// 지속 콘텐츠(미션과 업적의 수, 반복 던전·탑의 판)는 <see cref="Content"/>가 있을 때 (U5-c2, DungeonSession.Content.cs). 없으면 HTML의 bump가 false인 것과 같다.
    /// </summary>
    public sealed partial class DungeonSession
    {
        // HTML의 색 (index.html :root, getComputedStyle로 읽는 COL)
        public const string Ink = "#0b1024", Cave = "#121a3a", Cave2 = "#22306a", Stone = "#e6c272", Shade = "#b88a3a", Torch = "#e6c272",
            Ember = "#ff5b45", Aqua = "#59e3d0", Rose = "#ff6fb5", Cream = "#f6ecd6", Dim = "#9aa6cf";
        /// <summary>글꼴: 본문(Noto Sans KR)과 제목(Black Han Sans). 화면이 이 이름을 글꼴로 바꾼다.</summary>
        public const string FontBody = "body", FontDisp = "disp";
        public const double DW = 432, DH = 674, Floor = 468;
        public const double CounterX = 49, CounterY = 122, BadgeX = 357, BadgeY = 122;

        public sealed class LastRunInfo
        {
            public string Stage;
            public double StageId;
            public List<string> Deck;
            public bool Credited;
            public double Earned;
            public StageClearResult Clear;
            public string Ended;
            public bool Popped;
            public double Rooms;
            public double Cleared;
            public double DoneSec;
            public bool FirstShown;
            public string BossName;          // 멈춘 방의 보스 (없으면 null)
            public double BossLeft;
            public ContentRunReq Content;    // 반복 던전·탑의 판 (HTML lastRun.content, 본 진행이면 null)
            public JsDict<double> RdGot;     // 이겨서 받은 것 (HTML lastRun.rdGot)
            public List<double> Cutins;      // 끝날 때 캐릭터마다 쓴 컷인 수 (HTML lastRun.cutins: 탑의 다음 층에 넘긴다)
        }

        public sealed class ChainInfo
        {
            public double Runs;
            public readonly List<string> Cleared = new List<string>();
            public double Balls;
            public double FirstGold, FirstBox, FirstTicket;
            public double FirstN;
            public string Stop = "";
            public bool SettleShown;
        }

        public sealed class AutoNoteInfo
        {
            public double Left;
            public double Next;
        }

        public sealed class Popup
        {
            public double X, Y, Size, T0;
            public string Text, Color;
        }

        public sealed class Fly
        {
            public double X0, Y0, T0, Dur;
        }

        public sealed class Banner
        {
            public double T0;
            public string Title, Sub, Color;
        }

        public sealed class Merge
        {
            public double T0, A, B;
        }

        /// <summary>HTML <c>fxD</c>: 화면의 연출 상태.</summary>
        public sealed class FxState
        {
            public List<Popup> Popups = new List<Popup>();
            public List<Fly> Flies = new List<Fly>();
            public Banner Banner;
            public Merge Merge;
            public double ShakeUntil, BumpAt = -9, LastSeg = -1, Shown;
        }

        readonly RulesDb _db;
        readonly DungeonCfg _dcfg;
        readonly ViewCfg _view;
        readonly SaveState _save;
        readonly IRandom _rand, _fxRand;
        /// <summary>HTML <c>fxHeroes</c> (이펙트가 아는 캐릭터의 자리. 장면을 그릴 때만), <c>fightWas</c>.</summary>
        List<FxHero> _fxHeroes;
        bool _fightWas;

        /// <summary>이펙트를 부르는가 (장면을 그리고 <see cref="Effects"/>가 있을 때. HTML은 늘 부른다).</summary>
        bool FxOn
        {
            get { return SceneArt && Effects != null && _fxHeroes != null; }
        }
        readonly IDungeonGeometry _geo;
        readonly Func<string, double> _lead;
        double _now;                       // performance.now() (ms)
        double _lastFrame, _lastBlipAt;

        /// <summary>바닥이 흐르는 빠르기 (판 좌표 / 전투 초, HTML <c>WALK_PX</c>). 타일 판을 그릴 때 쓴다.</summary>
        public double WalkPx = 110;

        public string Phase = "lobby";
        public DungeonRun Run;
        public StageDef StageNow;
        public double StageNowId = double.NaN;
        public StageClearResult ClearInfo;
        public LastRunInfo LastRun;
        public ChainInfo Chain;
        public AutoNoteInfo AutoNote;
        public bool PopOpen;
        public double RunExtra, WallScroll;
        public readonly FxState Fx = new FxState();
        /// <summary>던전 화면의 그리기 (매 프레임 <see cref="Frame"/>이 채운다).</summary>
        public readonly CanvasRec Canvas = new CanvasRec();

        /// <summary>연속 진행 알림의 글 (HTML <c>#autoNoteA</c>, <c>#autoNoteB</c>)과 보이는가.</summary>
        public string AutoNoteA = "", AutoNoteB = "";
        public bool AutoNoteShown;

        /// <summary>팝업이 떴다 (제목, 몸의 HTML, 버튼). 버튼을 누르면 <see cref="Press"/>.</summary>
        public event Action<string, string, List<PopButton>> PopOpened;
        public List<PopButton> PopButtons;
        public string PopTitle, PopHtml;
        /// <summary>한 줄 알림 (HTML <c>toast</c>).</summary>
        public event Action<string> Toast;
        /// <summary>다른 화면으로 (lobby, pinball, 덱을 키워 보자: gacha, chars, inv). 던전으로 다시 들어가면 dungeon.</summary>
        public event Action<string> PhaseChanged;
        /// <summary>저장을 바로 쓸 때 (HTML <c>flushSave()</c>).</summary>
        public event Action Flush;
        /// <summary>화면의 hooks (그림의 연출: CombatStage). 규칙의 일을 받는 차례는 HTML의 hooks 다음이다.</summary>
        public DungeonHooks Presentation;
        /// <summary>새 판이 시작됐다 (HTML <c>createRun</c> 뒤).</summary>
        public event Action<DungeonRun> RunStarted;
        /// <summary>시험용 덱 (에디터의 PD/Test 메뉴): 있으면 <c>partyOf</c> 대신 쓴다. 게임에서는 null.</summary>
        public Func<List<PartyMemberDef>> PartyOverride;
        /// <summary>HTML이 화면의 요소에 하는 일 (확인용): ("text", "autoNoteA", 글), ("hidden", "autoNote", 0 또는 1).</summary>
        public Action<string, string, object> Dom;

        /// <param name="rand">규칙의 난수 (HTML <c>Math.random</c>: 던전과 첫 클리어 상자).</param>
        /// <param name="fxRand">화면만 쓰는 난수 (소리의 높이, 날아가는 구슬).</param>
        /// <param name="geo">캐릭터와 적의 자리 (U4-d의 기준 결과가 쓰는 가짜). null이면 HTML의 자리(<see cref="HeroX"/> 등). <see cref="Art"/>가 있으면 늘 HTML의 자리.</param>
        /// <param name="lead">캐릭터마다 공격 동작을 미리 시작하는 시간 (HTML <c>atkSpec(id).lead</c>. 유니티는 그림의 맞는 때).</param>
        public DungeonSession(RulesDb db, DungeonCfg dcfg, ViewCfg view, SaveState save, IRandom rand, IRandom fxRand, IDungeonGeometry geo, Func<string, double> lead)
        {
            _db = db;
            _dcfg = dcfg;
            _view = view;
            _save = save;
            _rand = rand;
            _fxRand = fxRand;
            _geo = geo;
            _lead = lead;
        }

        public SaveState Save
        {
            get { return _save; }
        }

        /// <summary>HTML <c>dnow()</c>: 판의 시계 + 끝난 뒤 흐른 때.</summary>
        public double DNow()
        {
            return Run != null ? Run.T + RunExtra : 0;
        }

        /// <summary>HTML <c>mtxt(v)</c> = <c>String(Math.round(v * 10) / 10)</c>.</summary>
        public static string Mtxt(double v)
        {
            return JsNum.ToString(JsMath.Round(v * 10) / 10);
        }

        /// <summary>HTML <c>fmt(v)</c> = <c>Math.round(v).toLocaleString('ko-KR')</c>.</summary>
        public static string Fmt(double v)
        {
            return GameRules.LocaleInt(JsMath.Round(v));
        }

        static string FmtS(double v)
        {
            return GameRules.FmtNum(v);
        }

        static string N(double v)
        {
            return JsNum.ToString(v);
        }

        // ───── 출격과 한 판 ─────

        /// <summary>HTML <c>sortie()</c>: 늘 다음에 깰 스테이지로. 모두 깼거나 안 열렸으면 알리고 그친다.</summary>
        public void Sortie()
        {
            SortieResult c = GameRules.SortieCheck(_db, _save);
            if (!c.Ok)
            {
                Toast?.Invoke(c.Reason == "all_clear" ? "모든 스테이지를 깼습니다." : "다음 스테이지가 아직 열리지 않았습니다.");
                return;
            }
            if (_save.Deck.Count == 0) GameRules.DeckAuto(_db, _save);
            Chain = new ChainInfo();
            StartRun();
        }

        /// <summary>HTML <c>startRun(cx)</c>. cx: 반복 던전·탑의 판 (본 진행이면 null).</summary>
        void StartRun(ContentRunReq cx = null)
        {
            if (Chain == null) Chain = new ChainInfo();
            Chain.Runs++;
            Fx.Popups = new List<Popup>();
            Fx.Flies = new List<Fly>();
            Fx.Banner = null;
            Fx.Merge = null;
            Fx.ShakeUntil = 0;
            Fx.BumpAt = -9;
            Fx.LastSeg = -1;
            Fx.Shown = 0;
            RunExtra = 0;
            WallScroll = 0;
            if (cx != null)
            {
                StageNowId = double.NaN;                      // HTML stageNow.id는 글 (rd_…, tower_…). 반복 던전·탑의 끝은 쓰지 않는다
                StageNow = cx.Tower ? GameRules.TowerStage(_db, cx.Floor) : GameRules.ContentStage(_db, cx.Dungeon, cx.Tier);   // 10 RD-7
            }
            else
            {
                StageNowId = GameRules.NextStageId(_db, _save);
                StageNow = GameRules.StageDef(_db, StageNowId);
            }
            ClearInfo = null;
            ResolveMobArt(StageNow);
            _walk.Clear();
            Effects?.Reset();
            List<PartyMemberDef> party = PartyOverride != null ? PartyOverride() : GameRules.PartyOf(_db, _save);
            foreach (PartyMemberDef p in party) p.Lead = _lead(p.Id);
            if (SceneArt && Effects != null)
            {
                // HTML fxHeroes = party.map((p, i) => ({ i, x: heroX(i), fy: heroY(i) − FLOOR, grade: p.grade })); Fx.reset(); Fx.sync(fxHeroes, [])
                _fxHeroes = new List<FxHero>();
                for (int i = 0; i < party.Count; i++) _fxHeroes.Add(new FxHero { I = i, X = HeroX(i), Fy = HeroY(i) - Floor, Grade = party[i].Grade });
                Effects.Rand = _fxRand;
                Effects.Sync(_fxHeroes, new List<FxEnemy>());
            }
            else _fxHeroes = null;
            LastRun = new LastRunInfo
            {
                Stage = StageNow.Label, StageId = StageNowId, Deck = new List<string>(_save.Deck), Credited = false, Earned = 0, Clear = null, Ended = null,
                Popped = false, Rooms = StageNow.Rooms.Count, Cleared = 0, Content = cx,
            };
            Run = DungeonRun.Create(_dcfg, party, StageNow, _rand, new Hooks(this));
            SetPhase("dungeon");
            AutoHidden = false;                              // HTML setPhase('dungeon'): 토글이 보인다
            if (cx != null) ContentRunStarted(cx);           // 연속 진행 토글을 감추고, 탑을 이어 오르면 컷인 수를 넘긴다
            RunStarted?.Invoke(Run);
        }

        void SetPhase(string p)
        {
            Phase = p;
            if (p != "dungeon" && AutoNote != null) AutoNote = null;
            PhaseChanged?.Invoke(p);
        }

        void ToLobby()
        {
            Run = null;
            SetPhase("lobby");
        }

        void GoPinball()
        {
            if (_save.Cur.Ball <= 0)
            {
                Toast?.Invoke("던전에서 구슬을 벌어 오자");
                return;
            }
            Run = null;
            SetPhase("pinball");
        }

        void FlushSave()
        {
            Flush?.Invoke();
        }

        /// <summary>HTML <c>creditBalls(n)</c>: 던전에서 번 구슬을 가진 구슬에 더한다. 한 판에 한 번.</summary>
        void CreditBalls(double n)
        {
            if (LastRun == null || LastRun.Credited) return;
            LastRun.Credited = true;
            LastRun.Earned = GameRules.BallGain(_db, _save, n, StageNow.RewardMult);
            if (Chain != null) Chain.Balls += LastRun.Earned;
        }

        /// <summary>HTML <c>pop(x, y, text, color, size)</c>: 피해와 획득 글자.</summary>
        void Pop(double x, double y, string text, string color, double size)
        {
            Fx.Popups.Add(new Popup { X = x, Y = y, Text = text, Color = color, Size = size != 0 && !double.IsNaN(size) ? size : 14, T0 = DNow() });
            if (Fx.Popups.Count > 28) Fx.Popups.RemoveAt(0);
        }

        void CheckMerge()
        {
            if (Run.Slot.On && Run.RoomMult > 0) Fx.Merge = new Merge { T0 = DNow(), A = Run.Slot.Mult, B = Run.RoomMult };
        }

        // ───── 프레임 ─────

        /// <summary>
        /// HTML <c>frame(now)</c>의 던전 갈래와 그리기: 흐른 때(0.05초까지) × 배속을 1/60초씩 판에 준다 (팝업이 떠 있으면 멈춘다).
        /// 끝났으면 연속 진행의 알림 또는 1.1초 뒤 종료의 알림. 그리고 <see cref="Canvas"/>에 그린다.
        /// </summary>
        public void Frame(double nowMs)
        {
            _now = nowMs;
            double raw = (nowMs - _lastFrame) / 1000;
            double el = JsMath.Min(0.05, double.IsNaN(raw) || raw == 0 ? 0 : raw);
            _lastFrame = nowMs;
            if (Phase != "dungeon" || Run == null) return;
            if (!PopOpen)
            {
                double speed = _save.Set.Speed;
                double left = el * speed;
                double bt0 = Run.Bt;
                while (left > 1e-6)
                {
                    double d = JsMath.Min(1.0 / 60, left);
                    left -= d;
                    if (Run.Phase == DungeonPhase.Done) RunExtra += d;
                    else
                    {
                        if (Run.Phase == DungeonPhase.Walk && !Run.Slot.Spinning) WallScroll += d * WalkPx;
                        Run.Step(d, d / speed);
                    }
                }
                if (_fightWas && Run.Phase != DungeonPhase.Fight) Effects?.ReleaseBattle();   // 전투가 끝난 뒤 전투 시계의 이펙트가 멈춰 남지 않게
                _fightWas = Run.Phase == DungeonPhase.Fight;
                Effects?.Tick(el, Run.Bt, Run.Bt - bt0);
                if (Run.Phase == DungeonPhase.Done && LastRun != null && !LastRun.Popped)
                {
                    if (AutoNote != null)
                    {
                        AutoNote.Left -= el;
                        if (AutoNote.Left <= 0) EndAutoNote();
                    }
                    else if (!TryAutoNote())
                    {
                        LastRun.DoneSec = LastRun.DoneSec + el;
                        if (LastRun.DoneSec > 1.1) OpenDungeonEnd();
                    }
                }
            }
            Canvas.Clear();
            Draw();
        }

        /// <summary>팝업의 버튼을 눌렀다 (HTML: closePop() 뒤 b.fn()).</summary>
        public void Press(PopButton b)
        {
            if (b == null || b.Disabled || !PopOpen) return;
            ClosePop();
            b.Fn?.Invoke();
        }

        /// <summary>HTML <c>closePop()</c>.</summary>
        public void ClosePop()
        {
            PopOpen = false;
            PopButtons = null;
        }

        void OpenPop(string title, string html, List<PopButton> btns)
        {
            PopOpen = true;
            PopTitle = title;
            PopHtml = html;
            PopButtons = btns;
            PopOpened?.Invoke(title, html, btns);
        }

        // ───── 연속 진행 ─────

        /// <summary>HTML <c>tryAutoNote()</c>: 연속 진행이 켜져 있고 깼으면 다음 스테이지를 잠깐 알린다.</summary>
        bool TryAutoNote()
        {
            if (AutoNote != null || LastRun == null || LastRun.Popped || LastRun.Content != null || LastRun.Ended != "clear" || !Truthy(_save.Set.AutoAdvance)) return false;
            SortieResult nx = GameRules.AutoNext(_db, _save);
            if (!nx.Ok)
            {
                Chain.Stop = nx.Reason;
                return false;
            }
            AutoNote = new AutoNoteInfo { Left = _view.AutoNoticeSec, Next = nx.Id };
            AutoNoteA = LastRun.Stage + " 클리어";
            Dom?.Invoke("text", "autoNoteA", AutoNoteA);
            AutoNoteB = "다음 " + GameRules.StageLabel(_db, nx.Id);
            Dom?.Invoke("text", "autoNoteB", AutoNoteB);
            AutoNoteShown = true;
            Dom?.Invoke("hidden", "autoNote", 0.0);
            return true;
        }

        /// <summary>HTML <c>endAutoNote()</c>: 알림이 끝나는 순간의 토글을 따른다.</summary>
        void EndAutoNote()
        {
            if (AutoNote == null) return;
            AutoNote = null;
            AutoNoteShown = false;
            Dom?.Invoke("hidden", "autoNote", 1.0);
            if (Truthy(_save.Set.AutoAdvance) && GameRules.AutoNext(_db, _save).Ok)
            {
                LastRun.Popped = true;
                StartRun();
            }
            else
            {
                Chain.Stop = "off";
                OpenDungeonEnd();
            }
        }

        /// <summary>연속 진행 알림을 눌렀다 (HTML: <c>if (autoNote) autoNote.left = 0</c>).</summary>
        public void TapAutoNote()
        {
            if (AutoNote != null) AutoNote.Left = 0;
        }

        /// <summary>HTML <c>setAuto(on)</c>: 연속 진행 토글. 바로 저장한다.</summary>
        public void SetAuto(bool on)
        {
            _save.Set.AutoAdvance = on ? 1 : 0;
            FlushSave();
            Toast?.Invoke(on ? "연속 진행을 켰습니다. 클리어하면 다음 스테이지로 이어 갑니다."
                : (Phase == "dungeon" && Run != null && Run.Phase != DungeonPhase.Done ? "연속 진행을 껐습니다. 이 던전까지만 합니다." : "연속 진행을 껐습니다."));
        }

        /// <summary>연속 진행 토글을 눌렀다 (HTML: <c>if (popOpen) return; setAuto(!save.set.auto_advance)</c>).</summary>
        public void ToggleAuto()
        {
            if (PopOpen) return;
            SetAuto(!Truthy(_save.Set.AutoAdvance));
        }

        static bool Truthy(double v)
        {
            return v != 0 && !double.IsNaN(v);
        }

        // ───── 일시 정지 ─────

        /// <summary>HTML <c>openPause()</c>: 일시 정지와 던전 끝내기 (끝내면 그때까지 모은 구슬을 가져간다).</summary>
        public void OpenPause()
        {
            if (Phase != "dungeon" || Run == null || Run.Phase == DungeonPhase.Done || PopOpen) return;
            bool canQuit = Run.Roulette == null;
            string html = "<p class=\"popline\">" + StageNow.Label + " · " + N(Math.Max(0, Run.Room) + 1) + "번 방 · 모은 구슬 " + FmtS(Run.Balls) + "개</p>" +
                (canQuit ? "<p class=\"popnote\">던전을 끝내면 지금까지 모은 구슬을 가지고 나갑니다.</p>" : "");
            var btns = new List<PopButton>();
            if (canQuit) btns.Add(new PopButton { Label = "던전 끝내기", Fn = delegate { Run.Quit(); } });
            btns.Add(new PopButton { Label = "계속", Main = true });
            OpenPop("일시 정지", html, btns);
        }

        // ───── 던전 종료의 알림 ─────

        static string FirstLine(StageClearResult ci)
        {
            if (ci == null || !ci.First) return "";
            var parts = new List<string>();
            if (Truthy(ci.Rewards.Gold)) parts.Add("골드 " + FmtS(ci.Rewards.Gold));
            if (Truthy(ci.Rewards.Box)) parts.Add("상자 " + N(ci.Rewards.Box));
            if (Truthy(ci.Rewards.Ticket)) parts.Add("뽑기권 " + N(ci.Rewards.Ticket));
            return parts.Count > 0 ? "<b>첫 클리어</b> " + string.Join(" · ", parts) + " <span class=\"tag-first\">처음</span>" : "";
        }

        string ChainFirstLine()
        {
            if (Chain == null || !Truthy(Chain.FirstN)) return "";
            var parts = new List<string>();
            if (Truthy(Chain.FirstGold)) parts.Add("골드 " + FmtS(Chain.FirstGold));
            if (Truthy(Chain.FirstBox)) parts.Add("상자 " + FmtS(Chain.FirstBox));
            if (Truthy(Chain.FirstTicket)) parts.Add("뽑기권 " + FmtS(Chain.FirstTicket));
            return parts.Count > 0 ? "<b>첫 클리어 " + N(Chain.FirstN) + "곳</b> " + string.Join(" · ", parts) : "";
        }

        /// <summary>쓰는 아이콘의 자리 (HTML <c>icoHtml(kind)</c>의 캔버스). 화면이 그림으로 바꾼다.</summary>
        public static string Ico(string kind)
        {
            return "{ico:" + kind + "}";
        }

        /// <summary>
        /// HTML <c>openDungeonEnd()</c> (pop_dungeon_end): 번 구슬과 가진 구슬, ① 깬 것 또는 멈춘 곳, 첫 클리어 보상, ④ 권장과 내 덱의 전투력, 멈춘 까닭,
        /// 두 판 이어서 못 깨면 "덱을 키워 보자". 버튼은 연속 진행이 아니면 [로비] [다음 단계] [핀볼], 연속 진행이면 [로비로] [핀볼로].
        /// </summary>
        void OpenDungeonEnd()
        {
            if (LastRun == null || LastRun.Popped) return;
            LastRun.Popped = true;
            if (LastRun.Content != null)
            {
                if (LastRun.Content.Tower) OpenTowerEnd();
                else OpenRdEnd();
                return;
            }
            bool multi = Chain != null && Chain.Runs > 1;
            double have = _save.Cur.Ball;
            int n = Chain != null ? Chain.Cleared.Count : 0;
            string first = multi ? ChainFirstLine() : FirstLine(LastRun.Clear);
            if (first.Length > 0) LastRun.FirstShown = true;
            string range = n > 1 ? Chain.Cleared[0] + " ~ " + Chain.Cleared[n - 1] + " · " + n + "개" : n == 1 ? Chain.Cleared[0] + " · 1개" : "";
            string stop = Chain != null && Chain.Stop == "all_clear" ? "모든 스테이지를 깼습니다." : Chain != null && Chain.Stop == "cap" ? "구슬이 가득 찼습니다."
                : GameRules.AllCleared(_db, _save) ? "모든 스테이지를 깼습니다." : "";
            bool cleared = LastRun.Ended == "clear";
            StageClearResult ci = LastRun.Clear;
            bool unlocked = ci != null && ci.HasUnlocked && Truthy(ci.Unlocked);
            string line1 = cleared
                ? "<p class=\"endline\"><b>" + LastRun.Stage + " 클리어</b>" + (unlocked ? "<span class=\"sky\">다음 " + GameRules.StageLabel(_db, ci.Unlocked) + " 열림</span>" : "") + "</p>"
                : "<p class=\"endline\"><b>" + LastRun.Stage + " · " + (LastRun.BossName != null ? "보스 방에서 멈춤" : N(LastRun.Cleared + 1) + "번째 방에서 멈춤") + "</b>" +
                  (LastRun.BossName != null ? "<span>" + LastRun.BossName + " 체력 " + N(Math.Max(1, JsMath.Round(LastRun.BossLeft * 100))) + "% 남음</span>" : "") + "</p>";
            StageDef st = GameRules.StageDef(_db, LastRun.StageId);
            double myCp = GameRules.DeckCp(_db, _save, LastRun.Deck);
            bool hasRec = Truthy(st.RecCp);
            CpBandRow band = hasRec ? GameRules.CpBand(_db, myCp, st.RecCp) : null;
            string line4 = hasRec ? "<p class=\"endcp\"><span>권장 <b>" + FmtS(st.RecCp) + "</b></span><span>내 덱 <b>" + FmtS(myCp) + "</b> <i class=\"band " + band.Id + "\">" + band.Name + "</i></span></p>" : "";
            double hint = Truthy(_db.RunCfg.HintFailCnt) ? _db.RunCfg.HintFailCnt : 2;
            double fail = Truthy(_save.Stage.FailCnt) ? _save.Stage.FailCnt : 0;
            string grow = fail >= hint && LastRun.Ended != "clear"
                ? "<p class=\"growline\"><span>덱을 키워 보자</span> " + (_save.Cur.Ticket >= 1
                    ? "<button type=\"button\" class=\"mini\" data-grow=\"gacha\">뽑기 <i class=\"cnt\">" + FmtS(_save.Cur.Ticket) + "</i></button>"
                    : "<button type=\"button\" class=\"mini\" data-grow=\"chars\">강화</button> <button type=\"button\" class=\"mini\" data-grow=\"inv\">장비</button>") + "</p>"
                : "";
            string html = (multi ? "<p class=\"chainline\"><b>연속 진행</b> " + range + " 클리어</p>" : "") +
                (multi ? "<p class=\"popline\">멈춘 곳 " + LastRun.Stage + " · 방 " + N(LastRun.Cleared) + "/" + N(LastRun.Rooms) + "</p>" : line1) +
                "<div class=\"endballs\"><div><small>" + (multi ? "번 구슬의 합" : "번 구슬") + "</small><b>" + Ico("ball") + " " + FmtS(multi ? Chain.Balls : LastRun.Earned) +
                "</b></div><div><small>가진 구슬</small><b>" + Ico("ball") + " " + FmtS(have) + "</b></div></div>" +
                (first.Length > 0 ? "<p class=\"firstline\">" + first + "</p>" : "") + line4 + (stop.Length > 0 ? "<p class=\"popnote\">" + stop + "</p>" : "") + grow;
            bool manual = !multi && !Truthy(_save.Set.AutoAdvance);
            bool canAdvance = cleared && GameRules.SortieCheck(_db, _save).Ok && GameRules.NextStageId(_db, _save) != LastRun.StageId;
            var btns = new List<PopButton>();
            if (manual)
            {
                btns.Add(new PopButton { Label = "로비", Fn = ToLobby });
                btns.Add(new PopButton { Label = "다음 단계", Main = true, Disabled = !canAdvance, Fn = Sortie });
                btns.Add(new PopButton { Label = "핀볼", Disabled = have <= 0, Fn = GoPinball });
            }
            else if (have > 0)
            {
                btns.Add(new PopButton { Label = "로비로", Fn = ToLobby });
                btns.Add(new PopButton { Label = "핀볼로", Main = true, Fn = GoPinball });
            }
            else btns.Add(new PopButton { Label = "로비로", Main = true, Fn = ToLobby });
            OpenPop("던전 종료", html, btns);
        }

        /// <summary>"덱을 키워 보자"의 버튼 (HTML <c>[data-grow]</c>: closePop(); run = null; setPhase(그 화면)).</summary>
        public void Grow(string phase)
        {
            ClosePop();
            Run = null;
            SetPhase(phase);
        }

        // ───── hooks (HTML startRun의 createRun hooks) ─────

        sealed class Hooks : DungeonHooks
        {
            readonly DungeonSession s;

            public Hooks(DungeonSession session)
            {
                s = session;
            }

            DungeonHooks P
            {
                get { return s.Presentation; }
            }

            public override void OnRoom(int idx, string kind, double mult)
            {
                string sub = kind == "mult" ? "배수 방 ×" + Mtxt(mult) : kind == "elite" ? "정예" : kind == "boss" ? "보스" : "";
                s.Fx.Banner = new Banner { T0 = s.DNow(), Title = N(idx + 1) + "번 방", Sub = sub, Color = kind == "mult" ? Rose : kind == "boss" ? Ember : Cream };
                if (s.FxOn) s.Effects.ClearAttacks();
                if (kind == "mult") s.CheckMerge();
                P?.OnRoom(idx, kind, mult);
            }

            public override void OnWindup(HeroUnit hero)
            {
                if (s.FxOn) s.Effects.Attack(s._fxHeroes[hero.Idx], s.AtkSpecOf(hero.Def.Id), hero.WindB, false);
                P?.OnWindup(hero);
            }

            public override void OnHit(HeroUnit h, DungeonUnit m, double dmg, bool crit, bool bySkill)
            {
                if (crit || bySkill)
                {
                    var mob = (MobUnit)m;
                    s.Pop(s.GeoMobX(mob), s.GeoMobTopY(mob) - 12, FmtS(dmg), bySkill ? "#ffe27a" : Torch, bySkill ? 19 : 17);
                }
                if (s._now - s._lastBlipAt > 70)
                {
                    s._lastBlipAt = s._now;
                    if (!crit) s._fxRand.Next();           // 소리의 높이 (380 + Math.random() * 120). 소리는 아직 없다
                }
                P?.OnHit(h, m, dmg, crit, bySkill);
            }

            public override void OnKill(DungeonUnit target, double gain, double baseBalls, double mult)
            {
                s.ContentAch("ach_mon_kill", 1);
                var m = (MobUnit)target;
                double x = s.GeoMobX(m), y = s.GeoMobTopY(m) + 10;
                s.Pop(x, y - 22, "+" + N(gain), mult > 1 ? Torch : Cream, mult > 1 ? 20 : 16);
                double n = JsMath.Min(gain, 8);
                for (int i = 0; i < n; i++)
                {
                    double x0 = x + (s._fxRand.Next() - 0.5) * 16;
                    double dur = 0.45 + s._fxRand.Next() * 0.2;
                    s.Fx.Flies.Add(new Fly { X0 = x0, Y0 = y, T0 = s.DNow() + i * 0.04, Dur = dur });
                }
                if (s.Fx.Flies.Count > 60) s.Fx.Flies.RemoveRange(0, s.Fx.Flies.Count - 60);
                P?.OnKill(target, gain, baseBalls, mult);
            }

            public override void OnHurt(MobUnit mob, HeroUnit h, double dmg, bool heavy)
            {
                if (s.FxOn) s.Effects.EnemyAttack(s._fxHeroes[h.Idx]);
                P?.OnHurt(mob, h, dmg, heavy);
                if (!heavy) return;
                s.Fx.ShakeUntil = s.DNow() + 0.18;
                s.Pop(s.GeoHeroX(h.Idx), s.GeoHeroTopY(h.Idx), "-" + FmtS(dmg), Ember, 17);
            }

            public override void OnFall(HeroUnit h)
            {
                s.Pop(s.GeoHeroX(h.Idx), s.GeoHeroTopY(h.Idx), "쓰러짐", Dim, 14);
                P?.OnFall(h);
            }

            public override void OnHeal(HeroUnit h, DungeonUnit target, double v)
            {
                s.Pop(s.GeoHeroX(target.Idx), s.GeoHeroTopY(target.Idx), "+" + FmtS(v), "#8fe6a8", 14);
                P?.OnHeal(h, target, v);
            }

            public override void OnBuff(HeroUnit h, DungeonUnit target, string kind, double v)
            {
                bool hasDef = target is HeroUnit th ? th.Def != null : ((MobUnit)target).Def != null;   // HTML target.def (적도 def가 있다)
                if (kind == "shield" && hasDef) s.Pop(s.GeoHeroX(target.Idx), s.GeoHeroTopY(target.Idx) + 16, "보호막 " + FmtS(v), "#9fd0ff", 12);
                P?.OnBuff(h, target, kind, v);
            }

            public override void OnSlotSpin(double mult)
            {
                P?.OnSlotSpin(mult);
            }

            public override void OnSlotOn(double mult)
            {
                s.Fx.Banner = new Banner { T0 = s.DNow(), Title = "슬롯 ×" + Mtxt(mult), Sub = N(s._dcfg.SlotSec) + "초 동안", Color = Ember };
                s.CheckMerge();
                P?.OnSlotOn(mult);
            }

            public override void OnSlotOff()
            {
                P?.OnSlotOff();
            }

            public override void OnCutin(HeroUnit hero, SkillDef skill, double sec)
            {
                s.StartCut(hero, skill, sec);
                P?.OnCutin(hero, skill, sec);
            }

            public override void OnCutinEnd(HeroUnit hero, SkillDef skill)
            {
                s.Effects?.EndCut();
                P?.OnCutinEnd(hero, skill);
            }

            public override void OnSkill(HeroUnit hero, SkillDef skill)
            {
                if (s.FxOn && skill.Kind != 2) s.PlaySkill(hero, skill.Kind == 3);       // HTML: 특성(kind 2)은 이펙트가 없다
                P?.OnSkill(hero, skill);
            }

            public override void OnRevive(HeroUnit hero, DungeonUnit target)
            {
                P?.OnRevive(hero, target);
            }

            public override void OnWalk(int room)
            {
                P?.OnWalk(room);
            }

            /// <summary>마지막 방의 마지막 적을 잡은 순간: 클리어를 적고 룰렛의 값까지 들어간 구슬을 더하고 저장한다. 룰렛은 그 뒤에 보여 준다.</summary>
            public override void OnClear(RouletteResult rl)
            {
                if (s.LastRun.Content != null)            // 반복 던전: 이긴 판만 횟수를 쓴다 (RD-4). 탑: 층을 처음 깨면 그 층의 보상 (TW-3)
                {
                    s.ContentWin();
                    P?.OnClear(rl);
                    return;
                }
                s.ClearInfo = GameRules.StageClear(s._db, s._save, s.StageNowId, s._rand);
                s.LastRun.Clear = s.ClearInfo;
                if (rl != null && rl.Mult >= s.RouletteMax()) s.ContentAch("ach_roulette_max", 1);   // 룰렛의 가장 큰 칸
                s.Chain.Cleared.Add(s.StageNow.Label);
                if (s.ClearInfo.First)
                {
                    s.Chain.FirstN++;
                    s.Chain.FirstGold += s.ClearInfo.Rewards.Gold;
                    s.Chain.FirstBox += s.ClearInfo.Rewards.Box;
                    s.Chain.FirstTicket += s.ClearInfo.Rewards.Ticket;
                }
                s.CreditBalls(rl.After);
                s.FlushSave();
                P?.OnClear(rl);
            }

            public override void OnRouletteStart(int idx, double mult)
            {
                P?.OnRouletteStart(idx, mult);
            }

            public override void OnRouletteStop(double mult, double balls)
            {
                P?.OnRouletteStop(mult, balls);
            }

            public override void OnEnd(string kind)
            {
                DungeonRun run = s.Run;
                if (s.LastRun.Content != null)            // 진 판과 끝내기는 횟수를 쓰지 않는다 (RD-4)
                {
                    s.ContentEnd(kind);
                    P?.OnEnd(kind);
                    return;
                }
                if (s.ContentBump("dungeon_run", 1)) s.TouchSave?.Invoke();   // 미션: 본 진행의 던전 한 판 (MS-3 dungeon_run. 클리어, 전멸, 끝내기 모두)
                s.ContentAch("ach_dungeon_run", 1);
                if (kind != "clear")
                {
                    GameRules.StageFail(s._db, s._save);
                    s.CreditBalls(run.Balls);
                    s.FlushSave();
                }
                s.LastRun.Ended = kind;
                s.LastRun.Cleared = run.Cleared;
                // 멈춘 방이 보스 방이면 보스의 남은 체력 (종료와_결과.html 1장 ①)
                int ci = (int)run.Cleared;
                RoomDef rm = ci >= 0 && ci < s.StageNow.Rooms.Count ? s.StageNow.Rooms[ci] : null;
                string bslot = null;
                if (rm != null) foreach (string k in rm.Mobs) if (k == "X" || k == "G") { bslot = k; break; }
                MobUnit boss = null;
                if (bslot != null) foreach (MobUnit m in run.Mobs) if (m.Type == bslot) { boss = m; break; }
                if (kind != "clear" && boss != null)
                {
                    s.LastRun.BossName = s.StageNow.Mobs[bslot].Name;
                    s.LastRun.BossLeft = Math.Max(0, boss.Hp / boss.MaxHp);
                }
                else s.LastRun.BossName = null;
                if (kind != "clear") s.Chain.Stop = kind;
                P?.OnEnd(kind);
            }
        }
    }
}
