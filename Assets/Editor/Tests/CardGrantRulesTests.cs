using System.Collections.Generic;
using NUnit.Framework;
using Prototype;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>고른 카드를 덱에 넣는 규칙.</summary>
    public class CardGrantRulesTests
    {
        private readonly List<Object> assets = new List<Object>();

        private SkillData strike;

        [SetUp]
        public void SetUp()
        {
            strike = NewSkill("회전강타", AttackType.Strike);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < assets.Count; i++) Object.DestroyImmediate(assets[i]);
            assets.Clear();
        }

        [Test]
        public void Pick_AddsOneCard()
        {
            var deck = new List<ComboCard> { new ComboCard(strike) };

            Assert.That(CardGrantRules.Apply(deck, new CardOffer { data = strike }), Is.Not.Null);

            Assert.That(deck.Count, Is.EqualTo(2));
            Assert.That(deck[1].Data, Is.EqualTo(strike));
        }

        [Test]
        public void EmptyPick_AddsNothing()
        {
            var deck = new List<ComboCard>();

            Assert.That(CardGrantRules.Apply(deck, default), Is.Null);
            Assert.That(deck, Is.Empty);
        }

        /// <summary>구조체 기본값 0이 그대로 새어 나가면 모든 스킬의 데미지가 0이 된다.</summary>
        [Test]
        public void SkillContext_DefaultDamageScale_IsOne()
        {
            Assert.That(default(SkillContext).DamageScale, Is.EqualTo(1f));
            Assert.That(new SkillContext { damageScale = 1.5f }.DamageScale, Is.EqualTo(1.5f));
        }

        private SkillData NewSkill(string name, AttackType type)
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            assets.Add(data);

            data.skillName = name;
            data.role = Role.Warrior;
            data.attackType = type;
            return data;
        }
    }
}
