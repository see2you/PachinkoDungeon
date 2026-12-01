using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;
using PD.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Dungeon 장면 (scn_dungeon): HTML 던전 화면의 틀 (재화 줄, 던전 캔버스 352 × 628, 일시 정지, 연속 진행, 소리·배속·구슬·기록)과 한 판의 흐름.
    /// 한 판은 <see cref="DungeonSession"/>(HTML의 sortie·startRun·hooks·frame·종료의 알림, 저장)이 돌리고, 위아래 정보와 덮개는 session이 적은 캔버스를
    /// <see cref="DungeonCanvasView"/>가 그린다. 캐릭터와 몬스터는 <see cref="CombatStage"/>의 스프라이트 (세계 좌표, 카메라가 UI 뒤에 그린다).
    /// 장면의 바닥(벽, 타일 판, 횃불, 그림자, 등급 고리와 빛)은 <see cref="DungeonMeshLayer"/>(층 1)가 스프라이트 뒤에, 기본 공격의 이펙트와 파편은 층 3이 스프라이트 앞에 (U4-d3b),
    /// 큰 스킬의 컷인 띠는 층 2가 그 위에 그린다 (U4-d2, U4-d3a).
    /// 큰 스킬의 컷인(HTML Fx.drawCutin)은 <see cref="DungeonFx"/>가 적고 층 2의 메시(띠·얼굴)와 UI의 글(이름)로 그린다 (U4-d3a). 기본 공격·스킬의 이펙트는 U4-d3b.
    /// 도전 화면에서 오면(<see cref="GameSession.ContentRun"/>) 반복 던전·탑의 판이고, 결과에서 "닫기"를 누르면 로비 장면의 그 화면으로 돌아간다 (U5-c2).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class DungeonScreen : MonoBehaviour
    {
        /// <summary>HTML #dun (캔버스)의 자리: 390 × 760 틀에서 (19, 57.172)부터 352 × 628 (dungeon.uss #dun-canvas).</summary>
        const float CanvasX = 19, CanvasY = 57.172f, CanvasW = 352, CanvasH = 628;
        const float FrameW = 390, FrameH = 760;
        const double ToastMs = 2200;

        /// <summary>로비와 같은 캐릭터 그림 (전투 그림을 불러오지 못했을 때의 대신 그림). 메뉴 PD/Build Scenes가 넣는다.</summary>
        [SerializeField] ArtCatalog art;

        GameSession _s;
        DungeonSession _d;
        CombatStage _stage;
        DungeonMeshLayer _back, _fx, _front;
        Camera _cam;
        DungeonCanvasView _canvas;
        VisualElement _frame, _pop, _popBody, _popBtns, _autoBtn, _note;
        Label _gold, _box, _ticket, _popTitle, _autoTxt, _autoMark, _noteA, _noteB, _ballTxt, _toast;
        Button _pause, _soundBtn, _speedBtn;
        double _toastUntil = -1;
        bool _started;

        async void Start()
        {
            _s = GameApp.Session;
            if (_s == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            _cam = Camera.main;
            if (_cam != null) _cam.backgroundColor = new Color(23 / 255f, 28 / 255f, 62 / 255f, 1);   // 캔버스 밖 (장면 자리는 DungeonMeshLayer가 HTML의 바탕부터 그린다)
            _frame = Ui.Frame(GetComponent<UIDocument>());
            Build(_frame);
            RefreshHud();

            var go = new GameObject("CombatStage");
            _stage = go.AddComponent<CombatStage>();
            _stage.View = _s.View;
            ArtCatalog a = art;
            _stage.StillArt = id => a != null ? a.Character(id) : null;
            if (a == null) Debug.Log("[PD] 던전 장면에 캐릭터 그림 목록(ArtCatalog)이 없다: 전투 그림을 못 불러오면 대신할 그림이 없다 (메뉴 PD/Build Scenes를 다시 누른다).");
            _back = new GameObject("DungeonBack").AddComponent<DungeonMeshLayer>();
            _back.Init(1, -100, true);                             // 층 1: 장면의 바닥 (스프라이트 뒤)
            _fx = new GameObject("DungeonFx").AddComponent<DungeonMeshLayer>();
            _fx.Init(DungeonSession.FrontLayer, 100, false);       // 층 3: 공격 이펙트, 섬광, 파편 (스프라이트 앞, 컷인 아래)
            _front = new GameObject("DungeonFront").AddComponent<DungeonMeshLayer>();
            _front.Init(2, 200, false);                            // 층 2: 컷인의 띠 (스프라이트 앞, UI의 글 아래)
            _front.ArtSprite = id => _stage.CutinFrame(id);
            _d = new DungeonSession(_s.Db, _s.Dungeon, _s.View, _s.Save, _s.Rand, GameRandom.FromClock(), null, id => _stage.LeadOf(id));
            _d.CodexLoaded = CombatStage.HasMonsterArt;           // HTML c16Imgs: 그림이 있는 종 (없으면 슬롯의 기본 그림)
            _d.Art = SceneArtJson.CfgFromTables(_s.Tables.Tables);  // 장면의 그림 설정과 HTML의 자리 (WALK_PX도 여기서)
            _d.Effects = new DungeonFx(FxJson.CfgFromTables(_s.Tables.Tables));   // HTML js/fx.js: 컷인 (U4-d3a)
            _stage.Session = _d;
            PlaceStage();
            _d.Presentation = _stage.Hooks;
            _d.RunStarted += run => _stage.Attach(run);
            _d.Flush += () => _s.SaveNow(GameApp.NowMs);
            _d.Content = ContentGame.Of(_s);                     // 지속 콘텐츠: 미션·업적 세기, 반복 던전·탑의 판 (U5-c2)
            _s.ActiveDungeon = _d;                               // 1초마다의 업적: 연속 진행의 최고, 배수 최대 (U5-d3)
            _d.TouchSave += () => _s.Touch();
            _d.Toast += Toast;
            _d.PhaseChanged += OnPhase;
            _d.PopOpened += OnPop;
            _canvas.Face = id => _stage.Face(id);
#if UNITY_EDITOR
            if (CombatStage.EditorTestDeck != null && CombatStage.EditorTestDeck.Length > 0) _d.PartyOverride = EditorParty;
#endif
            var ids = new List<string>(_s.Save.Deck);
#if UNITY_EDITOR
            if (CombatStage.EditorTestDeck != null) ids.AddRange(CombatStage.EditorTestDeck);
#endif
            if (ids.Count == 0) GameRules.DeckAuto(_s.Db, _s.Save);
            ids.AddRange(_s.Save.Deck);
            try
            {
                await _stage.Preload(ids);                // 공격 동작의 맞는 때(lead)를 그림에서 읽는다
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            if (this == null) return;
            ContentRunReq cx = _s.ContentRun;
            _s.ContentRun = null;
            if (cx != null && _d.Content != null) _d.StartContent(cx);   // 도전 화면의 출격·도전 (HTML rdStart·towerStart)
            else _d.Sortie();                              // HTML sortie(): 다음에 깰 스테이지로
            _started = true;
            if (_d.Phase != "dungeon") SceneManager.LoadScene(SceneNames.Lobby);   // 모두 깼거나 안 열렸으면 (로비가 먼저 막는다)
        }

        /// <summary>에디터 메뉴(PD/Build Scenes)가 장면을 만들 때 넣는다.</summary>
        public void SetArt(ArtCatalog catalog)
        {
            art = catalog;
        }

        void OnDestroy()
        {
            if (_s != null && ReferenceEquals(_s.ActiveDungeon, _d)) _s.ActiveDungeon = null;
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
            if (name != null) l.name = name;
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
            f.AddToClassList("pd-dungeon");
            if (f.parent != null) f.parent.AddToClassList("pd-dungeon");
            Abs(f, "lobby-main");
            _gold = Chip(f, "gold");
            _box = Chip(f, "box");
            _ticket = Chip(f, "ticket");

            _canvas = new DungeonCanvasView();
            _canvas.name = "dun-canvas";
            _canvas.AddToClassList("pd-abs");
            f.Add(_canvas);

            _pause = Btn(f, "dun-pause", () => _d?.OpenPause());
            _pause.text = "Ⅱ";
            _autoBtn = Btn(f, "dun-auto", () => { _d?.ToggleAuto(); });
            _autoTxt = Txt(_autoBtn, "dun-auto-txt", "연속 진행");
            _autoMark = Ui.Switch(_autoBtn, "dun-auto-sw", "dun-auto-mark", true);   // HTML #dungeonControls .cont .sw: 트랙 32 × 20과 손잡이 (pd.uss .pd-sw.narrow)
            _autoMark.text = "○";

            // 연속 진행의 스테이지 사이 알림 (누르면 바로 넘어간다)
            _note = Btn(f, "dun-note", () => _d?.TapAutoNote(), "hidden");
            _noteA = Txt(_note, "dun-note-a", "", "pd-disp");
            _noteB = Txt(_note, "dun-note-b", "", "pd-disp");
            Txt(_note, "dun-note-c", "누르면 바로 넘어갑니다");

            // 아래 줄: 소리, 배속, 구슬, 기록 (로비와 같은 자리)
            _soundBtn = Btn(f, "sound-btn", () => { LobbyActions.ToggleSound(_s); RefreshHud(); }, "pd-mini");
            _speedBtn = Btn(f, "speed-btn", () => { LobbyActions.CycleSpeed(_s); RefreshHud(); }, "pd-mini", "pd-disp");
            VisualElement pill = Abs(f, "ball-pill");
            Paint.Icon(pill, "ball");
            _ballTxt = Txt(pill, "ball-txt", "", "pd-disp");
            Button bench = Btn(f, "bench-btn", () => Toast(LobbyActions.Soon().Toast), "pd-mini");
            bench.text = "기록";
            bench.EnableInClassList("hidden", !_s.View.TestMode);

            // 팝업 (일시 정지, 던전 종료)
            _pop = Abs(f, "dun-pop", "hidden");
            VisualElement box = Abs(_pop, "dun-pop-box");
            box.style.position = Position.Relative;
            _popTitle = Txt(box, "dun-pop-title", "", "pd-disp");
            _popBody = new VisualElement();
            _popBody.name = "dun-pop-body";
            box.Add(_popBody);
            _popBtns = new VisualElement();
            _popBtns.name = "dun-pop-btns";
            box.Add(_popBtns);

            _toast = Txt(f, "toast", "", "pd-abs", "hidden");
        }

        Label Chip(VisualElement f, string id)
        {
            VisualElement c = Abs(f, "chip-" + id, "pd-chip");
            Paint.Icon(c, id);
            return Txt(c, "", "", "pd-chip-val");
        }

        // ───── 매 프레임 ─────

        void Update()
        {
            double now = GameApp.NowMs;
            if (_toast != null && _toastUntil >= 0 && now > _toastUntil)
            {
                _toast.EnableInClassList("hidden", true);
                _toastUntil = -1;
            }
            if (!_started || _d == null) return;
            PlaceStage();
            _stage.GameSpeed = _s.Save.Set.Speed;
            _stage.Paused = _d.PopOpen;
            _d.Frame(now);
            if (_d.Run != null && _d.Phase == "dungeon")
            {
                _canvas.Show(_d.Canvas.Cmds);                  // 층 0: 위 정보, 체력 막대, 피해 글자, 덱 카드, 덮개
                _back.Show(_d.Canvas.Cmds);                    // 층 1: 장면의 바닥 (스프라이트 뒤)
                _fx.Show(_d.Canvas.Cmds);                      // 층 3: 공격 이펙트와 파편 (스프라이트 앞)
                _front.Show(_d.Canvas.Cmds);                   // 층 2: 컷인 (스프라이트 앞)
            }
            bool done = _d.Run != null && _d.Run.Phase == DungeonPhase.Done;
            _pause.EnableInClassList("hidden", done || _d.PopOpen);      // #viewDungeon.is-done #pauseBtn: 끝나면 숨긴다
            _autoBtn.EnableInClassList("hidden", _d.AutoHidden);          // 반복 던전·탑에는 연속 진행 토글이 없다 (CC-10)
            _note.EnableInClassList("hidden", !_d.AutoNoteShown);
            _noteA.text = _d.AutoNoteA;
            _noteB.text = _d.AutoNoteB;
            if (Time.frameCount % 15 == 0) RefreshHud();
        }

        void RefreshHud()
        {
            LobbyView v = LobbyView.From(_s);
            SetChip(_gold, v.Gold, v.GoldTight);
            SetChip(_box, v.Box, v.BoxTight);
            SetChip(_ticket, v.Ticket, v.TicketTight);
            _soundBtn.text = v.SoundText;
            _speedBtn.text = v.SpeedText;
            _ballTxt.text = v.SideText;
            _autoTxt.text = v.AutoText;
            _autoMark.text = v.AutoMark;
            _autoBtn.EnableInClassList("on", v.AutoOn);
        }

        static void SetChip(Label l, string text, bool tight)
        {
            if (l.text != text) l.text = text;
            l.EnableInClassList("tight", tight);
        }

        /// <summary>
        /// 판 좌표 → 세계 좌표: 패널은 390 × 760을 화면 안에 맞춘다 (Scale With Screen Size, Expand: 배율 = min(가로 / 390, 세로 / 760), 틀은 가운데).
        /// 카메라는 원점, 세로 크기 orthographicSize × 2. 캔버스는 틀의 (19, 57.172) 352 × 628에 판 좌표 (13, 13) ~ (419, 661)을 늘려 놓는다.
        /// </summary>
        void PlaceStage()
        {
            if (_cam == null || _stage == null) return;
            float sw = Screen.width, sh = Screen.height;
            if (sw <= 0 || sh <= 0) return;
            float scale = Mathf.Min(sw / FrameW, sh / FrameH);
            float panelW = sw / scale, panelH = sh / scale;
            float fx0 = (panelW - FrameW) / 2, fy0 = (panelH - FrameH) / 2;
            float worldPerPanel = _cam.orthographicSize * 2 / panelH;
            float sx = CanvasW / 406f, sy = CanvasH / 648f;
            Vector3 c = _cam.transform.position;
            _stage.WorldPerDesign = sy * worldPerPanel;
            _stage.WorldPerDesignX = sx * worldPerPanel;       // HTML의 캔버스는 가로세로를 따로 늘린다 (352 / 406, 628 / 648)
            Func<double, double, Vector3> toWorld = (x, y) =>
            {
                float px = fx0 + CanvasX + ((float)x - 13) * sx, py = fy0 + CanvasY + ((float)y - 13) * sy;
                return new Vector3(c.x + (px - panelW / 2) * worldPerPanel, c.y + (panelH / 2 - py) * worldPerPanel, 0);
            };
            _stage.DesignToWorld = toWorld;
            foreach (DungeonMeshLayer layer in new[] { _back, _fx, _front })
            {
                if (layer == null) continue;
                layer.DesignToWorld = toWorld;
                layer.DevicePerUnit = CanvasW * scale / 406.0;        // HTML perUnit: 캔버스의 기기 화소 폭 / (DW − 26)
            }
            if (_d != null) _d.SetScreen(CanvasW, scale);         // HTML resize(): wCss × dpr = 캔버스의 화면 화소 폭
        }

        // ───── session의 일 ─────

        void OnPhase(string p)
        {
            if (p == "dungeon") return;
            _s.LastRun = _d.LastRun;                       // 정산이 첫 클리어 줄에 쓴다 (HTML의 전역 lastRun, chain)
            _s.Chain = _d.Chain;
            if (p == "lobby") SceneManager.LoadScene(SceneNames.Lobby);
            else if (p == "pinball") SceneManager.LoadScene(SceneNames.Pinball);
            else if (p == "rd" || p == "tower")
            {
                // 반복 던전·탑의 결과에서 "닫기": 로비 장면의 도전 화면으로 (HTML setPhase('rd'·'tower'), U5-c2)
                _s.ContentBack = p;
                _s.ContentBackDungeon = _d.RdNowDungeon;
                _s.ContentBackTier = _d.RdNowTier;
                SceneManager.LoadScene(SceneNames.Lobby);
            }
            else
            {
                // 덱을 키워 보자 (뽑기, 강화, 장비: HTML [data-grow]의 run = null; setPhase(그 화면)). 판 사이 화면은 로비 장면의 덮개라 로비를 켜고 연다 (U4-f6)
                LobbyAction a = LobbyActions.ToMeta(_s, p);
                SceneManager.LoadScene(a.Scene);
            }
        }

        void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text;
            _toast.EnableInClassList("hidden", false);
            _toastUntil = GameApp.NowMs + ToastMs;
        }

        // ───── 팝업 (HTML openPop: 제목, 몸, 버튼) ─────

        void OnPop(string title, string html, List<PopButton> btns)
        {
            _popTitle.text = title;
            _popBody.Clear();
            foreach (PopBlock b in PopHtml.Blocks(html)) AddBlock(b);
            _popBtns.Clear();
            bool next = btns.Count == 3 && btns[1].Label == "다음 단계";   // dungeon-next-actions: 가운데가 넓고 높다
            _popBtns.EnableInClassList("next-actions", next);
            foreach (PopButton b in btns)
            {
                PopButton btn = b;
                var el = new Button(() => { _pop.EnableInClassList("hidden", true); _d.Press(btn); });
                el.text = b.Label;
                el.AddToClassList("pd-pop-btn");
                el.AddToClassList("pd-disp");
                el.EnableInClassList("main", b.Main);
                el.SetEnabled(!b.Disabled);
                _popBtns.Add(el);
            }
            _pop.EnableInClassList("hidden", false);
        }

        void AddBlock(PopBlock b)
        {
            if (b.Kind == "rwlist")
            {
                // 반복 던전·탑의 결과: 받은 것의 목록 (HTML gotRows의 .rwlist, content.uss의 cc-rw와 같은 모양, U5-c2)
                VisualElement list = new VisualElement();
                list.AddToClassList("cc-rwlist");
                for (int i = 0; i + 2 < b.Cells.Count; i += 3)
                {
                    VisualElement li = new VisualElement();
                    li.AddToClassList("cc-rw");
                    string ico = b.Cells[i].StartsWith("box_", StringComparison.Ordinal) ? "box" : b.Cells[i];
                    Paint.Icon(li, ico).pickingMode = PickingMode.Ignore;
                    Txt(li, null, b.Cells[i + 1], "cc-rw-name");
                    Txt(li, null, b.Cells[i + 2], "cc-rw-val", "pd-disp");
                    list.Add(li);
                }
                _popBody.Add(list);
                return;
            }
            if (b.Kind == "endballs")
            {
                VisualElement row = new VisualElement();
                row.AddToClassList("pd-endballs");
                for (int i = 0; i + 1 < b.Cells.Count; i += 2)
                {
                    VisualElement cell = new VisualElement();
                    cell.AddToClassList("pd-endballs-cell");
                    Txt(cell, null, b.Cells[i], "pd-endballs-small");
                    VisualElement val = new VisualElement();
                    val.AddToClassList("pd-endballs-val");
                    Paint.Icon(val, "ball");
                    Txt(val, null, b.Cells[i + 1], "pd-disp");
                    cell.Add(val);
                    row.Add(cell);
                }
                _popBody.Add(row);
                return;
            }
            VisualElement line = new VisualElement();
            line.AddToClassList("pd-popblock");
            line.AddToClassList("pd-" + b.Kind);
            Txt(line, null, b.Rich, "pd-popblock-text");
            for (int i = 0; i < b.Grow.Count; i++)
            {
                string phase = b.Grow[i];
                var gb = new Button(() => { _pop.EnableInClassList("hidden", true); _d.Grow(phase); });
                gb.text = b.GrowLabel[i];
                gb.AddToClassList("pd-mini");
                gb.AddToClassList("pd-grow-btn");
                line.Add(gb);
            }
            _popBody.Add(line);
        }

#if UNITY_EDITOR
        /// <summary>PD/Test 메뉴의 덱: 저장을 베낀 것에서 덱과 캐릭터를 바꿔 partyOf (저장은 그대로).</summary>
        List<PartyMemberDef> EditorParty()
        {
            SaveState copy = GameRules.LoadSave(_s.Db, SaveJson.Stringify(_s.Save), new GameRandom(1));
            foreach (string id in CombatStage.EditorTestDeck)
                if (!copy.Chars.ContainsKey(id)) copy.Chars[id] = new OwnedChar();
            copy.Deck.Clear();
            copy.Deck.AddRange(CombatStage.EditorTestDeck);
            List<PartyMemberDef> list = GameRules.PartyOf(_s.Db, copy);
            if (CombatStage.EditorTestHpMul < 1) foreach (var d in list) d.Hp *= CombatStage.EditorTestHpMul;
            return list;
        }
#endif
    }
}
