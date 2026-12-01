using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 로비의 지속 콘텐츠 (U5-b): 방치 보상·미션·출석 아이콘과 도감(업적)의 팝업, 받은 보상, 아이콘의 쌓인 시간과 빨간 점, 날이 바뀜(출석, 지난 미션 보상, 처음 열림의 알림).
    /// <see cref="LobbyScreen"/>이 켤 때 <see cref="Attach"/>로 붙이고, 아이콘 버튼은 <see cref="Tap"/>을 부른다. 글과 규칙은 <see cref="ContentLobby"/>(테스트).
    /// 1초마다의 일(시간 쌓기, 업적의 가장 컸던 값)은 어느 장면에서나 <see cref="ContentClock"/>이 한다.
    /// </summary>
    public sealed class LobbyContent : MonoBehaviour
    {
        const double ToastMs = 2200;

        public static LobbyContent Current { get; private set; }

        GameSession _s;
        ContentLobby _m;
        ContentPopView _view;
        ChallengeView _chv;
        ChallengeScreen _ch;
        JackpotViews _jp;
        bool _chDirty;
        VisualElement _frame;
        Label _toast;
        double _toastUntil = -1;

        /// <summary>로비 화면이 지은 틀에 붙인다.</summary>
        public static LobbyContent Attach(MonoBehaviour host, VisualElement frame)
        {
            var c = host.gameObject.AddComponent<LobbyContent>();
            c.Init(frame);
            return c;
        }

        /// <summary>로비의 아이콘·메뉴 버튼: idle, mission, attend, codex, challenge.</summary>
        public static void Tap(string id)
        {
            if (Current != null) Current.Open(id);
        }

        void Init(VisualElement frame)
        {
            _s = GameApp.Session;
            _m = ContentGame.Of(_s);
            _frame = frame;
            if (_m == null) return;
            _toast = frame.Q("toast") as Label;
            _chv = new ChallengeView(_m, _s.Rand);
            _ch = new ChallengeScreen(frame, _chv);                             // 도전 화면 (U5-c1). 팝업은 그 위에
            _chv.Dom = delegate { _chDirty = true; };
            _chv.OnPhase = delegate (string p) { _ch.OnPhase(p); _chDirty = true; _m.Phase = p; if (p == "lobby") _m.RefreshCc(); };
            _chv.OnStart = delegate (ContentRunReq req)                         // 반복 던전·탑의 판: 던전 장면에서 (U5-c2)
            {
                _s.ContentRun = req;
                SceneManager.LoadScene(SceneNames.Dungeon);
            };
            _jp = new JackpotViews(frame, _m, true);                            // 잭팟 띠와 시작 연출 (U5-d2)
            _view = new ContentPopView(frame, _m);                              // 팝업이 도전 화면과 띠 위에
            _m.OnPop = _view.Show;
            _m.OnClose = _view.Hide;
            _m.OnToast = Toast;
            _m.OnFlush = delegate { _s.SaveNow(GameApp.NowMs); };
            _m.OnTouchSave = delegate { _s.Touch(); };
            _m.OnIcons = Icons;
            _m.OnGo = Go;
            _m.OnBand = _jp.Band;
            _m.OnJackpotFx = _jp.Fx;
            _m.Phase = "lobby";
            _m.PopOpen = false;
            Current = this;
            _m.ForceBand();
            _m.RefreshCc();
            if (_s.ContentBack != null)                                         // 반복 던전·탑의 결과에서 "닫기" (HTML setPhase('rd'·'tower'))
            {
                string p = _s.ContentBack;
                _s.ContentBack = null;
                if (p == "rd")
                {
                    _chv.RdDungeon = _s.ContentBackDungeon ?? "gold";
                    _chv.RdTier = _s.ContentBackTier;
                }
                _chv.SetPhase(p);
            }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_m == null) return;
            _m.OnPop = null;
            _m.OnClose = null;
            _m.OnToast = null;
            _m.OnIcons = null;
            _m.OnGo = null;
            _m.OnBand = null;
            _m.OnJackpotFx = null;
            _m.Phase = "other";
            _m.OnFlush = delegate { if (_s != null) _s.SaveNow(GameApp.NowMs); };
            _m.OnTouchSave = delegate { if (_s != null) _s.Touch(); };
            _m.PopOpen = false;
        }

        void Update()
        {
            if (_chDirty && _ch != null)
            {
                _chDirty = false;
                _ch.Redraw();
            }
            if (_jp != null) _jp.Update();
            if (_toast != null && _toastUntil >= 0 && GameApp.NowMs > _toastUntil)
            {
                _toast.EnableInClassList("hidden", true);
                _toastUntil = -1;
            }
        }

        void Open(string id)
        {
            if (_m == null || _m.PopOpen) return;
            switch (id)
            {
                case "idle": _m.OpenIdle(); break;
                case "mission": _m.OpenMission(); break;
                case "attend": _m.OpenAttend(null); break;
                case "codex": _m.OpenCodex(); break;
                case "challenge": _chv.SetPhase("challenge"); break;
            }
        }

        /// <summary>1초마다 (<see cref="ContentClock"/>): 아이콘을 고치고 날이 바뀌었는지 본다 (HTML ccTick의 로비 갈래).</summary>
        public void LobbyTick()
        {
            if (_m == null || (_ch != null && _ch.Visible)) return;   // 도전 화면에서는 로비로 돌아와서 (HTML phase === 'lobby')
            _m.Phase = "lobby";
            _m.RefreshCc();
            _m.DailyCheck(true);
            _m.JackpotFxCheck();
            _m.RenderJackpot();
        }

        void Toast(string text)
        {
            if (_toast == null || string.IsNullOrEmpty(text)) return;
            _toast.text = text;
            _toast.EnableInClassList("hidden", false);
            _toastUntil = GameApp.NowMs + ToastMs;
        }

        /// <summary>미션의 "가기" (HTML data-go2: <c>if (g === 'pinball') goPinball(); else setPhase(g)</c>). 강화·뽑기·인벤토리는 로비 위의 판 사이 화면 (U4-f6).</summary>
        void Go(string go)
        {
            if (go == "lobby") return;
            if (go == "challenge" || go == "tower")
            {
                if (go == "tower" && !PD.Core.Content.ContentRules.TowerInfo(_m.Db, _m.Save).Open) _chv.SetPhase("challenge");
                else _chv.SetPhase(go);
                return;
            }
            if (go == "pinball")
            {
                LobbyAction a = LobbyActions.Pinball(_s);
                Toast(a.Toast);
                if (a.Scene != null) SceneManager.LoadScene(a.Scene);
                return;
            }
            LobbyScreen lobby = GetComponent<LobbyScreen>();
            if (lobby != null && (go == "chars" || go == "gacha" || go == "inv"))
            {
                lobby.OpenMeta(go);
                return;
            }
            Toast(LobbyActions.Soon().Toast);
        }

        // ───── 아이콘의 글과 빨간 점 (HTML refreshCc) ─────

        void Icons(CcIcons ic)
        {
            VisualElement idle = _frame.Q("cc-idle");
            if (idle != null)
            {
                var txt = idle.Q(null, "pd-cc-txt") as Label;
                if (txt != null) txt.text = ic.IdleText;
                idle.EnableInClassList("full", ic.IdleFull);
            }
            Dot("cc-idle", ic.DotIdle);
            Dot("cc-mission", ic.DotMission);
            Dot("challenge-btn", ic.DotChallenge);
            Dot("menu-codex", ic.DotAchieve);
        }

        void Dot(string name, bool on)
        {
            VisualElement host = _frame.Q(name);
            if (host == null) return;
            VisualElement dot = host.Q(null, "cc-dot");
            if (dot == null)
            {
                dot = new VisualElement();
                dot.AddToClassList("cc-dot");
                dot.AddToClassList("cc-dot-icon");
                dot.pickingMode = PickingMode.Ignore;
                host.Add(dot);
            }
            dot.EnableInClassList("hidden", !on);
        }
    }

    /// <summary>
    /// 1초마다의 지속 콘텐츠 (HTML <c>ccTick</c>): 어느 장면에서나 시간을 쌓고(로비에서만, IR-1), 업적의 가장 컸던 값과 쓴 골드·얻은 교환 티켓을 센다.
    /// 로비에 있으면 아이콘을 고치고 날이 바뀌었는지 본다. 켜기가 끝나면 스스로 생긴다 (장면에 붙이지 않는다).
    /// </summary>
    public sealed class ContentClock : MonoBehaviour
    {
        static ContentClock _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            ContentGame.Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (_instance != null) return;
            var go = new GameObject("ContentClock");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ContentClock>();
        }

        void Update()
        {
            GameSession s = GameApp.Session;
            ContentLobby m = ContentGame.Of(s);
            if (m == null) return;
            LobbyContent lobby = LobbyContent.Current;
            if (!m.CcTick(GameApp.NowMs, lobby != null)) return;
            if (lobby != null) lobby.LobbyTick();
            if (PinballContent.Current != null) PinballContent.Current.PinballTick();
        }
    }
}
