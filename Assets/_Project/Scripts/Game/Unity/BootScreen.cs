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
    /// Boot 장면: 표를 고르고 검사하고 저장을 읽은 뒤(<see cref="GameBoot"/>) 로비로 간다.
    /// 표에 틀린 곳이 있으면 HTML처럼 게임을 열지 않고 틀린 곳을 보인다 ("표에 틀린 곳이 있습니다").
    /// HTML의 인트로(제목과 시작 버튼)와 로딩(막대와 팁)은 U4-b에서 이 장면에 옮긴다. 지금은 제목과 "불러오는 중…"만.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class BootScreen : MonoBehaviour
    {
        [SerializeField] TableBundleAsset tables;

        /// <summary>에디터 메뉴 <c>PD/Build Scenes</c>가 넣는다.</summary>
        public void SetTables(TableBundleAsset bundle)
        {
            tables = bundle;
        }

        IEnumerator Start()
        {
            Application.targetFrameRate = 60;          // HTML은 requestAnimationFrame(화면의 주사율). 안드로이드의 기본은 30이다
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            Ui.Box(frame, "pd-grow");
            Ui.Text(frame, "모여라 용자들", "pd-disp", "pd-title");
            Ui.Text(frame, "불러오는 중…", "pd-dim").AddToClassList("pd-center");
            Ui.Box(frame, "pd-grow");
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
            SceneManager.LoadScene(SceneNames.Lobby);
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

        /// <summary>HTML: <c>&lt;div class="fatal"&gt;&lt;h1&gt;표에 틀린 곳이 있습니다&lt;/h1&gt;&lt;ul&gt;&lt;li&gt;…</c></summary>
        static void ShowFatal(VisualElement frame, List<string> errors)
        {
            frame.Clear();
            Ui.Text(frame, BootResult.FatalTitle, "pd-disp", "pd-title");
            var list = new ScrollView();
            list.AddToClassList("pd-grow");
            frame.Add(list);
            foreach (string e in errors) Ui.Text(list, "· " + e, "pd-error");
        }
    }
}
