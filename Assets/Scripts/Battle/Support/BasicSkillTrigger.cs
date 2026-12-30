using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>평타 적중 판정에서 발동에 성공한 스킬 한 건.</summary>
    public readonly struct SkillTriggerHit
    {
        public SkillData Skill { get; }
        public string Key { get; }
        public Ally Caster { get; }
        public float DamageScale { get; }

        public SkillTriggerHit(SkillData skill, string key, Ally caster, float damageScale)
        {
            Skill = skill;
            Key = key;
            Caster = caster;
            DamageScale = damageScale;
        }
    }

    /// <summary>
    /// 평타 적중 시 보유 스킬들의 개별 발동을 판정하는 순수 엔진(<c>스킬 발동 규칙.docx</c>).
    ///
    /// <list type="bullet">
    /// <item>중복 보유 스킬은 종류당 1회만 판정하고, 발동 시 <see cref="SkillFusion.DamageMulFromCount"/> 합성 배율을 싣는다.</item>
    /// <item>현재 스킬을 시전 중인 동료(<paramref name="isCasterBusy"/>)는 판정 자체에서 제외하며 쿨타임도 적용하지 않는다.</item>
    /// <item>같은 동료의 스킬 두 개가 같은 타격에 대상이어도 먼저 성공한 하나만 발동한다.</item>
    /// <item>서로 다른 동료의 스킬은 같은 타격에 함께 발동할 수 있다.</item>
    /// </list>
    /// </summary>
    public sealed class BasicSkillTrigger
    {
        private readonly ISkillTriggerRule rule;
        private readonly Func<SkillData, float> cooldownOf;
        private readonly SkillCooldownTracker cooldowns = new SkillCooldownTracker();

        public BasicSkillTrigger(ISkillTriggerRule rule = null, Func<SkillData, float> cooldownOf = null)
        {
            this.rule = rule ?? new PerSkillTriggerRule();
            this.cooldownOf = cooldownOf ?? SkillTriggerAdapter.CooldownOf;
        }

        public void Tick(float dt) => cooldowns.Tick(dt);

        public void ClearCooldowns() => cooldowns.Clear();

        public bool IsOnCooldown(string key) => cooldowns.IsOnCooldown(key);

        public float CooldownRemaining(string key) => cooldowns.Remaining(key);

        /// <summary>
        /// 평타 1대 적중을 판정해 이번 타격에 발동할 스킬 목록을 돌려준다.
        /// 발동된 스킬 중 쿨타임이 양수인 것은 즉시 쿨타임에 들어간다.
        /// </summary>
        public List<SkillTriggerHit> Evaluate(RunProgression run,
                                              Func<Role, Ally> resolveCaster,
                                              Func<Ally, bool> isCasterBusy,
                                              int hitStage,
                                              float chanceScale,
                                              Func<float> roll)
        {
            var hits = new List<SkillTriggerHit>();
            if (run == null || resolveCaster == null || roll == null || chanceScale <= 0f) return hits;

            IReadOnlyList<SkillData> owned = run.OwnedSkills;
            if (owned.Count == 0) return hits;

            var triggeredAllies = new HashSet<Ally>();

            for (int i = 0; i < owned.Count; i++)
            {
                SkillData skill = owned[i];
                string key = RunSkills.KeyOf(skill);
                if (key == null) continue;

                Ally caster = resolveCaster(skill.role);
                if (caster == null) continue;

                // 시전 중인 동료와 이번 타격에 이미 발동한 동료는 판정 제외 (쿨타임도 미적용).
                if (triggeredAllies.Contains(caster) || (isCasterBusy != null && isCasterBusy(caster)))
                    continue;

                if (cooldowns.IsOnCooldown(key)) continue;

                float chance = rule.ChanceOf(skill, hitStage, chanceScale);
                if (chance <= 0f) continue;

                float r = roll();
                if (chance < 1f && r >= chance) continue;

                float damageScale = SkillFusion.DamageMulFromCount(run.CountOf(key));
                hits.Add(new SkillTriggerHit(skill, key, caster, damageScale));
                triggeredAllies.Add(caster);
                cooldowns.Start(key, cooldownOf(skill));
            }

            return hits;
        }
    }
}
