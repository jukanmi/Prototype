using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// <c>스킬 발동 규칙.docx</c> 기반 평타 적중 스킬 발동 순수 규칙.
    /// 씬 없이 확률 공식 · 3타 1.5배 · 쿨타임 · 시전 중 동료 제외 · 동시 발동 · 중복 합성 강화를 검증한다.
    /// </summary>
    public class SkillTriggerTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BalanceStub.Clear();
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private SkillData Skill(string name, Role role, AttackType attackType = AttackType.Strike)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = name;
            s.role = role;
            s.attackType = attackType;
            spawned.Add(s);
            return s;
        }

        private Ally NewAlly(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<Ally>();
        }

        // ── 임시 어댑터 매핑 ─────────────────────────────

        [Test]
        public void Adapter_MapsLegacyAttackTypesToCategories()
        {
            Assert.That(SkillTriggerAdapter.CategoryOf(Skill("G", Role.Tanker, AttackType.Gather)), Is.EqualTo(SkillTriggerCategory.Starter));
            Assert.That(SkillTriggerAdapter.CategoryOf(Skill("L", Role.Warrior, AttackType.Launcher)), Is.EqualTo(SkillTriggerCategory.Starter));
            Assert.That(SkillTriggerAdapter.CategoryOf(Skill("S", Role.Archer, AttackType.Strike)), Is.EqualTo(SkillTriggerCategory.Sustainer));
            Assert.That(SkillTriggerAdapter.CategoryOf(Skill("P", Role.Wizard, AttackType.Push)), Is.EqualTo(SkillTriggerCategory.Finisher));
            Assert.That(SkillTriggerAdapter.CategoryOf(null), Is.EqualTo(SkillTriggerCategory.Finisher));
        }

        // ── 확률 공식 · 밸런스 에셋 ──────────────────────

        [Test]
        public void PerSkillRule_AppliesFormula_ForHitStagesAndChanceScale()
        {
            BalanceStub.Use<SkillTriggerBalance>(
                ("baseChance", 0.045f),
                ("starterBonus", 0.04f),
                ("sustainerBonus", 0.025f),
                ("finisherBonus", 0f),
                ("normalHitMultiplier", 1f),
                ("thirdHitMultiplier", 1.5f),
                ("thirdHitStageIndex", 2));

            var rule = new PerSkillTriggerRule();
            SkillData starter = Skill("시동기", Role.Tanker, AttackType.Launcher);
            SkillData sustainer = Skill("유지기", Role.Warrior, AttackType.Strike);
            SkillData finisher = Skill("마무리", Role.Wizard, AttackType.Push);

            // 1 · 2타 (×1.0)
            Assert.That(rule.ChanceOf(starter, 0, 1f), Is.EqualTo(0.085f).Within(1e-5f));
            Assert.That(rule.ChanceOf(sustainer, 1, 1f), Is.EqualTo(0.070f).Within(1e-5f));
            Assert.That(rule.ChanceOf(finisher, 0, 1f), Is.EqualTo(0.045f).Within(1e-5f));

            // 3타 (×1.5)
            Assert.That(rule.ChanceOf(starter, 2, 1f), Is.EqualTo(0.1275f).Within(1e-5f));
            Assert.That(rule.ChanceOf(sustainer, 2, 1f), Is.EqualTo(0.105f).Within(1e-5f));
            Assert.That(rule.ChanceOf(finisher, 2, 1f), Is.EqualTo(0.0675f).Within(1e-5f));

            // 스크롤 배율 및 경계
            Assert.That(rule.ChanceOf(starter, 0, 2f), Is.EqualTo(0.17f).Within(1e-5f));
            Assert.That(rule.ChanceOf(starter, 2, 0f), Is.Zero);
            Assert.That(rule.ChanceOf(starter, 2, 20f), Is.EqualTo(1f));
            Assert.That(rule.ChanceOf(null, 2, 1f), Is.Zero);
        }

        /// <summary>
        /// 기획(<c>스킬 발동 규칙.docx</c>) 기준 검산: 시동기 2 · 유지기 1 · 마무리 1개 장착 시
        /// 평타 1사이클(1 · 2 · 3타) 동안 1개 이상 발동할 확률이 약 65%다.
        /// </summary>
        [Test]
        public void DefaultAsset_ThreeHitCycleProbability_Matches65PercentDesignTarget()
        {
            var rule = new PerSkillTriggerRule();
            SkillData[] skills =
            {
                Skill("S1", Role.Tanker, AttackType.Gather),
                Skill("S2", Role.Warrior, AttackType.Launcher),
                Skill("M1", Role.Archer, AttackType.Strike),
                Skill("F1", Role.Wizard, AttackType.Push),
            };

            float noProcAllThreeHits = 1f;
            for (int stage = 0; stage < 3; stage++)
            {
                float noProcThisHit = 1f;
                foreach (SkillData s in skills)
                    noProcThisHit *= 1f - rule.ChanceOf(s, stage, 1f);
                noProcAllThreeHits *= noProcThisHit;
            }

            float atLeastOne = 1f - noProcAllThreeHits;
            Assert.That(atLeastOne, Is.EqualTo(0.65f).Within(0.005f),
                $"시동기 2 · 유지기 1 · 마무리 1의 3타 사이클 발동 확률({atLeastOne:P2})이 65% 기준과 어긋난다.");
        }

        // ── 쿨타임 추적기 ────────────────────────────────

        [Test]
        public void CooldownTracker_CountsDown_Expires_AndClears()
        {
            var tracker = new SkillCooldownTracker();
            tracker.Start("A", 2.5f);
            tracker.Start("Zero", 0f);

            Assert.That(tracker.IsOnCooldown("A"), Is.True);
            Assert.That(tracker.IsOnCooldown("Zero"), Is.False);
            Assert.That(tracker.Remaining("A"), Is.EqualTo(2.5f).Within(1e-4f));

            tracker.Tick(1f);
            Assert.That(tracker.IsOnCooldown("A"), Is.True);
            Assert.That(tracker.Remaining("A"), Is.EqualTo(1.5f).Within(1e-4f));

            tracker.Tick(1.5f);
            Assert.That(tracker.IsOnCooldown("A"), Is.False);
            Assert.That(tracker.Remaining("A"), Is.Zero);

            tracker.Start("A", 5f);
            tracker.Clear();
            Assert.That(tracker.IsOnCooldown("A"), Is.False);
        }

        // ── 평타 발동 판정 엔진 ──────────────────────────

        private sealed class FixedChanceRule : ISkillTriggerRule
        {
            private readonly float chance;
            public FixedChanceRule(float chance) { this.chance = chance; }
            public float ChanceOf(SkillData skill, int hitStage, float chanceScale) => chance * chanceScale;
        }

        [Test]
        public void Evaluate_DifferentAllies_CanTriggerSimultaneouslyOnSameHit()
        {
            Ally war = NewAlly("War");
            Ally wiz = NewAlly("Wiz");
            SkillData sWar = Skill("베기", Role.Warrior);
            SkillData sWiz = Skill("화염구", Role.Wizard);

            var run = new RunProgression();
            run.AddSkill(sWar);
            run.AddSkill(sWiz);

            var trigger = new BasicSkillTrigger(new FixedChanceRule(1f));
            List<SkillTriggerHit> hits = trigger.Evaluate(
                run,
                role => role == Role.Warrior ? war : role == Role.Wizard ? wiz : null,
                _ => false,
                hitStage: 0,
                chanceScale: 1f,
                roll: () => 0f);

            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That(hits[0].Skill, Is.SameAs(sWar));
            Assert.That(hits[0].Caster, Is.SameAs(war));
            Assert.That(hits[1].Skill, Is.SameAs(sWiz));
            Assert.That(hits[1].Caster, Is.SameAs(wiz));
        }

        [Test]
        public void Evaluate_SameAllyWithTwoSkills_TriggersOnlyFirstOnePerHit()
        {
            Ally war = NewAlly("War");
            SkillData first = Skill("베기", Role.Warrior);
            SkillData second = Skill("회전베기", Role.Warrior);

            var run = new RunProgression();
            run.AddSkill(first);
            run.AddSkill(second);

            int rolls = 0;
            var trigger = new BasicSkillTrigger(new FixedChanceRule(1f), _ => 3f);
            List<SkillTriggerHit> hits = trigger.Evaluate(
                run,
                role => role == Role.Warrior ? war : null,
                _ => false,
                hitStage: 0,
                chanceScale: 1f,
                roll: () => { rolls++; return 0f; });

            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Skill, Is.SameAs(first));
            Assert.That(rolls, Is.EqualTo(1), "같은 동료의 두 번째 스킬은 판정 자체를 건너뛴다");
            Assert.That(trigger.IsOnCooldown("베기"), Is.True);
            Assert.That(trigger.IsOnCooldown("회전베기"), Is.False, "판정하지 않은 두 번째 스킬은 쿨타임 미적용");
        }

        [Test]
        public void Evaluate_BusyAlly_IsSkippedWithoutRollingOrCooldown()
        {
            Ally war = NewAlly("War");
            Ally wiz = NewAlly("Wiz");
            SkillData sWar = Skill("베기", Role.Warrior);
            SkillData sWiz = Skill("화염구", Role.Wizard);

            var run = new RunProgression();
            run.AddSkill(sWar);
            run.AddSkill(sWiz);

            int rolls = 0;
            var trigger = new BasicSkillTrigger(new FixedChanceRule(1f), _ => 4f);
            List<SkillTriggerHit> hits = trigger.Evaluate(
                run,
                role => role == Role.Warrior ? war : role == Role.Wizard ? wiz : null,
                ally => ally == war,
                hitStage: 0,
                chanceScale: 1f,
                roll: () => { rolls++; return 0f; });

            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Skill, Is.SameAs(sWiz));
            Assert.That(rolls, Is.EqualTo(1), "시전 중인 동료의 스킬은 확률 판정을 건너뛴다");
            Assert.That(trigger.IsOnCooldown("베기"), Is.False, "시전 중인 동안에는 발동 쿨타임도 미적용");
            Assert.That(trigger.IsOnCooldown("화염구"), Is.True);
        }

        [Test]
        public void Evaluate_SkipsSkillOnCooldown_UntilExpired()
        {
            Ally war = NewAlly("War");
            SkillData s = Skill("베기", Role.Warrior);
            var run = new RunProgression();
            run.AddSkill(s);

            var trigger = new BasicSkillTrigger(new FixedChanceRule(1f), _ => 2f);

            Assert.That(trigger.Evaluate(run, _ => war, _ => false, 0, 1f, () => 0f).Count, Is.EqualTo(1));
            Assert.That(trigger.Evaluate(run, _ => war, _ => false, 0, 1f, () => 0f), Is.Empty, "쿨타임 중 스킵");

            trigger.Tick(1.9f);
            Assert.That(trigger.Evaluate(run, _ => war, _ => false, 0, 1f, () => 0f), Is.Empty);

            trigger.Tick(0.2f);
            Assert.That(trigger.Evaluate(run, _ => war, _ => false, 0, 1f, () => 0f).Count, Is.EqualTo(1), "만료 후 다시 발동");
        }

        [Test]
        public void Evaluate_DuplicateOwnedSkill_RollsOnceAndCarriesFusionDamageScale()
        {
            BalanceStub.Use<SkillFusionBalance>(("damagePerLevel", 0.5f));
            Ally war = NewAlly("War");
            SkillData s = Skill("강타", Role.Warrior);
            var run = new RunProgression();
            run.AddSkill(s, count: 4);   // 4개 보유 → 3레벨 → 1 + 0.5 * 2 = 2.0배

            int rolls = 0;
            var trigger = new BasicSkillTrigger(new FixedChanceRule(1f));
            List<SkillTriggerHit> hits = trigger.Evaluate(
                run, _ => war, _ => false, 0, 1f, () => { rolls++; return 0f; });

            Assert.That(rolls, Is.EqualTo(1), "중복 보유 스킬은 종류당 1번만 판정한다");
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].DamageScale, Is.EqualTo(SkillFusion.DamageMulFromCount(4)).Within(1e-4f));
        }
    }
}
