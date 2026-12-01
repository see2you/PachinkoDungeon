using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Pinball 장면 (scn_pinball): HTML 핀볼 화면의 틀 (재화 줄, 전광판, 판 머리의 배수, 판 캔버스 352 × 447, 피버 띠, 로비로·발사·발사 배수, 소리·배속·구슬·기록).
    /// 판의 규칙은 <see cref="PD.Core.Pinball.PinballBoard"/>, 화면의 상태와 그리기는 <see cref="PinballView"/>(HTML과 같음을 Tests/Golden/u4e_pinball_view.json으로 본다),
    /// 이것은 그 DOM 쓰기를 UI 요소에 옮기고 판 캔버스를 <see cref="Canvas2DView"/>로 그린다. 판이 끝나면 같은 장면에서 정산(scn_result, <see cref="ResultView"/>)을 보인다.
    /// 정산의 [상자 열기]는 종류를 고르는 팝업(<see cref="MetaSession.OpenBoxPicker"/>, 판 사이 화면과 같은 팝업 <see cref="MetaPopUi"/>), [뽑기]는 로비 장면의 뽑기 화면으로 (U4-f6).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class PinballScreen : MonoBehaviour
    {
        const double ToastMs = 2200;
        /// <summary>판 바탕 (#viewBoard의 background, getComputedStyle). radial은 CssGradient가 읽는 ellipse at 꼴로 적었다.</summary>
        const string ViewBg =
            "repeating-linear-gradient(118deg, rgba(230, 194, 114, 0.07) 0px, rgba(230, 194, 114, 0.07) 1px, rgba(0, 0, 0, 0) 1px, rgba(0, 0, 0, 0) 9px), " +
            "repeating-linear-gradient(62deg, rgba(230, 194, 114, 0.043) 0px, rgba(230, 194, 114, 0.043) 1px, rgba(0, 0, 0, 0) 1px, rgba(0, 0, 0, 0) 13px), " +
            "radial-gradient(ellipse at 50% 0%, rgba(230, 194, 114, 0.165), rgba(0, 0, 0, 0) 60%), " +
            "linear-gradient(170deg, rgb(29, 42, 98), rgb(18, 26, 58) 50%, rgb(11, 16, 36))";

        [SerializeField] ArtCatalog art;

        GameSession _s;
        PinballView _v;
        Canvas2DView _canvas;
        VisualElement _frame, _sign, _fire, _lockBar, _lockFill, _feverBox, _view;
        readonly Label[] _reels = new Label[3];
        readonly VisualElement[] _pips = new VisualElement[4];
        Label _msg, _mult, _fireLabel, _fireSub, _feverTxt, _gold, _box, _ticket, _ballTxt, _mcTxt, _toast;
        Button _leave, _multCycle, _soundBtn, _speedBtn;
        double _toastUntil = -1;
        bool _started, _leaving;
        double _lastSig = double.NaN;
        // 정산 (scn_result)
        readonly List<VisualElement> _pinOnly = new List<VisualElement>();
        ResultView.Before _before;
        ResultView _res;
        double _resAt = -1;
        VisualElement _resBox, _resTiles, _resBoxes, _barFill;
        Label _resLine, _resFirst, _lvBadge, _lvMsg, _resHint, _resSideSmall, _resSideTxt, _resFireLabel, _resFireSub;
        Button _resOpen, _resGacha, _resSide, _resFire;
        // 정산의 상자 열기 팝업 (U4-f6)
        MetaSession _ms;
        VisualElement _popLayer;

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
            _frame = Ui.Frame(GetComponent<UIDocument>());
            Build(_frame);

            // 판의 난수는 규칙의 난수 하나 (HTML Math.random 하나), 화면만 쓰는 것(불티, 소리의 높이)은 따로
            _v = new PinballView(_s.Db, _s.Save, _s.Pinball, _s.Rand, GameRandom.FromClock(), ContentHooks.Jackpot(_s));
            ContentHooks.Pinball(_s, _v.Wallet);   // 미션(쏜 구슬)과 업적(쏜 구슬, 한 묶음, 고리, 피버, 뽑기권) (U5-d)
            PinballContent.Attach(this, _frame, () => _v.Board.Sim.Balls.Count > 0 || _v.Board.Queue.Count > 0);   // 잭팟 띠와 시작 연출 (U5-d2)
            _v.Dom = OnDom;
            _v.Toast = Toast;
            _v.Settled = keep => Finish();
            int frames = (int)_s.Pinball.BgFrames;
            Texture2D first = null;
            for (int k = 0; k < frames && first == null; k++) first = art != null ? art.PinballBg(k) : null;
            if (first != null)
            {
                _v.BgCount = frames;
                _v.BgW = first.width;
                _v.BgH = first.height;
            }
            _canvas.Bg = BgAt;
            _before = ResultView.Snapshot(_s.Db, _s.Save);   // HTML goPinball의 pinInfo (정산이 쓴다)
            _v.LastFrame = GameApp.NowMs - 1000.0 / 60;   // HTML은 앞 화면에서 이어 오므로 첫 장도 한 장의 시간이다
            if (!_v.Enter())
            {
                SceneManager.LoadScene(SceneNames.Lobby);
                return;
            }
            _mcTxt.text = "×" + JsNum.ToString(_v.ShotMultNow);
            RefreshControls();
            _started = true;
        }

        // HTML pinBgFrame: 안 풀린 컷은 앞 컷으로
        Texture2D BgAt(int k)
        {
            if (art == null || _v == null || _v.BgCount <= 0) return null;
            for (int j = 0; j < _v.BgCount; j++)
            {
                Texture2D t = art.PinballBg((k + _v.BgCount - j) % _v.BgCount);
                if (t != null) return t;
            }
            return null;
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
            f.AddToClassList("pd-pinball");
            Abs(f, "lobby-main");
            _gold = Chip(f, "gold");
            _box = Chip(f, "box");
            _ticket = Chip(f, "ticket");

            // 전광판
            _sign = Abs(f, "pin-sign");
            for (int i = 0; i < 3; i++)
            {
                _reels[i] = Txt(_sign, "pin-reel" + i, "", "pd-abs", "pd-reel");
            }
            _msg = Txt(_sign, "pin-msg", "");
            Txt(_sign, "pin-wait", "대기");
            for (int i = 0; i < 4; i++) _pips[i] = Abs(_sign, "pin-pip" + i, "pd-pip");

            // 판: 바탕(그림), 캔버스, 머리의 배수, 피버 띠
            _view = Abs(f, "pin-view");
            _view.pickingMode = PickingMode.Ignore;
            try
            {
                _view.style.backgroundImage = new StyleBackground(Gradient(ViewBg, 704, 948));
            }
            catch (FormatException e)
            {
                Debug.LogWarning("[PD] 핀볼 판 바탕을 그리지 못했다: " + e.Message);
            }
            _canvas = new Canvas2DView();
            _canvas.name = "pin-canvas";
            _canvas.AddToClassList("pd-abs");
            f.Add(_canvas);
            _mult = Txt(f, "pin-mult", "", "pd-abs");
            _feverBox = Abs(f, "pin-fever", "hidden");
            _feverBox.pickingMode = PickingMode.Ignore;
            _feverTxt = Txt(_feverBox, "pin-fever-txt", "");

            // 발사부
            Abs(f, "pin-rule");
            _leave = Btn(f, "pin-leave", OnLeave);          // HTML 표시는 class "off"로 시작하지만 첫 화면이 곧 정한다 (화면 모형은 빈 class에서 센다)
            _leave.text = "로비로";
            _fire = Abs(f, "pin-fire", "shot");
            _fireLabel = Txt(_fire, "pin-fire-label", "발사");
            _fireSub = Txt(_fire, "pin-fire-sub", "");
            _fire.RegisterCallback<PointerDownEvent>(e =>
            {
                if (_v == null || _leaving) return;
                _v.HoldStart(e.pointerId, GameApp.NowMs);
                _fire.CapturePointer(e.pointerId);
            });
            _fire.RegisterCallback<PointerUpEvent>(e => { if (_v != null) _v.HoldEnd(e.pointerId); _fire.ReleasePointer(e.pointerId); });
            _fire.RegisterCallback<PointerCancelEvent>(e => { if (_v != null) _v.HoldEnd(e.pointerId); });
            _fire.RegisterCallback<PointerCaptureOutEvent>(e => { if (_v != null) _v.HoldEnd(e.pointerId); });
            _lockBar = Abs(f, "pin-lockbar", "hidden");
            _lockBar.pickingMode = PickingMode.Ignore;
            _lockFill = Abs(_lockBar, "pin-lockfill");
            Abs(f, "pin-burst");
            _multCycle = Btn(f, "pin-multcycle", OnMultCycle);
            Txt(_multCycle, "pin-mc-small", "발사 배수");
            _mcTxt = Txt(_multCycle, "pin-mc-txt", "×1");

            // 아래 줄: 소리, 배속, 구슬, 기록 (로비와 같은 자리)
            _soundBtn = Btn(f, "sound-btn", () => { LobbyActions.ToggleSound(_s); RefreshControls(); }, "pd-mini");
            _speedBtn = Btn(f, "speed-btn", () => { LobbyActions.CycleSpeed(_s); RefreshControls(); }, "pd-mini", "pd-disp");
            VisualElement pill = Abs(f, "ball-pill");
            Paint.Icon(pill, "ball");
            _ballTxt = Txt(pill, "ball-txt", "", "pd-disp");
            Button bench = Btn(f, "bench-btn", () => Toast(LobbyActions.Soon().Toast), "pd-mini");
            bench.text = "기록";
            bench.EnableInClassList("hidden", !_s.View.TestMode);   // HTML: $('benchBtn').hidden = !TEST (로비·던전과 같이 시험 모드에서만)

            BuildResult(f);
            foreach (string n in new[] { "pin-sign", "pin-view", "pin-canvas", "pin-mult", "pin-fever", "pin-rule", "pin-leave", "pin-fire", "pin-lockbar", "pin-burst", "pin-multcycle" })
            {
                VisualElement e = f.Q(n);
                if (e != null) _pinOnly.Add(e);
            }

            _toast = Txt(f, "toast", "", "pd-abs", "hidden");
            _popLayer = Abs(f, "meta-pop", "hidden");          // 정산의 상자 열기 팝업 (판 사이 화면의 팝업과 같은 모양)
        }

        // 정산 (#viewResult)
        void BuildResult(VisualElement f)
        {
            _resBox = Abs(f, "res", "hidden");
            Txt(_resBox, "res-title", "정산");
            _resLine = Txt(_resBox, "res-line", "");
            _resTiles = new VisualElement { name = "res-tiles" };
            _resBox.Add(_resTiles);
            _resBoxes = new VisualElement { name = "res-boxes" };
            _resBoxes.AddToClassList("hidden");
            _resBox.Add(_resBoxes);
            _resFirst = Txt(_resBox, "res-first", "", "hidden");
            _resFirst.enableRichText = true;
            var acct = new VisualElement { name = "res-acct" };
            _resBox.Add(acct);
            _lvBadge = Txt(acct, "res-lvbadge", "Lv.1");
            var bar = new VisualElement { name = "res-bar" };
            acct.Add(bar);
            _barFill = new VisualElement { name = "res-barfill" };
            bar.Add(_barFill);
            _lvMsg = Txt(acct, "res-lvmsg", "");
            _resHint = Txt(_resBox, "res-hint", "동료를 늘리면 더 깊이 갈 수 있어요", "hidden");
            var btns = new VisualElement { name = "res-btns" };
            _resBox.Add(btns);
            _resOpen = new Button(OnResOpen) { name = "res-open" };
            _resOpen.AddToClassList("pd-resbtn");
            btns.Add(_resOpen);
            _resGacha = new Button(OnResGacha) { name = "res-gacha" };
            _resGacha.AddToClassList("pd-resbtn");
            _resGacha.AddToClassList("main");
            btns.Add(_resGacha);

            _resSide = Btn(f, "res-side", () => SceneManager.LoadScene(SceneNames.Lobby), "pd-hide");
            _resSideSmall = Txt(_resSide, "res-side-small", "돌아가기");
            _resSideTxt = Txt(_resSide, "res-side-txt", "로비");
            _resFire = Btn(f, "res-fire", OnNextSortie, "pd-hide");
            _resFireLabel = Txt(_resFire, "res-fire-label", "다음 출격");
            _resFireSub = Txt(_resFire, "res-fire-sub", "");
        }

        Label Chip(VisualElement f, string id)
        {
            VisualElement c = Abs(f, "chip-" + id, "pd-chip");
            Paint.Icon(c, id);
            return Txt(c, "", "", "pd-chip-val");
        }

        static Texture2D Gradient(string css, int w, int h)
        {
            byte[] topDown = CssGradient.Render(css, w, h);
            var flipped = new byte[topDown.Length];              // 유니티의 그림은 아래 줄부터
            int row = w * 4;
            for (int y = 0; y < h; y++) Buffer.BlockCopy(topDown, y * row, flipped, (h - 1 - y) * row, row);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.LoadRawTextureData(flipped);
            t.Apply();
            return t;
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
            if (_res != null && _resAt >= 0)
            {
                if (_res.Pending)
                {
                    _res.Advance(now - _resAt);              // 막대가 차고 레벨이 오른다 (HTML의 requestAnimationFrame, setTimeout 650ms)
                    RefreshLevel();
                }
                return;
            }
            if (!_started || _leaving) return;
            _v.Frame(now);
            if (_leaving) return;
            _canvas.Set(_v.Canvas.Cmds);
            // 핀볼에서 들어오는 재화는 바뀐 것만 알리고 1초에 한 번 쓴다 (HTML touchSave)
            CurState c = _s.Save.Cur;
            double sig = c.Ball * 1e-3 + c.Gold + c.Exp * 7 + c.Box * 13 + c.Ticket * 17;
            if (sig != _lastSig)
            {
                _lastSig = sig;
                _s.Touch();
            }
        }

        void RefreshControls()
        {
            LobbyView v = LobbyView.From(_s);
            _soundBtn.text = v.SoundText;
            _speedBtn.text = v.SpeedText;
        }

        // ───── 화면의 DOM 쓰기 → UI ─────

        void OnDom(string[] e)
        {
            string kind = e[0], id = e[1];
            switch (kind)
            {
                case "text": OnText(id, e[2]); break;
                case "cls": OnCls(id, e[2], e[3] == "1"); break;
                case "class":
                    if (id == "sign")
                    {
                        _sign.EnableInClassList("spinning", e[2].Contains(" spinning"));
                        _sign.EnableInClassList("fever", e[2].Contains(" fever"));
                        _sign.EnableInClassList("win", e[2].Contains(" win"));
                    }
                    else if (id == "fire")
                    {
                        _fire.EnableInClassList("wait", e[2].Contains(" wait"));
                        _fire.EnableInClassList("lock", e[2].Contains(" lock"));
                        _fire.EnableInClassList("shot", e[2].Contains(" shot"));
                        _lockBar.EnableInClassList("hidden", !e[2].Contains(" lock"));
                    }
                    break;
                case "disabled":
                    if (id == "leaveBtn") _leave.SetEnabled(e[2] == "0");
                    else if (id == "multCycle") _multCycle.SetEnabled(e[2] == "0");
                    break;
                case "style":
                    if (id == "fire" && e[2] == "--lockp")
                    {
                        double p = JsNum.Parse(e[3]);
                        _lockFill.style.width = new Length((float)(Math.Max(0, Math.Min(1, p)) * 100), LengthUnit.Percent);
                    }
                    break;
            }
        }

        void OnText(string id, string v)
        {
            switch (id)
            {
                case "reel0":
                case "reel1":
                case "reel2":
                {
                    Label r = _reels[id[4] - '0'];
                    r.text = v;
                    r.EnableInClassList("sym-7", v == "7");
                    r.EnableInClassList("sym-dia", v == "◆");
                    r.EnableInClassList("sym-tri", v == "▲");
                    break;
                }
                case "signMsg": _msg.text = v; break;
                case "pinMult": _mult.text = v; break;
                case "feverStrip": _feverTxt.text = v; break;
                case "fireLabel": _fireLabel.text = v; break;
                case "fireSub": _fireSub.text = v; break;
                case "wGold": _gold.text = v; break;
                case "wBox": _box.text = v; break;
                case "wTicket": _ticket.text = v; break;
                case "wBalls": _ballTxt.text = v; break;
            }
        }

        void OnCls(string id, string c, bool on)
        {
            if (id.StartsWith("pip", StringComparison.Ordinal) && c == "on") _pips[id[3] - '0'].EnableInClassList("on", on);
            else if (id == "viewBoard") _mult.EnableInClassList(c == "is-spinning" ? "spinning" : "fever", on);
            else if (id == "leaveBtn" && c == "off") _leave.EnableInClassList("off", on);
            else if (id == "feverStrip" && c == "on") _feverBox.EnableInClassList("hidden", !on);
            else if (c == "tight")
            {
                if (id == "wGold") _gold.EnableInClassList("tight", on);
                else if (id == "wBox") _box.EnableInClassList("tight", on);
                else if (id == "wTicket") _ticket.EnableInClassList("tight", on);
            }
        }

        // ───── 버튼 ─────

        void OnMultCycle()
        {
            if (_v == null || !_v.CycleMult()) return;               // 판이 쉴 때만 (W-6)
            _mcTxt.text = "×" + JsNum.ToString(_v.ShotMultNow);
            _s.Touch();
        }

        // HTML: 핀볼이고 로비로가 보이고 판이 쉬면 정산 (toResult)
        void OnLeave()
        {
            if (_v == null || !_v.Board.LeaveShown || _v.Board.PinBusy) return;
            _v.Leave();
            Finish();
        }

        // 정산 (HTML toResult → scn_result). 보여 줄 것이 없으면 로비로 (L-5)
        void Finish()
        {
            if (_leaving) return;
            _leaving = true;
            _s.SaveNow(GameApp.NowMs);
            _res = new ResultView();
            if (!_res.Open(_s.Db, _s.Save, _before, _s.LastRun, _s.Chain))
            {
                SceneManager.LoadScene(SceneNames.Lobby);
                return;
            }
            _s.SaveNow(GameApp.NowMs);                       // 상자를 처음 받은 표시 (flag.box_first)
            ShowResult();
        }

        void ShowResult()
        {
            foreach (VisualElement e in _pinOnly) e.EnableInClassList("pd-hide", true);
            _resBox.EnableInClassList("hidden", false);
            _resSide.EnableInClassList("pd-hide", false);
            _resFire.EnableInClassList("pd-hide", false);
            ResultView r = _res;
            _resLine.text = r.Line;
            _resTiles.Clear();
            string[] names = { "골드", "경험치", "상자", "뽑기권" }, icos = { "gold", "exp", "box", "ticket" };
            double[] vals = { r.Gold, r.Exp, r.Box, r.Ticket };
            for (int i = 0; i < 4; i++) Tile(icos[i], names[i], "+" + GameRules.FmtNum(vals[i]), false);
            Tile("ball", "남은 구슬", GameRules.FmtNum(r.Left), true);
            _resBoxes.Clear();
            foreach (KeyValuePair<string, double> k in r.Kinds)
            {
                var row = new VisualElement();
                row.AddToClassList("pd-resbox");
                Paint.Icon(row, k.Key);
                string part = k.Key.Substring(4), name;
                Txt(row, null, (r.PartName.TryGetValue(part, out name) ? name : part) + " " + GameRules.FmtNum(k.Value));
                _resBoxes.Add(row);
            }
            _resBoxes.EnableInClassList("hidden", r.Kinds.Count == 0);
            _resFirst.text = RichOf(r.First);
            _resFirst.EnableInClassList("hidden", r.First.Length == 0);
            _resHint.EnableInClassList("hidden", !r.Stuck);
            _resOpen.text = "상자 열기 (" + GameRules.FmtNum(_s.Save.Cur.Box) + ")";
            _resOpen.EnableInClassList("hidden", !r.ShowOpen);
            _resOpen.EnableInClassList("glow", r.FirstBox);
            _resGacha.text = "뽑기 (" + GameRules.FmtNum(_s.Save.Cur.Ticket) + "장)";
            _resGacha.EnableInClassList("hidden", !r.ShowGacha);
            _resFireLabel.text = r.MainLabel;
            _resFireSub.text = r.MainSub;
            _resFire.EnableInClassList("auto", r.MainClass == "auto");
            _resFire.EnableInClassList("wait", r.MainClass == "wait");
            _resAt = GameApp.NowMs;
            RefreshLevel();
        }

        void Tile(string ico, string name, string value, bool wide)
        {
            var t = new VisualElement();
            t.AddToClassList("pd-tile");
            if (wide) t.AddToClassList("wide");
            var dt = new VisualElement();
            dt.AddToClassList("pd-tile-dt");
            Paint.Icon(dt, ico);
            Txt(dt, null, name);
            t.Add(dt);
            Txt(t, null, value, "pd-tile-dd");
            _resTiles.Add(t);
        }

        void RefreshLevel()
        {
            _lvBadge.text = "Lv." + _res.LvText;
            _lvMsg.text = _res.LvMsg;
            _barFill.EnableInClassList("anim", _res.BarAnimate);
            _barFill.style.width = new Length((float)Math.Max(0, Math.Min(100, _res.BarPct)), LengthUnit.Percent);
        }

        // 첫 클리어 줄의 HTML(<b>, <span class="tag-first">) → 글
        static string RichOf(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string s = html.Replace("<span class=\"tag-first\">", "<color=#ff6fb5>").Replace("</span>", "</color>");
            return s;
        }

        // ───── 정산의 상자 열기와 뽑기 (U4-f6) ─────

        bool PopShown
        {
            get { return _ms != null && _ms.Pop != null; }
        }

        // HTML $('resOpen') click: tap(); openBoxPicker()
        void OnResOpen()
        {
            if (_res == null || PopShown) return;
            _ms = MetaSession.Of(_s);
            _ms.Clock = () => GameApp.NowMs;
            DoPop(_ms.OpenBoxPicker());
        }

        // 팝업의 버튼을 누른 결과: 알림, 상자를 열었으면 [상자 열기]와 재화 줄을 다시 쓰고(HTML openBox의 then), 팝업을 다시 그린다
        void DoPop(MetaResult r)
        {
            Toast(r.Toast);
            if (r.Opened && _res != null)
            {
                _res.BoxOpened(_s.Save);
                _resOpen.text = ResultView.OpenText(_s.Save);
                _resOpen.EnableInClassList("hidden", !_res.ShowOpen);
                LobbyView lv = LobbyView.From(_s);           // HTML renderHud: 재화 줄은 저장을 따른다 (열린 상자, 자동 판매의 골드)
                _gold.text = lv.Gold;
                _gold.EnableInClassList("tight", lv.GoldTight);
                _box.text = lv.Box;
                _box.EnableInClassList("tight", lv.BoxTight);
                _ticket.text = lv.Ticket;
                _ticket.EnableInClassList("tight", lv.TicketTight);
            }
            MetaPopUi.Render(_popLayer, _ms, DoPop);
        }

        // HTML #resGacha[data-go=gacha]: tap(); setPhase('gacha'). 뽑기 화면은 로비 장면의 덮개라 로비를 켜고 연다
        void OnResGacha()
        {
            if (PopShown) return;
            LobbyAction a = LobbyActions.ToMeta(_s, "gacha");
            SceneManager.LoadScene(a.Scene);
        }

        // 다음 출격 (HTML mainAction의 정산 갈래: sortie)
        void OnNextSortie()
        {
            LobbyAction a = LobbyActions.Sortie(_s);
            if (a.Toast != null) Toast(a.Toast);
            if (a.Scene != null) SceneManager.LoadScene(a.Scene);
        }

        void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text;
            _toast.EnableInClassList("hidden", false);
            _toastUntil = GameApp.NowMs + ToastMs;
        }
    }
}
