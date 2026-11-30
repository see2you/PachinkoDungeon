using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Pinball 장면 (임시, U4-a): 장면 사이를 오가는 것만.
    /// HTML의 핀볼 화면(판, 발사 관과 범퍼, 전광판, 발사 버튼과 배수, 정산)은 PD.Core의 PinballBoard를 그리는 것으로 U4-d에서 옮긴다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class PinballScreen : MonoBehaviour
    {
        void Start()
        {
            if (GameApp.Session == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            Ui.Text(frame, "핀볼", "pd-disp", "pd-title");
            Ui.Text(frame, "임시 화면 (U4-a). HTML의 핀볼 화면(판, 발사 관과 범퍼, 전광판, 발사 버튼과 배수, 정산)은 PD.Core의 PinballBoard를 그리는 것으로 U4-d에서 옮긴다.", "pd-dim");
            Ui.Box(frame, "pd-grow");
            VisualElement row = Ui.Row(frame);
            Ui.Btn(row, "로비로", delegate { SceneManager.LoadScene(SceneNames.Lobby); }, "pd-button--large");
        }
    }
}
