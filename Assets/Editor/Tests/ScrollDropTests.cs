using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>전투 보상 스크롤 — 확률 · 뽑기 · 뒷줄 자리.</summary>
    public class ScrollDropTests
    {
        private ScrollData[] pool;

        [SetUp]
        public void SetUp()
        {
            pool = new ScrollData[3];
            for (int i = 0; i < pool.Length; i++) pool[i] = ScriptableObject.CreateInstance<ScrollData>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScrollData s in pool) Object.DestroyImmediate(s);
        }

        [TestCase(false, 0.29f, true)]
        [TestCase(false, 0.30f, false)]
        [TestCase(true, 0.69f, true)]
        [TestCase(true, 0.70f, false)]
        public void Chance_DependsOnElite(bool elite, float roll, bool drops)
        {
            var table = new ScrollDropTable { chance = 0.3f, eliteChance = 0.7f };
            Assert.That(ScrollDropRules.Roll(table, elite, pool, roll, 0f) != null, Is.EqualTo(drops));
        }

        [TestCase(0f, 0)]
        [TestCase(0.5f, 1)]
        [TestCase(0.999f, 2)]
        [TestCase(1f, 2)]   // Random.value는 1도 낸다
        public void Pick_IsEven_AndStaysInRange(float roll, int index)
        {
            var table = new ScrollDropTable { chance = 1f };
            Assert.That(ScrollDropRules.Roll(table, false, pool, 0f, roll), Is.SameAs(pool[index]));
        }

        [Test]
        public void EmptyPoolOrNoTable_DropsNothing()
        {
            Assert.That(ScrollDropRules.Roll(new ScrollDropTable { chance = 1f }, false, new ScrollData[0], 0f, 0f), Is.Null);
            Assert.That(ScrollDropRules.Roll(null, false, pool, 0f, 0f), Is.Null);
        }

        /// <summary>음식 셋 · 스크롤 · 유물이 한꺼번에 떨어져도 좁은 방 밖이나 출구선 너머에 안 놓인다.</summary>
        [TestCase(18f)]
        [TestCase(10f)]
        [TestCase(7f)]
        public void FiveInTheBackRow_StayInsideTheRoom(float width)
        {
            var room = new RoomRect(0f, width, -3f, 3f);
            float exit = StageOutcomeRules.ExitLine(room.MaxX);

            foreach (Vector3 p in ClearLootRules.FoodRow(ClearLootRules.Center(Vector3.zero, room, exit), room, exit, 5))
            {
                Assert.That(p.x, Is.GreaterThanOrEqualTo(room.MinX + ClearLootRules.WallClearance - 0.001f));
                Assert.That(p.x, Is.LessThanOrEqualTo(exit - ClearLootRules.ExitClearance + 0.001f));
            }
        }
    }
}
