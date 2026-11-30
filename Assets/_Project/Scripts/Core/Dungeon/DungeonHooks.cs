namespace PD.Core.Dungeon
{
    /// <summary>
    /// 한 판에서 일어난 일을 화면에 알린다 (HTML <c>createRun</c>의 <c>hooks</c>). 화면(PD.Game)은 이것을 물려받아 필요한 것만 덮어쓴다.
    /// 규칙은 알리기만 하고 답을 받지 않는다. 알리는 차례와 인자는 HTML과 같다.
    /// </summary>
    public abstract class DungeonHooks
    {
        public virtual void OnSlotSpin(double mult) { }
        public virtual void OnSlotOn(double mult) { }
        public virtual void OnSlotOff() { }
        /// <summary><paramref name="target"/>은 보통 적이다 (스킬의 대상이 아군이면 캐릭터일 수 있다).</summary>
        public virtual void OnHit(HeroUnit hero, DungeonUnit target, double dmg, bool crit, bool bySkill) { }
        public virtual void OnKill(DungeonUnit target, double gain, double baseBalls, double mult) { }
        public virtual void OnHeal(HeroUnit hero, DungeonUnit target, double amount) { }
        public virtual void OnBuff(HeroUnit hero, DungeonUnit target, string effect, double value) { }
        public virtual void OnRevive(HeroUnit hero, DungeonUnit target) { }
        public virtual void OnSkill(HeroUnit hero, SkillDef skill) { }
        public virtual void OnWalk(int room) { }
        public virtual void OnRoom(int room, string kind, double roomMult) { }
        /// <summary>kind: "clear", "wipe", "quit".</summary>
        public virtual void OnEnd(string kind) { }
        public virtual void OnCutin(HeroUnit hero, SkillDef skill, double sec) { }
        public virtual void OnCutinEnd(HeroUnit hero, SkillDef skill) { }
        public virtual void OnWindup(HeroUnit hero) { }
        public virtual void OnHurt(MobUnit mob, HeroUnit hero, double dmg, bool heavy) { }
        public virtual void OnFall(HeroUnit hero) { }
        /// <summary>마지막 적을 잡은 순간. 반복 던전(구슬 없음)은 <c>null</c>.</summary>
        public virtual void OnClear(RouletteResult roulette) { }
        public virtual void OnRouletteStart(int idx, double mult) { }
        public virtual void OnRouletteStop(double mult, double balls) { }
    }
}
