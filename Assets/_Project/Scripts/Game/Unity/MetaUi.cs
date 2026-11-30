using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 판 사이 화면의 작은 조각 (UI Toolkit): 캐릭터 카드(gcard), 장비 아이콘(eqIcon), 스킬 아이콘 자리, 글.
    /// 모양은 <c>Art/UI/Styles/meta.uss</c>. 카드의 표식(보석, 징, 마름모, 모서리, 볏)은 <see cref="GCardView"/>대로 놓는다.
    /// 얼굴(HTML faceUrl의 얼굴 그림)은 아직 없어 캐릭터의 대기 그림 위쪽을 잘라 보인다 (그림이 없으면 고유색과 이름 첫 글자).
    /// </summary>
    public static class MetaUi
    {
        public static VisualElement Box(VisualElement parent, string name, params string[] classes)
        {
            var v = new VisualElement();
            if (!string.IsNullOrEmpty(name)) v.name = name;
            foreach (string c in classes) v.AddToClassList(c);
            if (parent != null) parent.Add(v);
            return v;
        }

        public static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text ?? "");
            foreach (string c in classes) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            if (parent != null) parent.Add(l);
            return l;
        }

        public static Button Btn(VisualElement parent, string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick);
            b.text = text ?? "";
            foreach (string c in classes) b.AddToClassList(c);
            if (parent != null) parent.Add(b);
            return b;
        }

        static VisualElement Ig(VisualElement v)
        {
            v.pickingMode = PickingMode.Ignore;
            return v;
        }

        static void Border(VisualElement v, Color c)
        {
            v.style.borderTopColor = c;
            v.style.borderBottomColor = c;
            v.style.borderLeftColor = c;
            v.style.borderRightColor = c;
        }

        /// <summary>캐릭터의 얼굴 자리: 대기 그림의 위쪽(머리)을 잘라 보인다. 그림이 없으면 고유색 바탕에 이름 첫 글자.</summary>
        public static void Face(VisualElement box, ArtCatalog art, string id, string name, string color, float w, float h)
        {
            Texture2D tex = art != null ? art.Character(id) : null;
            if (tex != null)
            {
                float iw = w * 1.9f, ih = iw * tex.height / Mathf.Max(1, tex.width);
                var img = new Image();
                img.image = tex;
                img.scaleMode = ScaleMode.StretchToFill;
                img.pickingMode = PickingMode.Ignore;
                img.style.position = Position.Absolute;
                img.style.left = -(iw - w) / 2f;
                img.style.top = -ih * 0.02f;
                img.style.width = iw;
                img.style.height = ih;
                box.Add(img);
                return;
            }
            box.style.backgroundColor = Paint.Hex(color ?? "#596080");
            Label l = Text(box, string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1), "pd-gface-glyph", "pd-disp");
            l.style.fontSize = (float)Math.Round(h * 0.45f);
        }

        /// <summary>캐릭터 카드 (gcard). kind s: 64 × 64, m: 96 × 128.</summary>
        public static VisualElement Card(VisualElement parent, GCardView c, ArtCatalog art, string name, string charColor, float width = 0f, float height = 0f)
        {
            bool m = c.Kind == "m";
            float w = width > 0f ? width : m ? 96f : 64f, h = height > 0f ? height : m ? 128f : 64f;
            VisualElement gc = Box(parent, "", "pd-gc", m ? "m" : "s");
            if (width > 0f)
            {
                gc.style.width = w;
                gc.style.height = h;
            }
            gc.pickingMode = PickingMode.Ignore;
            Color col = Paint.Hex(c.Color ?? "#9aa5b4");
            Border(gc, col);
            VisualElement face = Box(gc, "", "pd-gface");
            face.pickingMode = PickingMode.Ignore;
            Face(face, art, c.Id, name, charColor, w - 6f, h - 6f);
            if (c.Gems > 0)
            {
                VisualElement gems = Box(gc, "", "pd-gems");
                gems.pickingMode = PickingMode.Ignore;
                Border(gems, col);
                for (int i = 0; i < c.Gems; i++) Ig(Box(gems, "", "pd-gem")).style.backgroundColor = col;
            }
            if (c.Rivet)
            {
                Ig(Box(gc, "", "pd-rivet", "l"));
                Ig(Box(gc, "", "pd-rivet", "r"));
            }
            if (c.Notch) Ig(Box(gc, "", "pd-notch")).style.backgroundColor = col;
            if (c.Orn)
                foreach (string pos in new[] { "tl", "tr", "bl", "br" })
                    Ig(Box(gc, "", "pd-orn", pos)).style.backgroundColor = Paint.Hex(c.OrnFill ?? c.Color ?? "#ffffff");
            if (c.Crest) Text(gc, c.Wing ? "◆♛◆" : "♛", "pd-crest", c.Wing ? "rainbow" : "gold");
            if (c.Shine) Ig(Box(gc, "", "pd-shine"));
            Text(gc, RoleGlyph(c.Role), "pd-grole");
            if (c.Enh != null) Text(gc, c.Enh, "pd-genh", c.EnhMax ? "max" : "plain", "pd-disp");
            return gc;
        }

        /// <summary>역할의 표식 (HTML은 방패·칼·십자 SVG): 방, 공, 지.</summary>
        public static string RoleGlyph(string role)
        {
            if (role == "guard") return "방";
            if (role == "attack") return "공";
            if (role == "support") return "지";
            return "";
        }

        /// <summary>장비 아이콘 (eqIcon): 등급 색의 테두리와 보석, 파츠의 표식, 강화 수치. 등급이 없으면 빈 칸.</summary>
        public static VisualElement EquipIcon(VisualElement parent, EquipCellView e)
        {
            VisualElement box = Box(parent, "", "pd-eqi");
            box.pickingMode = PickingMode.Ignore;
            if (e.GradeColor == null)
            {
                box.AddToClassList("none");
                Text(box, e.PartName.Length > 0 ? e.PartName.Substring(0, 1) : "", "pd-eqglyph", "pd-disp");
                return box;
            }
            Color col = Paint.Hex(e.GradeColor);
            Border(box, col);
            VisualElement gems = Box(box, "", "pd-egem");
            gems.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < e.Gems; i++) Ig(Box(gems, "", "pd-gem")).style.backgroundColor = col;
            Text(box, e.PartName.Length > 0 ? e.PartName.Substring(0, 1) : "", "pd-eqglyph", "shape" + e.Shape, "pd-disp");
            if (e.Enh != null) Text(box, e.Enh, "pd-eenh", "pd-disp");
            return box;
        }

        /// <summary>스킬 아이콘 자리 (스킬 아트의 그림은 아직 유니티에 없다: 종류의 첫 글자).</summary>
        public static VisualElement SkillIcon(VisualElement parent, string kindName, float size)
        {
            VisualElement v = Box(parent, "", "pd-skico");
            v.pickingMode = PickingMode.Ignore;
            v.style.width = size;
            v.style.height = size;
            Label l = Text(v, string.IsNullOrEmpty(kindName) ? "" : kindName.Substring(0, 1), "pd-skico-glyph", "pd-disp");
            l.style.fontSize = (float)Math.Round(size * 0.42f);
            return v;
        }
    }
}
