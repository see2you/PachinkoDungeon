using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Dungeon 장면 (임시, U4-a): 장면 사이를 오가는 것만.
    /// HTML의 던전 화면(타일 판, 덱과 적, 슬롯 게이지, 컷인, 룰렛, 종료 팝업)은 PD.Core의 DungeonRun을 그리는 것으로 U4-c에서 옮긴다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class DungeonScreen : MonoBehaviour
    {
        void Start()
        {
            if (GameApp.Session == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            Ui.Text(frame, "던전", "pd-disp", "pd-title");
            Ui.Text(frame, "임시 화면 (U4-a). HTML의 던전 화면(타일 판, 덱과 적, 슬롯 게이지, 컷인, 룰렛, 종료 팝업)은 PD.Core의 DungeonRun을 그리는 것으로 U4-c에서 옮긴다.", "pd-dim");
            Ui.Box(frame, "pd-grow");
            VisualElement row = Ui.Row(frame);
            Ui.Btn(row, "로비로", delegate { SceneManager.LoadScene(SceneNames.Lobby); }, "pd-button--large");
        }
    }
}
