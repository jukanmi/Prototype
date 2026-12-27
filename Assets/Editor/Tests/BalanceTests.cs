using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 밸런스 에셋을 시험용 값으로 잠깐 바꿔 끼운다. 계산식을 볼 때 쓴다 —
    /// 진짜 에셋으로 보면 기획이 값을 고칠 때마다 테스트가 깨진다. TearDown에서 <see cref="Clear"/>를 부른다.
    /// </summary>
    internal static class BalanceStub
    {
        public static void Use<T>(params (string field, object value)[] numbers) where T : BalanceAsset
        {
            var asset = ScriptableObject.CreateInstance<T>();
            foreach ((string field, object value) in numbers)
                typeof(T).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(asset, value);

            Cache[typeof(T)] = asset;
        }

        public static void Clear() => Cache.Clear();

        private static Dictionary<Type, BalanceAsset> Cache
            => (Dictionary<Type, BalanceAsset>)typeof(Balance)
                .GetField("cache", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    }

    public class BalanceTests
    {
        [TearDown]
        public void TearDown() => BalanceStub.Clear();

        /// <summary>클래스만 만들고 에셋을 빠뜨리면 게임은 기본값으로 돌아 눈에 안 띈다. 새 종류도 저절로 검사된다.</summary>
        [Test]
        public void EveryBalanceClass_HasItsAsset()
        {
            var types = TypeCache.GetTypesDerivedFrom<BalanceAsset>();
            Assert.That(types.Count, Is.GreaterThan(0));

            foreach (Type t in types)
                if (!t.IsAbstract)
                    Assert.That(Resources.Load(Balance.Folder + t.Name, t), Is.Not.Null, $"Resources/{Balance.Folder}{t.Name}.asset 이 없다.");
        }

        [Test]
        public void Get_ReturnsTheAssetInTheProject()
        {
            Assert.That(AssetDatabase.Contains(Balance.Get<MetaBalance>()), Is.True);
        }

        /// <summary>줄이 없는 강화는 제단에서 살 수 없는 채로 조용히 남는다.</summary>
        [Test]
        public void MetaBalance_HasOneRowPerUpgrade()
        {
            var so = new SerializedObject(Balance.Get<MetaBalance>());
            SerializedProperty rows = so.FindProperty("upgrades");
            MetaUpgrade[] kinds = Enumerable.Range(0, rows.arraySize)
                .Select(i => (MetaUpgrade)rows.GetArrayElementAtIndex(i).FindPropertyRelative("kind").intValue).ToArray();

            Assert.That(kinds, Is.EquivalentTo(Enum.GetValues(typeof(MetaUpgrade))));
            foreach (MetaUpgrade u in Enum.GetValues(typeof(MetaUpgrade)))
                Assert.That(MetaRules.MaxLevel(u), Is.GreaterThan(0), $"{u}");
        }

        [Test]
        public void MetaRules_ReadTheAsset()
        {
            MetaUpgradeRow Row(MetaUpgrade kind, int max, int cost, float effect)
                => new MetaUpgradeRow { kind = kind, maxLevel = max, costPerLevel = cost, effectPerLevel = effect };

            BalanceStub.Use<MetaBalance>(
                ("perNode", 7), ("bossBonus", 11), ("restartPercent", 30), ("hireCost", 70),
                ("upgrades", new[]
                {
                    Row(MetaUpgrade.MaxHealth, 5, 20, 0.2f),
                    Row(MetaUpgrade.Revive, 4, 90, 2f),
                    Row(MetaUpgrade.StartGold, 2, 10, 15f),
                    Row(MetaUpgrade.ShopDiscount, 2, 10, 0.05f),
                    Row(MetaUpgrade.RestHeal, 2, 10, 0.3f),
                }));

            Assert.That(MetaRules.Reward(3, true, 100), Is.EqualTo(3 * 7 + 11));
            Assert.That(MetaRules.RestartPercent, Is.EqualTo(30));
            Assert.That(MetaRules.HireCost, Is.EqualTo(70));

            Assert.That(MetaRules.MaxLevel(MetaUpgrade.MaxHealth), Is.EqualTo(5));
            Assert.That(MetaRules.UpgradeCost(MetaUpgrade.MaxHealth, 0), Is.EqualTo(20));
            Assert.That(MetaRules.UpgradeCost(MetaUpgrade.MaxHealth, 4), Is.EqualTo(100));
            Assert.That(MetaRules.UpgradeCost(MetaUpgrade.MaxHealth, 5), Is.Zero);
            Assert.That(MetaRules.StatBonus(MetaUpgrade.MaxHealth, 4), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(MetaRules.StatBonus(MetaUpgrade.MaxHealth, 9), Is.EqualTo(1f).Within(1e-5f), "최대 단계를 넘지 않는다");

            Assert.That(MetaRules.Revives(3), Is.EqualTo(6));
            Assert.That(MetaRules.StartGold(2), Is.EqualTo(30));
            Assert.That(MetaRules.ShopDiscountPercent(2), Is.EqualTo(10));
            Assert.That(MetaRules.RestHealBonus(1), Is.EqualTo(0.3f).Within(1e-5f));

            Assert.That(MetaRules.MaxLevel(MetaUpgrade.Defense), Is.Zero, "줄이 없으면 살 수 없다");
            Assert.That(MetaRules.UpgradeCost(MetaUpgrade.Defense, 0), Is.Zero);
        }

        [Test]
        public void SkillFusion_ReadsTheAsset()
        {
            BalanceStub.Use<SkillFusionBalance>(("damagePerLevel", 2f));

            Assert.That(SkillFusion.DamageMul(1), Is.EqualTo(1f));
            Assert.That(SkillFusion.DamageMul(3), Is.EqualTo(4f).Within(1e-5f));
            Assert.That(SkillFusion.DamageMulFromCount(4), Is.EqualTo(4f).Within(1e-5f), "4개면 3레벨이다");
        }
    }
}
