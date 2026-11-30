using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>Codex 16칸 몬스터 시트 한 종 (spr_mon_codex16.species: 칸 픽셀의 크기, 발 자리, 몸의 높이와 폭, 움직임).</summary>
    public sealed class CodexSpecies
    {
        public string Id = "", File = "", Move;
        public double CellW = double.NaN, CellH = double.NaN, FootX = double.NaN, FootY = double.NaN, BodyH = double.NaN, BodyW = double.NaN, HMult = double.NaN;
    }

    /// <summary>Codex 변종 (spr_mon_codex16.variants: 바탕 종의 시트에 빛깔).</summary>
    public sealed class CodexVariant
    {
        public string Id = "", Base = "", Tint;
        public double TintA = double.NaN;
    }

    /// <summary>적 슬롯의 기본 그림 (spr_mon.rows: A, B, E, X, G).</summary>
    public sealed class MonSlotArt
    {
        public string Id = "", Sprite = "", Shape = "";
        public double Zoom = double.NaN, Rise = double.NaN, Scale = double.NaN;
    }

    /// <summary>캐릭터 공격의 그림 값 (spr_char.rows의 줄과 스킬 아트의 fx_{id}_atk 표의 맨 위 칸). 없는 칸은 NaN, 글은 null.</summary>
    public sealed class AtkArt
    {
        // spr_char.rows
        public double AtkLenSec = double.NaN, AtkHitSec = double.NaN, TravelSec = double.NaN, PreSec = double.NaN, TipX = double.NaN, TipY = double.NaN;
        public string FxBase;
        // fx_{id}_atk (없으면 Has가 거짓)
        public bool HasFx;
        public double AnimSec = double.NaN, HitAtSec = double.NaN, ReleaseAtSec = double.NaN, FxTravelSec = double.NaN;
        public string Base;
        /// <summary>fx_{id}_atk의 weapon_tip, release_from (없으면 null).</summary>
        public double[] WeaponTip, ReleaseFrom;
        /// <summary>
        /// fx_{id}_atk.sprite.tip: Codex 스프라이트의 타격 칸 오른쪽 끝 (설계 단위). HTML은 같은 값을 js/art/cast_img.js의 <c>Cast[ID].TIP</c>(Art.tipOf)에서 읽는다
        /// (기준 결과를 만들 때 둘이 같은지 본다: Tools/golden/make_u4d3b.js). 유니티는 cast_img.js가 없어 표의 것을 쓴다.
        /// </summary>
        public double[] SpriteTip;
        /// <summary>fx_{id}_atk.sprite.trail ('sprite'면 스프라이트가 휘두른 자국을 그린다).</summary>
        public string SpriteTrail;
    }

    /// <summary>
    /// 던전 장면의 그림 설정 (HTML game.js가 <c>VIEW</c>(cfg_view.value), <c>SC</c>(spr_char.value), <c>SPEC</c>(spr_char.rows), <c>Fx.atkCfg</c>(fx_{id}_atk),
    /// <c>MOB_SLOT</c>(spr_mon.rows), <c>C16CFG</c>·<c>C16</c>·<c>C16V</c>(spr_mon_codex16)로 읽는 것). 값은 표 그대로이고 없으면 NaN·null이다.
    /// 기본값(<c>VIEW.hero_slot_w || 54</c> 등)은 쓰는 곳(PD.Game의 DungeonSession.Scene)이 HTML과 같은 자리에서 붙인다.
    /// </summary>
    public sealed class SceneArtCfg
    {
        // cfg_view.value
        public double HeroSlotW = double.NaN, HeroRearX = double.NaN, MobGap = double.NaN, Lunge = double.NaN, WalkPxSec = double.NaN, WalkStopSec = double.NaN,
            WalkDesignSec = double.NaN, HeroHMult = double.NaN, MobLungeCodex = double.NaN, DieFadeFromSec = double.NaN, DieGoneSec = double.NaN;
        // spr_char.value
        public double UnitH = double.NaN, BaseH = double.NaN;
        /// <summary>캐릭터 ID → 공격의 그림 값 (spr_char.rows와 fx_{id}_atk).</summary>
        public readonly Dictionary<string, AtkArt> AtkOf = new Dictionary<string, AtkArt>(System.StringComparer.Ordinal);
        /// <summary>적 슬롯 (표의 차례: HTML <c>for (const k in MOB_SLOT)</c>).</summary>
        public readonly List<MonSlotArt> Slots = new List<MonSlotArt>();
        /// <summary>spr_mon_codex16이 있는가 (HTML <c>C16CFG = DB.codex16 || null</c>).</summary>
        public bool HasCodex;
        public readonly Dictionary<string, double> CodexRatio = new Dictionary<string, double>(System.StringComparer.Ordinal);
        public double FlyHover = double.NaN, IdleFps = double.NaN, WindupSec = double.NaN, StrikeSec = double.NaN, ShadowW = double.NaN, HpBarGap = double.NaN;
        public int[] IdleFrames, WindupFrames, StrikeFrames;
        public readonly Dictionary<string, CodexSpecies> CodexOf = new Dictionary<string, CodexSpecies>(System.StringComparer.Ordinal);
        public readonly Dictionary<string, CodexVariant> CodexVarOf = new Dictionary<string, CodexVariant>(System.StringComparer.Ordinal);

        public MonSlotArt Slot(string id)
        {
            foreach (MonSlotArt s in Slots)
                if (s.Id == id) return s;
            return null;
        }
    }

    public static class SceneArtJson
    {
        public static SceneArtCfg CfgFromTables(TableSet tables)
        {
            var c = new SceneArtCfg();
            JToken view = tables.TryGet("cfg_view");
            JToken v = view != null ? view["value"] : null;
            if (v != null && v.Type == JTokenType.Object)
            {
                c.HeroSlotW = DungeonJson.NumRaw(v, "hero_slot_w");
                c.HeroRearX = DungeonJson.NumRaw(v, "hero_rear_x");
                c.MobGap = DungeonJson.NumRaw(v, "mob_gap");
                c.Lunge = DungeonJson.NumRaw(v, "lunge");
                c.WalkPxSec = DungeonJson.NumRaw(v, "walk_px_sec");
                c.WalkStopSec = DungeonJson.NumRaw(v, "walk_stop_sec");
                c.WalkDesignSec = DungeonJson.NumRaw(v, "walk_design_sec");
                c.HeroHMult = DungeonJson.NumRaw(v, "hero_h_mult");
                c.MobLungeCodex = DungeonJson.NumRaw(v, "mob_lunge_codex");
                JToken die = v["die"];
                if (DungeonJson.Truthy(die))
                {
                    c.DieFadeFromSec = DungeonJson.NumRaw(die, "fade_from_sec");
                    c.DieGoneSec = DungeonJson.NumRaw(die, "gone_sec");
                }
            }
            JToken sc = tables.TryGet("spr_char");
            if (sc != null)
            {
                c.UnitH = DungeonJson.NumRaw(sc["value"], "unit_h");
                c.BaseH = DungeonJson.NumRaw(sc["value"], "base_h");
                foreach (JToken r in tables.Rows("spr_char"))
                {
                    AtkArt a = AtkOf(c, JsValue.ToJsString(r["id"]));
                    a.AtkLenSec = DungeonJson.NumRaw(r, "atk_len_sec");
                    a.AtkHitSec = DungeonJson.NumRaw(r, "atk_hit_sec");
                    a.TravelSec = DungeonJson.NumRaw(r, "travel_sec");
                    a.FxBase = Str(r, "fx_base");
                    a.PreSec = DungeonJson.NumRaw(r, "pre_sec");
                    a.TipX = DungeonJson.NumRaw(r, "tip_x");
                    a.TipY = DungeonJson.NumRaw(r, "tip_y");
                }
            }
            foreach (string name in tables.Names)
            {
                if (!name.StartsWith("fx_", System.StringComparison.Ordinal) || !name.EndsWith("_atk", System.StringComparison.Ordinal) || name.Length <= 7) continue;
                JToken t = tables.TryGet(name);
                AtkArt a = AtkOf(c, name.Substring(3, name.Length - 7));   // HTML: /^fx_(.+)_atk$/
                a.HasFx = true;
                a.AnimSec = DungeonJson.NumRaw(t, "anim_sec");
                a.HitAtSec = DungeonJson.NumRaw(t, "hit_at_sec");
                a.ReleaseAtSec = DungeonJson.NumRaw(t, "release_at_sec");
                a.FxTravelSec = DungeonJson.NumRaw(t, "travel_sec");
                a.Base = Str(t, "base");
                a.WeaponTip = Nums(t["weapon_tip"]);
                a.ReleaseFrom = Nums(t["release_from"]);
                JToken sp = t["sprite"];
                if (sp != null && sp.Type == JTokenType.Object)
                {
                    a.SpriteTip = Nums(sp["tip"]);
                    a.SpriteTrail = Str(sp, "trail");
                }
            }
            if (tables.Has("spr_mon"))
                foreach (JToken r in tables.Rows("spr_mon"))
                {
                    string id = JsValue.ToJsString(r["id"]);
                    MonSlotArt s = c.Slot(id);
                    if (s == null) c.Slots.Add(s = new MonSlotArt { Id = id });   // byKey: 같은 열쇠는 뒤의 줄이 덮고 차례는 처음 자리
                    s.Sprite = Str(r, "sprite") ?? "";
                    s.Shape = Str(r, "shape") ?? "";
                    s.Zoom = DungeonJson.NumRaw(r, "zoom");
                    s.Rise = DungeonJson.NumRaw(r, "rise");
                    s.Scale = DungeonJson.NumRaw(r, "scale");
                }
            JToken c16 = tables.TryGet("spr_mon_codex16");
            JToken cv = c16 != null ? c16["value"] : null;
            if (DungeonJson.Truthy(cv) && cv.Type == JTokenType.Object)
            {
                c.HasCodex = true;
                if (cv["ratio"] is JObject ratio)
                    foreach (var kv in ratio) c.CodexRatio[kv.Key] = DungeonJson.Num(kv.Value);
                c.FlyHover = DungeonJson.NumRaw(cv, "fly_hover");
                c.IdleFps = DungeonJson.NumRaw(cv, "idle_fps");
                c.WindupSec = DungeonJson.NumRaw(cv, "windup_sec");
                c.StrikeSec = DungeonJson.NumRaw(cv, "strike_sec");
                c.ShadowW = DungeonJson.NumRaw(cv, "shadow_w");
                c.HpBarGap = DungeonJson.NumRaw(cv, "hp_bar_gap");
                c.IdleFrames = Ints(cv["idle_frames"]);
                c.WindupFrames = Ints(cv["windup_frames"]);
                c.StrikeFrames = Ints(cv["strike_frames"]);
            }
            if (c16 != null)
            {
                if (c16["species"] is JArray sp)
                    foreach (JToken r in sp)
                    {
                        if (r == null || r.Type != JTokenType.Object) continue;
                        var s = new CodexSpecies { Id = JsValue.ToJsString(r["id"]), File = Str(r, "file") ?? "", Move = Str(r, "move") };
                        JToken cell = r["cell"], foot = r["foot"];
                        if (cell is JArray ca && ca.Count >= 2) { s.CellW = DungeonJson.Num(ca[0]); s.CellH = DungeonJson.Num(ca[1]); }
                        if (foot is JArray fa && fa.Count >= 2) { s.FootX = DungeonJson.Num(fa[0]); s.FootY = DungeonJson.Num(fa[1]); }
                        s.BodyH = DungeonJson.NumRaw(r, "body_h");
                        s.BodyW = DungeonJson.NumRaw(r, "body_w");
                        s.HMult = DungeonJson.NumRaw(r, "h_mult");
                        c.CodexOf[s.Id] = s;
                    }
                if (c16["variants"] is JArray va)
                    foreach (JToken r in va)
                    {
                        if (r == null || r.Type != JTokenType.Object) continue;
                        var x = new CodexVariant { Id = JsValue.ToJsString(r["id"]), Base = Str(r, "base") ?? "", Tint = Str(r, "tint"), TintA = DungeonJson.NumRaw(r, "tint_a") };
                        c.CodexVarOf[x.Id] = x;
                    }
            }
            return c;
        }

        static AtkArt AtkOf(SceneArtCfg c, string id)
        {
            AtkArt a;
            if (!c.AtkOf.TryGetValue(id, out a)) c.AtkOf[id] = a = new AtkArt();
            return a;
        }

        static string Str(JToken o, string key)
        {
            if (o == null || o.Type != JTokenType.Object) return null;
            JToken t = o[key];
            if (t == null || t.Type == JTokenType.Null || t.Type == JTokenType.Undefined) return null;
            return JsValue.ToJsString(t);
        }

        static double[] Nums(JToken t)
        {
            var a = t as JArray;
            if (a == null) return null;
            var o = new double[a.Count];
            for (int i = 0; i < a.Count; i++) o[i] = DungeonJson.Num(a[i]);
            return o;
        }

        static int[] Ints(JToken t)
        {
            var a = t as JArray;
            if (a == null) return null;
            var o = new int[a.Count];
            for (int i = 0; i < a.Count; i++) o[i] = (int)DungeonJson.Num(a[i]);
            return o;
        }
    }
}
