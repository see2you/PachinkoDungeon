using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PD.Core.Dungeon;
using PD.Data;
using PD.SpriteArt;
using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 던전의 전투 그림 (U4-d, 현의 맥에서 시작): 캐릭터와 몬스터의 스프라이트를 규칙의 판(<see cref="DungeonRun"/>)을 따라 움직인다.
    /// 판은 <see cref="DungeonSession"/>이 돌리고(HTML의 frame), 이것은 hooks(<see cref="Hooks"/>, session.Presentation)와 판의 상태로 그림만 바꾼다. 피해는 규칙만 정한다.
    /// 자리는 HTML의 판 좌표(432 × 674)로 셈해 <see cref="DesignToWorld"/>로 옮긴다: 캐릭터는 타일 판의 자리(heroX, heroY: 1번 앞 줄 오른쪽, 2번 뒤 줄 오른쪽,
    /// 3번 앞 줄 왼쪽, 4번 뒤 줄 왼쪽), 몬스터는 HTML mobXs의 식(적의 그림 폭은 아직 <see cref="MobW"/>로 둔다).
    /// <see cref="IDungeonGeometry"/>로 피해 글자의 자리를 session에 준다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStage : MonoBehaviour, IDungeonGeometry
    {
        const double Floor = 468;
        /// <summary>몬스터 그림의 판 좌표 폭과 높이 (가정: HTML은 종마다 그림의 크기 mobGeo. U4-d 다음 조각에서 옮긴다).</summary>
        public const double MobW = 70, MobH = 80;
        /// <summary>스프라이트의 키 (PPU 100, 대기 그림의 높이 약 2.4)를 판 좌표의 키(HERO_H = tile.dungeon.key)에 맞춘다.</summary>
        const float SpriteHeight = 2.4f;
        const double EnterSlide = 120;     // 방에 들어올 때 몬스터가 오른쪽에서 밀려 들어오는 거리 (판 좌표)

        static readonly HashSet<string> MonsterArt = new HashSet<string>(StringComparer.Ordinal) { "waterslime", "crystalbat", "oregolem", "g_rock" };

        /// <summary>판 좌표 → 세계 좌표 (DungeonScreen이 화면의 캔버스 자리로 정한다).</summary>
        public Func<double, double, Vector3> DesignToWorld = (x, y) => Vector3.zero;
        /// <summary>판 좌표 1의 세계 길이.</summary>
        public float WorldPerDesign = 0.01f;
        public ViewCfg View;
        public double GameSpeed = 1;
        public bool Paused;

        public DungeonRun Run { get; private set; }
        public readonly DungeonHooks Hooks;
        public event Action<HeroUnit, SkillDef, double, Sprite> Cutin;

        readonly Dictionary<string, CombatSpritePlayer> heroOf = new Dictionary<string, CombatSpritePlayer>(StringComparer.Ordinal);
        readonly List<CombatSpritePlayer> heroes = new List<CombatSpritePlayer>();
        readonly Dictionary<MobUnit, CombatSpritePlayer> mobs = new Dictionary<MobUnit, CombatSpritePlayer>();
        readonly Dictionary<MobUnit, bool> mobSwing = new Dictionary<MobUnit, bool>();
        readonly Dictionary<MobUnit, double> mobLastCd = new Dictionary<MobUnit, double>();
        Sprite dot;
        DungeonPhase lastPhase = DungeonPhase.Done;

        public CombatStage()
        {
            Hooks = new StageHooks(this);
        }

        double HeroH
        {
            get { return View != null && View.DungeonTile != null ? View.DungeonTile.Key : 115; }
        }

        float SpriteScale
        {
            get { return (float)(HeroH * WorldPerDesign / SpriteHeight); }
        }

        // ───── 자리 (판 좌표, HTML heroX·heroY·heroTopY·mobXs·mobTopY) ─────

        int[] SeatOf(int i)
        {
            return View != null && i < View.Seats.Count ? View.Seats[i] : null;
        }

        public double HeroX(int i)
        {
            DungeonTileCfg T = View != null ? View.DungeonTile : null;
            int[] s = T != null ? SeatOf(i) : null;
            if (s == null) return 40 + 3 * 54 - i * 54;          // heroFront() - i * heroStep()
            return T.X0 + s[1] * T.W + (2 - s[0]) * T.Sh + T.W / 2 - T.Sh / 2;
        }

        public double HeroY(int i)
        {
            DungeonTileCfg T = View != null ? View.DungeonTile : null;
            int[] s = T != null ? SeatOf(i) : null;
            return s != null ? T.YMid + (s[0] - 1) * T.H : Floor;
        }

        /// <summary>머리 위 (HTML: 발 + 그림 상자의 위 × 배율 − 6. 그림 상자를 모르면 키만큼).</summary>
        public double HeroTopY(int i)
        {
            return HeroY(i) - HeroH - 6;
        }

        public double MobX(DungeonRun run, int idx)
        {
            int n = run != null ? run.Mobs.Count : 0;
            if (n == 0) return 0;
            double first = 40 + 3 * 54 + 44 + MobW / 2, last = Math.Max(first, (432 - 20) - MobW / 2), gap = MobW * 0.86 + 4, total = gap * (n - 1);
            double k = Math.Min(1, (last - first) / (total != 0 ? total : 1));
            return first + gap * k * idx;
        }

        public double MobTopY(MobUnit m)
        {
            return Floor - MobH;
        }

        // ───── 그림 ─────

        /// <summary>덱의 캐릭터 그림을 미리 부른다 (공격 동작의 맞는 때가 판의 lead가 된다).</summary>
        public async Task Preload(IEnumerable<string> ids)
        {
            foreach (string id in ids)
            {
                if (heroOf.ContainsKey(id)) continue;
                CombatSpritePlayer p = MakePlayer("hero_" + id, 30);
                heroOf[id] = p;
                try { await p.LoadAsync(id, false); }
                catch (Exception e) { Debug.LogException(e); }
                if (p != null) p.gameObject.SetActive(false);
            }
        }

        /// <summary>캐릭터의 공격 lead (그림의 맞는 때 hit_sec. 그림이 없으면 HTML 기본 0.24).</summary>
        public double LeadOf(string id)
        {
            CombatSpritePlayer p;
            if (heroOf.TryGetValue(id, out p) && p != null && p.Loaded && p.AttackHitSec > 0) return p.AttackHitSec;
            return 0.24;
        }

        /// <summary>얼굴 (카드와 컷인).</summary>
        public Sprite Face(string id)
        {
            CombatSpritePlayer p;
            return heroOf.TryGetValue(id, out p) && p != null && p.Loaded ? p.GetFacePortrait() : null;
        }

        /// <summary>새 판: 덱의 그림을 자리에 세우고 몬스터를 지운다.</summary>
        public void Attach(DungeonRun run)
        {
            Run = run;
            foreach (var p in mobs.Values) if (p != null) Destroy(p.gameObject);
            mobs.Clear();
            mobSwing.Clear();
            mobLastCd.Clear();
            foreach (var p in heroOf.Values) if (p != null) p.gameObject.SetActive(false);
            heroes.Clear();
            for (int i = 0; i < run.Heroes.Count; i++)
            {
                CombatSpritePlayer p;
                heroOf.TryGetValue(run.Heroes[i].Def.Id, out p);
                heroes.Add(p);
                if (p == null) continue;
                p.gameObject.SetActive(true);
                p.transform.localScale = Vector3.one * SpriteScale;
                p.GetComponent<SpriteRenderer>().sortingOrder = 30 + (int)HeroY(i) / 10;   // 앞 줄(아래)이 위에
                p.transform.position = DesignToWorld(HeroX(i), HeroY(i));
                if (p.Loaded) p.PlayIdle();
            }
            lastPhase = DungeonPhase.Done;
        }

        void Update()
        {
            if (Run == null) return;
            float speed = Paused || Run.Cut != null ? 0f : (float)GameSpeed;
            foreach (var h in heroes) if (h != null) h.Speed = speed;
            foreach (var m in mobs.Values) if (m != null) m.Speed = speed;
            if (Run.Phase != lastPhase)
            {
                if (Run.Phase == DungeonPhase.Walk) SetHeroes(p => p.PlayRun());
                else if (lastPhase == DungeonPhase.Walk) SetHeroes(p => p.PlayIdle());
                lastPhase = Run.Phase;
            }
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i] != null) heroes[i].transform.position = DesignToWorld(HeroX(i), HeroY(i));
            PlaceMobs();
            if (Run.Phase == DungeonPhase.Fight && Run.Cut == null && !Paused) MobSwings();
        }

        void SetHeroes(Action<CombatSpritePlayer> f)
        {
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i] != null && Run.Heroes[i].Alive && heroes[i].Loaded) f(heroes[i]);
        }

        void PlaceMobs()
        {
            double k = 1;
            if (Run.Phase == DungeonPhase.Enter)
            {
                double enter = GameApp.Session != null ? GameApp.Session.Dungeon.EnterSec : 0.5;
                double q = Math.Max(0, Math.Min(1, 1 - Run.PhaseT / Math.Max(1e-6, enter)));
                k = 1 - (1 - q) * (1 - q);
            }
            foreach (var kv in mobs)
            {
                if (kv.Value == null) continue;
                MobUnit m = kv.Key;
                kv.Value.transform.position = DesignToWorld(MobX(Run, m.Idx) + EnterSlide * (1 - k), Floor);
            }
        }

        void MobSwings()
        {
            foreach (var kv in mobs)
            {
                MobUnit m = kv.Key;
                CombatSpritePlayer p = kv.Value;
                if (p == null || !m.Alive || !p.Loaded) continue;
                double last;
                if (mobLastCd.TryGetValue(m, out last) && m.Cd > last + 1e-6) mobSwing[m] = false;   // 공격 뒤 간격이 다시 찼다
                mobLastCd[m] = m.Cd;
                if (mobSwing.TryGetValue(m, out bool on) && on) continue;
                if (m.Buffs.ContainsKey("stun") || Run.Heroes.TrueForAll(h => !h.Alive)) continue;
                float impact = Mathf.Clamp((float)m.Def.Cd * .4f, .12f, .3f);
                if (m.Cd > impact) continue;
                mobSwing[m] = true;
                float hitIn = Mathf.Max(.01f, (float)m.Cd);
                HeroUnit target = Run.Heroes.Find(h => h.Alive);
                p.PlayMonsterAttack(hitIn / .45f, hitIn, () => { if (target != null) HeroOf(target)?.Flash(new Color(1, .55f, .55f)); });
            }
        }

        CombatSpritePlayer MakePlayer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * SpriteScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            return go.AddComponent<CombatSpritePlayer>();
        }

        CombatSpritePlayer HeroOf(HeroUnit h)
        {
            return h.Idx >= 0 && h.Idx < heroes.Count ? heroes[h.Idx] : null;
        }

        CombatSpritePlayer MobOf(DungeonUnit u)
        {
            return u is MobUnit m && mobs.TryGetValue(m, out var p) ? p : null;
        }

        static string MonsterArtOf(MobUnit m)
        {
            string sp = m.Def != null ? m.Def.Species : "";
            if (!string.IsNullOrEmpty(sp) && MonsterArt.Contains(sp)) return sp;
            switch (m.Type)
            {
                case "A": return "waterslime";
                case "B": return "crystalbat";
                case "E": return "oregolem";
                default: return "g_rock";
            }
        }

        async void SpawnMobs()
        {
            foreach (var p in mobs.Values) if (p != null) Destroy(p.gameObject);
            mobs.Clear();
            mobSwing.Clear();
            mobLastCd.Clear();
            DungeonRun run = Run;
            foreach (MobUnit m in run.Mobs)
            {
                var p = MakePlayer("mob_" + m.Idx + "_" + m.Type, 20 - m.Idx);
                p.transform.position = DesignToWorld(MobX(run, m.Idx) + EnterSlide, Floor);
                mobs[m] = p;
                try { await p.LoadAsync(MonsterArtOf(m), true); }
                catch (Exception e) { Debug.LogException(e); }
                if (p != null && !m.Alive) p.Vanish(.01f);
            }
        }

        void Shoot(Vector3 from, Vector3 to, Color c)
        {
            if (dot == null)
            {
                var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(8, 8)) / 8f;
                        tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.2f - d)));
                    }
                tex.Apply();
                dot = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 100);
            }
            var go = new GameObject("shot");
            go.transform.SetParent(transform, true);
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 1.6f * SpriteScale * 2;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = dot;
            r.color = c;
            r.sortingOrder = 80;
            StartCoroutine(Fly(go.transform, from, to, .12f));
        }

        System.Collections.IEnumerator Fly(Transform t, Vector3 a, Vector3 b, float sec)
        {
            float k = 0;
            while (k < 1 && t != null)
            {
                k += Time.deltaTime * (float)GameSpeed / sec;
                t.position = Vector3.Lerp(a, b, Mathf.Clamp01(k));
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        Vector3 MobChest(MobUnit m)
        {
            return DesignToWorld(MobX(Run, m.Idx), Floor - MobH * 0.55);
        }

        sealed class StageHooks : DungeonHooks
        {
            readonly CombatStage s;

            public StageHooks(CombatStage stage)
            {
                s = stage;
            }

            public override void OnRoom(int room, string kind, double roomMult)
            {
                s.SpawnMobs();
            }

            public override void OnWindup(HeroUnit hero)
            {
                CombatSpritePlayer p = s.HeroOf(hero);
                if (p == null || !p.Loaded) return;
                bool ranged = hero.Def.AtkType == "ranged";
                p.PlayAttack(() =>
                {
                    MobUnit front = s.Run != null ? s.Run.Mobs.Find(m => m.Alive) : null;
                    if (ranged && front != null) s.Shoot(p.WeaponTipWorld(), s.MobChest(front), new Color(1f, .92f, .6f));
                });
            }

            public override void OnHit(HeroUnit hero, DungeonUnit target, double dmg, bool crit, bool bySkill)
            {
                CombatSpritePlayer mp = s.MobOf(target);
                if (mp != null) mp.Flash(crit ? new Color(1, .85f, .4f) : new Color(1, .6f, .6f));
            }

            public override void OnKill(DungeonUnit target, double gain, double baseBalls, double mult)
            {
                s.MobOf(target)?.Vanish(.3f);
            }

            public override void OnFall(HeroUnit hero)
            {
                s.HeroOf(hero)?.PlayDeath();   // 1 ~ 7칸 0.8초, 8칸에서 0.3초 흐려지고 숨는다
            }

            public override void OnRevive(HeroUnit hero, DungeonUnit target)
            {
                if (target is HeroUnit h) s.HeroOf(h)?.PlayIdle();
            }

            public override void OnCutin(HeroUnit hero, SkillDef skill, double sec)
            {
                s.Cutin?.Invoke(hero, skill, sec, s.Face(hero.Def.Id));
            }

            public override void OnEnd(string kind)
            {
                s.SetHeroes(p => p.PlayIdle());
            }
        }

#if UNITY_EDITOR
        /// <summary>에디터 시험 메뉴(PD/Test)가 정하는 덱과 체력 배율 (저장은 바꾸지 않는다). DungeonScreen이 판을 시작할 때 쓴다.</summary>
        public static string[] EditorTestDeck;
        public static double EditorTestHpMul = 1;
#endif
    }
}
