using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PD.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Boot 장면: 인트로 → 로딩 → 로비 (HTML의 첫 화면, Art/UI/screens/08_인트로, 16차 1.1).
    /// <list type="number">
    /// <item>인트로를 바로 보인다 (HTML: 페이지를 열면 <c>#intro.on</c>). 한 번 그린 뒤 표를 고르고 검사하고 저장을 읽는다 (<see cref="GameBoot"/>, HTML <c>start()</c>).
    /// 표에 틀린 곳이 있으면 HTML처럼 게임을 열지 않고 틀린 곳을 보인다 ("표에 틀린 곳이 있습니다").</item>
    /// <item>켜기가 끝나면 <see cref="IntroFlow"/>(= <c>hideBoot()</c>)를 만든다. 로딩 막대가 따르는 것(<c>LOADQ</c>): 처음의 1(600ms 뒤),
    /// 사제 배경 컷(<c>bg_frames</c>개. 장면과 함께 이미 불렀다), 로비 장면 미리 부르기(유니티만의 것: 다 부르면 하나).</item>
    /// <item>인트로를 누르면 로딩. 막대가 차고 120ms 뒤 로딩을 끄면 로비 장면을 켜고, 이 UI는 로딩이 0.45초에 사라지는 동안 로비 위에 남았다가 지운다.</item>
    /// </list>
    /// 소리(<c>wakeAudio</c>)와 켰을 때의 차례(<c>dailyCheck</c>: 출석 등, 지속 콘텐츠)는 아직 없다 (U5).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class BootScreen : MonoBehaviour
    {
        /// <summary>로딩이 사라지는 때 (intro.uss .pd-scene의 transition 0.45s) 뒤에 이 UI를 지운다.</summary>
        const double FadeMs = 450;

        [SerializeField] TableBundleAsset tables;
        [SerializeField] ArtCatalog art;

        IntroView _view;
        IntroFlow _flow;
        LoadQueue _queue;
        AsyncOperation _lobby;
        bool _lobbyCounted;
        double _builtAt, _leftAt = -1;

        /// <summary>에디터 메뉴 <c>PD/Build Scenes</c>가 넣는다.</summary>
        public void SetTables(TableBundleAsset bundle)
        {
            tables = bundle;
        }

        /// <summary>에디터 메뉴 <c>PD/Build Scenes</c>가 넣는다 (사제 배경 컷).</summary>
        public void SetArt(ArtCatalog catalog)
        {
            art = catalog;
        }

        IEnumerator Start()
        {
            Application.targetFrameRate = 60;          // HTML은 requestAnimationFrame(화면의 주사율). 안드로이드의 기본은 30이다
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            _view = new IntroView(frame, art);
            _view.Tapped += OnTap;
            _builtAt = GameApp.NowMs;
            yield return null;                         // 한 번 그린 뒤에 읽는다

            BootResult r = null;
            Exception error = null;
            try
            {
                r = Boot();
            }
            catch (Exception e)
            {
                error = e;
            }
            if (error != null)
            {
                Debug.LogException(error);
                ShowFatal(frame, new List<string> { error.Message });
                yield break;
            }
            foreach (string note in r.Notes) Debug.Log("[PD] " + note);
            if (!r.Ok)
            {
                foreach (string e in r.Fatal) Debug.LogError("[PD] " + e);
                ShowFatal(frame, r.Fatal);
                yield break;
            }
            GameApp.Begin(r.Session);

            // = start()의 loadPinBg()와 hideBoot()
            int frames = Math.Max(0, (int)r.Session.Pinball.BgFrames);
            _queue = new LoadQueue();
            _queue.Total += frames;                    // 컷마다 total++ (이미 장면과 함께 불렀다. 없는 컷은 HTML의 onerror처럼 done)
            _queue.Done += frames;
            _queue.Total += 1;                         // 로비 장면
            _lobby = SceneManager.LoadSceneAsync(SceneNames.Lobby);
            if (_lobby != null) _lobby.allowSceneActivation = false;
            else _queue.Done += 1;
            ArtCatalog a = art;
            _flow = new IntroFlow(_queue, frames, r.Session.Pinball.BgFps, k => a != null && a.PinballBg(k) != null, GameApp.NowMs);
            if (art == null || art.PinballBgCount == 0) Debug.Log("[PD] 사제 배경 컷이 없다 (메뉴 PD/Import Design Art → PD/Build Scenes). 인트로는 배경 없이 보인다.");
        }

        void OnTap()
        {
            if (_flow == null) return;                 // 켜기 전에는 받지 않는다 (HTML: hideBoot에서 click을 붙인다)
            GameSession s = GameApp.Session;
            _flow.Tap(GameApp.NowMs, s.Rand);          // 팁: TIPS[Math.floor(Math.random() * TIPS.length)] (게임의 난수 하나를 쓴다)
        }

        void Update()
        {
            if (_flow == null) return;
            double now = GameApp.NowMs;
            if (_lobby != null && !_lobbyCounted && _lobby.progress >= 0.9f)
            {
                _lobbyCounted = true;
                _queue.Done++;
            }
            if (_leftAt >= 0 && now - _leftAt > FadeMs + 50)
            {
                Destroy(gameObject);                   // 그리기보다 먼저: 그리다 멈춰도 로비 위에 남지 않게
                return;
            }
            _flow.Advance(now);
            _view.Show(_flow, now - _builtAt);
            if (_leftAt < 0 && _flow.Gate == IntroGate.Lobby && !_flow.LoadOn) Leave(now);
        }

        /// <summary>로딩을 끈 때: 로비 장면을 켜고, 로딩이 사라지는 동안 이 UI를 로비 위에 남긴다.</summary>
        void Leave(double now)
        {
            _leftAt = now;
            DontDestroyOnLoad(gameObject);
            UIDocument doc = GetComponent<UIDocument>();
            doc.sortingOrder = 100;                    // 로비(0) 위에
            _view.Reveal();
            UiProbe.IgnoreAll(doc.rootVisualElement);  // 사라지는 동안 로비의 누름을 막지 않게 (인트로·로딩의 모든 요소)
            if (_lobby != null) _lobby.allowSceneActivation = true;
            else SceneManager.LoadScene(SceneNames.Lobby);
        }

        BootResult Boot()
        {
            if (tables == null) throw new InvalidOperationException("표 묶음(Config/TableBundle.asset)이 장면에 없다. 메뉴 PD/Build Scenes를 다시 누른다.");
            string dir = Application.persistentDataPath;
            RemoteTableConfig remote = tables.Remote();
            if (remote.Enabled) Debug.LogWarning("[PD] 원격 표 주소가 있지만 받는 코드는 아직 없다 (서버가 정해지면 붙인다). 앱의 표와 받아 둔 표만 쓴다.");
            return GameBoot.Start(new BootInput
            {
                App = tables.ToBundle(),
                CacheDir = Path.Combine(dir, "tables"),
                SaveDir = dir,
                AppVersion = Application.version,
                Rand = GameRandom.FromClock(),
            }, GameApp.NowMs);
        }

        /// <summary>HTML: <c>document.body.innerHTML = '&lt;div class="fatal"&gt;&lt;h1&gt;표에 틀린 곳이 있습니다&lt;/h1&gt;&lt;ul&gt;&lt;li&gt;…</c> (인트로도 지운다).</summary>
        static void ShowFatal(VisualElement frame, List<string> errors)
        {
            frame.Clear();
            frame.RemoveFromClassList("pd-intro");
            Ui.Text(frame, BootResult.FatalTitle, "pd-disp", "pd-title");
            var list = new ScrollView();
            list.AddToClassList("pd-grow");
            frame.Add(list);
            foreach (string e in errors) Ui.Text(list, "· " + e, "pd-error");
        }
    }
}
