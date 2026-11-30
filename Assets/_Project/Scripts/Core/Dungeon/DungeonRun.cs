using System;
using System.Collections.Generic;

namespace PD.Core.Dungeon
{
    /// <summary>
    /// 던전 한 판의 규칙. HTML <c>Build/js/dungeon_core.js</c>의 <c>createRun</c>을 그대로 옮겼다.
    /// 난수를 부르는 차례, 계산의 차례, 알리는 차례가 HTML과 같아서 같은 씨앗, 같은 입력, 같은 <c>Step</c>에 같은 결과가 나온다
    /// (테스트: <c>Tests/Golden/u2b_dungeon.json</c>). 화면은 <see cref="DungeonHooks"/>로 듣고 공개된 칸을 읽어 그린다.
    /// <para>HTML 코드에 박힌 수(처음 걷기 0.6초, 쿨타임을 흩는 0.4·0.6과 0.5·0.7, 효과 상한 0.9)도 그대로 두었다.</para>
    /// </summary>
    public sealed class DungeonRun
    {
        // ───── 공개 상태 (HTML run의 칸) ─────
        public double T;                 // 실제 흐른 시간 (컷인 중에는 서지 않는다)
        public double Bt;                // 전투 시계: 전투가 흐르는 동안에만 간다
        public int Room = -1;
        public DungeonPhase Phase = DungeonPhase.Walk;
        public double PhaseT = 0.6;
        public readonly List<HeroUnit> Heroes = new List<HeroUnit>();
        public List<MobUnit> Mobs = new List<MobUnit>();
        public readonly List<RoomDef> Rooms;
        public double Balls;
        public double Base;
        public double Kills;
        public double Cleared;
        public double Gauge;
        public readonly SlotState Slot = new SlotState();
        public double RoomMult;
        public RouletteResult Roulette;
        public string Ended;             // null, "clear", "wipe", "quit"
        public CutState Cut;
        public double S3Hold;
        public double CutSec;
        public double Casts;

        readonly DungeonCfg _cfg;
        readonly StageDef _stage;
        readonly IRandom _rand;
        readonly DungeonHooks _hooks;
        readonly double _hpM, _atkM;
        double _carry;                   // 배수로 생긴 소수점은 다음 처치로 넘긴다

        static readonly DungeonHooks NoHooks = new SilentHooks();

        sealed class SilentHooks : DungeonHooks
        {
        }

        DungeonRun(DungeonCfg cfg, List<PartyMemberDef> party, StageDef stage, IRandom rand, DungeonHooks hooks)
        {
            if (rand == null) throw new ArgumentNullException("rand", "난수를 주어야 한다 (씨앗은 부르는 쪽이 정한다)");
            _cfg = cfg;
            _stage = stage;
            _rand = rand;
            _hooks = hooks ?? NoHooks;
            Rooms = stage.Rooms;
            _hpM = Or(stage.HpMult, 1);
            _atkM = Or(stage.AtkMult, 1);
            // 자리 1번(맨 앞)부터 맞는다.
            for (int i = 0; i < party.Count; i++)
            {
                PartyMemberDef d = party[i];
                var h = new HeroUnit
                {
                    Def = d, Idx = i, Hp = d.Hp, MaxHp = d.Hp,
                    Cd = d.Cd * (0.4 + 0.6 * _rand.Next()),
                    HealCd = d.HealCd, Lead = d.Lead,
                };
                // 판을 시작할 때 쿨타임을 채워 둔다. 큰 스킬은 자리 n마다 s3_prefill − (n − 1) × s3_prefill_gap (K-6 8차)
                foreach (SkillDef s in d.Skills)
                {
                    double f = JsMath.Max(0, s.Prefill - i * s.PrefillGap);
                    h.Skills.Add(new SkillState { Def = s, Left = s.Trigger == "cooldown" ? s.TriggerValue * (1 - f) : 0 });
                }
                Heroes.Add(h);
            }
        }

        /// <summary>
        /// 한 판을 만든다 (HTML <c>createRun(cfg, party, stage, rand, hooks)</c>). 늘 켜져 있는 특성(<c>always</c>)이 여기서 나간다.
        /// </summary>
        public static DungeonRun Create(DungeonCfg cfg, List<PartyMemberDef> party, StageDef stage, IRandom rand, DungeonHooks hooks = null)
        {
            var run = new DungeonRun(cfg, party, stage, rand, hooks);
            foreach (HeroUnit h in run.Heroes) run.Fire(h, "always", 0);
            return run;
        }

        static double Or(double v, double fallback)
        {
            return v == 0 || double.IsNaN(v) ? fallback : v;   // JS의 v || fallback
        }

        // ───── 배수와 게이지 ─────

        double Pick(List<WeightedValue> table)
        {
            double total = 0;
            foreach (WeightedValue e in table) total += e.Weight;
            double r = _rand.Next() * total;
            foreach (WeightedValue e in table)
            {
                r -= e.Weight;
                if (r < 0) return e.Value;
            }
            return table[table.Count - 1].Value;
        }

        /// <summary>켜져 있는 배수의 합 (슬롯 + 배수 방). 아무것도 없으면 0.</summary>
        public double MultRaw()
        {
            return (Slot.On ? Slot.Mult : 0) + RoomMult;
        }

        /// <summary>처치 구슬에 곱하는 배수. 더한 배수는 mult_sum_cap에서 멈추고, 없으면 1배 (09 B-8).</summary>
        public double Mult()
        {
            double m = MultRaw();
            double cap = _cfg.MultSumCap > 0 ? _cfg.MultSumCap : double.PositiveInfinity;
            return m > 0 ? JsMath.Min(m, cap) : 1;
        }

        void AddGauge(double v)
        {
            if (_stage.NoBalls || Slot.On || Slot.Spinning) return;   // 반복 던전에는 구슬도 슬롯도 없다 (10 RD-8)
            Gauge = JsMath.Min(_cfg.GaugeMax, Gauge + v);
            if (Gauge >= _cfg.GaugeMax)
            {
                Slot.Spinning = true;
                Slot.SpinLeft = _cfg.SlotSpinSec;
                Slot.Mult = Pick(_cfg.MultTable);
                _hooks.OnSlotSpin(Slot.Mult);
            }
        }

        static T FirstAlive<T>(List<T> list) where T : DungeonUnit
        {
            foreach (T x in list) if (x.Alive) return x;
            return null;
        }

        // ───── 효과 (03 표 3). 같은 효과가 겹치면 더하고, 시간이 있는 효과가 다시 걸리면 시간을 새로 센다 (K-10) ─────

        static double BuffV(DungeonUnit u, string k)
        {
            Buff b;
            return u.Buffs.TryGetValue(k, out b) ? b.V : 0;
        }

        static void AddBuff(DungeonUnit u, string k, double v, double dur)
        {
            double left = dur > 0 ? dur : double.PositiveInfinity;
            Buff b;
            if (!u.Buffs.TryGetValue(k, out b)) u.Buffs[k] = new Buff { V = v, Left = left };
            else if (k == "stun" || k == "invuln") b.Left = JsMath.Max(b.Left, left);   // 기절이 다시 걸리면 긴 쪽을 따른다 (03 예외 9)
            else
            {
                b.V += v;
                b.Left = left;
            }
        }

        readonly List<string> _expired = new List<string>();

        void TickUnit(DungeonUnit u, double dt)
        {
            _expired.Clear();
            foreach (KeyValuePair<string, Buff> kv in u.Buffs)
            {
                Buff b = kv.Value;
                if (!double.IsPositiveInfinity(b.Left))
                {
                    b.Left -= dt;
                    if (b.Left <= 0) _expired.Add(kv.Key);
                }
            }
            foreach (string k in _expired) u.Buffs.Remove(k);
            if (u.Shield > 0 && !double.IsPositiveInfinity(u.ShieldLeft))
            {
                u.ShieldLeft -= dt;
                if (u.ShieldLeft <= 0)
                {
                    u.Shield = 0;
                    u.ShieldLeft = 0;
                }
            }
        }

        static double Cap(double v)
        {
            return JsMath.Max(0, JsMath.Min(0.9, v));
        }

        static double AtkNow(HeroUnit h)
        {
            return h.Def.Atk * (1 + BuffV(h, "atk_up"));
        }

        List<DungeonUnit> TargetsOf(HeroUnit h, string target)
        {
            var list = new List<DungeonUnit>();
            switch (target)
            {
                case "self":
                    if (h.Alive) list.Add(h);
                    break;
                case "front_ally":
                {
                    HeroUnit a = FirstAlive(Heroes);
                    if (a != null) list.Add(a);
                    break;
                }
                case "weak_ally":
                {
                    HeroUnit w = null;
                    foreach (HeroUnit a in Heroes) if (a.Alive && (w == null || a.Hp / a.MaxHp < w.Hp / w.MaxHp)) w = a;
                    if (w != null) list.Add(w);
                    break;
                }
                case "all_allies":
                    foreach (HeroUnit a in Heroes) if (a.Alive) list.Add(a);
                    break;
                case "down_ally":
                    foreach (HeroUnit a in Heroes)
                        if (!a.Alive)
                        {
                            list.Add(a);
                            break;
                        }
                    break;
                case "front_enemy":
                {
                    MobUnit m = FirstAlive(Mobs);
                    if (m != null) list.Add(m);
                    break;
                }
                case "weak_enemy":
                {
                    MobUnit w = null;
                    foreach (MobUnit m in Mobs) if (m.Alive && (w == null || m.Hp < w.Hp)) w = m;
                    if (w != null) list.Add(w);
                    break;
                }
                case "all_enemies":
                    foreach (MobUnit m in Mobs) if (m.Alive) list.Add(m);
                    break;
            }
            return list;
        }

        /// <summary>대상이 없으면 쿨타임을 쓰지 않고 기다린다: 적이 없음, 회복인데 다친 아군이 없음, 일으키기인데 쓰러진 아군이 없음 (03 예외 3).</summary>
        bool HasTarget(HeroUnit h, SkillState sk)
        {
            if (sk.Def.Effects.Count == 0) return false;
            SkillEffectDef e = sk.Def.Effects[0];
            List<DungeonUnit> list = TargetsOf(h, e.Target);
            if (list.Count == 0) return false;
            if (e.Effect == "heal")
            {
                foreach (DungeonUnit a in list) if (a.Hp < a.MaxHp) return true;
                return false;
            }
            return true;
        }

        void HurtMob(HeroUnit h, DungeonUnit m, double dmg, bool crit, bool bySkill)
        {
            m.Hp -= dmg;
            m.Hit = T;
            _hooks.OnHit(h, m, dmg, crit, bySkill);
            if (m.Hp <= 0)
            {
                m.Alive = false;
                m.Died = T;
                Kills++;
                var mob = m as MobUnit;
                double baseBalls = _stage.NoBalls ? 0 : (mob != null ? mob.Def.Balls : double.NaN);   // HTML에서 캐릭터를 치면 balls가 없어 NaN이 된다
                double k = Mult(), exact = baseBalls * k + _carry, gain = Math.Floor(exact);
                _carry = exact - gain;
                Base += baseBalls;
                Balls += gain;
                _hooks.OnKill(m, gain, baseBalls, k);
                AddGauge(_cfg.GaugePerKill);                  // 스킬로 잡아도 처치 구슬과 처치의 게이지는 같다 (K-9)
                h.KillN++;
                Fire(h, "on_kill", h.KillN);
            }
        }

        void ApplyEffect(HeroUnit h, SkillEffectDef e)
        {
            foreach (DungeonUnit t in TargetsOf(h, e.Target))
            {
                switch (e.Effect)
                {
                    case "dmg":
                        HurtMob(h, t, JsMath.Max(1, JsMath.Round(AtkNow(h) * e.Value * (1 + BuffV(t, "weaken")))), false, true);
                        break;
                    case "heal":
                    {
                        double v = JsMath.Min(t.MaxHp - t.Hp, JsMath.Round(e.Unit == "maxhp" ? e.Value * t.MaxHp : e.Value * AtkNow(h)));
                        if (v > 0)
                        {
                            t.Hp += v;
                            t.Healed = T;
                            _hooks.OnHeal(h, t, v);
                        }
                        break;
                    }
                    case "shield":
                    {
                        double v = JsMath.Round(e.Unit == "atk" ? e.Value * AtkNow(h) : e.Value * t.MaxHp);
                        t.Shield += v;
                        t.ShieldLeft = e.Dur > 0 ? e.Dur : double.PositiveInfinity;
                        t.ShieldMax = t.Shield;                  // ShieldMax, ShieldBy: 상태 표시의 몫과 색 (스킬 아트 16차 6번)
                        t.ShieldBy = h.Def != null ? h.Def.Id : "";
                        _hooks.OnBuff(h, t, "shield", v);
                        break;
                    }
                    case "revive":
                        if (!t.Alive)
                        {
                            t.Alive = true;
                            t.Hp = JsMath.Max(1, JsMath.Round(e.Value * t.MaxHp));
                            t.Healed = T;
                            _hooks.OnRevive(h, t);
                        }
                        break;
                    case "cd_cut":
                    {
                        var th = t as HeroUnit;
                        if (th == null) throw new InvalidOperationException("cd_cut의 대상은 캐릭터여야 한다 (HTML도 여기서 멈춘다)");
                        foreach (SkillState s in th.Skills) if (s.Def.Trigger == "cooldown") s.Left = JsMath.Max(0, s.Left - e.Value);
                        break;
                    }
                    default:                                     // guard, atk_up, spd_up, invuln, cover, stun, weaken, atk_down
                        AddBuff(t, e.Effect, e.Value, e.Dur);
                        _hooks.OnBuff(h, t, e.Effect, e.Value);
                        break;
                }
            }
        }

        void CastNow(HeroUnit h, SkillState sk)
        {
            foreach (SkillEffectDef e in sk.Def.Effects) ApplyEffect(h, e);
            if (sk.Def.Trigger == "cooldown") sk.Left = sk.Def.TriggerValue;
            if (sk.Def.Kind == 3)
            {
                CutinDef c = h.Def.Cutin;
                S3Hold = (c != null ? c.FxSec : 0) + (c != null ? c.Gap : 0);   // 앞 큰 스킬의 이펙트가 끝나고 조금 뒤에 다음 것이 나간다 (K-8)
            }
            Casts++;
            _hooks.OnSkill(h, sk.Def);
        }

        /// <summary>쿨타임이 아닌 조건의 스킬 (특성): 방에 들어갈 때, 기본 공격 n번째마다, 처치 n번째마다, 체력이 비율 아래로 (한 판에 한 번).</summary>
        void Fire(HeroUnit h, string trigger, double n)
        {
            if (!h.Alive) return;
            foreach (SkillState sk in h.Skills)
            {
                SkillDef d = sk.Def;
                if (d.Trigger != trigger) continue;
                if ((trigger == "on_attack" || trigger == "on_kill") && d.TriggerValue > 1 && n % d.TriggerValue != 0) continue;
                if (trigger == "on_hp_below")
                {
                    if (h.LowDone.Contains(d.Id) || !(h.Hp / h.MaxHp < d.TriggerValue)) continue;
                    h.LowDone.Add(d.Id);
                }
                CastNow(h, sk);
            }
        }

        // ───── 방 ─────

        void NextRoom()
        {
            Room++;
            Phase = DungeonPhase.Walk;
            PhaseT = _cfg.WalkSec;
            RoomMult = 0;
            Mobs = new List<MobUnit>();
            _hooks.OnWalk(Room);
        }

        void Arrive()
        {
            RoomDef r = Rooms[Room];
            double sc = 1 + _stage.RoomScale * Room;
            var types = new List<string>(r.Mobs);
            // 방마다 정해진 적에 더해, extra만큼의 범위에서 졸개A나 졸개B가 무작위로 더 나온다.
            for (double n = Math.Floor(_rand.Next() * (r.Extra + 1)); n > 0; n--)
                types.Add(_rand.Next() < 0.5 ? _stage.ExtraSlots[0] : _stage.ExtraSlots[1]);
            var mobs = new List<MobUnit>(types.Count);
            for (int i = 0; i < types.Count; i++)
            {
                string type = types[i];
                MobDef d = _stage.Mobs[type];
                double hp = JsMath.Max(1, JsMath.Round(d.Hp * sc * _hpM));
                mobs.Add(new MobUnit
                {
                    Type = type, Def = d, Idx = i, Hp = hp, MaxHp = hp,
                    Atk = d.Atk * sc * _atkM,
                    Cd = d.Cd * (0.5 + 0.7 * _rand.Next()),
                });
            }
            Mobs = mobs;
            if (r.Kind == "mult") RoomMult = Pick(_cfg.MultTable);
            Phase = DungeonPhase.Enter;
            PhaseT = _cfg.EnterSec;
            _hooks.OnRoom(Room, r.Kind, RoomMult);
            foreach (HeroUnit h in Heroes)
            {
                h.Wound = false;
                Fire(h, "on_room", 0);
            }
        }

        void Strike(HeroUnit h, MobUnit m)
        {
            bool crit = _rand.Next() < _cfg.CritChance;
            double s = _cfg.AtkSpread;
            double dmg = JsMath.Max(1, JsMath.Round(AtkNow(h) * (1 - s + 2 * s * _rand.Next()) * (crit ? _cfg.CritMult : 1) * (1 + BuffV(m, "weaken"))));
            HurtMob(h, m, dmg, crit, false);
        }

        void Finish(string kind)
        {
            Ended = kind;
            Phase = DungeonPhase.Done;
            _hooks.OnEnd(kind);
        }

        /// <summary>던전 끝내기: 그때까지 모은 구슬을 가지고 끝낸다. 전멸과 같게 다룬다 (09 R-7). 클리어가 적힌 뒤(룰렛)에는 끝낼 것이 없다.</summary>
        public bool Quit()
        {
            if (Phase != DungeonPhase.Done && Roulette == null)
            {
                Cut = null;
                Finish("quit");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 시간을 흘린다. <paramref name="dt"/>는 배속이 들어간 판의 시간, <paramref name="realDt"/>는 배속과 상관없는 실제 시간
        /// (컷인의 길이, 큰 스킬 사이의 간격). HTML 게임은 <c>Step(min(1/60, 남은 시간), 그것 / 배속)</c>으로 부른다.
        /// </summary>
        public void Step(double dt, double realDt)
        {
            if (Phase == DungeonPhase.Done) return;
            if (Cut != null)                              // 컷인: 전투, 쿨타임, 슬롯 배수의 남은 시간, 적의 공격이 모두 멈춘다 (K-7)
            {
                Cut.Left -= realDt;
                CutSec += realDt;
                if (Cut.Left <= 0)
                {
                    CutState c = Cut;
                    Cut = null;
                    _hooks.OnCutinEnd(c.Hero, c.Skill.Def);
                    if (c.Hero.Alive) CastNow(c.Hero, c.Skill);
                }
                return;
            }
            T += dt;
            if (S3Hold > 0) S3Hold -= realDt;
            if (Slot.Spinning)                            // 슬롯이 도는 동안은 전투와 이동이 멈춘다
            {
                Slot.SpinLeft -= dt;
                if (Slot.SpinLeft <= 0)
                {
                    Slot.Spinning = false;
                    Slot.On = true;
                    Slot.Left = _cfg.SlotSec;
                    Slot.Count++;
                    S3Hold = JsMath.Max(S3Hold, _cfg.SlotHoldSec);   // 컷인은 슬롯머신이 멈추고 배수 알림이 끝난 뒤에 나온다 (03의 2.4)
                    _hooks.OnSlotOn(Slot.Mult);
                }
                return;
            }
            if (Phase == DungeonPhase.Walk)
            {
                PhaseT -= dt;
                if (PhaseT <= 0)
                {
                    if (Room < 0) NextRoom();
                    else Arrive();
                }
                return;
            }
            if (Phase == DungeonPhase.Enter)
            {
                PhaseT -= dt;
                if (PhaseT <= 0) Phase = DungeonPhase.Fight;
                return;
            }
            if (Phase == DungeonPhase.Roulette)
            {
                PhaseT -= dt;
                if (PhaseT <= 0)
                {
                    Balls = Roulette.After;
                    _hooks.OnRouletteStop(Roulette.Mult, Balls);
                    Finish("clear");
                }
                return;
            }
            // 전투. 전투 시계, 슬롯 배수의 남은 시간, 쿨타임, 효과의 시간은 전투 중에만 흐른다 (K-6).
            Bt += dt;
            if (Slot.On)
            {
                Slot.Left -= dt;
                if (Slot.Left <= 0)
                {
                    Slot.On = false;
                    Slot.Left = 0;
                    Gauge = 0;
                    _hooks.OnSlotOff();
                }
            }
            foreach (HeroUnit h in Heroes) TickUnit(h, dt);
            foreach (MobUnit m in Mobs) if (m.Alive) TickUnit(m, dt);
            // 스킬: 쿨타임이 차면 나간다. 큰 스킬은 한 번에 하나, 앞 자리부터다 (K-8). 스킬과 큰 스킬이 같이 차면 큰 스킬이 먼저다.
            foreach (HeroUnit h in Heroes)
                if (h.Alive)
                    foreach (SkillState sk in h.Skills)
                        if (sk.Def.Trigger == "cooldown" && sk.Left > 0) sk.Left = JsMath.Max(0, sk.Left - dt);
            if (S3Hold <= 0)
            {
                foreach (HeroUnit h in Heroes)
                {
                    if (!h.Alive) continue;
                    SkillState sk = null;
                    foreach (SkillState s in h.Skills)
                        if (s.Def.Kind == 3 && s.Def.Trigger == "cooldown" && s.Left <= 0)
                        {
                            sk = s;
                            break;
                        }
                    if (sk == null || !HasTarget(h, sk)) continue;
                    CutinDef c = h.Def.Cutin;
                    if (c != null && c.Use && c.Sec > 0 && h.Cutins < c.PerRun)   // 그 캐릭터가 한 판에서 처음 쓸 때만 컷인으로 멈춘다 (K-7)
                    {
                        h.Cutins++;
                        Cut = new CutState { Hero = h, Skill = sk, Left = c.Sec, Sec = c.Sec };
                        _hooks.OnCutin(h, sk.Def, c.Sec);
                        return;
                    }
                    CastNow(h, sk);
                    break;
                }
            }
            foreach (HeroUnit h in Heroes)
            {
                if (!h.Alive) continue;
                bool big = false;
                foreach (SkillState s in h.Skills)
                    if (s.Def.Kind == 3 && s.Def.Trigger == "cooldown" && s.Left <= 0)
                    {
                        big = true;
                        break;
                    }
                if (!big)
                    foreach (SkillState sk in h.Skills)
                        if (sk.Def.Kind == 1 && sk.Def.Trigger == "cooldown" && sk.Left <= 0 && HasTarget(h, sk)) CastNow(h, sk);
            }
            foreach (HeroUnit h in Heroes)
            {
                if (!h.Alive) continue;
                h.Cd -= dt;
                if (!h.Wound && h.Lead > 0 && h.Cd <= h.Lead && FirstAlive(Mobs) != null)
                {
                    h.Wound = true;
                    h.WindB = Bt - (h.Lead - JsMath.Max(0, h.Cd));
                    _hooks.OnWindup(h);
                }
                if (h.Cd <= 0)
                {
                    h.Cd += h.Def.Cd * (1 - Cap(BuffV(h, "spd_up")));
                    h.Act = T;
                    h.ActB = Bt;
                    h.Wound = false;
                    MobUnit m = FirstAlive(Mobs);
                    if (m != null) Strike(h, m);              // 기본 공격은 맨 앞의 적 하나만 친다 (03 K-17). 여럿을 치는 것은 스킬과 큰 스킬만
                    AddGauge(_cfg.GaugePerHit);                // 스킬의 타격은 게이지를 채우지 않는다. 기본 공격만 채운다 (K-9)
                    h.AtkN++;
                    Fire(h, "on_attack", h.AtkN);
                }
                if (h.Def.Heal != 0 && !double.IsNaN(h.Def.Heal))
                {
                    h.HealCd -= dt;
                    if (h.HealCd <= 0)
                    {
                        h.HealCd += h.Def.HealCd;
                        HeroUnit worst = null;
                        foreach (HeroUnit a in Heroes)
                            if (a.Alive && a.Hp < a.MaxHp && (worst == null || a.Hp / a.MaxHp < worst.Hp / worst.MaxHp)) worst = a;
                        if (worst != null)
                        {
                            double v = JsMath.Min(h.Def.Heal, worst.MaxHp - worst.Hp);
                            worst.Hp += v;
                            worst.Healed = T;
                            _hooks.OnHeal(h, worst, v);
                        }
                    }
                }
            }
            foreach (MobUnit m in Mobs)
            {
                if (!m.Alive || m.Buffs.ContainsKey("stun")) continue;   // 기절한 적은 공격하지 못한다
                m.Cd -= dt;
                if (m.Cd <= 0)
                {
                    m.Cd += m.Def.Cd;
                    m.Act = T;
                    HeroUnit h = FirstAlive(Heroes);
                    if (h != null)
                    {
                        bool heavy = _rand.Next() < m.Def.Heavy;
                        double dmg = JsMath.Max(1, JsMath.Round(m.Atk * (1 - Cap(BuffV(m, "atk_down"))) * Or(h.Def.Guard, 1) * (1 - Cap(BuffV(h, "guard"))) * (1 - _cfg.MobSpread + 2 * _cfg.MobSpread * _rand.Next()) * (heavy ? _cfg.HeavyMult : 1)));
                        if (h.Buffs.ContainsKey("invuln")) dmg = 0;
                        if (h.Shield > 0 && dmg > 0)
                        {
                            double ab = JsMath.Min(h.Shield, dmg);
                            h.Shield -= ab;
                            dmg -= ab;
                            h.ShieldHitAt = T;                 // 막은 때, 다 닳은 때 (상태 표시)
                            if (h.Shield <= 0)
                            {
                                h.ShieldLeft = 0;
                                h.ShieldBreakAt = T;
                            }
                        }
                        h.Hp -= dmg;
                        h.Hit = T;
                        _hooks.OnHurt(m, h, dmg, heavy);
                        if (h.Hp <= 0)
                        {
                            h.Hp = 0;
                            h.Alive = false;
                            h.Died = T;                       // 쓰러지기 동작의 시계 (16차 1.4)
                            h.Wound = false;
                            _hooks.OnFall(h);
                        }
                        else Fire(h, "on_hp_below", 0);
                    }
                }
            }
            if (FirstAlive(Heroes) == null)
            {
                Finish("wipe");
                return;
            }
            if (FirstAlive(Mobs) == null)
            {
                Cleared = Room + 1;
                if (Room >= Rooms.Count - 1)
                {
                    // 마지막 방의 마지막 적을 잡은 순간: 룰렛의 값을 정하고 결과를 먼저 알린다. 부르는 쪽이 저장한 뒤에 룰렛을 보여 준다 (R-4).
                    if (_stage.NoBalls)                     // 반복 던전: 클리어 룰렛이 없다 (10 RD-8)
                    {
                        _hooks.OnClear(null);
                        Finish("clear");
                        return;
                    }
                    int i = (int)Math.Floor(_rand.Next() * _cfg.RouletteSegs.Count);
                    double m = _cfg.RouletteSegs[i];
                    Roulette = new RouletteResult { Idx = i, Mult = m, Before = Balls, After = JsMath.Round(Balls * m) };
                    _hooks.OnClear(Roulette);
                    Phase = DungeonPhase.Roulette;
                    PhaseT = _cfg.RouletteSpinSec;
                    _hooks.OnRouletteStart(i, m);
                }
                else NextRoom();
            }
        }

        /// <summary><c>Step(dt, dt)</c>와 같다 (HTML에서 realDt를 주지 않은 때).</summary>
        public void Step(double dt)
        {
            Step(dt, dt);
        }
    }
}
