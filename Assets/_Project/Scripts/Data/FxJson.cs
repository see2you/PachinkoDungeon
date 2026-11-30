using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>큰 스킬(s3)의 등급별 연출 값 (fxgrade.grades의 s3와 cutin: HTML fx.js <c>G3[등급]</c>).</summary>
    public sealed class FxGrade3
    {
        public double Cut = double.NaN, Dur = double.NaN, Sc = double.NaN, Parts = double.NaN, L = double.NaN, ShakePx = double.NaN, ShakeSec = double.NaN, Tint = double.NaN, Dim = double.NaN, Band = double.NaN;
    }

    /// <summary>
    /// 이펙트의 표 (HTML fx.js <c>init(tables)</c>가 읽는 것): fxgrade(한도, 큰 스킬 배율, 컷인의 가운데와 기울기, 등급마다의 s1·s3와 띠 높이),
    /// fx_theme(캐릭터 → 속성 이름과 큰 스킬 이름). 없으면 HTML의 기본값 (LIMIT 420 · 4, BIG_MULT 1.1, CUT 322 · 14).
    /// </summary>
    public sealed class FxCfg
    {
        public double LimitParts = 420, LimitSkillFx = 4, BigMult = 1.1, CutCy = 322, CutSlope = 14;
        /// <summary>등급(1 ~ 6) → s3 값. 없는 등급은 null (HTML: <c>G3[g] || G3[1]</c>).</summary>
        public readonly Dictionary<int, FxGrade3> G3 = new Dictionary<int, FxGrade3>();
        /// <summary>등급(1 ~ 6) → s1 값 (작은 스킬: HTML <c>G1[g]</c>. Cut과 Band는 없다).</summary>
        public readonly Dictionary<int, FxGrade3> G1 = new Dictionary<int, FxGrade3>();
        public readonly Dictionary<string, string> ThemeOf = new Dictionary<string, string>(System.StringComparer.Ordinal);
        public readonly Dictionary<string, string> S3Of = new Dictionary<string, string>(System.StringComparer.Ordinal);
    }

    public static class FxJson
    {
        public static FxCfg CfgFromTables(TableSet tables)
        {
            var c = new FxCfg();
            JToken fg = tables.TryGet("fxgrade");
            if (DungeonJson.Truthy(fg))
            {
                JToken lim = fg["limits"];
                c.LimitParts = DungeonJson.NumRaw(lim, "particles");
                c.LimitSkillFx = DungeonJson.NumRaw(lim, "skill_fx");
                c.BigMult = DungeonJson.NumOr(fg, "big_skill_scale_mult", 1.1);
                JToken cc = fg["cutin_common"];
                c.CutCy = DungeonJson.NumRaw(cc, "center_y");
                c.CutSlope = DungeonJson.NumRaw(cc, "slope");
                if (fg["grades"] is JObject gs)
                    foreach (var kv in gs)
                    {
                        JToken g = kv.Value, b = g["s3"], cut = g["cutin"], a = g["s1"];
                        int grade = (int)DungeonJson.Num(g["grade"]);
                        c.G1[grade] = new FxGrade3
                        {
                            Dur = DungeonJson.NumRaw(a, "dur_sec"), Sc = DungeonJson.NumRaw(a, "scale"), Parts = DungeonJson.NumRaw(a, "particles"), L = DungeonJson.NumRaw(a, "layers"),
                            ShakePx = DungeonJson.NumRaw(a, "shake_px"), ShakeSec = DungeonJson.NumRaw(a, "shake_sec"), Tint = DungeonJson.NumRaw(a, "tint"), Dim = DungeonJson.NumRaw(a, "dim"),
                        };
                        c.G3[grade] = new FxGrade3
                        {
                            Cut = DungeonJson.NumRaw(b, "cutin_sec"), Dur = DungeonJson.NumRaw(b, "dur_sec"), Sc = DungeonJson.NumRaw(b, "scale"), Parts = DungeonJson.NumRaw(b, "particles"),
                            L = DungeonJson.NumRaw(b, "layers"), ShakePx = DungeonJson.NumRaw(b, "shake_px"), ShakeSec = DungeonJson.NumRaw(b, "shake_sec"), Tint = DungeonJson.NumRaw(b, "tint"),
                            Dim = DungeonJson.NumRaw(b, "dim"), Band = DungeonJson.NumRaw(cut, "band_h"),
                        };
                    }
            }
            JToken ft = tables.TryGet("fx_theme");
            if (ft != null && ft["chars"] is JObject chars)
                foreach (var kv in chars)
                {
                    JToken th = kv.Value["theme"], s3 = kv.Value["s3"];
                    if (th != null && th.Type != JTokenType.Null) c.ThemeOf[kv.Key] = JsValue.ToJsString(th);
                    if (s3 != null && s3.Type != JTokenType.Null) c.S3Of[kv.Key] = JsValue.ToJsString(s3);
                }
            return c;
        }
    }
}
