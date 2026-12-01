using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// UI의 누름이 어디로 가는지 보는 도구 (에디터에서만). 2026-12-01 총괄이 맥에서 플레이했을 때 로비의 버튼이 하나도 눌리지 않았고 콘솔 오류는 없었다
    /// (보이지 않는 덮개가 누름을 받는다는 의심). 패널을 누를 때마다 누름을 받은 요소의 길(장면, 문서의 맨 위부터 그 요소까지의 이름과 클래스)을 콘솔에 적는다.
    /// 버튼이 아닌 것이 받았으면 경고로 적는다. 패널은 장면을 바꿔도 남으므로 한 번만 붙인다.
    /// </summary>
    public static class UiProbe
    {
        static readonly HashSet<IPanel> Attached = new HashSet<IPanel>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Attached.Clear();
        }

        /// <summary>이 문서가 든 패널에 붙인다 (에디터가 아니면 아무것도 하지 않는다).</summary>
        public static void Attach(UIDocument doc)
        {
            if (!Application.isEditor || doc == null) return;
            VisualElement root = doc.rootVisualElement;
            IPanel panel = root != null ? root.panel : null;
            if (panel == null || !Attached.Add(panel)) return;
            panel.visualTree.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
        }

        static void OnDown(PointerDownEvent e)
        {
            var v = e.target as VisualElement;
            bool button = false;
            for (VisualElement p = v; p != null; p = p.parent) if (p is Button) button = true;
            string msg = "[PD] 누름 (" + SceneManager.GetActiveScene().name + ", " + e.position.x.ToString("0") + ", " + e.position.y.ToString("0") + ") → " + PathOf(v);
            if (button) Debug.Log(msg);
            else Debug.LogWarning(msg + "  (버튼이 아닌 것이 받았다: 이것이 덮개면 hidden 또는 pickingMode Ignore로)");
        }

        /// <summary>문서의 맨 위부터 그 요소까지: 종류#이름.클래스 &gt; …</summary>
        public static string PathOf(VisualElement v)
        {
            if (v == null) return "(없음)";
            var parts = new List<string>();
            for (VisualElement p = v; p != null; p = p.parent)
            {
                var sb = new StringBuilder(p.GetType().Name);
                if (!string.IsNullOrEmpty(p.name)) sb.Append('#').Append(p.name);
                foreach (string c in p.GetClasses()) sb.Append('.').Append(c);
                parts.Add(sb.ToString());
            }
            parts.Reverse();
            return string.Join(" > ", parts);
        }

        /// <summary>요소와 그 아래 모두가 누름을 받지 않게 한다 (사라지는 중인 덮개).</summary>
        public static void IgnoreAll(VisualElement v)
        {
            if (v == null) return;
            v.pickingMode = PickingMode.Ignore;
            foreach (VisualElement c in v.Children()) IgnoreAll(c);
        }
    }
}
