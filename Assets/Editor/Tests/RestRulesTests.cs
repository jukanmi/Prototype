using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>휴식 노드(모닥불 · 씬 없는 지도 휴식) 순수 규칙. 씬 없이 검증한다.</summary>
    public class RestRulesTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BalanceStub.Clear();
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private PartyMemberData Member(string id, Role role)
        {
            var m = ScriptableObject.CreateInstance<PartyMemberData>();
            m.memberId = id;
            m.role = role;
            spawned.Add(m);
            return m;
        }

        private ScrollData RestScroll(string label, float maxHealthBonus)
        {
            var s = ScriptableObject.CreateInstance<ScrollData>();
            s.scrollName = label;
            s.trigger = ScrollTrigger.Rest;
            s.effects.Add(new ScrollEffect { stat = ScrollStat.MaxHealth, value = maxHealthBonus });
            spawned.Add(s);
            return s;
        }

        private static MetaProgression MetaWithRestLevel(int level, float effectPerLevel)
        {
            BalanceStub.Use<MetaBalance>(("upgrades", new[]
            {
                new MetaUpgradeRow { kind = MetaUpgrade.RestHeal, maxLevel = 5, costPerLevel = 10, effectPerLevel = effectPerLevel },
            }));

            var meta = new MetaProgression();
            var save = (MetaSave)typeof(MetaProgression).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(meta);
            save.currency = 10000;
            for (int i = 0; i < level; i++)
                Assert.That(meta.TryUpgrade(MetaUpgrade.RestHeal), Is.True);
            return meta;
        }

        [Test]
        public void HealRatio_CombinesStageBaseAndMetaUpgrade()
        {
            MetaProgression meta = MetaWithRestLevel(level: 2, effectPerLevel: 0.05f);
            var rest = new RestData { healRatio = 0.25f };

            Assert.That(RestRules.HealRatio(rest, meta), Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(RestRules.HealRatio(null, meta), Is.EqualTo(0.10f).Within(1e-4f));
        }

        [Test]
        public void Apply_FiresRestScrolls_AndHealsWholeParty_CappedAtFull()
        {
            MetaProgression meta = MetaWithRestLevel(level: 1, effectPerLevel: 0.1f);
            PartyMemberData war = Member("War", Role.Warrior);
            PartyMemberData wiz = Member("Wiz", Role.Wizard);
            ScrollData restScroll = RestScroll("활력", 25f);
            ScrollData shopScroll = ScriptableObject.CreateInstance<ScrollData>();
            shopScroll.trigger = ScrollTrigger.Shop;
            spawned.Add(shopScroll);

            var run = new RunProgression();
            run.AddScroll(restScroll);
            run.AddScroll(shopScroll);
            run.Party.ChangeHp(-0.6f, new[] { war });   // hero 0.4, war 0.4, wiz 미기록(1.0)

            RestOutcome outcome = RestRules.Apply(run, new RestData { healRatio = 0.2f }, new[] { war, wiz }, meta);

            Assert.That(outcome.HealRatio, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(outcome.UsedScrolls, Is.EqualTo(new[] { restScroll }));
            Assert.That(run.BonusMaxHealth, Is.EqualTo(25f).Within(1e-4f));
            Assert.That(run.Scrolls, Is.EqualTo(new[] { shopScroll }), "휴식 트리거가 아닌 스크롤은 남는다");
            Assert.That(run.Party.HeroHpRatio, Is.EqualTo(0.7f).Within(1e-4f));
            Assert.That(run.Party.HpRatioOf(war), Is.EqualTo(0.7f).Within(1e-4f));
            Assert.That(run.Party.HpRatioOf(wiz), Is.EqualTo(1f).Within(1e-4f), "최대 체력 비율 1.0을 넘지 않는다");
        }

        [Test]
        public void Apply_NullRun_ReturnsEmptyOutcome()
        {
            RestOutcome outcome = RestRules.Apply(null, new RestData { healRatio = 0.3f }, null, new MetaProgression());

            Assert.That(outcome.HealRatio, Is.Zero);
            Assert.That(outcome.UsedScrolls, Is.Empty);
        }
    }
}
