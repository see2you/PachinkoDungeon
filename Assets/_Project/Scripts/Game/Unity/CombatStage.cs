using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.SpriteArt;
using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 던전 한 판을 돌리며 캐릭터·몬스터 스프라이트를 세운다 (U4-d 전투 화면의 스프라이트 몫).
    /// 피해, 쓰러짐, 방, 걷기는 모두 <see cref="DungeonRun"/>(PD.Core)이 정한다. 이 클래스는 규칙이 알린 것(hooks)과
    /// 규칙의 상태를 보고 동작만 바꾼다. 스프라이트의 맞는 칸 콜백은 연출(번쩍임, 발사체)에만 쓰고 피해를 다시 주지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStage : MonoBehaviour
    {
        // 화면에서의 자리 (월드 단위, 카메라 orthographicSize 5 = 세로 10). 가정: UI 부서의 던전 화면 시안이 오면 맞춘다.
        public float Scale = .5f;          // 스프라이트 PPU 100에서 키 약 2.4 → 약 1.2
        public float GroundY = -.6f;
        public float HeroFrontX = -.45f, HeroGap = .62f;
        public float MobFrontX = .55f, MobGap = .62f;
        public float EnterSlide = 2.4f;    // 방에 들어올 때 몬스터가 오른쪽에서 밀려 들어오는 거리

        static readonly HashSet<string> MonsterArt = new HashSet<string>(StringComparer.Ordinal) { "waterslime", "crystalbat", "oregolem", "g_rock" };

        public DungeonRun Run { get; private set; }
        public StageDef Stage { get; private set; }
        public double GameSpeed { get; set; } = 1;
        public bool Ready { get; private set; }
        public event Action<string> Ended;
        public event Action<HeroUnit, SkillDef, double, Sprite> Cutin;
        public event Action Changed;

        readonly List<CombatSpritePlayer> heroes = new List<CombatSpritePlayer>();
        readonly Dictionary<MobUnit, CombatSpritePlayer> mobs = new Dictionary<MobUnit, CombatSpritePlayer>();
        readonly Dictionary<MobUnit, bool> mobSwing = new Dictionary<MobUnit, bool>();
        readonly Dictionary<MobUnit, double> mobLastCd = new Dictionary<MobUnit, double>();
        Sprite dot;
        DungeonPhase lastPhase = DungeonPhase.Done;

        /// <summary>그림을 불러오고 판을 만든다. 덱의 공격 동작 길이(맞는 때)를 <c>Lead</c>로 넘긴다 (겉모습, 계산은 같다).</summary>
        public async Task StartRun(GameSession s)
        {
            Stage = GameRules.StageDef(s.Db, GameRules.NextStageId(s.Db, s.Save));
            if (Stage == null) throw new InvalidOperationException("스테이지가 없다");
            List<PartyMemberDef> party = PartyForRun(s);
            for (int i = 0; i < party.Count; i++)
            {
                var p = MakePlayer("hero_" + party[i].Id, 30 - i);
                await p.LoadAsync(party[i].Id, false);
                party[i].Lead = p.AttackHitSec;   // HTML: 동작을 맞는 때만큼 먼저 시작 (일반 0.24, fin 0.16)
                heroes.Add(p);
            }
            double sp = s.Save.Set.Speed;
            GameSpeed = double.IsNaN(sp) || sp <= 0 ? 1 : sp;
            Run = DungeonRun.Create(s.Dungeon, party, Stage, s.Rand, new Hooks(this));
            for (int i = 0; i < heroes.Count; i++) heroes[i].transform.localPosition = HeroPos(i);
            Ready = true;
            Changed?.Invoke();
        }

        void Update()
        {
            if (!Ready || Run == null) return;
            // HTML: Step(min(1/60, 남은 시간), 그것 / 배속). 컷인 중에는 전투가 서고 컷인의 실제 시간만 간다.
            double left = Time.deltaTime * GameSpeed;
            while (left > 1e-9 && Run.Phase != DungeonPhase.Done)
            {
                double d = Math.Min(1.0 / 60, left);
                Run.Step(d, d / GameSpeed);
                left -= d;
            }
            float speed = Run.Cut != null ? 0f : (float)GameSpeed;
            foreach (var h in heroes) h.Speed = speed;
            foreach (var m in mobs.Values) m.Speed = speed;
            if (Run.Phase != lastPhase)
            {
                if (Run.Phase == DungeonPhase.Walk) SetHeroes(p => p.PlayRun());
                else if (lastPhase == DungeonPhase.Walk) SetHeroes(p => p.PlayIdle());
                lastPhase = Run.Phase;
            }
            if (Run.Phase == DungeonPhase.Enter) SlideMobs(1 - (float)(Run.PhaseT / Math.Max(1e-6, Session().Dungeon.EnterSec)));
            else if (Run.Phase == DungeonPhase.Fight) SlideMobs(1);
            if (Run.Phase == DungeonPhase.Fight && Run.Cut == null) MobSwings();
            AdvanceHeroes();
        }

        // 살아 있는 덱을 앞에서부터 자리 순으로 (앞 캐릭터가 쓰러지면 뒤가 다가온다). 쓰러진 캐릭터는 제자리에서 쓰러지고 사라진다.
        void AdvanceHeroes()
        {
            int r = 0;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (!Run.Heroes[i].Alive) continue;
                Transform t = heroes[i].transform;
                t.localPosition = Vector3.MoveTowards(t.localPosition, HeroPos(r++), Time.deltaTime * 2.5f * (float)GameSpeed);
            }
        }

        static GameSession Session() => GameApp.Session;

#if UNITY_EDITOR
        /// <summary>에디터 시험 전용: 비어 있지 않으면 이 덱으로 판을 연다. 저장은 바꾸지 않는다 (같은 프레임 안에서 덱을 바꿔 계산하고 되돌린다).</summary>
        public static string[] EditorTestDeck;
        /// <summary>에디터 시험 전용: 1보다 작으면 덱의 체력에 곱한다 (쓰러짐 확인용).</summary>
        public static double EditorTestHpMul = 1;
#endif

        static List<PartyMemberDef> PartyForRun(GameSession s)
        {
#if UNITY_EDITOR
            if (EditorTestDeck != null && EditorTestDeck.Length > 0)
            {
                var deck = new List<string>(s.Save.Deck);
                var added = new List<string>();
                try
                {
                    foreach (string id in EditorTestDeck)
                        if (!s.Save.Chars.ContainsKey(id)) { s.Save.Chars[id] = new OwnedChar(); added.Add(id); }
                    s.Save.Deck.Clear();
                    s.Save.Deck.AddRange(EditorTestDeck);
                    List<PartyMemberDef> list = GameRules.PartyOf(s.Db, s.Save);
                    if (EditorTestHpMul < 1) foreach (var d in list) d.Hp *= EditorTestHpMul;
                    return list;
                }
                finally
                {
                    s.Save.Deck.Clear();
                    s.Save.Deck.AddRange(deck);
                    foreach (string id in added) s.Save.Chars.Remove(id);
                }
            }
#endif
            return GameRules.PartyOf(s.Db, s.Save);
        }

        void SetHeroes(Action<CombatSpritePlayer> f)
        {
            for (int i = 0; i < heroes.Count; i++)
                if (Run.Heroes[i].Alive && heroes[i].Loaded) f(heroes[i]);
        }

        // 몬스터의 공격은 규칙에 미리 시작하는 때가 없다. 다음 공격까지 남은 전투 시간(m.Cd)이 맞는 때보다 짧아지면 동작을 시작해
        // 5번째 칸이 규칙의 공격 순간(OnHurt)에 오게 한다. 맞는 때와 길이는 규칙의 공격 간격(MobDef.Cd)에서 정한다 (가정).
        void MobSwings()
        {
            foreach (var kv in mobs)
            {
                MobUnit m = kv.Key;
                CombatSpritePlayer p = kv.Value;
                if (!m.Alive || !p.Loaded) continue;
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

        void SlideMobs(float k)
        {
            k = Mathf.Clamp01(k);
            float ease = 1 - (1 - k) * (1 - k);
            // 살아 있는 몬스터를 앞에서부터 자리 순으로 채운다 (앞 몬스터가 쓰러지면 뒤가 한 칸씩 다가온다). 쓰러진 몬스터는 제자리에서 사라진다.
            var alive = new List<MobUnit>();
            foreach (var kv in mobs) if (kv.Key.Alive) alive.Add(kv.Key);
            alive.Sort((a, b) => a.Idx.CompareTo(b.Idx));
            for (int r = 0; r < alive.Count; r++)
            {
                Transform t = mobs[alive[r]].transform;
                Vector3 goal = MobPos(r) + new Vector3(EnterSlide * (1 - ease), 0, 0);
                t.localPosition = k < 1 ? goal : Vector3.MoveTowards(t.localPosition, goal, Time.deltaTime * 2.5f * (float)GameSpeed);
            }
        }

        Vector3 HeroPos(int i) => new Vector3(HeroFrontX - i * HeroGap, GroundY, 0);
        Vector3 MobPos(int i) => new Vector3(MobFrontX + (i % 3) * MobGap + (i / 3) * MobGap * .5f, GroundY + (i / 3) * .35f, 0);   // 한 줄에 셋 (화면 폭 390 기준)

        CombatSpritePlayer MakePlayer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * Scale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            return go.AddComponent<CombatSpritePlayer>();
        }

        CombatSpritePlayer HeroOf(HeroUnit h) => h.Idx >= 0 && h.Idx < heroes.Count ? heroes[h.Idx] : null;

        CombatSpritePlayer MobOf(DungeonUnit u) => u is MobUnit m && mobs.TryGetValue(m, out var p) ? p : null;

        /// <summary>몬스터 그림 (가정): 챕터 표의 종 ID에 그림이 있으면 그것, 없으면 자리로 고른다 (졸개 A 물방울슬라임, B 수정박쥐, 정예 광석골렘, 그 밖 반석).</summary>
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
            mobs.Clear(); mobSwing.Clear(); mobLastCd.Clear();
            foreach (MobUnit m in Run.Mobs)
            {
                var p = MakePlayer("mob_" + m.Idx + "_" + m.Type, 20 - m.Idx);
                p.transform.localPosition = MobPos(m.Idx) + new Vector3(EnterSlide, 0, 0);
                mobs[m] = p;
                try { await p.LoadAsync(MonsterArtOf(m), true); }
                catch (Exception e) { Debug.LogException(e); }
                if (p != null && !m.Alive) p.Vanish(.01f);
            }
        }

        // 발사체 (연출만): 무기 끝의 월드 좌표에서 맨 앞 몬스터로. 피해는 이미 규칙이 주었다.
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
            go.transform.localScale = Vector3.one * 1.6f;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = dot; r.color = c; r.sortingOrder = 50;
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

        Vector3 MobChest(CombatSpritePlayer p) => p.transform.position + new Vector3(0, .5f * Scale * 2f, 0);

        sealed class Hooks : DungeonHooks
        {
            readonly CombatStage s;
            public Hooks(CombatStage stage) { s = stage; }

            // 걷기(달리기)는 Update에서 판의 단계(Walk)를 보고 바꾼다. 첫 방으로 가는 걷기에는 OnWalk가 오지 않는다.

            public override void OnRoom(int room, string kind, double roomMult)
            {
                s.SpawnMobs();
                s.Changed?.Invoke();
            }

            // 공격 동작의 시작 (맞는 때만큼 먼저). 맞는 칸의 콜백은 연출만 한다.
            public override void OnWindup(HeroUnit hero)
            {
                CombatSpritePlayer p = s.HeroOf(hero);
                if (p == null || !p.Loaded) return;
                bool ranged = hero.Def.AtkType == "ranged";
                p.PlayAttack(() =>
                {
                    MobUnit front = s.Run.Mobs.Find(m => m.Alive);
                    CombatSpritePlayer mp = front != null ? s.MobOf(front) : null;
                    if (ranged && mp != null) s.Shoot(p.WeaponTipWorld(), s.MobChest(mp), new Color(1f, .92f, .6f));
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
                s.Changed?.Invoke();
            }

            public override void OnFall(HeroUnit hero)
            {
                s.HeroOf(hero)?.PlayDeath();   // 1 ~ 7칸 0.8초, 8칸에서 0.3초 흐려지고 숨는다
                s.Changed?.Invoke();
            }

            public override void OnRevive(HeroUnit hero, DungeonUnit target)
            {
                if (target is HeroUnit h) s.HeroOf(h)?.PlayIdle();
                s.Changed?.Invoke();
            }

            public override void OnCutin(HeroUnit hero, SkillDef skill, double sec)
            {
                s.Cutin?.Invoke(hero, skill, sec, s.HeroOf(hero)?.GetFacePortrait());
            }

            public override void OnEnd(string kind)
            {
                s.SetHeroes(p => p.PlayIdle());
                s.Ended?.Invoke(kind);
            }
        }
    }
}
