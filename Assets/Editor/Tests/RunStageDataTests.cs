using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype.Tests
{
    /// <summary>스테이지 에셋 — 노드 종류별 클리어 보상과 상점.</summary>
    public class RunStageDataTests
    {
        private const string Stage1Path = "Assets/Data/Map/RunStage_1.asset";

        internal static RunStageData Stage1 => AssetDatabase.LoadAssetAtPath<RunStageData>(Stage1Path);

        /// <summary>프로젝트의 스테이지 전부. 새 스테이지 에셋도 저절로 검사된다.</summary>
        private static IEnumerable<string> AllStages
            => AssetDatabase.FindAssets("t:RunStageData").Select(AssetDatabase.GUIDToAssetPath);

        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
        }

        // ── 보상 계산 ───────────────────────────────────

        [Test]
        public void GoldAt_GrowsPerFloor()
        {
            var reward = new NodeReward { gold = 40, goldPerFloor = 10 };

            Assert.That(reward.GoldAt(1), Is.EqualTo(40));
            Assert.That(reward.GoldAt(2), Is.EqualTo(50));
            Assert.That(reward.GoldAt(5), Is.EqualTo(80));
        }

        [Test]
        public void GoldAt_BelowOne_IsFloorOne()
        {
            var reward = new NodeReward { gold = 40, goldPerFloor = 10 };

            Assert.That(reward.GoldAt(0), Is.EqualTo(40));
            Assert.That(reward.GoldAt(-3), Is.EqualTo(40));
        }

        [Test]
        public void GoldAt_ZeroPerFloor_IsTheSameOnEveryFloor()
        {
            var reward = new NodeReward { gold = 40 };
            for (int floor = 1; floor <= 8; floor++) Assert.That(reward.GoldAt(floor), Is.EqualTo(40), $"{floor}층");
        }

        [Test]
        public void RewardOf_PicksTheRowOfThatKind_AndNoRowMeansNull()
        {
            var stage = ScriptableObject.CreateInstance<RunStageData>();
            stage.rewards = new[]
            {
                new NodeReward { kind = MapNodeKind.Battle, gold = 1 },
                new NodeReward { kind = MapNodeKind.Elite, gold = 2 },
            };

            Assert.That(stage.RewardOf(MapNodeKind.Elite).gold, Is.EqualTo(2));
            Assert.That(stage.RewardOf(MapNodeKind.Boss), Is.Null);
            UnityEngine.Object.DestroyImmediate(stage);
        }

        // ── 만들어 둔 스테이지 ──────────────────────────

        /// <summary>지도에 나오는 전투 노드의 보상 줄을 빠뜨리면 깨도 아무것도 안 떨어진다.</summary>
        [TestCaseSource(nameof(AllStages))]
        public void EveryStage_HasAMap_AndOneRewardRowPerBattleKindOnIt(string path)
        {
            var stage = AssetDatabase.LoadAssetAtPath<RunStageData>(path);

            Assert.That(stage.map, Is.Not.Null, "지도가 비어 있다.");
            Assert.That(stage.map.Issues(), Is.Empty);
            Assert.That(stage.rewards.Select(r => r.kind), Is.Unique, "같은 종류가 두 줄이면 아래 줄은 안 쓰인다.");

            IEnumerable<MapNodeKind> fights = stage.map.floors.SelectMany(f => f.candidates).Select(c => c.kind)
                .Where(k => k == MapNodeKind.Battle || k == MapNodeKind.Elite);
            foreach (MapNodeKind kind in fights.Distinct())
                Assert.That(stage.RewardOf(kind), Is.Not.Null, $"보상표에 {kind} 노드가 없다.");
        }

        /// <summary>1층 보상만으로는 스킬 하나를 못 산다 — <see cref="GoldRules"/> 주석이 약속한 값이다.</summary>
        [Test]
        public void Stage1_FirstClear_CannotBuyASkill()
        {
            Assert.That(Stage1.RewardOf(MapNodeKind.Battle).GoldAt(1), Is.LessThan(Stage1.shop.skillPrice));
        }

        /// <summary>정예의 대가가 의미가 있는가 — 같은 층 일반 전투보다 스킬 반 개 값 이상을 더 줘야 고를 만하다.</summary>
        [Test]
        public void Stage1_EliteBonus_IsWorthAtLeastHalfASkill()
        {
            for (int floor = 2; floor <= 4; floor++)
            {
                int bonus = Stage1.RewardOf(MapNodeKind.Elite).GoldAt(floor) - Stage1.RewardOf(MapNodeKind.Battle).GoldAt(floor);
                Assert.That(bonus, Is.GreaterThanOrEqualTo(Stage1.shop.skillPrice / 2), $"{floor}층");
            }
        }

        // ── 상점 ────────────────────────────────────────

        [Test]
        public void Shop_ShowsTheNumbersInTheAsset()
        {
            Shop(new ShopData { foodPrice = 70, foodHealRatio = 0.4f, foodStock = 6, removePrice = 90, removeStock = 2 });

            // 할인은 이 컴퓨터의 저장 파일에 달려 있어 규칙에게 묻는다.
            Assert.That(TextOf("Btn_Food"), Does.Contain($"{GoldRules.PriceNow(70)} 골드").And.Contain($"{0.4f:0%}").And.Contain("×6"));
            Assert.That(TextOf("Btn_Remove"), Does.Contain($"{GoldRules.PriceNow(90)} 골드"));
        }

        [Test]
        public void Shop_WithNoStock_HasNoFoodOrRemoval()
        {
            Shop(new ShopData { foodStock = 0, removeStock = 0 });

            Assert.That(TextOf("Btn_Food"), Is.Null);
            Assert.That(TextOf("Btn_Remove"), Is.Null);
        }

        private void Shop(ShopData shop)
        {
            root = new GameObject("Root", typeof(RectTransform));
            new ShopWindow(root.transform, Array.Empty<PartyMemberData>(), shop, () => { });
        }

        private string TextOf(string button)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
                if (b.name == button) return b.GetComponentInChildren<Text>(true).text;
            return null;
        }
    }
}
