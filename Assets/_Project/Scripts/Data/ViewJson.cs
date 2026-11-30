using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>로비 덱 무대의 타일 판 (HTML <c>TILE.lobby</c>: UI의 BL, 설계 366 × 300).</summary>
    public sealed class LobbyTileCfg
    {
        public double W, H, X0, Y0, TileW, TileH, Shear, Key, StageH;
    }

    /// <summary>
    /// 화면의 설정 (<c>cfg_view.value</c> = HTML <c>DB.view</c>) 가운데 화면이 쓰는 것. 지금은 로비의 덱 무대(<c>tile.lobby</c>)와 자리(<c>tile.seats</c>).
    /// HTML: <c>TILE = { lobby: (VIEW.tile &amp;&amp; VIEW.tile.lobby) || { W: 366, … }, seats: (VIEW.tile &amp;&amp; VIEW.tile.seats) || [[2, 2], [0, 2], [2, 0], [0, 0]] }</c>.
    /// </summary>
    public sealed class ViewCfg
    {
        public LobbyTileCfg LobbyTile;
        /// <summary>덱 자리 i(0이 맨 앞)의 [줄, 칸]. 줄 0이 뒤, 2가 앞. 칸 0이 왼쪽, 2가 오른쪽.</summary>
        public List<int[]> Seats = new List<int[]>();
        /// <summary>등급의 색 (HTML <c>DB.gradeOf[등급].color</c>, 열쇠는 String(등급)). 타일 테두리와 빛.</summary>
        public Dictionary<string, string> GradeColor = new Dictionary<string, string>(System.StringComparer.Ordinal);
        /// <summary>캐릭터의 고유색 (HTML <c>DB.charOf[id].color</c> = char_add의 color). 그림이 없을 때의 동그라미.</summary>
        public Dictionary<string, string> CharColor = new Dictionary<string, string>(System.StringComparer.Ordinal);
        /// <summary>시험 모드 (HTML <c>TEST = RCFG.test_mode === 1</c>): 기록 버튼(벤치)이 보인다.</summary>
        public bool TestMode;
        /// <summary>역할의 이름 (HTML <c>DB.roleOf[id].name</c>, role 표). 던전의 덱 카드 "방어 +3" (<c>traitShort</c>).</summary>
        public Dictionary<string, string> RoleName = new Dictionary<string, string>(System.StringComparer.Ordinal);
        /// <summary>연속 진행의 스테이지 사이 알림 (초, HTML <c>RCFG.auto_notice_sec || 1.5</c>).</summary>
        public double AutoNoticeSec = 1.5;
        /// <summary>던전의 타일 판 (HTML <c>TILE_D = VIEW.tile.dungeon || null</c>). 없으면 null.</summary>
        public DungeonTileCfg DungeonTile;
    }

    /// <summary>던전의 타일 판 (cfg_view.tile.dungeon: x0, y_mid, w, h, sh, key. 판 좌표).</summary>
    public sealed class DungeonTileCfg
    {
        public double X0, YMid, W, H, Sh, Key;
    }

    public static class ViewJson
    {
        public static ViewCfg CfgFromTables(TableSet tables)
        {
            JToken t = tables.TryGet("cfg_view");
            ViewCfg c = Cfg(t != null ? t["value"] : null);
            foreach (JToken r in tables.Rows("grade"))
            {
                JToken col = r["color"];
                if (col != null && col.Type == JTokenType.String) c.GradeColor[JsValue.ToJsString(r["grade"])] = (string)col;
            }
            var colorOf = new Dictionary<string, string>(System.StringComparer.Ordinal);
            foreach (string table in new[] { "char", "char_add" })
            {
                if (!tables.Has(table)) continue;
                foreach (JToken r in tables.Rows(table))
                {
                    JToken col = r["color"];
                    if (col != null && col.Type == JTokenType.String) colorOf[JsValue.ToJsString(r["id"])] = (string)col;   // char_add가 char를 덮는다 (buildChars)
                }
            }
            foreach (var kv in colorOf) c.CharColor[kv.Key] = kv.Value;
            JToken run = tables.TryGet("cfg_run");
            JToken tm = run != null && run["value"] != null ? run["value"]["test_mode"] : null;
            c.TestMode = tm != null && (tm.Type == JTokenType.Integer || tm.Type == JTokenType.Float) && DungeonJson.Num(tm) == 1;   // === 1 (글 "1"은 아니다)
            if (run != null) c.AutoNoticeSec = DungeonJson.NumOr(run["value"], "auto_notice_sec", 1.5);
            if (tables.Has("role"))
                foreach (JToken r in tables.Rows("role"))
                {
                    JToken name = r["name"];
                    if (name != null) c.RoleName[JsValue.ToJsString(r["id"])] = JsValue.ToJsString(name);
                }
            return c;
        }

        public static ViewCfg Cfg(JToken view)
        {
            var c = new ViewCfg();
            JToken tile = view != null && view.Type == JTokenType.Object ? view["tile"] : null;
            JToken lobby = DungeonJson.Truthy(tile) && tile.Type == JTokenType.Object ? tile["lobby"] : null;
            if (DungeonJson.Truthy(lobby))
            {
                c.LobbyTile = new LobbyTileCfg
                {
                    W = DungeonJson.NumRaw(lobby, "W"), H = DungeonJson.NumRaw(lobby, "H"), X0 = DungeonJson.NumRaw(lobby, "x0"), Y0 = DungeonJson.NumRaw(lobby, "y0"),
                    TileW = DungeonJson.NumRaw(lobby, "w"), TileH = DungeonJson.NumRaw(lobby, "h"), Shear = DungeonJson.NumRaw(lobby, "sh"),
                    Key = DungeonJson.NumRaw(lobby, "key"), StageH = DungeonJson.NumRaw(lobby, "stage_h"),
                };
            }
            else c.LobbyTile = new LobbyTileCfg { W = 366, H = 300, X0 = 28, Y0 = 150, TileW = 95, TileH = 38, Shear = 25, Key = 142, StageH = 176 };
            JToken dun = DungeonJson.Truthy(tile) && tile.Type == JTokenType.Object ? tile["dungeon"] : null;
            if (DungeonJson.Truthy(dun) && dun.Type == JTokenType.Object)
                c.DungeonTile = new DungeonTileCfg
                {
                    X0 = DungeonJson.NumRaw(dun, "x0"), YMid = DungeonJson.NumRaw(dun, "y_mid"), W = DungeonJson.NumRaw(dun, "w"), H = DungeonJson.NumRaw(dun, "h"),
                    Sh = DungeonJson.NumRaw(dun, "sh"), Key = DungeonJson.NumRaw(dun, "key"),
                };
            JToken seats = DungeonJson.Truthy(tile) && tile.Type == JTokenType.Object ? tile["seats"] : null;
            if (DungeonJson.Truthy(seats) && seats is JArray)
            {
                foreach (JToken s in (JArray)seats)
                {
                    var a = s as JArray;
                    c.Seats.Add(a != null && a.Count >= 2 ? new[] { (int)DungeonJson.Num(a[0]), (int)DungeonJson.Num(a[1]) } : null);
                }
            }
            else
            {
                c.Seats.Add(new[] { 2, 2 });
                c.Seats.Add(new[] { 0, 2 });
                c.Seats.Add(new[] { 2, 0 });
                c.Seats.Add(new[] { 0, 0 });
            }
            return c;
        }
    }
}
