using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Dungeon;
using PD.Data;

namespace PD.Game
{
    /// <summary>캐릭터 한 명을 이번 프레임에 어디에 어떻게 그리나 (HTML drawHero가 <c>Art.draw</c>에 넘기는 것). 유니티의 스프라이트가 따른다.</summary>
    public sealed class HeroMark
    {
        public bool Shown;
        /// <summary>발 가운데 (판 좌표. 내딛기와 맞은 흔들림을 더한 자리).</summary>
        public double X, Y;
        public double Alpha = 1;
        /// <summary>공격 동작의 시간 (공격하지 않으면 -1).</summary>
        public double Since = -1;
        /// <summary>걷기의 세기 0 ~ 1.</summary>
        public double Walk;
        /// <summary>쓰러진 뒤 흐른 초 (살아 있으면 -1).</summary>
        public double DeadSec = -1;
    }

    /// <summary>적 하나를 이번 프레임에 어디에 어떻게 그리나 (HTML drawMobCodex의 <c>drawImage</c>). 유니티의 스프라이트가 따른다.</summary>
    public sealed class MobMark
    {
        public bool Shown;
        /// <summary>Codex 시트의 종 (변종이면 바탕 종).</summary>
        public string Species = "";
        /// <summary>16칸 가운데 몇째 칸 (0 ~ 7 대기, 8 ~ 11 준비, 12 ~ 15 타격).</summary>
        public int Frame;
        /// <summary>발 자리 (판 좌표: 칸의 foot이 오는 곳)와 시트 픽셀 하나의 판 길이.</summary>
        public double FootX, FootY, Kk;
        public double Alpha = 1;
        /// <summary>변종의 빛깔 (없으면 "")과 섞는 양, 맞아서 옅게 번쩍임 (크림색 0.36).</summary>
        public string Tint = "";
        public double TintA;
        public bool Flash;
    }

    /// <summary>
    /// 던전 장면 (HTML game.js의 drawScene, drawDunTiles, drawHero, drawMob·drawMobCodex와 자리 heroX·heroY·heroTopY·mobGeo·mobUp·mobTopY·mobXs·mobOrder,
    /// 그림 고르기 resolveMobArt·codexOf, 화면 배율 zinfo·zk·blit·blitSpr, 공격 동작 atkSpec·atkSince). 글 그대로 옮겼다.
    /// 캔버스에 적는 것은 HTML과 같고(확인: Tests/Golden/u4d2_scene.json), 캐릭터와 적의 그림은 <c>art|…</c>, <c>drawImage|codex:…</c>로 적힐 뿐
    /// 유니티는 <see cref="HeroMarks"/>·<see cref="MobMarks"/>를 따라 스프라이트로 그린다. 바닥(층 1)과 위(층 0)는 <see cref="CanvasRec.Layer"/>로 나눈다:
    /// 스프라이트보다 뒤에 그리는 것(벽, 타일, 횃불, 배수 방의 기운, 슬롯 테두리, 발밑의 그림자와 등급 고리, 적의 그림자)이 층 1.
    /// 등급의 빛(Art.light)과 큰 스킬의 컷인은 <see cref="DungeonFx"/> (U4-d3a). 나머지 이펙트(Fx.attack·playSkill·sceneTransform·drawBack·drawFront·sync)와 스킬 아트의 상태 표시(FxStatus)는 U4-d3b.
    /// </summary>
    public sealed partial class DungeonSession
    {
        /// <summary>그림자 (HTML sprites/shadow.png, 28 × 10). '.' 빈칸, 'a' 알파 70, 'b' 알파 105, 색은 (20, 16, 28).</summary>
        public static readonly string[] ShadowPixels =
        {
            "........aaaaaaaaaaaa........",
            "....aaaaaaabbbbbbaaaaaaa....",
            "..aaaabbbbbbbbbbbbbbbbaaaa..",
            ".aaaabbbbbbbbbbbbbbbbbbaaaa.",
            "aaaabbbbbbbbbbbbbbbbbbbbaaaa",
            "aaaabbbbbbbbbbbbbbbbbbbbaaaa",
            ".aaaabbbbbbbbbbbbbbbbbbaaaa.",
            "..aaaabbbbbbbbbbbbbbbbaaaa..",
            "....aaaaaaabbbbbbaaaaaaa....",
            "........aaaaaaaaaaaa........",
        };

        const double SprWant = 1.4, MobStagger = 14, MobFade = 0.25, SceneRight = DW - 20;

        sealed class CodexPick
        {
            public CodexSpecies G;
            public string Img = "";
            public string Tint = "";
            public double TintA;
        }

        sealed class MobSprite
        {
            public CodexPick Codex;
            public double Kk;
            public string Move = "";
        }

        sealed class Geo
        {
            public double K, W, H, Up;
            public bool Codex;
        }

        SceneArtCfg _art;
        readonly Dictionary<string, MobSprite> _mobSprite = new Dictionary<string, MobSprite>(StringComparer.Ordinal);
        readonly Dictionary<string, FxAtk> _atkSpec = new Dictionary<string, FxAtk>(StringComparer.Ordinal);
        readonly Dictionary<HeroUnit, double[]> _walk = new Dictionary<HeroUnit, double[]>();
        double _sprKd = 2, _sprK = 1.4, _sprUnit = 1.43, _canvasW;
        bool _sprSmooth;

        /// <summary>캐릭터마다 (판의 자리 차례대로) 이번 프레임의 그림.</summary>
        public readonly List<HeroMark> HeroMarks = new List<HeroMark>();
        /// <summary>적마다 (run.mobs의 차례대로) 이번 프레임의 그림.</summary>
        public readonly List<MobMark> MobMarks = new List<MobMark>();
        /// <summary>그리는 차례 (HTML: 뒤 줄 → 앞 줄, 공격하는 캐릭터를 나중에. 적은 큰 적부터). 캐릭터 다음에 적이다. 나중일수록 위에.</summary>
        public readonly List<int> HeroDrawOrder = new List<int>(), MobDrawOrder = new List<int>();
        /// <summary>장면의 흔들림 (판 좌표, 이번 프레임). 스프라이트도 같이 옮긴다.</summary>
        public double ShakeX, ShakeY;
        /// <summary>이펙트의 흔들림과 당겨 보기 (HTML Fx.sceneTransform: 흔들림 뒤에 옮기고 (W/2, FLOOR − 40)을 가운데로 SceneZoom배). 스프라이트도 같이.</summary>
        public double SceneDx, SceneDy, SceneZoom = 1;
        /// <summary>이펙트의 앞 층 (공격 이펙트, 섬광, 파편: 스프라이트 앞, 컷인의 띠 아래).</summary>
        public const int FrontLayer = 3;

        /// <summary>판 좌표의 점이 이번 프레임의 장면 변환(흔들림, 이펙트의 흔들림과 당겨 보기) 뒤에 오는 곳. 스프라이트를 놓을 때 쓴다.</summary>
        public void ScenePoint(double x, double y, out double sx, out double sy)
        {
            double cx = DungeonFx.W / 2, cy = Floor - 40;
            sx = ShakeX + SceneDx + cx + (x - cx) * SceneZoom;
            sy = ShakeY + SceneDy + cy + (y - cy) * SceneZoom;
        }

        /// <summary>
        /// 장면의 그림 설정. 있으면 HTML drawScene 전체를 그리고 자리도 HTML의 것(<see cref="HeroX"/> 등)을 쓴다.
        /// 없으면 장면의 피해 글자만 그리고 자리는 생성자의 <see cref="IDungeonGeometry"/>를 쓴다 (U4-d 기준 결과).
        /// </summary>
        public SceneArtCfg Art
        {
            get { return _art; }
            set
            {
                _art = value;
                if (_art != null)
                {
                    WalkPx = WalkPxOf(_art, _view);
                    ResolveMobArt(StageNow);
                }
            }
        }

        /// <summary>던전의 이펙트 (HTML js/fx.js: 지금은 컷인과 시계. U4-d3a). 없으면 컷인을 그리지 않는다 (U4-d 기준 결과).</summary>
        public DungeonFx Effects;

        /// <summary>HTML onCutin의 <c>Fx.startCut(q)</c>: q = meta(h) + 이름, 스킬 이름, 길이, 글꼴, 얼굴(Art.draw: 발 (x − 4k, yb + 168k), 배율 k, 대기 0.7초).</summary>
        void StartCut(HeroUnit h, SkillDef sk, double sec)
        {
            if (Effects == null) return;
            string id = h.Def.Id;
            PD.Core.Rules.CharRow cr;
            _db.CharOf.TryGetValue(id, out cr);
            var q = new CutQ
            {
                I = h.Idx, Grade = (int)h.Def.Grade, Id = id, Role = h.Def.Role ?? "", Color = HeroColorRaw(id), Ranged = cr != null && cr.AtkType == "ranged",
                Name = h.Def.Name ?? "", Skill = sk.Name ?? "", Dur = sec, Font = FontDisp,
                Face = (c, x, yb, k) => c.Mark("art", id, x - 4 * k, yb + 168 * k, k, 0.7, -1, false),
            };
            Effects.StartCut(q, _fxRand);
        }

        /// <summary>HTML onSkill의 <c>q = meta(h); q.big = sk.kind === 3; Fx.playSkill(q)</c>.</summary>
        void PlaySkill(HeroUnit h, bool big)
        {
            string id = h.Def.Id;
            PD.Core.Rules.CharRow cr;
            _db.CharOf.TryGetValue(id, out cr);
            Effects.PlaySkill(new FxSkillQ { I = h.Idx, Grade = h.Def.Grade, Id = id, Role = h.Def.Role ?? "", Color = HeroColorRaw(id), Ranged = cr != null && cr.AtkType == "ranged", Big = big });
        }

        /// <summary>HTML <c>DB.charOf[id].color</c> (없으면 undefined: themeFromColor가 기본 색을 쓴다).</summary>
        string HeroColorRaw(string id)
        {
            string col;
            return _view.CharColor.TryGetValue(id, out col) ? col : null;
        }

        /// <summary>Codex 시트를 가진 종 (HTML <c>c16Imgs</c>: 불러온 그림). 없으면 표의 종 모두.</summary>
        public Func<string, bool> CodexLoaded;

        bool SceneArt
        {
            get { return _art != null; }
        }

        static double Or(double v, double d)
        {
            return v != 0 && !double.IsNaN(v) ? v : d;
        }

        // ───── 크기 ─────

        DungeonTileCfg TileD
        {
            get { return _view.DungeonTile; }
        }

        double HeroMult
        {
            get { return Or(_art.HeroHMult, 1); }
        }

        /// <summary>HTML <c>HERO_H = TILE_D ? TILE_D.key : SC.base_h * HERO_MULT</c>.</summary>
        double HeroH
        {
            get { return TileD != null ? TileD.Key : _art.BaseH * HeroMult; }
        }

        /// <summary>HTML <c>HERO_SC = HERO_H / SC.unit_h</c>: 설계 단위 1의 판 길이.</summary>
        double HeroSc
        {
            get { return HeroH / _art.UnitH; }
        }

        /// <summary>HTML <c>WALK_PX</c>: walk_design_sec × (HERO_H / unit_h), 없으면 walk_px_sec || 110.</summary>
        public static double WalkPxOf(SceneArtCfg art, ViewCfg view)
        {
            double heroH = view.DungeonTile != null ? view.DungeonTile.Key : art.BaseH * Or(art.HeroHMult, 1);
            return art.WalkDesignSec > 0 ? art.WalkDesignSec * (heroH / art.UnitH) : Or(art.WalkPxSec, 110);
        }

        /// <summary>
        /// HTML <c>resize()</c>의 던전 배율: 캔버스의 CSS 폭 × 기기 배율(wCss × dpr)로 판 좌표 1의 기기 픽셀(perUnit)을 정하고 스프라이트 한 픽셀의 크기 sprK를 고른다.
        /// 유니티는 던전 캔버스 요소의 화면 픽셀 폭을 wCss × dpr로 준다.
        /// </summary>
        public void SetScreen(double wCss, double dpr)
        {
            double perUnit = (wCss * dpr) / (DW - 26);
            double want = SprWant;
            _sprKd = JsMath.Max(1, JsMath.Round(perUnit * want));
            _sprK = _sprKd / perUnit;
            _sprUnit = perUnit;
            _sprSmooth = _sprK < want * 0.82 || _sprK > want * 1.2;
            if (_sprSmooth) _sprK = want;
            _canvasW = JsMath.Round(wCss * dpr);
        }

        public double SprK
        {
            get { return _sprK; }
        }

        // ───── 자리 (HTML heroStep … mobOrder) ─────

        double HeroStep()
        {
            return Or(_art.HeroSlotW, 54);
        }

        double HeroFront()
        {
            return Or(_art.HeroRearX, 40) + 3 * HeroStep();
        }

        int[] SeatOf(int i)
        {
            List<int[]> s = _view.Seats;
            return s != null && i >= 0 && i < s.Count && s[i] != null ? s[i] : null;
        }

        /// <summary>HTML <c>heroX(i)</c>: 타일 판의 자리 [줄, 칸]의 가운데.</summary>
        public double HeroX(int i)
        {
            DungeonTileCfg T = TileD;
            int[] s = T != null ? SeatOf(i) : null;
            if (s == null) return HeroFront() - i * HeroStep();
            return T.X0 + s[1] * T.W + (2 - s[0]) * T.Sh + T.W / 2 - T.Sh / 2;
        }

        /// <summary>HTML <c>heroY(i)</c>: 줄의 높이 (가운데 줄이 바닥).</summary>
        public double HeroY(int i)
        {
            DungeonTileCfg T = TileD;
            int[] s = T != null ? SeatOf(i) : null;
            return s != null ? T.YMid + (s[0] - 1) * T.H : Floor;
        }

        /// <summary>HTML <c>heroTopY(i)</c>: 발 + (그림 상자의 위 × 배율, 없으면 −키) − 6. 지금의 그림은 상자(BOX)가 없다.</summary>
        public double HeroTopY(int i)
        {
            return HeroY(i) + (-HeroH) - 6;
        }

        CodexPick CodexOf(string id)
        {
            if (!_art.HasCodex || string.IsNullOrEmpty(id)) return null;
            CodexSpecies g;
            if (_art.CodexOf.TryGetValue(id, out g) && Loaded(id)) return new CodexPick { G = g, Img = "codex:" + id };
            CodexVariant v;
            if (_art.CodexVarOf.TryGetValue(id, out v) && _art.CodexOf.TryGetValue(v.Base, out g) && Loaded(v.Base))
                return new CodexPick { G = g, Img = "codex:" + v.Base, Tint = v.Tint ?? "", TintA = Or(v.TintA, 0) };
            return null;
        }

        bool Loaded(string id)
        {
            return CodexLoaded == null || CodexLoaded(id);
        }

        /// <summary>HTML <c>resolveMobArt(stage)</c>: 슬롯마다 (1) 스테이지의 종 (2) 슬롯의 기본 그림의 Codex 시트. 크기는 키 × ratio × h_mult를 몸의 높이로.</summary>
        void ResolveMobArt(StageDef stage)
        {
            if (_art == null) return;
            foreach (MonSlotArt S0 in _art.Slots)
            {
                string k = S0.Id;
                MobDef md;
                string want0 = stage != null && stage.Mobs.TryGetValue(k, out md) && md != null ? md.Species : "";
                CodexPick cx = CodexOf(want0) ?? CodexOf(S0.Sprite);
                if (cx != null)
                {
                    double ratio;
                    double r = _art.CodexRatio.TryGetValue(k, out ratio) ? Or(ratio, 1) : 1;
                    double H = (TileD != null ? TileD.Key : HeroH) * r * Or(cx.G.HMult, 1);
                    _mobSprite[k] = new MobSprite { Codex = cx, Kk = H / cx.G.BodyH, Move = cx.G.Move ?? "" };
                    continue;
                }
                _mobSprite[k] = new MobSprite { Codex = null, Kk = 1, Move = "" };   // 옛 시트와 코드 그림은 유니티에 없다 (기본 그림은 모두 Codex 시트가 있다)
            }
        }

        Geo MobGeo(string type)
        {
            MobSprite S;
            if (!_mobSprite.TryGetValue(type, out S) || S.Codex == null) return new Geo { K = 1, W = 70, H = 80, Up = 0 };
            CodexSpecies G = S.Codex.G;
            double kk = S.Kk;
            return new Geo
            {
                K = kk, W = G.BodyW * kk, H = G.BodyH * kk, Codex = true,
                Up = G.Move == "fly" ? (TileD != null ? TileD.Key : HeroH) * Or(_art.FlyHover, 0) : 0,
            };
        }

        double MobUp(MobUnit m)
        {
            Geo g = MobGeo(m.Type);
            return g.Up + (g.Up != 0 && !double.IsNaN(g.Up) && m.Idx % 2 != 0 ? MobStagger * (g.Codex ? _sprK : g.K) : 0);
        }

        /// <summary>HTML <c>mobTopY(m)</c>.</summary>
        public double MobTopY(MobUnit m)
        {
            Geo g = MobGeo(m.Type);
            return Floor - MobUp(m) - g.H;
        }

        /// <summary>HTML <c>mobXs()</c>: 맨 앞 적은 맨 앞 캐릭터 바로 앞, 맨 뒤 적은 오른쪽 벽 안쪽. 모자라면 사이를 고르게 좁힌다.</summary>
        public List<double> MobXs()
        {
            var outp = new List<double>();
            int n = Run.Mobs.Count;
            if (n == 0) return outp;
            var ws = new double[n];
            for (int i = 0; i < n; i++) ws[i] = MobGeo(Run.Mobs[i].Type).W;
            double first = HeroFront() + Or(_art.MobGap, 44) + ws[0] / 2, last = JsMath.Max(first, SceneRight - ws[n - 1] / 2);
            var gaps = new double[Math.Max(0, n - 1)];
            double total = 0;
            for (int i = 0; i + 1 < n; i++)
            {
                gaps[i] = ((ws[i] + ws[i + 1]) / 2) * 0.86 + 4;
                total += gaps[i];
            }
            double k = JsMath.Min(1, (last - first) / (total != 0 && !double.IsNaN(total) ? total : 1));
            double x = first;
            outp.Add(x);
            for (int i = 0; i + 1 < n; i++)
            {
                x += gaps[i] * k;
                outp.Add(x);
            }
            return outp;
        }

        List<int> MobOrder()
        {
            var idx = new List<int>();
            foreach (MobUnit m in Run.Mobs) idx.Add(m.Idx);
            idx.Sort((a, b) =>
            {
                double d = MobGeo(Run.Mobs[b].Type).W - MobGeo(Run.Mobs[a].Type).W;
                if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
                return b - a;
            });
            return idx;
        }

        double GeoHeroX(int i)
        {
            return SceneArt || _geo == null ? HeroX(i) : _geo.HeroX(i);
        }

        double GeoHeroTopY(int i)
        {
            return SceneArt || _geo == null ? HeroTopY(i) : _geo.HeroTopY(i);
        }

        double GeoMobX(MobUnit m)
        {
            return SceneArt || _geo == null ? MobXs()[m.Idx] : _geo.MobX(Run, m.Idx);
        }

        double GeoMobTopY(MobUnit m)
        {
            return SceneArt || _geo == null ? MobTopY(m) : _geo.MobTopY(m);
        }

        // ───── 공격 동작 (HTML atkSpec, atkSince) ─────

        /// <summary>
        /// HTML <c>atkSpec(id)</c>의 시간: 길이 = fx.anim_sec || spr_char.atk_len_sec || 0.6, 맞는 때 = (원거리면 release_at_sec, 아니면 hit_at_sec) || hit_at_sec || atk_hit_sec || 0.24,
        /// rate = max(1, 길이 / 공격 간격), 날아가는 때 = 원거리면 fx.travel_sec ?? spr_char.travel_sec ?? 0.12, lead = min(맞는 때 / rate + 날아가는 때, 간격 × 0.95).
        /// </summary>
        public double AtkLead(string id)
        {
            return AtkSpecOf(id).Lead;
        }

        /// <summary>HTML <c>atkSpec(id)</c> 전부 (기본 공격의 이펙트가 쓴다). 속성의 색 단은 <see cref="Effects"/>가 있을 때.</summary>
        public FxAtk AtkSpec(string id)
        {
            return AtkSpecOf(id);
        }

        /// <summary>
        /// HTML <c>atkSpec(id)</c>: 갈래 base = fx.base || spr_char.fx_base || (원거리 'orb', 근접 'hit'), 이펙트를 붙이는 자리 from = 스프라이트의 TIP × HERO_SC
        /// (TIP이 없으면 (fx.weapon_tip || fx.release_from || [tip_x || 24, tip_y || 56]) × TIP_K, y는 위로), sprite = TIP이 있는가, trailOff = sprite이고 fx.sprite.trail이 'sprite',
        /// pre = (spr_char.pre_sec || 0.10) / rate, hit = 맞는 때 / rate, arc = 약병이면 50 아니면 46, aoe 거짓 (K-17). TIP은 표의 fx_{id}_atk.sprite.tip (= cast_img.js의 TIP).
        /// </summary>
        FxAtk AtkSpecOf(string id)
        {
            FxAtk a;
            if (_atkSpec.TryGetValue(id, out a))
            {
                if (a.Th == null && Effects != null) a.Th = Effects.Theme(id, HeroColorRaw(id), a.Type == "ranged");
                return a;
            }
            CharRowView c = CharOf(id);
            AtkArt f;
            if (_art == null || !_art.AtkOf.TryGetValue(id, out f)) f = new AtkArt();
            bool ranged = c.AtkType == "ranged";
            double fcAnim = f.HasFx ? f.AnimSec : double.NaN, fcHit = f.HasFx ? f.HitAtSec : double.NaN, fcRel = f.HasFx ? f.ReleaseAtSec : double.NaN;
            double len = Or(Or(fcAnim, f.AtkLenSec), 0.6);
            double hit = Or(Or(Or(ranged ? fcRel : fcHit, fcHit), f.AtkHitSec), 0.24);
            double rate = JsMath.Max(1, len / c.AtkIntervalSec);
            string bas = (f.HasFx ? f.Base : null) is string b0 && b0.Length > 0 ? b0 : !string.IsNullOrEmpty(f.FxBase) ? f.FxBase : ranged ? "orb" : "hit";
            double tv = ranged ? (f.HasFx && !double.IsNaN(f.FxTravelSec) ? f.FxTravelSec : !double.IsNaN(f.TravelSec) ? f.TravelSec : 0.12) : 0;
            double[] T = f.HasFx ? f.SpriteTip : null;
            double[] tip = (f.HasFx ? f.WeaponTip ?? f.ReleaseFrom : null) ?? new[] { Or(f.TipX, 24), Or(f.TipY, 56) };
            double tipK = (_art != null ? HeroMult : 1) / 1.4;
            double[] from = T != null && T.Length >= 2 && _art != null ? new[] { T[0] * HeroSc, T[1] * HeroSc } : new[] { tip[0] * tipK, -tip[1] * tipK };
            bool sprite = T != null && T.Length >= 2;
            a = new FxAtk
            {
                Id = id, Sprite = sprite, TrailOff = sprite && f.SpriteTrail == "sprite", Type = ranged ? "ranged" : "melee", Base = bas,
                Th = Effects != null ? Effects.Theme(id, HeroColorRaw(id), ranged) : null, From = from, Pre = Or(f.PreSec, 0.10) / rate, Hit = hit / rate, Tv = tv,
                Arc = bas == "flask" ? 50 : 46, Aoe = false, Rate = rate, AnimLen = len, Lead = JsMath.Min(hit / rate + tv, c.AtkIntervalSec * 0.95),
            };
            _atkSpec[id] = a;
            return a;
        }

        struct CharRowView
        {
            public string AtkType;
            public double AtkIntervalSec;
        }

        CharRowView CharOf(string id)
        {
            PD.Core.Rules.CharRow r;
            if (_db.CharOf.TryGetValue(id, out r)) return new CharRowView { AtkType = r.AtkType, AtkIntervalSec = r.AtkIntervalSec };
            return new CharRowView { AtkType = "", AtkIntervalSec = double.NaN };
        }

        /// <summary>HTML <c>atkSince(h)</c>: 공격 동작의 시간 (공격하지 않으면 -1). lead는 판에 준 것(h.Lead).</summary>
        double AtkSince(HeroUnit h)
        {
            FxAtk A = AtkSpecOf(h.Def.Id);
            if (!h.Alive || Run.Phase != DungeonPhase.Fight) return -1;
            if (h.Wound) return JsMath.Max(0, Run.Bt - h.WindB) * A.Rate;
            double v = (h.Lead + Run.Bt - h.ActB) * A.Rate;
            return h.ActB >= 0 && v < A.AnimLen ? v : -1;
        }

        // ───── 그리기 (HTML zinfo, zk, blit, blitSpr) ─────

        void ZInfo(double z, out double kd, out double k)
        {
            if (_sprSmooth) { kd = 0; k = _sprK * z; return; }
            if (z == 1) { kd = _sprKd; k = _sprK; return; }
            double want = SprWant * z * _sprUnit, kd0 = JsMath.Max(1, JsMath.Round(want)), r = kd0 / want;
            if (r > 0.87 && r < 1.15) { kd = kd0; k = kd0 / _sprUnit; }
            else { kd = 0; k = SprWant * z; }
        }

        double Zk(double z)
        {
            double kd, k;
            ZInfo(z, out kd, out k);
            return k;
        }

        void Blit(string img, double sx, double sy, double sw, double sh, double x, double y, double kd)
        {
            CanvasRec c = Canvas;
            double sc = _canvasW / DW;
            c.Set("imageSmoothingEnabled", "false");
            c.DrawImage(img, sx, sy, sw, sh, JsMath.Round(x * sc) / sc, JsMath.Round(y * sc) / sc, (sw * kd) / sc, (sh * kd) / sc);
            c.Set("imageSmoothingEnabled", "true");
        }

        void BlitSpr(string img, double sx, double sy, double sw, double sh, double x, double y, double z)
        {
            double kd, k;
            ZInfo(z != 0 && !double.IsNaN(z) ? z : 1, out kd, out k);
            if (kd != 0) { Blit(img, sx, sy, sw, sh, x, y, kd); return; }
            CanvasRec c = Canvas;
            string up = "up:" + img + "@" + N(sx) + "," + N(sy) + "/" + N(sw * 4) + "x" + N(sh * 4);   // 4배로 키운 캔버스 (upCv)
            c.Set("imageSmoothingEnabled", "true");
            c.Set("imageSmoothingQuality", "high");
            c.DrawImage(up, 0, 0, sw * 4, sh * 4, x, y, sw * k, sh * k);
        }

        // ───── 장면 (HTML drawScene) ─────

        void DrawScene(double t)
        {
            CanvasRec c = Canvas;
            double top = 206, bottom = 522;
            c.Save();
            c.BeginPath();
            c.Rect(13, top, DW - 26, bottom - top);
            c.Clip();
            ShakeX = ShakeY = 0;
            if (t < Fx.ShakeUntil)
            {
                ShakeX = (_fxRand.Next() - 0.5) * 6;
                ShakeY = (_fxRand.Next() - 0.5) * 4;
                c.Translate(ShakeX, ShakeY);
            }
            SceneDx = SceneDy = 0;
            SceneZoom = 1;
            if (FxOn)
            {
                Effects.SceneTransform(c);                        // 스킬의 흔들림과 당겨 보기. 위쪽 정보는 움직이지 않는다
                SceneDx = Effects.SceneDx;
                SceneDy = Effects.SceneDy;
                SceneZoom = Effects.SceneZoom;
            }
            c.Layer(1);
            // 벽과 바닥
            c.FillStyle = "rgba(19,12,30,.35)";
            c.FillRect(13, top, DW - 26, bottom - top);
            double off = WallScroll % 72;
            c.BeginPath();
            int j = 0;
            for (double y = top + 6; y < Floor; j++, y += 34)
            {
                c.MoveTo(13, y);
                c.LineTo(DW - 13, y);
                for (double x = (j % 2 != 0 ? 36 : 0) - off; x <= DW; x += 72)
                {
                    c.MoveTo(x, y);
                    c.LineTo(x, y + 34);
                }
            }
            c.LineWidth = 1.5;
            c.StrokeStyle = "rgba(255,243,214,.07)";
            c.Stroke();
            if (TileD != null) DrawDunTiles(c, bottom);
            else
            {
                c.FillStyle = "#21132f";
                c.FillRect(13, Floor, DW - 26, bottom - Floor);
                c.FillStyle = "rgba(255,243,214,.14)";
                c.FillRect(13, Floor, DW - 26, 2);
            }
            // 횃불
            foreach (double tx in new[] { ((80 - WallScroll) % (DW + 80) + DW + 80) % (DW + 80) - 30, ((300 - WallScroll) % (DW + 80) + DW + 80) % (DW + 80) - 30 })
            {
                double fl = JsMath.Sin(t * 11 + tx) * 2;
                int g = c.CreateRadialGradient(tx, 262, 4, tx, 262, 70);
                c.AddColorStop(g, 0, "rgba(255,200,58,.3)");
                c.AddColorStop(g, 1, "rgba(255,200,58,0)");
                c.FillGradient(g);
                c.FillRect(tx - 70, 192, 140, 140);
                c.FillStyle = Shade;
                c.FillRect(tx - 3, 268, 6, 22);
                c.BeginPath();
                c.Ellipse(tx, 258 + fl * 0.3, 7, 11 + fl, 0, 0, TAU);
                c.FillStyle = Torch;
                c.Fill();
                c.BeginPath();
                c.Ellipse(tx, 261, 3.5, 6, 0, 0, TAU);
                c.FillStyle = Cream;
                c.Fill();
            }
            // 배수가 켜진 방의 기운
            if (Run.RoomMult > 0)
            {
                c.FillStyle = "rgba(255,111,181," + JsNum.ToFixed(0.06 + 0.04 * JsMath.Sin(t * 5), 3) + ")";
                c.FillRect(13, top, DW - 26, bottom - top);
            }
            if (Run.Slot.On)
            {
                c.LineWidth = 12;
                c.StrokeStyle = "rgba(255,91,69," + JsNum.ToFixed(0.22 + 0.12 * JsMath.Sin(t * 9), 2) + ")";
                c.StrokeRect(13, top, DW - 26, bottom - top);
            }
            List<double> xs = MobXs();
            // 그리는 순서 (등급별_연출_기준 6.1): 어둡게 하는 막과 바닥 이펙트 → 등급의 빛 → 캐릭터와 적 → 공격 이펙트 → 스킬 이펙트 → 파편 → 피해 숫자
            bool casting = false;
            if (FxOn)
            {
                var enemies = new List<FxEnemy>();
                foreach (MobUnit m in Run.Mobs)
                {
                    Geo g = MobGeo(m.Type);
                    enemies.Add(new FxEnemy { X = xs[m.Idx], W = g.W, H = g.H, Lift = MobUp(m), Alive = m.Alive, Ref = m, Shown = m.Alive || t - m.Died <= MobFade });   // 공격 이펙트가 맞을 적에 묶여 그 적과 함께 사라진다
                }
                Effects.Sync(_fxHeroes, enemies);
                Effects.DrawBack(c);                              // 층 1: 스프라이트 뒤
                casting = Effects.Casting();
            }
            // 등급의 빛 (Art.light: 전설부터. kit.js Kit.light). 스킬이 한창이면 0.35
            for (int i = Run.Heroes.Count - 1; i >= 0; i--)
            {
                HeroUnit h = Run.Heroes[i];
                if (h.Alive) DungeonFx.ArtLight(c, HeroX(i), HeroY(i), HeroSc, t, h.Def.Grade, HeroCol(h.Def.Id), casting ? 0.35 : 1);
            }
            // 뒤 줄을 먼저, 공격하고 있는 캐릭터를 나중에 (공격_동작 5장)
            var order = new List<HeroUnit>(Run.Heroes);
            order.Sort((a, b) =>
            {
                int ra = Row(a), rb = Row(b);
                if (ra != rb) return ra - rb;
                int sa = AtkSince(a) >= 0 ? 1 : 0, sb = AtkSince(b) >= 0 ? 1 : 0;
                if (sa != sb) return sa - sb;
                return b.Idx - a.Idx;
            });
            while (HeroMarks.Count < Run.Heroes.Count) HeroMarks.Add(new HeroMark());
            while (HeroMarks.Count > Run.Heroes.Count) HeroMarks.RemoveAt(HeroMarks.Count - 1);
            foreach (HeroMark hm in HeroMarks) hm.Shown = false;
            HeroDrawOrder.Clear();
            foreach (HeroUnit h in order)
            {
                HeroDrawOrder.Add(h.Idx);
                DrawHero(h, t);
            }
            while (MobMarks.Count < Run.Mobs.Count) MobMarks.Add(new MobMark());
            while (MobMarks.Count > Run.Mobs.Count) MobMarks.RemoveAt(MobMarks.Count - 1);
            foreach (MobMark mm in MobMarks) mm.Shown = false;
            MobDrawOrder.Clear();
            foreach (int i in MobOrder())
            {
                MobDrawOrder.Add(i);
                DrawMob(Run.Mobs[i], xs[i], t);
            }
            if (FxOn)
            {
                c.Layer(FrontLayer);                              // 층 3: 스프라이트 앞 (공격 이펙트, 섬광, 파편)
                Effects.DrawFront(c);
            }
            // 피해와 획득 글자
            c.Layer(0);
            for (int i = Fx.Popups.Count - 1; i >= 0; i--)
            {
                Popup p = Fx.Popups[i];
                double age = t - p.T0;
                if (age > 0.8)
                {
                    Fx.Popups.RemoveAt(i);
                    continue;
                }
                c.GlobalAlpha = age > 0.5 ? 1 - (age - 0.5) / 0.3 : 1;
                DText(p.Text, JsMath.Min(DW - 40, JsMath.Max(40, p.X)), p.Y - age * 40, p.Size, p.Color, 4);
            }
            c.GlobalAlpha = 1;
            c.Restore();
        }

        int Row(HeroUnit h)
        {
            int[] s = TileD != null ? SeatOf(h.Idx) : null;
            return s != null ? s[0] : 0;
        }

        string HeroCol(string id)
        {
            string col;
            return _view.CharColor.TryGetValue(id, out col) && !string.IsNullOrEmpty(col) ? col : Stone;
        }

        /// <summary>HTML <c>drawDunTiles(c, bottom)</c>: UI의 BD와 같은 평행사변형 타일 줄 셋을 바닥이 흐르는 만큼 민다.</summary>
        void DrawDunTiles(CanvasRec c, double bottom)
        {
            DungeonTileCfg T = TileD;
            double top = T.YMid - 1.5 * T.H;
            c.FillStyle = "#140c22";
            c.FillRect(13, top, DW - 26, bottom - top);
            double off = ((WallScroll % T.W) + T.W) % T.W;
            for (int r = 0; r < 3; r++)
            {
                double y = top + r * T.H, far = (2.0 - r) / 3;
                for (double x = -T.W * 2 - off + ((T.X0 % T.W) + T.W) % T.W; x < DW + T.W; x += T.W)
                {
                    double xl = x + (2 - r) * T.Sh;
                    TilePath(c, T, xl, y);
                    c.Save();
                    c.Clip();
                    int face = c.CreateLinearGradient(xl, y, xl + T.W, y + T.H);
                    c.AddColorStop(face, 0, "#2d6e8c");
                    c.AddColorStop(face, 0.45, "#1d4c64");
                    c.AddColorStop(face, 1, "#143c52");
                    c.FillGradient(face);
                    c.FillRect(xl - T.Sh, y, T.W + T.Sh, T.H);
                    c.FillStyle = "rgba(11,16,36," + JsNum.ToFixed(0.25 + far * 0.25, 2) + ")";
                    c.FillRect(xl - T.Sh, y, T.W + T.Sh, T.H);
                    c.FillStyle = "#0b1024";
                    c.FillRect(xl - T.Sh, y + T.H - 3.5, T.W + T.Sh, 3.5);
                    c.Restore();
                    TilePath(c, T, xl, y);
                    c.StrokeStyle = "#0b1024";
                    c.LineWidth = 1.6;
                    c.Stroke();
                    c.BeginPath();
                    c.MoveTo(xl + 2, y + 1.5);
                    c.LineTo(xl + T.W - 2, y + 1.5);
                    c.StrokeStyle = "rgba(154,166,207,.38)";
                    c.LineWidth = 1.1;
                    c.Stroke();
                }
            }
            c.FillStyle = "rgba(255,243,214,.10)";
            c.FillRect(13, top, DW - 26, 1.5);
        }

        static void TilePath(CanvasRec c, DungeonTileCfg T, double xl, double y)
        {
            c.BeginPath();
            c.MoveTo(xl, y);
            c.LineTo(xl + T.W, y);
            c.LineTo(xl + T.W - T.Sh, y + T.H);
            c.LineTo(xl - T.Sh, y + T.H);
            c.ClosePath();
        }

        /// <summary>HTML <c>drawHero(h, t)</c> (그림이 있는 21종): 발밑의 그림자와 등급 고리를 그리고 그림(Art.draw)은 'art|…'로 적는다.</summary>
        void DrawHero(HeroUnit h, double t)
        {
            CanvasRec c = Canvas;
            string id = h.Def.Id;
            double x0 = HeroX(h.Idx), Y = HeroY(h.Idx);
            HeroMark mk = HeroMarks[h.Idx];
            if (!h.Alive)
            {
                double ds = JsMath.Max(0, t - h.Died), end = Or(_art.DieGoneSec, 1.1), fade = Or(_art.DieFadeFromSec, 0.8);
                if (ds >= end || Run.Phase == DungeonPhase.Walk) return;
                double alpha = ds > fade ? JsMath.Max(0, 1 - (ds - fade) / (end - fade)) : 1;
                c.GlobalAlpha = alpha;
                c.Mark("art", id, x0, Y, HeroSc, t, -1, false, 0, ds);
                c.GlobalAlpha = 1;
                mk.Shown = true; mk.X = x0; mk.Y = Y; mk.Alpha = alpha; mk.Since = -1; mk.Walk = 0; mk.DeadSec = ds;
                return;
            }
            double since = AtkSince(h);
            bool melee = AtkSpecOf(id).Type == "melee";
            double lunge = since >= 0 && melee
                ? Or(_art.Lunge, 0) * JsMath.Sin(JsMath.Min(1, since / 0.12) * Math.PI / 2) * (since < 0.36 ? 1 : JsMath.Max(0, 1 - (since - 0.36) / 0.24))
                : 0;
            bool walking = Run.Phase == DungeonPhase.Walk && !Run.Slot.Spinning && Run.Cut == null;
            double[] w;
            if (!_walk.TryGetValue(h, out w)) _walk[h] = w = new[] { t, 0.0 };
            double wdt = JsMath.Max(0, t - w[0]);
            w[0] = t;
            w[1] = walking ? 1 : JsMath.Max(0, w[1] - wdt / Or(_art.WalkStopSec, 0.3));
            double jolt = t - h.Hit < 0.1 ? -2.5 : 0;
            c.FillStyle = "rgba(0,0,0,.3)";
            c.BeginPath();
            c.Ellipse(x0 + lunge + 2, Y + 2, 16 * HeroMult, 4.5, 0, 0, TAU);
            c.Fill();
            if (TileD != null)
            {
                string gc;
                _view.GradeColor.TryGetValue(N(h.Def.Grade), out gc);
                c.Save();
                c.StrokeStyle = gc;
                c.LineWidth = 2;
                c.GlobalAlpha = 0.85;
                c.Set("shadowBlur", 8);
                c.Set("shadowColor", gc);
                c.BeginPath();
                c.Ellipse(x0 + 1, Y + 2, TileD.W * 0.36, TileD.H * 0.24, 0, 0, TAU);
                c.Stroke();
                c.Restore();
            }
            double tt = t + h.Idx * 0.37;
            c.Mark("art", id, x0 + lunge + jolt, Y, HeroSc, tt, since, true, w[1]);
            mk.Shown = true; mk.X = x0 + lunge + jolt; mk.Y = Y; mk.Alpha = 1; mk.Since = since; mk.Walk = w[1]; mk.DeadSec = -1;
            // 보호막과 회복의 상태 표시 (스킬 아트 fx_status.js, 16차 1.5의 6). 막이 숨 쉬는 것은 실제 시계. 캐릭터 그림 위에 그리므로 층 3(스프라이트 앞)
            if (Effects != null)
            {
                c.Layer(FrontLayer);
                FxTheme sth = !string.IsNullOrEmpty(h.ShieldBy) ? Effects.Theme(h.ShieldBy, HeroCol(h.ShieldBy), false) : FxStatus.Steel;
                double real = _now / 1000, hh = HeroH;
                if (h.Shield > 0) FxStatus.Shield(c, x0, Y, hh, new FxStatusOpt { T = real, Th = sth, Frac = h.Shield / (h.ShieldMax != 0 ? h.ShieldMax : h.Shield) });
                if (t - h.ShieldHitAt < FxStatus.LenShieldHit && h.Shield > 0) FxStatus.ShieldHit(c, x0, Y, hh, new FxStatusOpt { Age = t - h.ShieldHitAt, Th = sth });
                if (t - h.ShieldBreakAt < FxStatus.LenShieldBreak) FxStatus.ShieldBreak(c, x0, Y, hh, new FxStatusOpt { Age = t - h.ShieldBreakAt, Th = sth });
                if (t - h.Healed < FxStatus.LenHeal) FxStatus.HealFx(c, x0, Y, hh, new FxStatusOpt { Age = t - h.Healed });
                c.Layer(1);
            }
        }

        /// <summary>HTML <c>drawMob(m, x, t)</c>: 흐려져 사라진 적은 그리지 않는다. 그림은 모두 Codex 시트다.</summary>
        void DrawMob(MobUnit m, double x, double t)
        {
            bool dead = !m.Alive;
            double since = t - m.Died;
            if (dead && since > MobFade) return;
            MobSprite S;
            if (_mobSprite.TryGetValue(m.Type, out S) && S.Codex != null) DrawMobCodex(m, x, t);
        }

        /// <summary>
        /// HTML <c>drawMobCodex(m, x, t)</c>: 대기 0 ~ 7칸 초당 8칸, 때릴 때 12 → 15칸 0.32초, 그 0.32초 전부터 8 → 11칸. 왼쪽을 본다.
        /// 그림자(그림 sprites/shadow.png)와 몸(drawImage)과 체력 막대. 몸은 <see cref="MobMarks"/>로 유니티의 스프라이트가 그린다.
        /// </summary>
        void DrawMobCodex(MobUnit m, double x, double t)
        {
            CanvasRec c = Canvas;
            bool dead = !m.Alive;
            double since = t - m.Died;
            MobSprite S = _mobSprite[m.Type];
            CodexPick cx = S.Codex;
            CodexSpecies G = cx.G;
            SceneArtCfg V = _art;
            Geo g = MobGeo(m.Type);
            double kk = S.Kk, cw = G.CellW, ch = G.CellH;
            bool fight = Run.Phase == DungeonPhase.Fight && !dead;
            double sinceAct = t - m.Act, wsec = Or(V.WindupSec, 0.32), ssec = Or(V.StrikeSec, 0.32);
            int[] SF = V.StrikeFrames ?? new[] { 12, 13, 14, 15 }, WF = V.WindupFrames ?? new[] { 8, 9, 10, 11 }, IF = V.IdleFrames ?? new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
            int f;
            if (sinceAct >= 0 && sinceAct < ssec) f = SF[(int)JsMath.Min(SF.Length - 1, Math.Floor(sinceAct / ssec * SF.Length))];
            else if (fight && m.Cd > 0 && m.Cd < wsec) f = WF[(int)JsMath.Min(WF.Length - 1, Math.Floor((1 - m.Cd / wsec) * WF.Length))];
            else f = IF[(int)(Math.Floor(t * Or(V.IdleFps, 8) + m.Idx * 2.7) % IF.Length)];
            double lungeD = Or(V.MobLungeCodex, 0), lunge = sinceAct >= 0 && sinceAct < 0.14 ? -lungeD * (1 - sinceAct / 0.14) : 0;
            bool flash = t - m.Hit < 0.07;
            double bob = G.Move == "fly" ? JsMath.Sin(t * 6 + m.Idx * 2) * 3 : G.Move == "hop" && fight ? -Math.Abs(JsMath.Sin(t * 5 + m.Idx)) * 3 : 0;
            double drop = dead ? since * 50 : 0, foot = Floor - MobUp(m) + bob + drop;
            c.Layer(1);
            if (!dead)
            {
                double want = g.W * Or(V.ShadowW, 0.7) * (g.Up != 0 && !double.IsNaN(g.Up) ? 0.7 : 1), sz = want / (28 * SprWant), ks = Zk(sz);
                c.GlobalAlpha = 0.7;
                BlitSpr("img:shadow", 0, 0, 28, 10, x - 14 * ks, Floor - _sprK - 5 * ks, sz);
                c.GlobalAlpha = 1;
            }
            double alpha = dead ? JsMath.Max(0, 1 - since / MobFade) : 1;
            c.GlobalAlpha = alpha;
            double sx = (f % 4) * cw, sy = Math.Floor(f / 4.0) * ch, left = x + lunge - G.FootX * kk, top = foot - G.FootY * kk;
            string src = cx.Img;
            double ssx = sx, ssy = sy;
            if (cx.Tint.Length > 0 || flash)
            {
                src = "c16:" + cx.Img + "@" + N(sx) + "," + N(sy) + "/" + N(cw) + "x" + N(ch);
                if (cx.Tint.Length > 0) src += "+" + cx.Tint + "*" + N(cx.TintA) + ":source-atop";
                if (flash) src += "+" + Cream + "*0.36:source-atop";
                ssx = 0;
                ssy = 0;
            }
            c.Set("imageSmoothingEnabled", "true");
            c.Set("imageSmoothingQuality", "high");
            c.DrawImage(src, ssx, ssy, cw, ch, left, top, cw * kk, ch * kk);
            c.GlobalAlpha = 1;
            MobMark mk = MobMarks[m.Idx];
            mk.Shown = true;
            mk.Species = cx.Img.StartsWith("codex:", StringComparison.Ordinal) ? cx.Img.Substring(6) : cx.Img;
            mk.Frame = f;
            mk.FootX = x + lunge;
            mk.FootY = foot;
            mk.Kk = kk;
            mk.Alpha = alpha;
            mk.Tint = cx.Tint;
            mk.TintA = cx.TintA;
            mk.Flash = flash;
            c.Layer(0);
            if (m.Alive)
            {
                double bw = JsMath.Max(24, g.W * 0.8), y = Floor - MobUp(m) - g.H - Or(V.HpBarGap, 8) - 6;
                Rr(c, x - bw / 2, y, bw, 6, 3);
                c.FillStyle = Ink;
                c.Fill();
                c.FillStyle = Ember;
                c.FillRect(x - bw / 2 + 1, y + 1, (bw - 2) * JsMath.Max(0, m.Hp / m.MaxHp), 4);
            }
        }
    }
}
