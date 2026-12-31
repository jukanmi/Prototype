using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>유물 — 보유 규칙 · 합산 · 뽑기 · 몸에 거는 계산 · 에셋 등록.</summary>
    public class RelicTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned)
                if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        // ── 보유 ────────────────────────────────────────

        [Test]
        public void SameRelic_IsHeldOnce_UnlessStackable()
        {
            var run = new RunProgression();
            RelicData single = Relic("하나"), stack = Relic("겹침", stackable: true);

            Assert.That(run.AddRelic(single), Is.True);
            Assert.That(run.AddRelic(single), Is.False);
            Assert.That(run.AddRelic(stack), Is.True);
            Assert.That(run.AddRelic(stack), Is.True);

            Assert.That(run.Relics, Is.EqualTo(new[] { single, stack, stack }));
        }

        [Test]
        public void Limit_BlocksMore_AndZeroMeansNoLimit()
        {
            var held = new[] { Relic("가"), Relic("나") };
            RelicData next = Relic("다");

            Assert.That(RelicRules.CanHold(held, next, 2), Is.False);
            Assert.That(RelicRules.CanHold(held, next, 3), Is.True);
            Assert.That(RelicRules.CanHold(held, next, 0), Is.True);
        }

        /// <summary>유물은 현재 런에서만 유지된다.</summary>
        [Test]
        public void NewRun_LosesRelics_AndTellsBodies()
        {
            var run = new RunProgression();
            run.AddRelic(Relic("가"));

            int told = 0;
            run.OnRelicsChanged += () => told++;
            run.Reset();

            Assert.That(run.Relics, Is.Empty);
            Assert.That(told, Is.EqualTo(1));
        }

        // ── 뽑기 ────────────────────────────────────────

        [Test]
        public void Pick_ChoosesRarityByWeight()
        {
            RelicData common = Relic("커먼"), epic = Relic("에픽", RelicRarity.Epic);
            var pool = new[] { epic, common };

            Assert.That(Pick(pool, 0f), Is.SameAs(common));
            Assert.That(Pick(pool, 0.74f), Is.SameAs(common));
            Assert.That(Pick(pool, 0.76f), Is.SameAs(epic), "75 : 25");
        }

        [Test]
        public void Pick_SkipsWhatCannotBeHeld()
        {
            RelicData owned = Relic("가진 것"), other = Relic("다른 것", RelicRarity.Epic);

            Assert.That(Pick(new[] { owned, other }, 0f, owned), Is.SameAs(other));
            Assert.That(Pick(new[] { owned }, 0f, owned), Is.Null, "나올 게 없으면 null이다");
            Assert.That(Pick(new RelicData[0], 0f), Is.Null);
        }

        [TestCase(MapNodeKind.Battle, false)]
        [TestCase(MapNodeKind.Elite, true)]
        [TestCase(MapNodeKind.Rest, false)]
        [TestCase(MapNodeKind.Shop, false)]
        [TestCase(MapNodeKind.Event, false)]
        [TestCase(MapNodeKind.Boss, true)]
        public void OnlyEliteAndBoss_GrantARelic(MapNodeKind kind, bool grants)
            => Assert.That(RunStageDataTests.Stage1.RewardOf(kind)?.relic ?? false, Is.EqualTo(grants));

        [Test]
        public void BossNode_RollsOnlyBossRelics()
        {
            var catalog = ScriptableObject.CreateInstance<RelicCatalog>();
            spawned.Add(catalog);
            RelicData common = Relic("커먼"), boss = Relic("보스", RelicRarity.Boss);
            var pool = new[] { common, boss };

            foreach (float roll in new[] { 0f, 0.999f })
            {
                Assert.That(RelicRules.Pick(pool, new RelicData[0], 0, r => catalog.WeightOf(r, MapNodeKind.Boss), roll, 0f), Is.SameAs(boss));
                Assert.That(RelicRules.Pick(pool, new RelicData[0], 0, r => catalog.WeightOf(r, MapNodeKind.Elite), roll, 0f), Is.SameAs(common));
            }
        }

        /// <summary>보스 유물은 표에 있어도 정예 보상 뽑기에 안 나온다.</summary>
        [Test]
        public void BossRelic_NeverComesFromTheNormalRoll()
        {
            var catalog = ScriptableObject.CreateInstance<RelicCatalog>();
            spawned.Add(catalog);
            Assert.That(catalog.WeightOf(RelicRarity.Boss), Is.Zero);

            var pool = new[] { Relic("보스", RelicRarity.Boss) };
            Assert.That(RelicRules.Pick(pool, new RelicData[0], 0, catalog.WeightOf, 0f, 0f), Is.Null);
        }

        private static RelicData Pick(RelicData[] pool, float roll, params RelicData[] held)
            => RelicRules.Pick(pool, held, 0, r => r == RelicRarity.Common ? 75f : 25f, roll, 0.5f);

        // ── 몸 ──────────────────────────────────────────

        [Test]
        public void Body_AddsPercents_AndDoesNotAccumulate()
        {
            Ally ally = NewAlly();
            float atk = ally.Stats.GetValue(StatType.AttackPower);
            float speed = ally.Stats.GetValue(StatType.MoveSpeed);
            var body = new BodyBonuses(ally);

            RelicData power = Relic("힘", stackable: true, bonuses: Bonus(RelicStat.AttackPower, 0.1f));
            var held = new[] { power, power };

            body.Apply(held);
            body.Apply(held);

            Assert.That(ally.Stats.GetValue(StatType.AttackPower), Is.EqualTo(atk * 1.2f).Within(0.001f), "10% + 10%");
            Assert.That(ally.SkillDamageScale, Is.EqualTo(1.2f).Within(0.001f), "스킬도 같은 비율");
            Assert.That(ally.Stats.GetValue(StatType.MoveSpeed), Is.EqualTo(speed).Within(0.001f));

            body.Apply(new RelicData[0]);
            Assert.That(ally.Stats.GetValue(StatType.AttackPower), Is.EqualTo(atk).Within(0.001f), "없어지면 돌아온다");
            Assert.That(ally.SkillDamageScale, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Body_KeepsHealthRatio_WhenMaxChanges()
        {
            Ally ally = NewAlly();
            Energy health = ally.Combat.Health;
            float max = health.MaxValue;
            health.SetRatio(0.5f);

            new BodyBonuses(ally).Apply(new[] { Relic("활력", bonuses: Bonus(RelicStat.MaxHealth, 0.2f)) });

            Assert.That(health.MaxValue, Is.EqualTo(max * 1.2f).Within(0.001f));
            Assert.That(health.Ratio, Is.EqualTo(0.5f).Within(0.001f));
        }

        // ── 에셋 ────────────────────────────────────────

        [Test]
        public void EveryRelicAsset_IsFilledAndInCatalog()
        {
            var catalog = Resources.Load<RelicCatalog>(RelicCatalog.ResourcePath);
            Assert.That(catalog, Is.Not.Null, "Assets/Data/Resources/RelicCatalog.asset 이 없다");
            Assert.That(catalog.Relics, Has.None.Null, "표에 빈 칸이 있다");

            foreach (string guid in AssetDatabase.FindAssets("t:RelicData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);

                Assert.That(relic.relicName, Is.Not.Empty, $"{path}: 이름이 없다");
                Assert.That(relic.bonuses.Count > 0 || relic.battleStartScrolls > 0, Is.True, $"{path}: 효과가 없다");
                Assert.That(catalog.Relics.Contains(relic), Is.True, $"{path}: RelicCatalog에 안 넣어 게임에 안 나온다");
            }
        }

        // ── 준비물 ──────────────────────────────────────

        private RelicData Relic(string label, RelicRarity rarity = RelicRarity.Common, bool stackable = false,
                                params RelicBonus[] bonuses)
        {
            var r = ScriptableObject.CreateInstance<RelicData>();
            r.relicName = label;
            r.rarity = rarity;
            r.stackable = stackable;
            r.bonuses.AddRange(bonuses);
            spawned.Add(r);
            return r;
        }

        private static RelicBonus Bonus(RelicStat stat, float percent) => new RelicBonus { stat = stat, percent = percent };

        /// <summary>에디트 모드는 Awake를 안 부른다. 스탯 · 체력이 서도록 직접 부른다.</summary>
        private Ally NewAlly()
        {
            var go = new GameObject("Ally");
            spawned.Add(go);
            Ally body = go.AddComponent<Ally>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Physics).GetMethod("Awake", flags).Invoke(body.Physics, null);
            typeof(Combat).GetMethod("Awake", flags).Invoke(body.Combat, null);
            typeof(Entity).GetMethod("Awake", flags).Invoke(body, null);
            return body;
        }
    }
}
