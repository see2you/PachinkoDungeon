using System;
using System.Collections.Generic;
using PD.Core;

namespace PD.Game
{
    /// <summary>
    /// 로딩 막대가 따르는 것 (HTML game.js의 <c>LOADQ = { total: 1, done: 0 }</c>). 처음의 1은 <see cref="IntroFlow"/>가 켤 때 600ms 뒤에 채우는 몫이다
    /// (HTML: 캐릭터 그림(WebP)이 풀리는 때). 그림 하나를 부르기 시작하면 Total을, 다 불렀거나 못 불렀으면 Done을 하나 올린다.
    /// </summary>
    public sealed class LoadQueue
    {
        public int Total = 1;
        public int Done;
    }

    /// <summary>인트로 → 로딩 → 로비의 자리 (HTML <c>gate</c>: 'intro', 'loading', null).</summary>
    public enum IntroGate
    {
        Intro,
        Loading,
        Lobby,
    }

    /// <summary>
    /// 인트로 → 로딩 → 로비 (HTML game.js의 <c>hideBoot()</c>와 <c>pinBgFrame</c>, Art/UI/screens/08_인트로, 16차 1.1).
    /// <list type="bullet">
    /// <item>만들 때(= <c>hideBoot()</c>, 켜기가 끝난 때): 600ms 뒤 로비를 다시 그리고 <c>LOADQ.done++</c>. 사제 배경을 1000 / 15ms마다 지금 때의 컷으로 (로비가 보이면 멈춘다).</item>
    /// <item>인트로를 누르면(<see cref="Tap"/>): 인트로를 끄고 로딩을 켜고 팁 하나를 고른다 (<c>TIPS[Math.floor(Math.random() * TIPS.length)]</c>).
    /// 60ms마다 막대: 다 받기 전에는 받은 몫(최대 97%), 다 받으면 0.4초 안에 채운다. 100%면 120ms 뒤 로딩을 끄고 로비를 그리고, 500ms 뒤 dailyCheck.</item>
    /// </list>
    /// 타이머는 브라우저처럼 ms를 정수로 자르고(<c>1000 / 15</c> → 66), <see cref="Advance"/>가 때가 된 것을 때의 차례로(같으면 먼저 만든 것) 돌린다.
    /// 반복 타이머의 다음 때는 앞의 때 + 간격이고 이미 지난 때는 건너뛴다. 타이머 안의 <c>performance.now()</c>는 <see cref="Advance"/>에 준 때다.
    /// 화면(BootScreen)은 이것이 정한 것(<see cref="IntroOn"/>, <see cref="LoadOn"/>, <see cref="Tip"/>, <see cref="Pct"/>, <see cref="BgFrame"/>)을 그리기만 한다.
    /// 확인: Tests/Golden/u4c_intro.json의 flows (game.js의 줄을 node로 돌린 것).
    /// </summary>
    public sealed class IntroFlow
    {
        /// <summary>HTML TIPS (토이: 시스템·콘텐츠의 문구가 오기 전). <c>&lt;b&gt;</c>는 금색 굵은 글 (<c>#load .ltip b</c>).</summary>
        public static readonly string[] Tips =
        {
            "연발을 올리면 한 번에 여러 발을 쏜다. <b>구슬은 그만큼 준다.</b>",
            "같은 파츠·같은 등급의 장비는 능력치가 같다. <b>모양만 다르다.</b>",
            "피버는 구슬이 다 떨어지면 지워진다. <b>남겨 두지 말고 써라.</b>",
            "덱 무대의 발밑 타일 색이 그 용자의 <b>등급</b>이다.",
        };

        sealed class Timer
        {
            public int Id;
            public double Due;
            public double Every;
            public Action Run;
        }

        readonly LoadQueue _q;
        readonly int _frames;
        readonly double _fps;
        readonly Func<int, bool> _ready;
        readonly List<Timer> _timers = new List<Timer>();
        readonly int[] _bgSrc = { -1, -1 };
        int _seq;
        double _now;
        IntroGate _lastGate;
        int _spin;
        double _shown, _fullAt;
        int _tick;

        /// <summary>일어난 일 (확인용): [때, 종류, 값]. 종류는 기준 결과와 같다 (bg0, bg1, tap, audio, introOff, loadOn, tip, gate, width, pct, render, loadOff, daily).</summary>
        public readonly List<object[]> Log = new List<object[]>();
        /// <summary>일어난 일을 <see cref="Log"/>에 적는가 (게임에서는 끈다).</summary>
        public bool Logging;

        public IntroGate Gate { get; private set; }
        /// <summary>인트로가 보인다 (<c>#intro.on</c>).</summary>
        public bool IntroOn { get; private set; }
        /// <summary>로딩이 보인다 (<c>#load.on</c>).</summary>
        public bool LoadOn { get; private set; }
        /// <summary>고른 팁의 번호 (<see cref="Tips"/>). 누르기 전에는 -1.</summary>
        public int Tip { get; private set; }
        /// <summary>막대 (<c>Math.round(shown * 100)</c>). 첫 tick 전에는 0 (HTML의 처음 글 "0%").</summary>
        public double Pct { get; private set; }
        /// <summary>인트로와 로딩의 배경 컷 (0부터). 아직 없으면 -1 (그림 없이 바탕색).</summary>
        public int BgFrame
        {
            get { return _bgSrc[0]; }
        }

        /// <summary>로비를 다시 그릴 때 (<c>RENDER[phase]()</c>: 600ms 뒤, 로딩을 끈 때).</summary>
        public event Action Render;
        /// <summary>소리를 깨울 때 (<c>wakeAudio()</c>: 인트로를 누른 때).</summary>
        public event Action WakeAudio;
        /// <summary>켰을 때의 차례 (<c>dailyCheck</c>: 로딩을 끈 뒤 500ms. 지속 콘텐츠는 U5).</summary>
        public event Action DailyCheck;

        /// <summary>
        /// = <c>hideBoot()</c>. <paramref name="queue"/>는 <c>LOADQ</c> (부르기 시작한 그림을 이미 Total에 넣은 것),
        /// 배경 컷은 <paramref name="frames"/>개(<c>CFG.bg_frames || 0</c>)이고 <paramref name="ready"/>(k)는 k번 컷이 다 풀렸는가
        /// (<c>im.complete &amp;&amp; im.naturalWidth</c>), <paramref name="bgFps"/>는 <c>CFG.bg_fps</c> (0이면 15).
        /// </summary>
        public IntroFlow(LoadQueue queue, int frames, double bgFps, Func<int, bool> ready, double nowMs, bool logging = false)
        {
            _q = queue;
            _frames = frames;
            _fps = bgFps;
            _ready = ready;
            _now = nowMs;
            Logging = logging;
            Gate = IntroGate.Intro;
            _lastGate = Gate;
            IntroOn = true;
            Tip = -1;
            SetTimeout(delegate
            {
                Render?.Invoke();
                L("render");
                _q.Done++;
            }, 600);
            _spin = SetInterval(Spin, 1000.0 / 15);
            AfterCallback();
        }

        /// <summary>인트로를 눌렀다 (<c>$('intro')</c>의 click: 인트로 어디를 눌러도 된다).</summary>
        public void Tap(double nowMs, IRandom rand)
        {
            _now = nowMs;
            L("tap");
            OnClick(rand);
            AfterCallback();
        }

        /// <summary>때를 <paramref name="nowMs"/>(<c>performance.now()</c>)로 옮기고 때가 된 타이머를 돌린다.</summary>
        public void Advance(double nowMs)
        {
            _now = nowMs;
            for (;;)
            {
                Timer best = null;
                foreach (Timer x in _timers)
                    if (x.Due <= nowMs && (best == null || x.Due < best.Due || (x.Due == best.Due && x.Id < best.Id))) best = x;
                if (best == null) return;
                if (best.Every > 0)
                {
                    do best.Due += best.Every;
                    while (best.Due <= nowMs);
                }
                else _timers.Remove(best);
                best.Run();
                AfterCallback();
            }
        }

        /// <summary>
        /// HTML <c>pinBgFrame(now)</c>: 지금 때의 컷 <c>k = Math.floor(now / 1000 * (CFG.bg_fps || 15)) % n</c>. 아직 안 풀린 컷이면 앞의 컷으로 거슬러 간다.
        /// 하나도 없으면 -1.
        /// </summary>
        public static int PickFrame(double nowMs, int frames, double bgFps, Func<int, bool> ready)
        {
            if (frames <= 0) return -1;
            double fps = bgFps != 0 && !double.IsNaN(bgFps) ? bgFps : 15;   // CFG.bg_fps || 15
            double k = Math.Floor(nowMs / 1000 * fps) % frames;
            for (int j = 0; j < frames; j++)
            {
                double idx = (k + frames - j) % frames;
                if (double.IsNaN(idx) || idx < 0) return -1;    // (fps가 무한이거나 음수: 배열에 없는 칸. HTML은 여기서 멈춘다)
                if (ready((int)idx)) return (int)idx;
            }
            return -1;
        }

        void Spin()
        {
            if (Gate == IntroGate.Lobby)
            {
                ClearInterval(_spin);
                return;
            }
            int k = PickFrame(_now, _frames, _fps, _ready);
            if (k < 0) return;
            for (int i = 0; i < 2; i++)
            {
                if (_bgSrc[i] == k) continue;
                _bgSrc[i] = k;
                L("bg" + i, (double)k);
            }
        }

        void OnClick(IRandom rand)
        {
            if (Gate != IntroGate.Intro) return;
            Gate = IntroGate.Loading;
            WakeAudio?.Invoke();
            L("audio");
            IntroOn = false;
            L("introOff");
            LoadOn = true;
            L("loadOn");
            Tip = (int)Math.Floor(rand.Next() * Tips.Length);
            L("tip", (double)Tip);
            _shown = 0;
            _fullAt = 0;
            _tick = SetInterval(Tick, 60);
        }

        void Tick()
        {
            double real = _q.Total != 0 ? (double)_q.Done / _q.Total : 1, now = _now;
            if (real >= 1 && _fullAt == 0) _fullAt = now;
            double want = _fullAt != 0
                ? JsMath.Min(1, _shown + (1 - _shown) * JsMath.Min(1, (now - _fullAt) / 400) + 0.01)
                : JsMath.Min(0.97, real);
            _shown = JsMath.Max(_shown, want);
            Pct = JsMath.Round(_shown * 100);
            string pc = JsNum.ToString(Pct) + "%";
            L("width", pc);
            L("pct", pc);
            if (_shown >= 1)
            {
                ClearInterval(_tick);
                Gate = IntroGate.Lobby;
                SetTimeout(delegate
                {
                    LoadOn = false;
                    L("loadOff");
                    Render?.Invoke();
                    L("render");
                    SetTimeout(delegate
                    {
                        DailyCheck?.Invoke();
                        L("daily");
                    }, 500);
                }, 120);
            }
        }

        void AfterCallback()
        {
            if (Gate == _lastGate) return;
            _lastGate = Gate;
            L("gate", Gate == IntroGate.Intro ? "intro" : Gate == IntroGate.Loading ? "loading" : "null");
        }

        int SetTimeout(Action run, double ms)
        {
            return Add(run, ms, false);
        }

        int SetInterval(Action run, double ms)
        {
            return Add(run, ms, true);
        }

        int Add(Action run, double ms, bool every)
        {
            double iv = Math.Truncate(ms);            // WebIDL long: 1000 / 15 → 66
            var t = new Timer { Id = ++_seq, Due = _now + iv, Every = every ? iv : 0, Run = run };
            _timers.Add(t);
            return t.Id;
        }

        void ClearInterval(int id)
        {
            _timers.RemoveAll(t => t.Id == id);
        }

        void L(string kind)
        {
            if (Logging) Log.Add(new object[] { _now, kind });
        }

        void L(string kind, object value)
        {
            if (Logging) Log.Add(new object[] { _now, kind, value });
        }
    }
}
