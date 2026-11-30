using PD.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PD.EditorTools
{
    /// <summary>
    /// 전투 그림 시험 (에디터 전용). 플레이 중 로비 이후에 누르면 정한 덱으로 던전 장면을 연다.
    /// 저장은 바꾸지 않는다 (<see cref="CombatStage.EditorTestDeck"/>).
    /// </summary>
    static class PdCombatTestMenu
    {
        const string Root = "PD/Test/";

        [MenuItem(Root + "던전: fin + hero")]
        static void FinHero() => Open(1, "fin", "hero");

        [MenuItem(Root + "던전: fin + hero (체력 5%, 쓰러짐 확인)")]
        static void FinHeroWeak() => Open(.05, "fin", "hero");

        [MenuItem(Root + "던전: 덱 그대로")]
        static void SaveDeck() => Open(1);

        [MenuItem(Root + "던전: fin + hero", true)]
        [MenuItem(Root + "던전: 덱 그대로", true)]
        [MenuItem(Root + "던전: fin + hero (체력 5%, 쓰러짐 확인)", true)]
        static bool CanOpen() => EditorApplication.isPlaying && GameApp.Session != null;

        static void Open(double hpMul, params string[] deck)
        {
            CombatStage.EditorTestDeck = deck.Length > 0 ? deck : null;
            CombatStage.EditorTestHpMul = hpMul;
            Debug.Log("[PD] 시험 던전: " + (deck.Length > 0 ? string.Join(", ", deck) : "저장된 덱") + (hpMul < 1 ? ", 체력 ×" + hpMul : ""));
            SceneManager.LoadScene(SceneNames.Dungeon);
        }
    }
}
