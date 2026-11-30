using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 켠 동안 남는 것 하나 (장면을 바꿔도 남는다): 게임(<see cref="Session"/>)을 들고, 매 프레임 저장을 쓸 때인지 보고,
    /// 앱이 뒤로 가거나 꺼질 때 바뀐 것을 쓴다 (HTML game.js의 <c>frame()</c> 끝과 <c>visibilitychange</c>, <c>pagehide</c>).
    /// Boot 장면이 <see cref="Begin"/>으로 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameApp : MonoBehaviour
    {
        static GameApp _instance;
        static System.Exception _loggedError;

        /// <summary>지금 게임. 켜기 전(에디터에서 Boot가 아닌 장면부터 켰을 때)은 null.</summary>
        public static GameSession Session { get; private set; }

        /// <summary>켠 뒤로 흐른 밀리초 (HTML <c>performance.now()</c>).</summary>
        public static double NowMs
        {
            get { return Time.realtimeSinceStartupAsDouble * 1000.0; }
        }

        /// <summary>켜기가 끝나면 Boot가 부른다.</summary>
        public static void Begin(GameSession session)
        {
            Session = session;
            if (_instance != null) return;
            var go = new GameObject("GameApp");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameApp>();
        }

        // 에디터의 "도메인을 다시 읽지 않고 플레이"에서도 앞 판의 게임이 남지 않게
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Session = null;
            _instance = null;
            _loggedError = null;
        }

        void Update()
        {
            GameSession s = Session;
            if (s == null) return;
            s.Saver.Tick(NowMs);                     // if (saveDirty && now - lastSaveAt > 1000) flushSave()
            ReportSaveError(s);
        }

        // 앱이 뒤로 갈 때 (HTML visibilitychange: document.hidden)
        void OnApplicationPause(bool paused)
        {
            if (paused) FlushIfDirty();
        }

        // 꺼질 때 (HTML pagehide)
        void OnApplicationQuit()
        {
            FlushIfDirty();
        }

        static void FlushIfDirty()
        {
            GameSession s = Session;
            if (s == null) return;
            s.Saver.FlushIfDirty(NowMs);
            ReportSaveError(s);
        }

        static void ReportSaveError(GameSession s)
        {
            System.Exception e = s.Saver.LastError;
            if (e == null || ReferenceEquals(e, _loggedError)) return;
            _loggedError = e;
            Debug.LogError("[PD] 저장을 쓰지 못했다: " + e.Message);
        }
    }
}
