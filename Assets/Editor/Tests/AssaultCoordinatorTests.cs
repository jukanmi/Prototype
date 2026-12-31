using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>총공격 조율기(<see cref="AssaultCoordinator"/>) 순수 단위 테스트.</summary>
    public class AssaultCoordinatorTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BalanceStub.Clear();
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private SkillData Skill(string name, Role role)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = name;
            s.role = role;
            spawned.Add(s);
            return s;
        }

        private T NewEntity<T>(string name) where T : Entity
        {
            var go = new GameObject(name);
            spawned.Add(go);
            T entity = go.AddComponent<T>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Physics).GetMethod("Awake", flags).Invoke(entity.Physics, null);
            typeof(Combat).GetMethod("Awake", flags).Invoke(entity.Combat, null);
            typeof(Entity).GetMethod("Awake", flags).Invoke(entity, null);
            return entity;
        }

        [Test]
        public void TrackHit_RecordsAllyHitOnLivingEnemy_AndClearsWhenInvalid()
        {
            BalanceStub.Use<AssaultGaugeBalance>(("max", 100f), ("regen", 10f));
            var assault = new AssaultCoordinator();
            Ally ally = NewEntity<Ally>("Ally");
            Enemy enemy = NewEntity<Enemy>("Enemy");

            // 적→아군 타격은 추적하지 않는다.
            assault.TrackHit(enemy.Combat, ally.Combat);
            Assert.That(assault.RecentTargetOrNull(), Is.Null);

            // 아군→적 타격은 최근 대상으로 기록한다.
            assault.TrackHit(ally.Combat, enemy.Combat);
            Assert.That(assault.RecentTargetOrNull(), Is.SameAs(enemy));

            // 비활성화되면 자동으로 비운다.
            enemy.gameObject.SetActive(false);
            Assert.That(assault.RecentTargetOrNull(), Is.Null);
        }

        [Test]
        public void BuildQueue_UsesAssaultSlotsWithFusionScaleAndFocusTarget()
        {
            BalanceStub.Use<AssaultGaugeBalance>(("max", 100f), ("regen", 10f));
            BalanceStub.Use<SkillFusionBalance>(("damagePerLevel", 0.5f));

            var assault = new AssaultCoordinator();
            Ally war = NewEntity<Ally>("War");
            Ally wiz = NewEntity<Ally>("Wiz");
            Enemy target = NewEntity<Enemy>("Target");
            assault.TrackHit(war.Combat, target.Combat);

            SkillData sWar = Skill("베기", Role.Warrior);
            SkillData sArc = Skill("사격", Role.Archer);   // 시전자 없음 → 건너뜀
            SkillData sWiz = Skill("화염", Role.Wizard);

            var run = new RunProgression();
            run.AddSkill(sWar, count: 4);   // 3레벨
            run.AddSkill(sArc, count: 1);
            run.AddSkill(sWiz, count: 1);
            run.SetAssaultSlot(0, "베기");
            run.SetAssaultSlot(1, "사격");
            run.SetAssaultSlot(2, "화염");

            List<CastRequest> requests = assault.BuildQueue(
                run, role => role == Role.Warrior ? war : role == Role.Wizard ? wiz : null);

            Assert.That(requests.Count, Is.EqualTo(2));
            Assert.That(requests[0].Skill, Is.SameAs(sWar));
            Assert.That(requests[0].Caster, Is.SameAs(war));
            Assert.That(requests[0].BulletTime, Is.True);
            Assert.That(requests[0].TargetEntity, Is.SameAs(target));
            Assert.That(requests[0].DamageScale, Is.EqualTo(SkillFusion.DamageMulFromCount(4)).Within(1e-4f));

            Assert.That(requests[1].Skill, Is.SameAs(sWiz));
            Assert.That(requests[1].Caster, Is.SameAs(wiz));
            Assert.That(requests[1].DamageScale, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void TryPrepareFire_EnforcesBlockRules_AndReturnsQueueWhenReady()
        {
            BalanceStub.Use<AssaultGaugeBalance>(("max", 100f), ("regen", 100f));
            var assault = new AssaultCoordinator();
            assault.SpendGauge();

            Ally war = NewEntity<Ally>("War");
            SkillData sWar = Skill("베기", Role.Warrior);
            var run = new RunProgression();
            run.AddSkill(sWar);
            run.SetAssaultSlot(0, "베기");

            Assert.That(assault.TryPrepareFire(false, false, 1, run, _ => war, out List<CastRequest> req),
                        Is.EqualTo(AssaultBlock.Charging));
            Assert.That(req, Is.Null);

            assault.Tick(1f, 1f);
            Assert.That(assault.IsReady, Is.True);

            Assert.That(assault.TryPrepareFire(true, false, 1, run, _ => war, out _), Is.EqualTo(AssaultBlock.Busy));
            Assert.That(assault.TryPrepareFire(false, true, 1, run, _ => war, out _), Is.EqualTo(AssaultBlock.HeroDown));
            Assert.That(assault.TryPrepareFire(false, false, 0, run, _ => war, out _), Is.EqualTo(AssaultBlock.NoEnemy));
            Assert.That(assault.TryPrepareFire(false, false, 1, new RunProgression(), _ => war, out _), Is.EqualTo(AssaultBlock.NoSlots));

            Assert.That(assault.TryPrepareFire(false, false, 1, run, _ => war, out req), Is.EqualTo(AssaultBlock.None));
            Assert.That(req, Is.Not.Null);
            Assert.That(req.Count, Is.EqualTo(1));
        }
    }
}
