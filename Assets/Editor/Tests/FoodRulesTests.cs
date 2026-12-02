using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 전투 클리어 음식 — 개수 뽑기(확정 1 · 25% 1개 더 · 10% 2개 더)와 놓이는 자리.
    /// </summary>
    public class FoodRulesTests
    {
        private static readonly RoomRect Room = RoomRect.Default;   // x[-9..9] z[-3..3]
        private static float ExitLine => StageOutcomeRules.ExitLine(Room.MaxX);

        [TestCase(0.00f, 2)]    // 첫 줄(25%) 안
        [TestCase(0.249f, 2)]
        [TestCase(0.25f, 3)]    // 둘째 줄(10%)은 25~35%
        [TestCase(0.349f, 3)]
        [TestCase(0.351f, 1)]   // 나머지 65%는 확정분만
        [TestCase(0.999f, 1)]
        public void DefaultTable_RollPicksOneTier(float roll, int expected)
        {
            Assert.That(FoodRules.DropCount(new FoodDropTable(), roll), Is.EqualTo(expected));
        }

        [Test]
        public void DefaultTable_Distribution_Is65_25_10()
        {
            var table = new FoodDropTable();
            int[] hits = new int[4];
            const int Steps = 1000;

            for (int i = 0; i < Steps; i++)
                hits[FoodRules.DropCount(table, (i + 0.5f) / Steps)]++;

            Assert.That(hits[1], Is.EqualTo(650));
            Assert.That(hits[2], Is.EqualTo(250));
            Assert.That(hits[3], Is.EqualTo(100));
        }

        [Test]
        public void NullTable_DropsNothing()
        {
            Assert.That(FoodRules.DropCount(null, 0f), Is.EqualTo(0));
        }

        [Test]
        public void ChancesOverOne_LastTierNeverReached_AndNegativeIgnored()
        {
            var table = new FoodDropTable
            {
                guaranteed = 1,
                bonuses = new[]
                {
                    new FoodBonus { chance = -0.5f, extra = 9 },
                    new FoodBonus { chance = 1f, extra = 1 },
                    new FoodBonus { chance = 0.5f, extra = 5 },
                },
            };

            Assert.That(FoodRules.DropCount(table, 0f), Is.EqualTo(2));
            Assert.That(FoodRules.DropCount(table, 0.999f), Is.EqualTo(2));
        }

        [Test]
        public void NoBonuses_OnlyGuaranteed()
        {
            var table = new FoodDropTable { guaranteed = 2, bonuses = null };
            Assert.That(FoodRules.DropCount(table, 0f), Is.EqualTo(2));
        }

        [Test]
        public void FoodRow_InsideRoom_AndClearOfExit_AndApartFromEachOther()
        {
            Vector3 c = ClearLootRules.Center(new Vector3(ExitLine, 0f, Room.MaxZ), Room, ExitLine);
            Vector3[] row = ClearLootRules.FoodRow(c, Room, ExitLine, 3);

            Assert.That(row.Length, Is.EqualTo(3));
            foreach (Vector3 p in row)
            {
                Assert.That(p.x, Is.LessThanOrEqualTo(ExitLine - ClearLootRules.ExitClearance + 0.001f));
                Assert.That(p.z, Is.InRange(Room.MinZ, Room.MaxZ));
            }

            Assert.That(row[1].x - row[0].x, Is.GreaterThan(ClearLootRules.FoodRadius * 2f), "둘이 한 번에 잡힌다.");
        }

        [Test]
        public void FoodRow_SitsBehindTheCenter_SoItMissesTheSkillRowInFront()
        {
            Vector3 c = ClearLootRules.Center(Vector3.zero, Room, ExitLine);

            Assert.That(ClearLootRules.FoodRow(c, Room, ExitLine, 1)[0].z, Is.GreaterThan(c.z));
            Assert.That(ClearLootRules.FoodRow(c, Room, ExitLine, 0), Is.Empty);
        }
    }
}
