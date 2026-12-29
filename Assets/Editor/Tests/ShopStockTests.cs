using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>상점 진열 · 할인 가격 · 구매/삭제 순수 규칙. UI 창 없이 검증한다.</summary>
    public class ShopStockTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            BalanceStub.Clear();
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private SkillData Skill(string name, Role role = Role.Warrior)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = name;
            s.role = role;
            spawned.Add(s);
            return s;
        }

        [Test]
        public void Prices_ApplyDiscount_AndFloorAtOne()
        {
            var shop = new ShopData { skillPrice = 50, foodPrice = 30, removePrice = 70, skillStock = 0 };

            var discounted = new ShopStock(shop, new SkillData[0], () => 0f, discountPercent: 20);
            Assert.That(discounted.SkillPrice, Is.EqualTo(40));
            Assert.That(discounted.FoodPrice, Is.EqualTo(24));
            Assert.That(discounted.RemovePrice, Is.EqualTo(56));

            Assert.That(ShopStock.PriceOf(10, 100), Is.EqualTo(1), "할인 가격은 1 아래로 내려가지 않는다");
        }

        [Test]
        public void DiscountPercent_ReadsFromMetaUpgrade()
        {
            BalanceStub.Use<MetaBalance>(("upgrades", new[]
            {
                new MetaUpgradeRow { kind = MetaUpgrade.ShopDiscount, maxLevel = 3, costPerLevel = 10, effectPerLevel = 0.05f },
            }));

            var meta = new MetaProgression();
            var save = (MetaSave)typeof(MetaProgression).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(meta);
            save.currency = 1000;
            Assert.That(meta.TryUpgrade(MetaUpgrade.ShopDiscount), Is.True);
            Assert.That(meta.TryUpgrade(MetaUpgrade.ShopDiscount), Is.True);

            Assert.That(ShopStock.DiscountPercent(meta), Is.EqualTo(10));
            Assert.That(ShopStock.PriceNow(100, meta), Is.EqualTo(90));
        }

        [Test]
        public void Offers_RespectsStockLimit_AndAvoidsDuplicates()
        {
            SkillData a = Skill("A");
            SkillData b = Skill("B");
            SkillData c = Skill("C");
            var shop = new ShopData { skillStock = 2 };

            var stock = new ShopStock(shop, new[] { a, b, c }, () => 0f);

            Assert.That(stock.Offers.Count, Is.EqualTo(2));
            Assert.That(stock.Offers[0].data, Is.SameAs(a));
            Assert.That(stock.Offers[1].data, Is.SameAs(b));
        }

        [Test]
        public void TryBuySkill_Succeeds_SpendsGold_AcquiresSkill_AndMarksSold()
        {
            SkillData a = Skill("Slash");
            var stock = new ShopStock(new ShopData { skillPrice = 50, skillStock = 1 }, new[] { a }, () => 0f);
            var run = new RunProgression();
            run.AddGold(80);

            Assert.That(stock.CanBuySkill(0, run.Gold), Is.True);
            ShopBuyStatus status = stock.TryBuySkill(0, run, out SkillData acquired);

            Assert.That(status, Is.EqualTo(ShopBuyStatus.Ok));
            Assert.That(acquired, Is.SameAs(a));
            Assert.That(run.Gold, Is.EqualTo(30));
            Assert.That(run.CountOf("Slash"), Is.EqualTo(1));
            Assert.That(stock.IsSold(0), Is.True);
            Assert.That(stock.CanBuySkill(0, 999), Is.False);
        }

        [Test]
        public void TryBuySkill_InsufficientGold_AlreadySold_OrOutOfRange_ChangesNothing()
        {
            SkillData a = Skill("Slash");
            var stock = new ShopStock(new ShopData { skillPrice = 50, skillStock = 1 }, new[] { a }, () => 0f);
            var run = new RunProgression();
            run.AddGold(49);

            Assert.That(stock.TryBuySkill(0, run, out SkillData missing), Is.EqualTo(ShopBuyStatus.InsufficientGold));
            Assert.That(missing, Is.Null);
            Assert.That(run.Gold, Is.EqualTo(49));
            Assert.That(run.CountOf("Slash"), Is.EqualTo(0));
            Assert.That(stock.IsSold(0), Is.False);

            Assert.That(stock.TryBuySkill(-1, run, out _), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(stock.TryBuySkill(1, run, out _), Is.EqualTo(ShopBuyStatus.Unavailable));

            run.AddGold(100);
            Assert.That(stock.TryBuySkill(0, run, out _), Is.EqualTo(ShopBuyStatus.Ok));
            int afterBuy = run.Gold;
            Assert.That(stock.TryBuySkill(0, run, out SkillData again), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(again, Is.Null);
            Assert.That(run.Gold, Is.EqualTo(afterBuy));
        }

        [Test]
        public void TryBuyFood_Succeeds_DecrementsStock_ThenBecomesUnavailable()
        {
            var stock = new ShopStock(new ShopData { foodPrice = 30, foodHealRatio = 0.25f, foodStock = 1 },
                                      new SkillData[0], () => 0f);
            var run = new RunProgression();
            run.AddGold(20);

            Assert.That(stock.TryBuyFood(run, out float shortHeal), Is.EqualTo(ShopBuyStatus.InsufficientGold));
            Assert.That(shortHeal, Is.EqualTo(0f));
            Assert.That(stock.FoodLeft, Is.EqualTo(1));
            Assert.That(run.Gold, Is.EqualTo(20));

            run.AddGold(40);
            Assert.That(stock.CanBuyFood(run.Gold), Is.True);
            Assert.That(stock.TryBuyFood(run, out float heal), Is.EqualTo(ShopBuyStatus.Ok));
            Assert.That(heal, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(run.Gold, Is.EqualTo(30));
            Assert.That(stock.FoodLeft, Is.EqualTo(0));
            Assert.That(stock.CanBuyFood(run.Gold), Is.False);

            Assert.That(stock.TryBuyFood(run, out float soldOut), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(soldOut, Is.EqualTo(0f));
            Assert.That(run.Gold, Is.EqualTo(30));
        }

        [Test]
        public void TryRemoveSkill_ValidatesOwnershipGoldAndStock()
        {
            SkillData a = Skill("Slash");
            var stock = new ShopStock(new ShopData { removePrice = 70, removeStock = 1 }, new SkillData[0], () => 0f);
            var run = new RunProgression();
            run.AddGold(100);

            Assert.That(stock.TryRemoveSkill("Missing", run), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(stock.TryRemoveSkill(null, run), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(run.Gold, Is.EqualTo(100));

            run.AddSkill(a);
            var poor = new RunProgression();
            poor.AddSkill(a);
            poor.AddGold(69);
            Assert.That(stock.TryRemoveSkill("Slash", poor), Is.EqualTo(ShopBuyStatus.InsufficientGold));
            Assert.That(poor.CountOf("Slash"), Is.EqualTo(1));
            Assert.That(poor.Gold, Is.EqualTo(69));
            Assert.That(stock.RemoveLeft, Is.EqualTo(1));

            Assert.That(stock.TryRemoveSkill("Slash", run), Is.EqualTo(ShopBuyStatus.Ok));
            Assert.That(run.CountOf("Slash"), Is.EqualTo(0));
            Assert.That(run.Gold, Is.EqualTo(30));
            Assert.That(stock.RemoveLeft, Is.EqualTo(0));

            run.AddSkill(a);
            run.AddGold(100);
            Assert.That(stock.TryRemoveSkill("Slash", run), Is.EqualTo(ShopBuyStatus.Unavailable));
            Assert.That(run.CountOf("Slash"), Is.EqualTo(1));
        }
    }
}
