using System;
using System.Collections.Generic;
using PD.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Lobby 장면 (U4-b 뼈대): HTML 빌드의 로비와 같은 자리에 재화 줄(경험치 칸은 11-30 결정으로 뺌), 계정 레벨, 로고, 지속 콘텐츠 아이콘 셋,
    /// 덱 카드(타일 판 3 × 3과 자리 넷: 1번 앞 줄 오른쪽, 2번 뒤 줄 오른쪽, 3번 앞 줄 왼쪽, 4번 뒤 줄 왼쪽, 덱 설정, 덱 전투력 줄), 메뉴 넷,
    /// 연속 진행, 핀볼·출격·도전, 소리·배속·구슬·기록. 자리와 색은 <c>Art/UI/Styles/lobby.uss</c>.
    /// 보이는 글은 <see cref="LobbyView"/>(HTML과 같은 글, 테스트), 버튼은 <see cref="LobbyActions"/>. 아직 옮기지 않은 화면으로 가는 버튼(기록)은 "준비 중".
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class LobbyScreen : MonoBehaviour
    {
        /// <summary>덱 카드(#lobbyDeck)의 안쪽 폭: 328 - 테두리 2 × 2 (HTML box.clientWidth).</summary>
        const double DeckBoxWidth = 324;
        /// <summary>덱 무대(#lobbyStage)의 크기 (lobby.uss #deck-stage).</summary>
        const float StageW = 312f, StageH = 221.1f;
        /// <summary>레벨 막대의 폭 (lobby.uss #acct-track).</summary>
        const float TrackW = 210f;
        const double ToastMs = 2200;

        [SerializeField] ArtCatalog art;

        GameSession _s;
        TileBoard _board;
        LobbyView _v;
        VisualElement _main, _stage, _bar, _autoBtn, _sideBtn, _fire;
        Label _gold, _box, _ticket, _lv, _lvTxt, _cp, _recK, _rec, _band, _charsBadge, _gachaBadge, _invBadge;
        Label _autoTxt, _autoMark, _sideSmall, _sideTxt, _fireSub, _fireLabel, _ballTxt, _toast;
        Button _soundBtn, _speedBtn, _benchBtn;
        double _toastUntil = -1;

        /// <summary>에디터 메뉴 <c>PD/Build Scenes</c>가 넣는다.</summary>
        public void SetArt(ArtCatalog catalog)
        {
            art = catalog;
        }

        void Start()
        {
            _s = GameApp.Session;
            if (_s == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            _board = TileBoard.Lobby(_s.View.LobbyTile, DeckBoxWidth);
            UIDocument doc = GetComponent<UIDocument>();
            VisualElement frame = Ui.Frame(doc);
            UiProbe.Attach(doc);                // 에디터에서만: 누름을 받은 요소를 콘솔에 (총괄 12-01: 로비의 버튼이 눌리지 않음)
            Build(frame);
            Refresh();
            LobbyContent.Attach(this, frame);   // 방치·미션·출석·도감(업적)의 팝업과 빨간 점 (U5-b)
            if (_s.MetaOpen != null)            // 던전 종료의 "덱을 키워 보자", 정산의 [뽑기]에서 왔다 (U4-f6)
            {
                string p = _s.MetaOpen;
                _s.MetaOpen = null;
                OpenMeta(p);
            }
        }

        void Update()
        {
            if (_toast != null && _toastUntil >= 0 && GameApp.NowMs > _toastUntil)
            {
                _toast.EnableInClassList("hidden", true);
                _toastUntil = -1;
            }
        }

        // ───── 짓기 ─────

        static VisualElement Abs(VisualElement parent, string name, params string[] classes)
        {
            var v = new VisualElement();
            v.name = name;
            v.AddToClassList("pd-abs");
            foreach (string c in classes) v.AddToClassList(c);
            parent.Add(v);
            return v;
        }

        static Label Txt(VisualElement parent, string name, string text, params string[] classes)
        {
            var l = new Label(text);
            l.name = name;
            foreach (string c in classes) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            parent.Add(l);
            return l;
        }

        static Button Btn(VisualElement parent, string name, Action onClick, params string[] classes)
        {
            var b = new Button(onClick);
            b.name = name;
            b.text = "";
            b.AddToClassList("pd-abs");
            foreach (string c in classes) b.AddToClassList(c);
            parent.Add(b);
            return b;
        }

        void Build(VisualElement f)
        {
            f.AddToClassList("pd-lobby");
            _main = Abs(f, "lobby-main");

            // 재화 줄: 골드, 상자, 뽑기권 (경험치는 11-30 결정으로 뺌)
            _gold = Chip(f, "gold");
            _box = Chip(f, "box");
            _ticket = Chip(f, "ticket");

            // 계정 레벨
            VisualElement acct = Abs(f, "acct");
            Txt(acct, "acct-lv-tag", "Lv.", "pd-abs", "pd-disp");
            _lv = Txt(acct, "acct-lv", "", "pd-abs", "pd-disp");
            VisualElement track = Abs(acct, "acct-track");
            _bar = Abs(track, "acct-bar");
            _lvTxt = Txt(acct, "acct-txt", "", "pd-abs");

            // 로고 줄 (HTML은 SVG 로고. 임시로 방패와 글자)
            Paint.Canvas(f, "brand-shield", delegate (Painter2D p, Rect r) { Paint.DrawIcon(p, r, "shield"); }, "pd-abs");
            Txt(f, "brand-title", "모여라 용자들", "pd-abs", "pd-disp");
            Cc(f, "idle", "방치");
            Cc(f, "mission", "미션");
            Cc(f, "attend", "출석");

            // 덱 카드 (누르면 덱 편성)
            Btn(f, "deck-card", () => OpenMeta("deck"));
            _stage = Paint.Canvas(f, "deck-stage", DrawStage, "pd-abs");
            _stage.pickingMode = PickingMode.Ignore;
            Txt(f, "deck-set", "덱 설정", "pd-abs", "pd-disp");
            VisualElement cp = Abs(f, "cp-line");
            cp.pickingMode = PickingMode.Ignore;
            Txt(cp, "", "덱 전투력", "pd-cp-k");
            _cp = Txt(cp, "", "", "pd-cp-v", "pd-disp");
            _recK = Txt(cp, "", "권장", "pd-cp-k");
            _rec = Txt(cp, "", "", "pd-cp-v", "pd-disp");
            _band = Txt(cp, "cp-band", "");

            // 메뉴 넷
            _charsBadge = Menu(f, "chars", "캐릭터", () => OpenMeta("chars"));
            _gachaBadge = Menu(f, "gacha", "뽑기", () => OpenMeta("gacha"));
            _invBadge = Menu(f, "inv", "인벤토리", () => OpenMeta("inv"));
            Menu(f, "codex", "도감", () => LobbyContent.Tap("codex"));   // 도감·업적 (U5-b의 openCodex. HTML data-go="codex")

            // 연속 진행
            _autoBtn = Btn(f, "auto-btn", OnAuto);
            _autoTxt = Txt(_autoBtn, "auto-txt", "");
            VisualElement sw = new VisualElement();
            sw.name = "auto-sw";
            sw.pickingMode = PickingMode.Ignore;
            _autoBtn.Add(sw);
            _autoMark = Txt(sw, "auto-mark", "");

            // 아래 조작부: 핀볼, 출격, 도전
            Abs(f, "ctrl-line");
            _sideBtn = Btn(f, "side-btn", OnSide);
            _sideSmall = Txt(_sideBtn, "side-small", "");
            _sideTxt = Txt(_sideBtn, "side-txt", "", "pd-disp");
            _fire = Btn(f, "fire", OnFire);
            _fireSub = Txt(_fire, "fire-sub", "", "pd-disp");
            _fireLabel = Txt(_fire, "fire-label", "", "pd-disp");
            Button ch = Btn(f, "challenge-btn", () => LobbyContent.Tap("challenge"));
            Paint.Icon(ch, "trophy").pickingMode = PickingMode.Ignore;
            Txt(ch, "challenge-txt", "도전", "pd-disp");

            // 작은 버튼 줄
            _soundBtn = Btn(f, "sound-btn", OnSound, "pd-mini");
            _speedBtn = Btn(f, "speed-btn", OnSpeed, "pd-mini", "pd-disp");
            VisualElement pill = Abs(f, "ball-pill");
            Paint.Icon(pill, "ball");
            _ballTxt = Txt(pill, "ball-txt", "", "pd-disp");
            _benchBtn = Btn(f, "bench-btn", Soon, "pd-mini");
            _benchBtn.text = "기록";

            _toast = Txt(f, "toast", "", "pd-abs", "hidden");
        }

        Label Chip(VisualElement f, string id)
        {
            VisualElement c = Abs(f, "chip-" + id, "pd-chip");
            Paint.Icon(c, id);
            return Txt(c, "", "", "pd-chip-val");
        }

        void Cc(VisualElement f, string id, string label)
        {
            Button b = Btn(f, "cc-" + id, () => LobbyContent.Tap(id), "pd-cc");
            VisualElement box = new VisualElement();
            box.AddToClassList("pd-cc-box");
            box.pickingMode = PickingMode.Ignore;
            b.Add(box);
            Paint.Icon(box, id).pickingMode = PickingMode.Ignore;
            Txt(b, "", label, "pd-cc-txt");
        }

        Label Menu(VisualElement f, string id, string label, Action onClick = null)
        {
            Button b = Btn(f, "menu-" + id, onClick ?? Soon, "pd-menu");
            Paint.Icon(b, id).pickingMode = PickingMode.Ignore;
            Txt(b, "", label, "pd-menu-txt", "pd-disp");
            return Txt(b, "", "", "pd-badge", "empty");
        }

        // ───── 채우기 ─────

        void Refresh()
        {
            LobbyView v = LobbyView.From(_s);
            _v = v;
            SetChip(_gold, v.Gold, v.GoldTight);
            SetChip(_box, v.Box, v.BoxTight);
            SetChip(_ticket, v.Ticket, v.TicketTight);
            _lv.text = v.Level;
            _bar.style.width = TrackW * (float)(JsNum.Parse(v.LevelBar) / 100.0);
            _lvTxt.text = v.LevelText;
            _cp.text = v.Cp;
            bool rec = v.Rec != null;
            _recK.EnableInClassList("hidden", !rec);
            _rec.text = rec ? v.Rec : "";
            _band.text = v.BandName ?? "";
            foreach (string b in new[] { "low", "similar", "high" }) _band.EnableInClassList(b, v.BandId == b);
            _band.EnableInClassList("hidden", !rec);
            SetBadge(_charsBadge, v.CharsBadge, false);
            SetBadge(_gachaBadge, v.GachaBadge, v.GachaDot);
            SetBadge(_invBadge, v.InvBadge, false);
            _autoTxt.text = v.AutoText;
            _autoMark.text = v.AutoMark;
            _autoBtn.EnableInClassList("on", v.AutoOn);
            _sideSmall.text = v.SideSmall;
            _sideTxt.text = v.SideText;
            _sideBtn.EnableInClassList("dim", v.SideDim);
            _fireSub.text = v.MainSub;
            _fireLabel.text = v.MainLabel;
            _fire.EnableInClassList("auto", v.MainClass == "auto");
            _fire.EnableInClassList("wait", v.MainClass == "wait");
            _fire.EnableInClassList("long", v.MainLong);
            _soundBtn.text = v.SoundText;
            _speedBtn.text = v.SpeedText;
            _ballTxt.text = v.SideText;
            _benchBtn.EnableInClassList("hidden", !v.ShowBench);
            PlaceCharacters();
            _stage.MarkDirtyRepaint();
        }

        static void SetChip(Label l, string text, bool tight)
        {
            l.text = text;
            l.EnableInClassList("tight", tight);
        }

        static void SetBadge(Label l, string text, bool dot)
        {
            l.text = text;
            l.EnableInClassList("empty", text.Length == 0);
            l.EnableInClassList("dot", dot);
        }

        // ───── 덱 무대 ─────

        /// <summary>판 좌표 → 무대 요소의 좌표 (HTML 캔버스의 cssW × cssH를 object-fit: contain으로 칸에 맞춘 것).</summary>
        Vector2 StagePoint(double x, double y, out float scale)
        {
            float s = (float)Math.Min(StageW / _board.CssW, StageH / _board.CssH);
            float ox = (StageW - (float)_board.CssW * s) / 2f, oy = (StageH - (float)_board.CssH * s) / 2f;
            scale = (float)_board.K * s;
            return new Vector2(ox + (float)x * scale, oy + (float)y * scale);
        }

        void DrawStage(Painter2D p, Rect r)
        {
            if (_v == null) return;
            Paint.Tiles(p, r, _board, _v);
            foreach (int i in _v.DrawOrder)
            {
                if (i >= _v.Seats.Count) continue;
                SeatView seat = _v.Seats[i];
                if (seat.Id == null || (art != null && art.Character(seat.Id) != null)) continue;
                TilePoint t = _board.TileOf(seat.Row, seat.Col);
                Paint.Placeholder(p, r, _board, t.Cx, t.Cy, seat.CharColor);
            }
        }

        void PlaceCharacters()
        {
            _stage.Clear();
            foreach (int i in _v.DrawOrder)                // 뒤 줄부터 (나중에 넣은 것이 위에 보인다)
            {
                if (i >= _v.Seats.Count) continue;
                SeatView seat = _v.Seats[i];
                if (seat.Id == null) continue;             // 빈 자리는 타일만
                TilePoint t = _board.TileOf(seat.Row, seat.Col);
                float k;
                Vector2 foot = StagePoint(t.Cx, t.Cy, out k);
                Texture2D tex = art != null ? art.Character(seat.Id) : null;
                if (tex != null)
                {
                    // 그림의 높이(픽셀) = 설계 단위의 키. HTML: Art.draw(c, id, p.cx, p.cy, sc = L.key / 330)
                    float h = tex.height * (float)_board.CharScale * k, w = tex.width * (float)_board.CharScale * k;
                    var img = new Image();
                    img.image = tex;
                    img.scaleMode = ScaleMode.ScaleToFit;
                    img.pickingMode = PickingMode.Ignore;
                    img.style.position = Position.Absolute;
                    img.style.left = foot.x - w / 2f;
                    img.style.top = foot.y - h;
                    img.style.width = w;
                    img.style.height = h;
                    _stage.Add(img);
                }
                else
                {
                    Label label = Txt(_stage, "", seat.Name ?? seat.Id, "pd-seat-name");
                    label.style.position = Position.Absolute;
                    label.style.left = foot.x - 40f;
                    label.style.top = foot.y - 26f * k;
                }
            }
        }

        // ───── 버튼 ─────

        void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text;
            _toast.EnableInClassList("hidden", false);
            _toastUntil = GameApp.NowMs + ToastMs;
        }

        void Go(LobbyAction a)
        {
            Toast(a.Toast);
            if (a.Scene != null) SceneManager.LoadScene(a.Scene);
        }

        void Soon()
        {
            Toast(LobbyActions.Soon().Toast);
        }

        /// <summary>판 사이 화면 (U4-f: 덱 편성, 캐릭터, 뽑기, 인벤토리)을 로비 위에 연다. 로비로 돌아오면 다시 그린다. 미션의 "가기"도 부른다 (U4-f6).</summary>
        public void OpenMeta(string phase)
        {
            MetaScreen m = GetComponent<MetaScreen>();
            if (m == null) m = gameObject.AddComponent<MetaScreen>();
            m.Open(_main.parent, _s, art, phase, Refresh);
        }

        void OnFire()
        {
            Go(LobbyActions.Sortie(_s));
        }

        void OnSide()
        {
            Go(LobbyActions.Pinball(_s));
        }

        void OnAuto()
        {
            Go(LobbyActions.ToggleAuto(_s, GameApp.NowMs));
            Refresh();
        }

        void OnSound()
        {
            LobbyActions.ToggleSound(_s);
            Refresh();
        }

        void OnSpeed()
        {
            LobbyActions.CycleSpeed(_s);
            Refresh();
        }
    }
}
