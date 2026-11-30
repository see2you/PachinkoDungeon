using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>
    /// 캐릭터 카드의 그림 (HTML game.js <c>gcard(id, kind, enh)</c>와 <c>gmarks(g)</c>): 등급 색의 틀, 얼굴, 틀 위의 보석, 틀 장식, 역할, 강화 수치.
    /// 등급의 표식 A안 (Art/UI/표시_체계.md 1 ~ 2장): 고급·희귀는 좌우의 징, 희귀는 아래 마름모, 영웅부터 네 모서리 장식, 전설은 왕관 볏, 신화는 날개 달린 무지갯빛 볏과 지나가는 빛.
    /// </summary>
    public sealed class GCardView
    {
        public string Id;
        /// <summary>s: 64 × 64 (덱 자리, 목록의 줄), m: 96 × 128 (캐릭터 목록, 뽑기 결과).</summary>
        public string Kind;
        public double Grade;
        /// <summary>등급의 색 (<c>--c</c>).</summary>
        public string Color;
        /// <summary>틀 위의 보석 수 (<c>G.gem_cnt || g</c>).</summary>
        public int Gems;
        /// <summary>좌우의 징 (frame stud, stud_dia).</summary>
        public bool Rivet;
        /// <summary>아래 마름모 (frame stud_dia).</summary>
        public bool Notch;
        /// <summary>네 모서리 장식 (등급 4 이상)과 그 색 (5 이상이면 #ffe08a, 아니면 등급 색).</summary>
        public bool Orn;
        public string OrnFill;
        /// <summary>볏 (등급 5 이상): 색은 #ffd36a, 6이면 무지갯빛(<c>url(#rb)</c>)과 날개.</summary>
        public bool Crest;
        public string CrestFill;
        public bool Wing;
        /// <summary>지나가는 빛 (등급 6).</summary>
        public bool Shine;
        public string Role;
        public string RoleName;
        /// <summary>강화 수치 "+n" (0이면 null). <see cref="EnhMax"/>면 금색.</summary>
        public string Enh;
        public bool EnhMax;
    }

    /// <summary>덱 편성의 가진 캐릭터 카드 (HTML <c>charCard(id, opt)</c>).</summary>
    public sealed class CharCardView
    {
        public string Id;
        public string GradeColor;
        /// <summary>aria-pressed (덱에 있으면 true). 주지 않으면 null.</summary>
        public bool? Pressed;
        public GCardView Card;
        public string Name;
        /// <summary>"+n" (강화 단계, 0도 쓴다).</summary>
        public string Enh;
        public string GradeName;
        public string RoleName;
        /// <summary>"전투력 n".</summary>
        public string Stat;
        /// <summary>"덱" | "새로 얻음" | null.</summary>
        public string Badge;
    }

    /// <summary>판 사이 화면이 함께 쓰는 것 (카드, 등급, 역할, 파츠의 이름).</summary>
    public static class MetaCards
    {
        public const string GoldOrn = "#ffe08a";
        public const string CrestGold = "#ffd36a";
        public const string CrestRainbow = "url(#rb)";

        static string F(double v)
        {
            return GameRules.FmtNum(v);
        }

        /// <summary>gcard(id, kind, enh). enh가 NaN이면 가진 강화 단계 (<c>enh !== undefined ? enh : (o ? o.enh : 0)</c>).</summary>
        public static GCardView GCard(GameSession s, MetaCfg m, string id, string kind, double enh = double.NaN)
        {
            CharRow c = s.Db.CharOf[id];
            OwnedChar o = s.Save.Chars.ContainsKey(id) ? s.Save.Chars[id] : null;
            double e = !double.IsNaN(enh) ? enh : (o != null ? o.Enh : 0);
            GradeLook g = m.GradeOf(c.Grade);
            var v = new GCardView { Id = id, Kind = kind, Grade = c.Grade, Color = g != null ? g.Color : null, Role = c.Role };
            Marks(v, m, c.Grade);
            string rn;
            v.RoleName = c.Role != null && m.RoleName.TryGetValue(c.Role, out rn) ? rn : "undefined";
            if (e > 0)
            {
                v.Enh = "+" + JsNum.ToString(e);
                v.EnhMax = e >= s.Db.EnhMax;
            }
            return v;
        }

        /// <summary>gmarks(g): 틀 위의 보석과 틀 장식.</summary>
        public static void Marks(GCardView v, MetaCfg m, double g)
        {
            GradeLook G = m.GradeOf(g);
            double n = G != null && G.GemCnt != 0 && !double.IsNaN(G.GemCnt) ? G.GemCnt : g;
            v.Gems = (int)n;
            string frame = G != null ? G.Frame : "";
            v.Rivet = frame == "stud" || frame == "stud_dia";
            v.Notch = frame == "stud_dia";
            v.Orn = g >= 4;
            v.OrnFill = v.Orn ? (g >= 5 ? GoldOrn : (G != null ? G.Color : null)) : null;
            v.Crest = g >= 5;
            v.CrestFill = v.Crest ? (g >= 6 ? CrestRainbow : CrestGold) : null;
            v.Wing = g >= 6;
            v.Shine = g >= 6;
        }

        /// <summary>틀 위의 보석 수만 (<c>g.gem_cnt || 등급</c>: 상세의 dgems, 장비의 egem).</summary>
        public static int GemCount(MetaCfg m, double g)
        {
            GradeLook G = m.GradeOf(g);
            return (int)(G != null && G.GemCnt != 0 && !double.IsNaN(G.GemCnt) ? G.GemCnt : g);
        }

        /// <summary>charCard(id, { pressed, badge }).</summary>
        public static CharCardView CharCard(GameSession s, MetaCfg m, string id, bool? pressed, string badge)
        {
            CharRow c = s.Db.CharOf[id];
            OwnedChar o = s.Save.Chars.ContainsKey(id) ? s.Save.Chars[id] : null;
            GradeLook g = m.GradeOf(c.Grade);
            double enh = o != null ? o.Enh : 0;
            string rn;
            double cp = GameRules.OwnedCp(s.Db, s.Save, id);
            if (!(cp != 0 && !double.IsNaN(cp))) cp = GameRules.CharCp(s.Db, id, enh, GameRules.AccMult(s.Db, s.Save));   // ownedCp || charCp(…)
            return new CharCardView
            {
                Id = id, GradeColor = g != null ? g.Color : null, Pressed = pressed, Card = GCard(s, m, id, "s"), Name = c.Name,
                Enh = "+" + JsNum.ToString(enh), GradeName = g != null ? g.Name : "undefined",
                RoleName = c.Role != null && m.RoleName.TryGetValue(c.Role, out rn) ? rn : "undefined",
                Stat = "전투력 " + F(cp), Badge = string.IsNullOrEmpty(badge) ? null : badge,
            };
        }

        /// <summary>DB.charOf[id] &amp;&amp; DB.charOf[id].hp &gt; 0 (가진 캐릭터의 목록에 드는가).</summary>
        public static bool Listed(RulesDb db, string id)
        {
            CharRow c;
            return db.CharOf.TryGetValue(id, out c) && c.Hp > 0;
        }

        /// <summary>장비의 이름 (<c>DB.equipOf[id] ? DB.equipOf[id].name : id</c>).</summary>
        public static string EquipName(RulesDb db, string id)
        {
            EquipRow e;
            return id != null && db.EquipOf.TryGetValue(id, out e) ? e.Name : id;
        }

        public static string PartName(MetaCfg m, string part)
        {
            string n;
            return part != null && m.PartName.TryGetValue(part, out n) ? n : "undefined";
        }

        /// <summary>eqShape(part, id): 장비 아이콘의 모양 0 ~ 3 (id가 없으면 0).</summary>
        public static int EquipShape(MetaCfg m, string id)
        {
            int k;
            return id != null && m.EquipShape.TryGetValue(id, out k) ? k : 0;
        }

        /// <summary>stable sort (JS Array.prototype.sort와 같다: 같으면 앞의 차례를 지킨다).</summary>
        public static List<string> Sorted(List<string> ids, System.Func<string, string, double> cmp)
        {
            var list = new List<string>(ids);
            JsSort.Sort(list, cmp);
            return list;
        }
    }
}
