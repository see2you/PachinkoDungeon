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
    /// 던전의 전투 그림: 캐릭터와 몬스터의 스프라이트. 판은 <see cref="DungeonSession"/>이 돌리고(HTML의 frame), 자리와 몬스터의 칸·크기·알파는
    /// session이 HTML drawScene대로 정한 것(<see cref="DungeonSession.HeroMarks"/>, <see cref="DungeonSession.MobMarks"/>, 흔들림)을 그대로 따른다 (U4-d2).
    /// 몬스터: Codex 16칸(0 ~ 7 대기, 8 ~ 15 공격)이 유니티 시트의 idle 8칸과 attack 8칸이고, 시트 화소 하나가 판 좌표 kk(HTML mobGeo)다. 발 자리가 스프라이트의 피벗.
    /// 캐릭터: 동작(대기, 달리기, 공격, 쓰러짐)은 스프라이트의 시간으로 돌리고 자리(내딛기, 맞은 흔들림 포함)는 session을 따른다.
    /// 판 좌표는 가로세로 배율이 다르다 (HTML의 캔버스가 406 × 648을 352 × 628로 늘린다): 그림도 같이 늘린다.
    /// 근사: 맞을 때의 번쩍임(크림색 0.36)과 변종의 빛깔은 셰이더 없이 곱하는 색으로 (번쩍임은 거의 보이지 않는다).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStage : MonoBehaviour
    {
        /// <summary>스프라이트의 키 (PPU 100, 대기 그림의 높이 약 2.4)를 판 좌표의 키(HERO_H = tile.dungeon.key)에 맞춘다 (가정. HTML은 그림마다의 배율 cast_img.js의 k).</summary>
        const float SpriteHeight = 2.4f;
        const float Ppu = 100;

        static readonly HashSet<string> MonsterArt = new HashSet<string>(StringComparer.Ordinal) { "waterslime", "crystalbat", "oregolem", "g_rock" };

        /// <summary>이 종의 몬스터 그림(Codex 16칸을 자른 시트)이 있나 (HTML의 c16Imgs).</summary>
        public static bool HasMonsterArt(string species)
        {
            return species != null && MonsterArt.Contains(species);
        }

        /// <summary>판 좌표 → 세계 좌표 (DungeonScreen이 화면의 캔버스 자리로 정한다).</summary>
        public Func<double, double, Vector3> DesignToWorld = (x, y) => Vector3.zero;
        /// <summary>판 좌표 1의 세계 길이 (세로, 가로).</summary>
        public float WorldPerDesign = 0.01f, WorldPerDesignX = 0.01f;
        public ViewCfg View;
        public DungeonSession Session;
        public double GameSpeed = 1;
        public bool Paused;

        public DungeonRun Run { get; private set; }
        public readonly DungeonHooks Hooks;

        readonly Dictionary<string, CombatSpritePlayer> heroOf = new Dictionary<string, CombatSpritePlayer>(StringComparer.Ordinal);
        readonly List<CombatSpritePlayer> heroes = new List<CombatSpritePlayer>();
        readonly Dictionary<MobUnit, CombatSpritePlayer> mobs = new Dictionary<MobUnit, CombatSpritePlayer>();
        readonly Dictionary<MobUnit, string> mobArt = new Dictionary<MobUnit, string>();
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

        Vector3 HeroScale
        {
            get
            {
                float k = (float)(HeroH / SpriteHeight);
                return new Vector3(k * WorldPerDesignX, k * WorldPerDesign, 1);
            }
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

        /// <summary>
        /// 컷인의 얼굴 (HTML q.face: Art.draw(…, t 0.7, 공격 아님) = cast_img.js의 대기 칸 floor(((0.7 / 2.4 + ph) mod 1) × 8), ph = (첫 글자 코드 × 7 + 길이 × 13) mod 10 / 10).
        /// </summary>
        public Sprite CutinFrame(string id)
        {
            CombatSpritePlayer p;
            if (!heroOf.TryGetValue(id, out p) || p == null || !p.Loaded || string.IsNullOrEmpty(id)) return null;
            double ph = ((id[0] * 7 + id.Length * 13) % 10) / 10.0, q = ((0.7 / 2.4 + ph) % 1 + 1) % 1;
            return p.Frame("idle", (int)Math.Floor(q * 8) % 8);
        }

        /// <summary>새 판: 덱의 그림을 세우고 몬스터를 지운다.</summary>
        public void Attach(DungeonRun run)
        {
            Run = run;
            ClearMobs();
            foreach (var p in heroOf.Values) if (p != null) p.gameObject.SetActive(false);
            heroes.Clear();
            for (int i = 0; i < run.Heroes.Count; i++)
            {
                CombatSpritePlayer p;
                heroOf.TryGetValue(run.Heroes[i].Def.Id, out p);
                heroes.Add(p);
                if (p == null) continue;
                p.gameObject.SetActive(true);
                p.transform.localScale = HeroScale;
                if (p.Loaded) p.PlayIdle();
            }
            lastPhase = DungeonPhase.Done;
        }

        void ClearMobs()
        {
            foreach (var p in mobs.Values) if (p != null) Destroy(p.gameObject);
            mobs.Clear();
            mobArt.Clear();
        }

        void Update()
        {
            if (Run == null || Session == null) return;
            float speed = Paused || Run.Cut != null ? 0f : (float)GameSpeed;
            foreach (var h in heroes) if (h != null) h.Speed = speed;
            if (Run.Phase != lastPhase)
            {
                if (Run.Phase == DungeonPhase.Walk) SetHeroes(p => p.PlayRun());
                else if (lastPhase == DungeonPhase.Walk) SetHeroes(p => p.PlayIdle());
                lastPhase = Run.Phase;
            }
            double sx = Session.ShakeX, sy = Session.ShakeY;
            for (int i = 0; i < heroes.Count; i++)
            {
                CombatSpritePlayer p = heroes[i];
                if (p == null) continue;
                HeroMark mk = i < Session.HeroMarks.Count ? Session.HeroMarks[i] : null;
                var r = p.GetComponent<SpriteRenderer>();
                if (mk == null || !mk.Shown)
                {
                    if (!Run.Heroes[i].Alive) r.enabled = false;   // 쓰러지고 1.1초가 지났거나 다음 방으로 걷기 시작했다 (HTML은 그리지 않는다)
                    continue;
                }
                p.transform.localScale = HeroScale;
                p.transform.position = DesignToWorld(mk.X + sx, mk.Y + sy);
                r.sortingOrder = 30 + Math.Max(0, Session.HeroDrawOrder.IndexOf(i));   // HTML의 그리는 차례 (뒤 줄 → 앞 줄, 공격하는 캐릭터가 위)
            }
            PlaceMobs(sx, sy);
        }

        void SetHeroes(Action<CombatSpritePlayer> f)
        {
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i] != null && Run.Heroes[i].Alive && heroes[i].Loaded) f(heroes[i]);
        }

        /// <summary>몬스터: session이 정한 종·칸·발 자리·크기·알파. 종이 바뀌면(새 방) 그림을 다시 부른다.</summary>
        void PlaceMobs(double sx, double sy)
        {
            if (mobs.Count > 0)
            {
                bool stale = false;
                foreach (MobUnit m in mobs.Keys) if (!Run.Mobs.Contains(m)) stale = true;
                if (stale) ClearMobs();
            }
            for (int i = 0; i < Run.Mobs.Count; i++)
            {
                MobUnit m = Run.Mobs[i];
                MobMark mk = m.Idx < Session.MobMarks.Count ? Session.MobMarks[m.Idx] : null;
                CombatSpritePlayer p;
                mobs.TryGetValue(m, out p);
                if (mk == null || !mk.Shown || !HasMonsterArt(mk.Species))
                {
                    if (p != null) p.GetComponent<SpriteRenderer>().enabled = false;
                    continue;
                }
                string art;
                if (p == null || !mobArt.TryGetValue(m, out art) || art != mk.Species)
                {
                    if (p != null) Destroy(p.gameObject);
                    p = MakePlayer("mob_" + m.Idx + "_" + m.Type, 20);
                    mobs[m] = p;
                    mobArt[m] = mk.Species;
                    Load(p, mk.Species);
                }
                if (!p.Loaded) continue;
                p.ShowFrame(mk.Frame < 8 ? "idle" : "attack", mk.Frame % 8);
                float k = (float)mk.Kk * Ppu;
                p.transform.localScale = new Vector3(k * WorldPerDesignX, k * WorldPerDesign, 1);
                p.transform.position = DesignToWorld(mk.FootX + sx, mk.FootY + sy);
                Color c = Color.white;
                if (!string.IsNullOrEmpty(mk.Tint) && ColorUtility.TryParseHtmlString(mk.Tint, out Color tint)) c = Color.Lerp(c, tint, (float)mk.TintA);
                if (mk.Flash) c = Color.Lerp(c, new Color(0xf6 / 255f, 0xec / 255f, 0xd6 / 255f), 0.36f);
                c.a = (float)mk.Alpha;
                p.SetTint(c);
                p.GetComponent<SpriteRenderer>().sortingOrder = 40 + Math.Max(0, Session.MobDrawOrder.IndexOf(m.Idx));   // 캐릭터 다음, 큰 적부터
            }
        }

        async void Load(CombatSpritePlayer p, string species)
        {
            try { await p.LoadAsync(species, true); }
            catch (OperationCanceledException) { }            // 다 불러오기 전에 방이 바뀌어 지웠다
            catch (Exception e) { Debug.LogException(e); }
        }

        CombatSpritePlayer MakePlayer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = HeroScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            return go.AddComponent<CombatSpritePlayer>();
        }

        CombatSpritePlayer HeroOf(HeroUnit h)
        {
            return h.Idx >= 0 && h.Idx < heroes.Count ? heroes[h.Idx] : null;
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
            go.transform.localScale = HeroScale * 1.6f * 2;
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

        /// <summary>맨 앞 적의 가슴 (원거리 점이 날아가는 곳: 임시. HTML의 발사체는 Fx.attack, U4-d3).</summary>
        Vector3 FrontChest()
        {
            if (Session == null || Run == null) return Vector3.zero;
            MobUnit front = Run.Mobs.Find(m => m.Alive);
            if (front == null || front.Idx >= Session.MobMarks.Count) return Vector3.zero;
            MobMark mk = Session.MobMarks[front.Idx];
            double top = Session.MobTopY(front);
            return DesignToWorld(mk.FootX, (top + mk.FootY) / 2);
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
                s.ClearMobs();
            }

            public override void OnWindup(HeroUnit hero)
            {
                CombatSpritePlayer p = s.HeroOf(hero);
                if (p == null || !p.Loaded) return;
                bool ranged = hero.Def.AtkType == "ranged";
                p.PlayAttack(() =>
                {
                    if (ranged && s.Run != null && s.Run.Mobs.Exists(m => m.Alive)) s.Shoot(p.WeaponTipWorld(), s.FrontChest(), new Color(1f, .92f, .6f));
                });
            }

            public override void OnFall(HeroUnit hero)
            {
                s.HeroOf(hero)?.PlayDeath();   // 1 ~ 7칸 0.8초, 8칸에서 0.3초 흐려지고 숨는다 (HTML: 0.8 ~ 1.1초에 흐려짐)
            }

            public override void OnRevive(HeroUnit hero, DungeonUnit target)
            {
                if (target is HeroUnit h)
                {
                    CombatSpritePlayer p = s.HeroOf(h);
                    if (p == null) return;
                    p.GetComponent<SpriteRenderer>().enabled = true;
                    p.PlayIdle();
                }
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
