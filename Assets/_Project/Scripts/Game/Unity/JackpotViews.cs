using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 잭팟 타임의 보이는 것 (U5-d2): 로비의 띠(#jpBand: 덱 카드 위, 누르면 선물 또는 핀볼), 핀볼의 띠(#jpStrip: 판 위),
    /// 시간대마다 한 번의 시작 연출. 글과 때는 <see cref="ContentLobby"/>(테스트), 모양은 content.uss의 #jp-…(index.html의 .jpband, .jpstrip).
    /// 시작 연출은 HTML의 캔버스 연출(fx_jackpot.js, 1.8초·띠만 0.8초, 누르면 건너뜀) 대신 글자 판이 나타났다 사라지는 것으로 줄였다.
    /// </summary>
    public sealed class JackpotViews
    {
        readonly ContentLobby _m;
        readonly Button _band;
        readonly Label _bandTxt, _bandSub, _gift, _strip, _fxTitle, _fxSub;
        readonly VisualElement _fx;
        double _fxEnd = -1, _fxDur = 1;
        Action _fxDone;

        /// <summary>lobby: 로비의 띠를 만든다, 아니면 핀볼의 띠.</summary>
        public JackpotViews(VisualElement frame, ContentLobby m, bool lobby)
        {
            _m = m;
            if (lobby)
            {
                _band = new Button(delegate { _m.BandTap(); });
                _band.name = "jp-band";
                _band.text = "";
                _band.AddToClassList("pd-abs");
                _band.AddToClassList("hidden");
                _bandTxt = Text(_band, "jp-band-txt");
                _bandSub = Text(_band, "jp-band-sub");
                _gift = Text(_band, "jp-gift");
                _gift.text = "선물 받기";
                frame.Add(_band);
            }
            else
            {
                _strip = new Label("");
                _strip.name = "jp-strip";
                _strip.AddToClassList("pd-abs");
                _strip.AddToClassList("hidden");
                _strip.pickingMode = PickingMode.Ignore;
                frame.Add(_strip);
            }
            _fx = new VisualElement();
            _fx.name = "jp-fx";
            _fx.AddToClassList("pd-abs");
            _fx.AddToClassList("hidden");
            _fxTitle = Text(_fx, "jp-fx-title");
            _fxTitle.text = "잭팟 타임";
            _fxSub = Text(_fx, "jp-fx-sub");
            _fx.RegisterCallback<PointerDownEvent>(delegate { Skip(); });
            frame.Add(_fx);
        }

        static Label Text(VisualElement parent, string name)
        {
            var l = new Label("");
            l.name = name;
            l.pickingMode = PickingMode.Ignore;
            parent.Add(l);
            return l;
        }

        /// <summary><see cref="ContentLobby.OnBand"/>.</summary>
        public void Band(JpBandView v)
        {
            if (_band != null)
            {
                _band.EnableInClassList("hidden", v.Hidden);
                _band.EnableInClassList("on", v.On);
                _bandTxt.text = v.Txt;
                _bandSub.text = v.Sub;
                _gift.EnableInClassList("hidden", !v.Gift);
            }
            if (_strip != null)
            {
                _strip.EnableInClassList("hidden", v.StripHidden);
                _strip.text = v.StripText;
            }
        }

        /// <summary><see cref="ContentLobby.OnJackpotFx"/>: full은 화면 가운데 글자 판 1.8초, band는 띠만 0.8초. 끝나면 done.</summary>
        public void Fx(string mode, Action done)
        {
            Finish();
            _fxDone = done;
            _fxDur = mode == "band" ? 800 : 1800;
            _fxEnd = GameApp.NowMs + _fxDur;
            _fxSub.text = "골드·경험치 ×" + ContentLobby.Mtxt(PD.Core.Content.ContentRules.JpCfg(_m.Db).Mult);
            _fx.EnableInClassList("band", mode == "band");
            _fx.EnableInClassList("hidden", false);
            _fx.style.opacity = 1f;
        }

        void Skip()
        {
            if (_fxEnd < 0) return;
            double t = GameApp.NowMs + 120;
            if (t < _fxEnd) _fxEnd = t;
        }

        void Finish()
        {
            if (_fxEnd < 0) return;
            _fxEnd = -1;
            _fx.EnableInClassList("hidden", true);
            Action d = _fxDone;
            _fxDone = null;
            if (d != null) d();
        }

        /// <summary>매 프레임: 연출이 사라지고 끝나면 done.</summary>
        public void Update()
        {
            if (_fxEnd < 0) return;
            double left = _fxEnd - GameApp.NowMs;
            if (left <= 0)
            {
                Finish();
                return;
            }
            _fx.style.opacity = (float)Math.Min(1.0, left / Math.Min(400.0, _fxDur));
        }
    }

    /// <summary>
    /// 핀볼 장면의 지속 콘텐츠 (U5-d2): 판 위의 잭팟 띠와 시작 연출(판에 구슬이 있으면 띠만). <see cref="PinballScreen"/>이 켤 때 <see cref="Attach"/>로 붙인다.
    /// 1초마다의 일은 <see cref="ContentClock"/>이 한다 (HTML ccTick의 핀볼 갈래: renderJackpot, jackpotFxCheck).
    /// </summary>
    public sealed class PinballContent : MonoBehaviour
    {
        public static PinballContent Current { get; private set; }

        ContentLobby _m;
        JackpotViews _jp;
        Func<bool> _ballsInPlay;

        public static PinballContent Attach(MonoBehaviour host, VisualElement frame, Func<bool> ballsInPlay)
        {
            var c = host.gameObject.AddComponent<PinballContent>();
            c.Init(frame, ballsInPlay);
            return c;
        }

        void Init(VisualElement frame, Func<bool> ballsInPlay)
        {
            _m = ContentGame.Of(GameApp.Session);
            if (_m == null) return;
            _ballsInPlay = ballsInPlay;
            _jp = new JackpotViews(frame, _m, false);
            _m.OnBand = _jp.Band;
            _m.OnJackpotFx = _jp.Fx;
            _m.Phase = "pinball";
            _m.PopOpen = false;
            Current = this;
            _m.ForceBand();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_m == null) return;
            _m.OnBand = null;
            _m.OnJackpotFx = null;
            _m.Phase = "other";
        }

        void Update()
        {
            if (_jp != null) _jp.Update();
        }

        /// <summary>1초마다 (<see cref="ContentClock"/>).</summary>
        public void PinballTick()
        {
            if (_m == null) return;
            _m.Phase = "pinball";
            _m.BallsInPlay = _ballsInPlay != null && _ballsInPlay();
            _m.RenderJackpot();
            _m.JackpotFxCheck();
        }
    }
}
