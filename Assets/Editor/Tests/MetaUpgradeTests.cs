using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>유산 제단 — 강화 값 · 몸에 거는 계산 · 부활 횟수.</summary>
    public class MetaUpgradeTests
    {
        private static readonly MetaUpgrade[] All = (MetaUpgrade[])Enum.GetValues(typeof(MetaUpgrade));

        [TearDown]
        public void TearDown() => BalanceStub.Clear();

        /// <summary>계산을 보는 테스트가 쓰는 값. 나머지는 진짜 에셋을 본다.</summary>
        private static void UseTestUpgrades()
        {
            MetaUpgradeRow Row(MetaUpgrade kind, float effect)
                => new MetaUpgradeRow { kind = kind, maxLevel = 3, costPerLevel = 50, effectPerLevel = effect };

            BalanceStub.Use<MetaBalance>(("upgrades", new[]
            {
                Row(MetaUpgrade.MaxHealth, 0.05f),
                Row(MetaUpgrade.AttackPower, 0.05f),
                Row(MetaUpgrade.AttackSpeed, 0.04f),
                Row(MetaUpgrade.Defense, -0.04f),
                Row(MetaUpgrade.MoveSpeed, 0.03f),
                Row(MetaUpgrade.DashCooldown, -0.05f),
            }));
        }

        [Test]
        public void EveryUpgrade_HasLabel_AndEachLevelChangesSomething()
        {
            foreach (MetaUpgrade u in All)
            {
                Assert.That(MetaRules.Label(u), Is.Not.EqualTo(u.ToString()), $"{u} 이름이 없다");

                string[] effects = Enumerable.Range(0, MetaRules.MaxLevel(u) + 1).Select(i => MetaRules.Effect(u, i)).ToArray();
                Assert.That(effects, Is.Unique, $"{u}");
            }
        }

        [Test]
        public void Cost_Rises_ThenStopsAtMax()
        {
            foreach (MetaUpgrade u in All)
            {
                for (int i = 1; i < MetaRules.MaxLevel(u); i++)
                    Assert.That(MetaRules.UpgradeCost(u, i), Is.GreaterThan(MetaRules.UpgradeCost(u, i - 1)), $"{u} {i}");

                Assert.That(MetaRules.UpgradeCost(u, MetaRules.MaxLevel(u)), Is.Zero, $"{u}");
            }
        }

        [Test]
        public void Effect_ShowsSign()
        {
            UseTestUpgrades();

            Assert.That(MetaRules.Effect(MetaUpgrade.MaxHealth, 2), Is.EqualTo("+10%"));
            Assert.That(MetaRules.Effect(MetaUpgrade.Defense, 3), Is.EqualTo("-12%"));
        }

        [Test]
        public void Revives_RunOut_AndRestartReturnsToNodeEntry()
        {
            var run = new RunProgression();
            run.SetRevives(1);
            run.MarkScrolls();

            Assert.That(run.TryUseRevive(), Is.True);
            Assert.That(run.TryUseRevive(), Is.False);

            run.RestoreScrolls();
            Assert.That(run.Revives, Is.EqualTo(1));

            run.Reset();
            Assert.That(run.Revives, Is.Zero);
            run.RestoreScrolls();
            Assert.That(run.Revives, Is.Zero, "지난 런의 횟수가 되살아나면 안 된다");
        }

        [Test]
        public void Body_GetsEveryStatUpgrade()
        {
            UseTestUpgrades();
            var go = new GameObject("Ally");
            try
            {
                Ally ally = go.AddComponent<Ally>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(Physics).GetMethod("Awake", flags).Invoke(ally.Physics, null);
                typeof(Combat).GetMethod("Awake", flags).Invoke(ally.Combat, null);
                typeof(Entity).GetMethod("Awake", flags).Invoke(ally, null);

                float hp = ally.Combat.Health.MaxValue;
                float atk = ally.Stats.GetValue(StatType.AttackPower);
                float move = ally.Stats.GetValue(StatType.MoveSpeed);
                float dash = ally.Stats.GetValue(StatType.DashCooldown);

                new BodyBonuses(ally).Apply(new RelicData[0], meta: Maxed());

                Assert.That(ally.Combat.Health.MaxValue, Is.EqualTo(hp * 1.15f).Within(0.01f));
                Assert.That(ally.Stats.GetValue(StatType.AttackPower), Is.EqualTo(atk * 1.15f).Within(0.01f));
                Assert.That(new SkillContext { caster = ally }.DamageScale, Is.EqualTo(1.15f).Within(0.001f), "스킬 피해");
                Assert.That(new SkillContext { caster = ally, damageScale = 2f }.DamageScale,
                            Is.EqualTo(2.3f).Within(0.001f), "카드 배율과 곱해진다");
                Assert.That(ally.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(move * 1.09f).Within(0.01f));
                Assert.That(ally.Stats.GetValue(StatType.DashCooldown), Is.EqualTo(dash * 0.85f).Within(0.01f));
                Assert.That(ally.AttackSpeedScale, Is.EqualTo(1.12f).Within(0.001f));

                float before = ally.Combat.Health.CurValue;
                ally.Combat.TakeDamage(new DamageData(10f));
                Assert.That(before - ally.Combat.Health.CurValue, Is.EqualTo(8.8f).Within(0.01f), "받는 피해 -12%");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>전부 끝까지 산 진행. 에디트 모드라 디스크는 안 건드린다.</summary>
        private static MetaProgression Maxed()
        {
            var meta = new MetaProgression();
            var save = (MetaSave)typeof(MetaProgression).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(meta);
            save.currency = 100000;

            foreach (MetaUpgrade u in All)
                while (meta.TryUpgrade(u)) { }

            return meta;
        }
    }
}
