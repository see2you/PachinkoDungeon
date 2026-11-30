using System.Collections.Generic;
using PD.Core.Dungeon;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// Dungeon 장면 (U4-d 진행 중): 다음 스테이지 한 판을 <see cref="CombatStage"/>로 돌리며 캐릭터·몬스터 스프라이트를 보여 준다.
    /// 지금 있는 것: 스프라이트(대기, 달리기, 공격, 쓰러지기, 몬스터의 대기와 공격), 덱의 얼굴 카드, 컷인의 얼굴, 끝 알림.
    /// 아직 없는 것 (HTML의 던전 화면에서 옮길 것): 타일 판 배경, 체력 막대, 피해 숫자, 슬롯 게이지, 룰렛, 종료 팝업과 보상 저장.
    /// 이 화면은 판의 결과를 저장하지 않는다 (클리어·전멸의 처리는 U4-d의 남은 몫).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class DungeonScreen : MonoBehaviour
    {
        CombatStage stage;
        Label title, info, cutText;
        VisualElement cards, cut, endBox;
        Image cutFace;
        readonly List<VisualElement> faces = new List<VisualElement>();
        float cutLeft;

        async void Start()
        {
            if (GameApp.Session == null)
            {
                SceneManager.LoadScene(SceneNames.Boot);   // 에디터에서 이 장면부터 켰을 때: 켜기부터
                return;
            }
            VisualElement frame = Ui.Frame(GetComponent<UIDocument>());
            // 월드의 스프라이트가 보이도록 틀과 화면의 바탕을 비운다 (바탕색은 카메라가 칠한다).
            frame.style.backgroundColor = Color.clear;
            if (frame.parent != null) frame.parent.style.backgroundColor = Color.clear;
            frame.pickingMode = PickingMode.Ignore;

            title = Ui.Text(frame, "던전", "pd-disp", "pd-title");
            info = Ui.Text(frame, "불러오는 중…", "pd-dim");
            Ui.Box(frame, "pd-grow").pickingMode = PickingMode.Ignore;

            cut = new VisualElement();
            cut.style.position = Position.Absolute;
            cut.style.left = 0; cut.style.right = 0; cut.style.top = 220; cut.style.height = 150;
            cut.style.backgroundColor = new Color(0, 0, 0, .55f);
            cut.style.flexDirection = FlexDirection.Row;
            cut.style.alignItems = Align.Center;
            cut.style.display = DisplayStyle.None;
            cutFace = new Image { scaleMode = ScaleMode.ScaleToFit };
            cutFace.style.width = 140; cutFace.style.height = 140;
            cut.Add(cutFace);
            cutText = Ui.Text(cut, "", "pd-disp", "pd-title");
            frame.Add(cut);

            endBox = Ui.Box(frame);
            endBox.style.display = DisplayStyle.None;

            cards = Ui.Row(frame);
            cards.style.justifyContent = Justify.FlexStart;   // 덱 순서대로 왼쪽부터
            VisualElement row = Ui.Row(frame);
            Ui.Btn(row, "로비로", delegate { SceneManager.LoadScene(SceneNames.Lobby); }, "pd-button--large");

            var go = new GameObject("CombatStage");
            stage = go.AddComponent<CombatStage>();
            stage.Ended += OnEnded;
            stage.Cutin += OnCutin;
            stage.Changed += RefreshCards;
            try
            {
                await stage.StartRun(GameApp.Session);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                info.text = "그림이나 스테이지를 불러오지 못했다: " + e.Message;
                return;
            }
            if (this == null) return;
            title.text = stage.Stage.Label + "  " + stage.Stage.ChapterName;
            BuildCards();
        }

        void BuildCards()
        {
            cards.Clear();
            faces.Clear();
            foreach (Transform t in stage.transform)
            {
                var p = t.GetComponent<PD.SpriteArt.CombatSpritePlayer>();
                if (p == null || !t.name.StartsWith("hero_")) continue;
                var img = new Image { sprite = p.GetFacePortrait(), scaleMode = ScaleMode.ScaleToFit };
                img.style.width = 58; img.style.height = 58;   // 카드 S (UI 표시 체계 3장)
                img.style.marginRight = 6;
                img.style.borderTopWidth = img.style.borderBottomWidth = img.style.borderLeftWidth = img.style.borderRightWidth = 2;
                img.style.borderTopColor = img.style.borderBottomColor = img.style.borderLeftColor = img.style.borderRightColor = new Color(.9f, .8f, .5f);
                img.style.backgroundColor = new Color(0, 0, 0, .35f);
                cards.Add(img);
                faces.Add(img);
            }
            RefreshCards();
        }

        void RefreshCards()
        {
            if (stage == null || stage.Run == null) return;
            DungeonRun r = stage.Run;
            for (int i = 0; i < faces.Count && i < r.Heroes.Count; i++)
                faces[i].style.opacity = r.Heroes[i].Alive ? 1f : .3f;
            int alive = r.Mobs.FindAll(m => m.Alive).Count;
            info.text = "방 " + (r.Room + 1) + " / " + r.Rooms.Count + "   적 " + alive + "   배속 ×" + stage.GameSpeed;
        }

        void OnCutin(HeroUnit hero, SkillDef skill, double sec, Sprite face)
        {
            cutFace.sprite = face;
            cutText.text = skill.Name;
            cut.style.display = DisplayStyle.Flex;
            cutLeft = (float)sec;
        }

        void OnEnded(string kind)
        {
            RefreshCards();
            endBox.Clear();
            endBox.style.display = DisplayStyle.Flex;
            string msg = kind == "clear" ? "클리어" : kind == "wipe" ? "전멸" : "끝냄";
            Ui.Text(endBox, msg, "pd-disp", "pd-title");
            Ui.Text(endBox, "이 화면은 아직 결과를 저장하지 않는다 (U4-d).", "pd-dim");
        }

        void Update()
        {
            if (cutLeft > 0)
            {
                cutLeft -= Time.deltaTime;   // 컷인은 실제 시간 (배속과 상관없다)
                if (cutLeft <= 0) cut.style.display = DisplayStyle.None;
            }
            if (stage != null && stage.Ready && Time.frameCount % 10 == 0) RefreshCards();
        }
    }
}
