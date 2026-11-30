using System.Collections.Generic;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>덱 자리 하나 (HTML <c>drawLobbyStage</c>의 marks와 그리는 차례).</summary>
    public sealed class SeatView
    {
        /// <summary>덱의 자리 번호 (0이 맨 앞 = 1번).</summary>
        public int Index;
        /// <summary>판 위의 자리가 있는가 (<c>TILE.seats[i]</c>).</summary>
        public bool HasSeat;
        /// <summary>타일의 줄과 칸 (<c>TILE.seats[i]</c>).</summary>
        public int Row, Col;
        /// <summary>선 캐릭터 (빈 자리면 null: 타일만 둔다).</summary>
        public string Id;
        public string Name;
        /// <summary>등급 (타일 테두리와 빛).</summary>
        public double Grade = double.NaN;
        /// <summary>등급의 색 (<c>DB.gradeOf[grade].color</c>). 빈 자리면 null.</summary>
        public string GradeColor;
        /// <summary>캐릭터의 고유색 (그림이 없을 때 HTML이 그리는 동그라미, <c>heroCol(id)</c>).</summary>
        public string CharColor;
    }

    /// <summary>
    /// 로비에 보이는 것 (HTML game.js의 <c>renderHud</c>, <c>renderLobby</c>, <c>renderMain</c>의 로비, <c>applyControls</c>, <c>drawLobbyStage</c>의 자리).
    /// 글은 HTML과 한 글자도 같게 만든다 (수는 <see cref="GameRules.FmtNum"/>). 화면(LobbyScreen)은 이것을 그리기만 한다.
    /// 경험치 칸(<see cref="Exp"/>)은 HTML과 같게 만들지만, 11-30 결정("hud 상단에 경험치가 표시되는데 해당 내용 빼")으로 화면에 두지 않는다.
    /// 계정 보너스 줄(<c>acctBonus</c>)은 11-30 결정("계정능력치는 없어")으로 만들지 않는다.
    /// 확인: Tests/Golden/u4b_lobby.json (HTML 빌드를 브라우저로 켜서 읽은 로비의 글).
    /// </summary>
    public sealed class LobbyView
    {
        // 재화 줄 (HUD: fmtS(값), 6글자 이상이면 좁은 글자 'tight')
        public string Gold, Exp, Box, Ticket;
        public bool GoldTight, ExpTight, BoxTight, TicketTight;

        // 계정 레벨
        public string Level;                 // String(lv.level)
        public double LevelRatio;            // lv.ratio
        public string LevelBar;              // (lv.ratio * 100).toFixed(1): 막대의 폭(%)
        public string LevelText;             // fmtS(lv.cur) + ' / ' + fmtS(lv.need)

        // 덱 전투력 줄 (cpLine): 덱 전투력 <b>cp</b> [권장 <b>rec</b> 띠]
        public string Cp;
        public string Rec;                   // 권장이 없으면 null
        public string BandId, BandName;      // 권장이 없으면 null

        // 메뉴의 표시
        public string CharsBadge;            // 새로 얻음 n | 강화 n | ''
        public string GachaBadge;            // 뽑기권 수 | ''
        public bool GachaDot;
        public string InvBadge;              // 상자 n | ''

        // 큰 버튼 (출격)
        public string MainLabel, MainSub;
        public string MainClass;             // '', 'auto', 'wait'
        public bool MainLong;                // label.length > 3
        public string NextLabel;             // 다음에 깰 스테이지 ("1-1")
        public bool AllCleared;

        // 큰 버튼 왼쪽: 핀볼 (가진 구슬)
        public string SideSmall, SideText;
        public bool SideDim;

        // 연속 진행, 소리, 배속, 기록
        public bool AutoOn;
        public string AutoText, AutoMark;
        public string SoundText, SpeedText;
        public bool ShowBench;

        // 덱 무대
        public int DeckMax;
        public List<SeatView> Seats = new List<SeatView>();
        /// <summary>그리는 차례 (뒤 줄부터, 같은 줄이면 큰 번호부터). 자리가 있는 번호만.</summary>
        public List<int> DrawOrder = new List<int>();

        static string F(double v)
        {
            return GameRules.FmtNum(v);
        }

        static bool Truthy(double v)
        {
            return v != 0 && !double.IsNaN(v);
        }

        public static LobbyView From(GameSession s)
        {
            RulesDb db = s.Db;
            SaveState save = s.Save;
            ViewCfg view = s.View;
            var v = new LobbyView();

            // renderHud: 처음 그릴 때는 바로 목표 값 (shown이 -1)
            v.Gold = F(save.Cur.Gold);
            v.Exp = F(save.Cur.Exp);
            v.Box = F(save.Cur.Box);
            v.Ticket = F(save.Cur.Ticket);
            v.GoldTight = v.Gold.Length >= 6;
            v.ExpTight = v.Exp.Length >= 6;
            v.BoxTight = v.Box.Length >= 6;
            v.TicketTight = v.Ticket.Length >= 6;

            // renderLobby
            LevelInfo lv = GameRules.LevelInfo(db, save.Cur.Exp);
            v.Level = JsNum.ToString(lv.Level);
            v.LevelRatio = lv.Ratio;
            v.LevelBar = JsNum.ToFixed(lv.Ratio * 100, 1);
            v.LevelText = F(lv.Cur) + " / " + F(lv.Need);

            double nextId = GameRules.NextStageId(db, save);
            StageDef st = GameRules.StageDef(db, nextId);       // selStage()
            double cp = GameRules.DeckCp(db, save), rec = st.RecCp;
            v.Cp = F(cp);
            if (Truthy(rec))
            {
                CpBandRow band = GameRules.CpBand(db, cp, rec);
                v.Rec = F(rec);
                v.BandId = band != null ? band.Id : null;
                v.BandName = band != null ? band.Name : null;
            }

            int enhN = 0;
            foreach (string id in save.Chars.Keys())
            {
                CharRow c;
                if (!db.CharOf.TryGetValue(id, out c) || !(c.Hp > 0)) continue;   // ownedIds: DB.charOf[id] && hp > 0
                if (GameRules.CanEnh(db, save, id)) enhN++;
            }
            int newN = save.NewChars.Count;
            v.CharsBadge = newN > 0 ? "새로 얻음 " + newN : enhN > 0 ? "강화 " + enhN : "";
            double tk = System.Math.Floor(save.Cur.Ticket);
            v.GachaBadge = tk > 0 ? F(tk) : "";
            v.GachaDot = tk > 0;
            v.InvBadge = save.Cur.Box > 0 ? "상자 " + F(save.Cur.Box) : "";

            // renderMain (phase lobby)
            bool auto = Truthy(save.Set.AutoAdvance);
            v.AllCleared = GameRules.AllCleared(db, save);
            v.NextLabel = GameRules.StageLabel(db, nextId);
            v.MainLabel = auto && !v.AllCleared ? "연속 출격" : "출격";
            v.MainSub = v.AllCleared ? "모두 깸" : v.NextLabel + (auto ? " ▶▶" : "");
            v.MainClass = v.AllCleared ? "wait" : auto ? "auto" : "";
            v.MainLong = v.MainLabel.Length > 3;
            v.SideSmall = "핀볼";
            v.SideText = F(save.Cur.Ball);
            v.SideDim = save.Cur.Ball <= 0;

            // applyControls
            v.AutoOn = auto;
            v.AutoText = auto ? "연속 진행 중" : "연속 진행";
            v.AutoMark = auto ? "✓" : "○";
            v.SoundText = save.Set.Sound ? "소리" : "무음";
            v.SpeedText = JsNum.ToString(save.Set.Speed) + "배속";
            v.ShowBench = view.TestMode;

            // drawLobbyStage: 자리
            int n = (int)GameRules.DeckMax(db);
            v.DeckMax = n;
            for (int i = 0; i < n; i++)
            {
                var seat = new SeatView { Index = i };
                int[] sp = i < view.Seats.Count ? view.Seats[i] : null;
                if (sp != null)
                {
                    seat.HasSeat = true;
                    seat.Row = sp[0];
                    seat.Col = sp[1];
                }
                string id = i < save.Deck.Count ? save.Deck[i] : null;
                CharRow c;
                if (!string.IsNullOrEmpty(id) && db.CharOf.TryGetValue(id, out c))
                {
                    seat.Id = id;
                    seat.Name = c.Name;
                    seat.Grade = c.Grade;
                    string gc, cc;
                    seat.GradeColor = view.GradeColor.TryGetValue(JsNum.ToString(c.Grade), out gc) ? gc : null;
                    seat.CharColor = view.CharColor.TryGetValue(id, out cc) ? cc : null;
                }
                v.Seats.Add(seat);
            }
            // [0, 1, 2, 3].filter(i => TILE.seats[i]).sort((a, b) => seats[a][0] - seats[b][0] || b - a)
            var order = new List<int>();
            for (int i = 0; i < 4; i++)
                if (i < view.Seats.Count && view.Seats[i] != null) order.Add(i);
            order.Sort(delegate (int a, int b)
            {
                int d = view.Seats[a][0] - view.Seats[b][0];
                return d != 0 ? d : b - a;
            });
            v.DrawOrder = order;
            return v;
        }
    }
}
