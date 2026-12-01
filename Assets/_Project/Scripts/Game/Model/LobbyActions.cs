using System.Collections.Generic;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>로비의 버튼을 누른 결과: 갈 장면과 띄울 한 줄.</summary>
    public sealed class LobbyAction
    {
        /// <summary>갈 장면 (<see cref="SceneNames"/>). 가지 않으면 null.</summary>
        public string Scene;
        /// <summary>띄울 한 줄 (HTML <c>toast</c>). 없으면 null.</summary>
        public string Toast;
    }

    /// <summary>
    /// 로비의 버튼 (HTML game.js의 <c>sortie</c>, <c>goPinball</c>, <c>setAuto</c>, 소리·배속 버튼). 규칙은 PD.Core를 부르고, 글은 HTML과 같다.
    /// 판 사이 화면(덱, 캐릭터, 뽑기, 인벤토리)은 로비 장면 위의 덮개다. 다른 장면에서 그리로 가면 <see cref="ToMeta"/>. 아직 갈 곳이 없는 버튼(기록)은 <see cref="Soon"/>.
    /// UnityEngine을 쓰지 않는다. 확인: Tests/EditMode/U4bLobbyTests.
    /// </summary>
    public static class LobbyActions
    {
        public const string ToastNoBall = "던전에서 구슬을 벌어 오자";
        public const string ToastAllClear = "모든 스테이지를 깼습니다.";
        public const string ToastLocked = "다음 스테이지가 아직 열리지 않았습니다.";
        public const string ToastAutoOn = "연속 진행을 켰습니다. 클리어하면 다음 스테이지로 이어 갑니다.";
        public const string ToastAutoOff = "연속 진행을 껐습니다.";
        /// <summary>유니티에 아직 옮기지 않은 화면 (가정: 총괄 전달 "버튼이 아직 갈 곳이 없으면 눌러도 '준비 중'").</summary>
        public const string ToastSoon = "준비 중";

        /// <summary>출격 (HTML <c>sortie()</c>): 다음 스테이지로. 덱이 비었으면 추천 편성 (D-11).</summary>
        public static LobbyAction Sortie(GameSession s)
        {
            SortieResult c = GameRules.SortieCheck(s.Db, s.Save);
            if (!c.Ok) return new LobbyAction { Toast = c.Reason == "all_clear" ? ToastAllClear : ToastLocked };
            if (s.Save.Deck.Count == 0) GameRules.DeckAuto(s.Db, s.Save);
            return new LobbyAction { Scene = SceneNames.Dungeon };
        }

        /// <summary>핀볼 버튼 (HTML <c>goPinball()</c>): 구슬이 0개면 들어가지 않는다 (09 예외 1).</summary>
        public static LobbyAction Pinball(GameSession s)
        {
            if (s.Save.Cur.Ball <= 0) return new LobbyAction { Toast = ToastNoBall };
            return new LobbyAction { Scene = SceneNames.Pinball };
        }

        /// <summary>연속 진행 토글 (HTML <c>setAuto(!save.set.auto_advance)</c>): 바로 저장한다.</summary>
        public static LobbyAction ToggleAuto(GameSession s, double nowMs)
        {
            bool on = !(s.Save.Set.AutoAdvance != 0 && !double.IsNaN(s.Save.Set.AutoAdvance));
            s.Save.Set.AutoAdvance = on ? 1 : 0;
            s.SaveNow(nowMs);
            return new LobbyAction { Toast = on ? ToastAutoOn : ToastAutoOff };
        }

        /// <summary>소리 (HTML <c>state.sound = !state.sound</c>): 1초 안에 저장.</summary>
        public static void ToggleSound(GameSession s)
        {
            s.Save.Set.Sound = !s.Save.Set.Sound;
            s.Touch();
        }

        /// <summary>배속 (HTML <c>state.speed = SPEEDS[(SPEEDS.indexOf(state.speed) + 1) % SPEEDS.length]</c>, SPEEDS = cfg_dungeon.speeds): 1초 안에 저장.</summary>
        public static void CycleSpeed(GameSession s)
        {
            List<double> speeds = s.Db.DungeonSpeeds;
            if (speeds == null || speeds.Count == 0) return;
            int i = speeds.IndexOf(s.Save.Set.Speed);   // indexOf: ===, 없으면 -1
            if (double.IsNaN(s.Save.Set.Speed)) i = -1;
            s.Save.Set.Speed = speeds[(i + 1) % speeds.Count];
            s.Touch();
        }

        /// <summary>
        /// 다른 장면(던전, 정산)에서 판 사이 화면으로 (HTML <c>setPhase('gacha' | 'chars' | 'inv')</c>, U4-f6): 로비 장면을 켜고 그 덮개를 연다 (<see cref="GameSession.MetaOpen"/>).
        /// 던전 종료의 "덱을 키워 보자"(<c>[data-grow]</c>)와 정산의 [뽑기](<c>#resGacha[data-go=gacha]</c>).
        /// </summary>
        public static LobbyAction ToMeta(GameSession s, string phase)
        {
            s.MetaOpen = phase;
            return new LobbyAction { Scene = SceneNames.Lobby };
        }

        /// <summary>아직 옮기지 않은 화면으로 가는 버튼.</summary>
        public static LobbyAction Soon()
        {
            return new LobbyAction { Toast = ToastSoon };
        }
    }
}
