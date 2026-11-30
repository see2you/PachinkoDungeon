using System.Collections.Generic;
using PD.Core.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Lobby 장면 (임시, U4-a): 켜기와 저장이 된 것을 보이는 판 하나와 던전·핀볼로 가는 버튼.
    /// HTML의 로비(덱 무대, 메뉴, 출격, 연속 진행, 잭팟 띠)와 판 사이의 화면(덱, 캐릭터, 뽑기, 인벤토리)은 U4-b부터 이 장면에 옮긴다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class LobbyScreen : MonoBehaviour
    {
        void Start()
        {
            GameSession s = GameApp.Session;
            if (s == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            RulesDb db = s.Db;
            SaveState save = s.Save;
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            Ui.Text(frame, "로비", "pd-disp", "pd-title");

            VisualElement box = Ui.Box(frame, "pd-panel");
            LevelInfo lv = GameRules.LevelInfo(db, save.Cur.Exp);
            Ui.Text(box, "계정 레벨 " + GameRules.FmtNum(lv.Level), "pd-line");
            Ui.Text(box, GameRules.AllCleared(db, save) ? "모든 스테이지를 깼습니다." : "다음 스테이지 " + GameRules.StageLabel(db, GameRules.NextStageId(db, save)), "pd-line");
            Ui.Text(box, "골드 " + GameRules.FmtNum(save.Cur.Gold) + " · 뽑기권 " + GameRules.FmtNum(save.Cur.Ticket) + " · 구슬 " + GameRules.FmtNum(save.Cur.Ball), "pd-line");
            var names = new List<string>();
            foreach (string id in save.Deck)
            {
                CharRow c;
                names.Add(db.CharOf.TryGetValue(id, out c) && c.Name != null ? c.Name : id);
            }
            Ui.Text(box, "덱 " + string.Join(", ", names) + " · 전투력 " + GameRules.FmtNum(GameRules.DeckCp(db, save)), "pd-line");
            Ui.Text(box, s.Tables.Origin == PD.Data.TableOrigin.Bundled ? "표: 앱의 표" : "표: 받아 둔 표 (묶음 " + s.Tables.Manifest.Bundle + ")", "pd-dim");

            Ui.Text(frame, "임시 화면 (U4-a). HTML의 로비는 다음 조각(U4-b)에서 옮긴다.", "pd-dim");
            Ui.Box(frame, "pd-grow");
            VisualElement row = Ui.Row(frame);
            Ui.Btn(row, "던전", delegate { SceneManager.LoadScene(SceneNames.Dungeon); }, "pd-button--large");
            Ui.Gap(row);
            Ui.Btn(row, "핀볼", delegate { SceneManager.LoadScene(SceneNames.Pinball); }, "pd-button--large");
        }
    }
}
