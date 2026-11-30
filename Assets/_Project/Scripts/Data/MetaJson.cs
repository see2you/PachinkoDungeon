using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>등급 한 줄 가운데 화면이 쓰는 것 (grade 표: 이름, 색, 틀 위의 보석 수, 틀 장식).</summary>
    public sealed class GradeLook
    {
        public double Grade = double.NaN;
        public string Name;
        public string Color;
        /// <summary>틀 위의 보석 수 (<c>G.gem_cnt</c>. 없거나 0이면 등급 수: <c>G.gem_cnt || g</c>).</summary>
        public double GemCnt;
        /// <summary>틀 장식 (plain, stud, stud_dia, corner, crown, wing).</summary>
        public string Frame;
    }

    /// <summary>
    /// 판 사이 화면(덱 편성, 캐릭터, 캐릭터 상세, 뽑기, 인벤토리, 장비)이 표에서 읽는 것 (HTML game.js의 <c>DB.gradeOf</c>, <c>DB.roleOf</c>,
    /// <c>PART_NAME</c>, 장비 표의 <c>icon_shape</c>). 규칙의 표(RulesDb)에 없는 칸만 둔다.
    /// </summary>
    public sealed class MetaCfg
    {
        public Dictionary<string, GradeLook> Grade = new Dictionary<string, GradeLook>(System.StringComparer.Ordinal);
        /// <summary>역할의 이름과 추천 순서 (role 표).</summary>
        public Dictionary<string, string> RoleName = new Dictionary<string, string>(System.StringComparer.Ordinal);
        public Dictionary<string, double> RoleSort = new Dictionary<string, double>(System.StringComparer.Ordinal);
        /// <summary>파츠의 이름 (<c>PART_NAME = EQV.part_name || { helm: '투구', armor: '갑옷', boots: '신발', weapon: '무기' }</c>).</summary>
        public Dictionary<string, string> PartName = new Dictionary<string, string>(System.StringComparer.Ordinal);
        /// <summary>장비 종류마다 아이콘의 모양 번호 0 ~ 3 (game.js <c>eqShape</c>: 표의 icon_shape(1 ~ 4)가 있으면 그것, 없으면 파츠 안의 차례를 4로 돌린 것).</summary>
        public Dictionary<string, int> EquipShape = new Dictionary<string, int>(System.StringComparer.Ordinal);
        /// <summary>상자를 한 번에 여는 수 (<c>DB.invCfg.box_open_bulk || 10</c>).</summary>
        public double BoxOpenBulk = 10;

        public GradeLook GradeOf(double g)
        {
            GradeLook r;
            return Grade.TryGetValue(PD.Core.JsNum.ToString(g), out r) ? r : null;
        }
    }

    public static class MetaJson
    {
        public static MetaCfg CfgFromTables(TableSet tables)
        {
            var c = new MetaCfg();
            foreach (JToken r in tables.Rows("grade"))
            {
                var g = new GradeLook
                {
                    Grade = DungeonJson.Num(r["grade"]),
                    Name = r["name"] != null ? JsValue.ToJsString(r["name"]) : "undefined",
                    Color = r["color"] != null && r["color"].Type == JTokenType.String ? (string)r["color"] : null,
                    GemCnt = r["gem_cnt"] != null && r["gem_cnt"].Type != JTokenType.Null ? DungeonJson.Num(r["gem_cnt"]) : 0,
                    Frame = r["frame"] != null && r["frame"].Type == JTokenType.String ? (string)r["frame"] : "",
                };
                c.Grade[JsValue.ToJsString(r["grade"])] = g;
            }
            if (tables.Has("role"))
                foreach (JToken r in tables.Rows("role"))
                {
                    string id = JsValue.ToJsString(r["id"]);
                    c.RoleName[id] = r["name"] != null ? JsValue.ToJsString(r["name"]) : "undefined";
                    c.RoleSort[id] = r["sort"] != null ? DungeonJson.Num(r["sort"]) : double.NaN;
                }
            JToken ic = tables.TryGet("cfg_inventory");
            JToken bulk = ic != null && ic["value"] != null && ic["value"].Type == JTokenType.Object ? ic["value"]["box_open_bulk"] : null;
            double bv = bulk != null && bulk.Type != JTokenType.Null ? DungeonJson.Num(bulk) : double.NaN;
            c.BoxOpenBulk = bv != 0 && !double.IsNaN(bv) ? bv : 10;   // invCfg.box_open_bulk || 10
            JToken eq = tables.TryGet("equip");
            JToken names = eq != null && eq["value"] != null && eq["value"].Type == JTokenType.Object ? eq["value"]["part_name"] : null;
            if (names != null && names.Type == JTokenType.Object)
                foreach (JProperty p in ((JObject)names).Properties()) c.PartName[p.Name] = JsValue.ToJsString(p.Value);
            else
            {
                c.PartName["helm"] = "투구";
                c.PartName["armor"] = "갑옷";
                c.PartName["boots"] = "신발";
                c.PartName["weapon"] = "무기";
            }
            if (eq != null)
            {
                // Object.keys(DB.equipOf): 표의 차례 (id가 같으면 뒤의 줄이 앞 자리를 덮는다)
                var order = new List<string>();
                var rowOf = new Dictionary<string, JToken>(System.StringComparer.Ordinal);
                foreach (JToken r in tables.Rows("equip"))
                {
                    string id = JsValue.ToJsString(r["id"]);
                    if (!rowOf.ContainsKey(id)) order.Add(id);
                    rowOf[id] = r;
                }
                var k = new Dictionary<string, int>(System.StringComparer.Ordinal);
                foreach (string id in order)
                {
                    JToken r = rowOf[id];
                    string part = JsValue.ToJsString(r["part"]);
                    int n;
                    if (!k.TryGetValue(part, out n)) n = 0;
                    double shape = r["icon_shape"] != null && r["icon_shape"].Type != JTokenType.Null ? DungeonJson.Num(r["icon_shape"]) : double.NaN;
                    c.EquipShape[id] = (int)((shape > 0 ? shape - 1 : n) % 4);
                    k[part] = n + 1;
                }
            }
            return c;
        }
    }
}
