using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>전투 노드 클리어 보상 결정 순수 규칙. 씬 없이 검증한다.</summary>
    public class ClearRewardTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private ScrollData Scroll(string label)
        {
            var s = ScriptableObject.CreateInstance<ScrollData>();
            s.scrollName = label;
            spawned.Add(s);
            return s;
        }

        private RelicData Relic(string label)
        {
            var r = ScriptableObject.CreateInstance<RelicData>();
            r.relicName = label;
            r.stackable = true;
            spawned.Add(r);
            return r;
        }

        [Test]
        public void Resolve_NullReward_ReturnsEmpty()
        {
            var run = new RunProgression();

            ClearRewardResult result = ClearReward.Resolve(null, MapNodeKind.Battle, run,
                                                           new ScrollData[0], _ => null, 5, () => 0f);

            Assert.That(result.IsEmpty, Is.True);
            Assert.That(result.Gold, Is.Zero);
            Assert.That(result.Relic, Is.Null);
            Assert.That(result.Scroll, Is.Null);
        }

        [Test]
        public void Resolve_MapsGoldChoicesEliteFoodAndScroll()
        {
            ScrollData s0 = Scroll("화염");
            ScrollData s1 = Scroll("빙결");
            var reward = new NodeReward
            {
                kind = MapNodeKind.Elite,
                gold = 45,
                skillChoices = 3,
                relic = false,
                scrollChance = 0.5f,
                food = new FoodDropTable
                {
                    guaranteed = 1,
                    bonuses = new[] { new FoodBonus { chance = 0.25f, extra = 2 } },
                    healRatio = 0.2f,
                },
            };

            // roll 순서: 음식(0.1 → +2 = 3개), 스크롤 확률(0.4 < 0.5 → 드랍), 스크롤 선택(0.75 → s1)
            var rolls = new Queue<float>(new[] { 0.1f, 0.4f, 0.75f });
            bool relicRolled = false;

            ClearRewardResult result = ClearReward.Resolve(
                reward, MapNodeKind.Elite, new RunProgression(),
                new[] { s0, s1 },
                _ => { relicRolled = true; return null; },
                5, () => rolls.Dequeue());

            Assert.That(result.Gold, Is.EqualTo(45));
            Assert.That(result.SkillChoices, Is.EqualTo(3));
            Assert.That(result.Elite, Is.True);
            Assert.That(result.FoodCount, Is.EqualTo(3));
            Assert.That(result.FoodHealRatio, Is.EqualTo(0.2f).Within(1e-4f));
            Assert.That(result.Scroll, Is.SameAs(s1));
            Assert.That(relicRolled, Is.False, "reward.relic이 거짓이면 유물을 굴리지 않는다");
            Assert.That(result.Relic, Is.Null);
        }

        [Test]
        public void Resolve_Relic_AutoTakesUnderLimit_AndDropsWhenFull()
        {
            RelicData existing = Relic("기존");
            RelicData rewardRelic = Relic("보상");
            var reward = new NodeReward { kind = MapNodeKind.Elite, relic = true, food = null };

            // 한도(2) 미만 → 자동 습득, 바닥 드랍 null
            var runWithSpace = new RunProgression();
            runWithSpace.AddRelic(existing, maxHeld: 2);
            ClearRewardResult autoTaken = ClearReward.Resolve(
                reward, MapNodeKind.Elite, runWithSpace, new ScrollData[0], _ => rewardRelic, 2, () => 0.99f);

            Assert.That(autoTaken.Relic, Is.SameAs(rewardRelic));
            Assert.That(autoTaken.RelicAutoTaken, Is.True);
            Assert.That(autoTaken.DroppedRelic, Is.Null);
            Assert.That(runWithSpace.Relics.Count, Is.EqualTo(2));
            Assert.That(runWithSpace.Relics[1], Is.SameAs(rewardRelic));

            // 한도(1) 도달 → 자동 습득 실패, 바닥에 놓여 교체 창 유도
            var fullRun = new RunProgression();
            fullRun.AddRelic(existing, maxHeld: 1);
            ClearRewardResult dropped = ClearReward.Resolve(
                reward, MapNodeKind.Elite, fullRun, new ScrollData[0], _ => rewardRelic, 1, () => 0.99f);

            Assert.That(dropped.Relic, Is.SameAs(rewardRelic));
            Assert.That(dropped.RelicAutoTaken, Is.False);
            Assert.That(dropped.DroppedRelic, Is.SameAs(rewardRelic));
            Assert.That(fullRun.Relics.Count, Is.EqualTo(1));
        }
    }
}
