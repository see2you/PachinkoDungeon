using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 인트로와 로딩의 화면 (HTML index.html의 <c>#intro</c>, <c>#load</c>). 자리와 색은 <c>Art/UI/Styles/intro.uss</c>,
    /// 그라데이션은 <see cref="IntroArt"/>의 CSS 글로 만든 그림, 무엇을 보일지는 <see cref="IntroFlow"/>가 정한다.
    /// 장면이 나타나고 사라지는 것(0.45초)과 막대가 자라는 것(0.18초)은 USS의 transition, 점과 줄무늬의 움직임은 <see cref="CssAnim"/>.
    /// </summary>
    public sealed class IntroView
    {
        const float FrameW = IntroArt.FrameW, FrameH = IntroArt.FrameH;
        /// <summary>점의 자리 (intro.uss #load-dot-*의 top).</summary>
        const double DotTop = 716;

        readonly ArtCatalog _art;
        readonly VisualElement _frame, _intro, _load, _fill, _stripe, _tap;
        readonly Image _introBg, _loadBg;
        readonly Label _pct, _tip;
        readonly VisualElement[] _dots = new VisualElement[3];
        int _bg = -1, _tipShown = -1;
        double _pctShown = -1;

        /// <summary>인트로를 누른 때 (인트로 어디를 눌러도 된다: HTML <c>$('intro')</c>의 click).</summary>
        public event Action Tapped;

        /// <summary>틀(<see cref="Ui.Frame"/>) 안에 인트로(켜짐)와 로딩(꺼짐)을 짓는다. 그림이 없으면 배경 없이 밤색 바탕이다.</summary>
        public IntroView(VisualElement frame, ArtCatalog art)
        {
            _art = art;
            _frame = frame;
            frame.AddToClassList("pd-intro");

            // 인트로
            // 누름은 인트로(어디든)와 시작 버튼만 받는다. 나머지는 모두 지나가게 둔다 (HTML: 꺼진 .scene은 pointer-events: none, 안의 것도 같다)
            _intro = Box(frame, "intro", "pd-scene", "on");       // 'on'을 먼저 붙여 처음에는 나타나는 움직임이 없다 (HTML class="scene on")
            _intro.pickingMode = PickingMode.Position;
            _introBg = Bg(_intro, "intro-bg");
            Veil(_intro, "intro-veil", IntroArt.IntroVeil);
            Box(_intro, "intro-rim");
            Text(_intro, "intro-title-1", IntroText.Title1, "pd-itext", "pd-jua", "pd-title-line");
            Text(_intro, "intro-title-2", IntroText.Title2, "pd-itext", "pd-jua", "pd-title-line");
            VisualElement sub = Box(_intro, "intro-sub");
            Box(sub, null, "pd-intro-dot");
            Text(sub, "intro-sub-text", IntroText.Sub, "pd-jua");
            Box(sub, null, "pd-intro-dot");
            VisualElement tap = _tap = Box(_intro, "intro-tap");
            tap.pickingMode = PickingMode.Position;
            Box(tap, "intro-tap-shadow");
            VisualElement face = Box(tap, "intro-tap-face");
            face.style.backgroundImage = new StyleBackground(Gradient(IntroArt.Tap, IntroArt.TapW, IntroArt.TapH));
            Text(face, "intro-tap-text", IntroText.Tap, "pd-itext", "pd-jua");
            tap.AddManipulator(new Clickable(OnTap));             // 눌린 동안 :active (그림자가 4px → 2px)
            Text(_intro, "intro-legal", IntroText.Legal, "pd-itext");
            _intro.AddManipulator(new Clickable(OnTap));

            // 로딩
            _load = Box(frame, "load", "pd-scene");
            _loadBg = Bg(_load, "load-bg");
            Veil(_load, "load-veil", IntroArt.LoadVeil);
            Text(_load, "load-title", IntroText.LoadTitle, "pd-itext", "pd-disp");
            VisualElement bar = Box(_load, "load-bar");
            _fill = Box(bar, "load-fill");
            Layer(_fill, "load-fill-gold", Gradient(IntroArt.BarGold, IntroArt.BarW, IntroArt.BarH));
            _stripe = Layer(_fill, "load-fill-stripe", StripeTexture());
            Layer(_fill, "load-fill-tip", Gradient(IntroArt.BarTip, IntroArt.TipW, IntroArt.BarH));
            _pct = Text(_load, "load-pct", IntroText.Pct0, "pd-itext", "pd-disp");
            _tip = Text(_load, "load-tip", "", "pd-itext");
            for (int i = 0; i < 3; i++) _dots[i] = Box(_load, "load-dot-" + i, "pd-load-dot");
        }

        void OnTap()
        {
            Tapped?.Invoke();
        }

        /// <summary>
        /// 지금 보일 것. <paramref name="animMs"/>는 화면을 지은 뒤로 흐른 ms (HTML의 CSS 움직임은 페이지를 연 때부터 돈다: 점, 줄무늬).
        /// </summary>
        public void Show(IntroFlow f, double animMs)
        {
            _intro.EnableInClassList("on", f.IntroOn);
            _intro.pickingMode = f.IntroOn ? PickingMode.Position : PickingMode.Ignore;
            _tap.pickingMode = f.IntroOn ? PickingMode.Position : PickingMode.Ignore;
            _load.EnableInClassList("on", f.LoadOn);
            if (f.BgFrame != _bg)
            {
                _bg = f.BgFrame;
                Texture2D t = _art != null && _bg >= 0 ? _art.PinballBg(_bg) : null;
                Place(_introBg, t, IntroArt.IntroBgX, IntroArt.IntroBgY);
                Place(_loadBg, t, IntroArt.LoadBgX, IntroArt.LoadBgY);
            }
            if (f.Tip != _tipShown && f.Tip >= 0)
            {
                _tipShown = f.Tip;
                _tip.text = IntroText.TipRich(IntroFlow.Tips[f.Tip]);
            }
            if (f.Pct != _pctShown)
            {
                _pctShown = f.Pct;
                _fill.style.width = (float)(IntroArt.BarW * f.Pct / 100);   // HTML: width = pc + '%' (막대 안쪽 318px의)
                _pct.text = PD.Core.JsNum.ToString(f.Pct) + "%";
            }
            _stripe.style.left = (float)(CssAnim.Stripe(animMs) - IntroArt.StripeTile);
            for (int i = 0; i < 3; i++)
            {
                CssAnim.Dot d = CssAnim.LoadDot(i, animMs);
                _dots[i].style.opacity = (float)d.Opacity;
                _dots[i].style.top = (float)(DotTop + d.Y);       // transform: translateY (자리에는 영향이 없다)
            }
        }

        /// <summary>로비로 넘어가는 동안: 로딩만 남겨 사라지게 하고 바탕과 누름을 비운다 (아래에 로비가 보인다).</summary>
        public void Reveal()
        {
            _frame.AddToClassList("pd-intro-leaving");
            if (_frame.parent != null) _frame.parent.AddToClassList("pd-intro-leaving");
            for (VisualElement v = _frame; v != null; v = v.parent) v.pickingMode = PickingMode.Ignore;   // 틀, 화면, 문서의 맨 위
            _intro.pickingMode = PickingMode.Ignore;
            _tap.pickingMode = PickingMode.Ignore;
        }

        // ───── 짓기 ─────

        static VisualElement Box(VisualElement parent, string name, params string[] classes)
        {
            var v = new VisualElement();
            if (name != null) v.name = name;
            foreach (string c in classes) v.AddToClassList(c);
            v.pickingMode = PickingMode.Ignore;
            parent.Add(v);
            return v;
        }

        static Label Text(VisualElement parent, string name, string text, params string[] classes)
        {
            var l = new Label(text);
            l.name = name;
            foreach (string c in classes) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            parent.Add(l);
            return l;
        }

        static Image Bg(VisualElement scene, string name)
        {
            var holder = Box(scene, null, "pd-scene-bg");
            var img = new Image();
            img.name = name;
            img.scaleMode = ScaleMode.StretchToFill;
            img.pickingMode = PickingMode.Ignore;
            img.style.position = Position.Absolute;
            img.style.display = DisplayStyle.None;
            holder.Add(img);
            return img;
        }

        /// <summary>그림을 object-fit: cover로 (그림의 크기에서 셈한다). 없으면 숨긴다.</summary>
        static void Place(Image img, Texture2D t, double px, double py)
        {
            if (t == null)
            {
                img.style.display = DisplayStyle.None;
                return;
            }
            double[] r = CssAnim.Cover(t.width, t.height, FrameW, FrameH, px, py);
            img.image = t;
            img.style.left = (float)r[0];
            img.style.top = (float)r[1];
            img.style.width = (float)r[2];
            img.style.height = (float)r[3];
            img.style.display = DisplayStyle.Flex;
        }

        static void Veil(VisualElement scene, string name, string css)
        {
            VisualElement v = Box(scene, name, "pd-veil");
            v.style.backgroundImage = new StyleBackground(Gradient(css, IntroArt.FrameW, IntroArt.FrameH));
        }

        static VisualElement Layer(VisualElement parent, string name, Texture2D tex)
        {
            VisualElement v = Box(parent, name, "pd-fill-layer");
            v.style.backgroundImage = new StyleBackground(tex);
            return v;
        }

        /// <summary>CSS 그라데이션 → 그림 (sRGB, 양선형).</summary>
        static Texture2D Gradient(string css, int w, int h)
        {
            return Upload(CssGradient.Render(css, w, h), w, h);
        }

        /// <summary>줄무늬: 44 × 10 조각을 막대 폭 + 44만큼 이어 붙인 것 (<c>background-size: 44px 100%</c>의 되풀이).</summary>
        static Texture2D StripeTexture()
        {
            int tw = IntroArt.StripeTile, h = IntroArt.BarH, w = IntroArt.BarW + IntroArt.StripeTile;
            byte[] tile = CssGradient.Render(IntroArt.BarStripe, tw, h);
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    Buffer.BlockCopy(tile, (y * tw + x % tw) * 4, px, (y * w + x) * 4, 4);
            return Upload(px, w, h);
        }

        static Texture2D Upload(byte[] topDown, int w, int h)
        {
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
    }
}
