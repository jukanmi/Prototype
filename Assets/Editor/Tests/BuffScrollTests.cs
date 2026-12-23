using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>버프 스크롤 — 얻는 즉시 사용 · 노드 수만큼 유지 · 유물과 합산.</summary>
    public class BuffScrollTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        [Test]
        public void EventReward_IsUsedImmediately()
        {
            var run = new RunProgression();
            int told = 0;
            run.OnBuffsChanged += () => told++;
            var choice = new RunEventChoice { buffScroll = Scroll(2, 0.2f) };

            RunEventRules.Apply(in choice, run, null, null, null, out _);

            Assert.That(run.Buffs.Count, Is.EqualTo(1));
            Assert.That(told, Is.EqualTo(1), "몸이 다시 계산하라는 알림");
            Assert.That(Attack(run), Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(RunEventRules.Summary(in choice), Is.EqualTo("힘의 스크롤 사용 — 다음 2칸"));
        }

        /// <summary>얻은 칸은 안 센다 — 전투를 깨고 얻은 1칸짜리가 나가는 순간 사라지면 쓸 수가 없다.</summary>
        [TestCase(1)]
        [TestCase(3)]
        public void Lasts_ForTheNextNodes_NotCountingThisOne(int nodes)
        {
            var run = new RunProgression();
            run.UseBuffScroll(Scroll(nodes, 0.2f));

            run.PassNode();   // 얻은 칸
            for (int i = 0; i < nodes; i++)
            {
                Assert.That(run.Buffs.Count, Is.EqualTo(1), $"다음 {i + 1}번째 칸 안");
                run.PassNode();
            }

            Assert.That(run.Buffs, Is.Empty);
        }

        [Test]
        public void AddsUp_WithOtherScrollsAndRelics()
        {
            var run = new RunProgression();
            var relic = ScriptableObject.CreateInstance<RelicData>();
            spawned.Add(relic);
            relic.bonuses.Add(new RelicBonus { stat = RelicStat.AttackPower, percent = 0.1f });
            run.AddRelic(relic);

            BuffScrollData scroll = Scroll(1, 0.2f);
            run.UseBuffScroll(scroll);
            run.UseBuffScroll(scroll);

            Assert.That(Attack(run), Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void NewRun_ClearsBuffs_AndNullIsIgnored()
        {
            var run = new RunProgression();
            Assert.That(run.UseBuffScroll(null), Is.False);

            run.UseBuffScroll(Scroll(3, 0.2f));
            run.Reset();

            Assert.That(run.Buffs, Is.Empty);
        }

        // ── 혼돈의 연금술 항아리 ────────────────────────

        [Test]
        public void ChaosJar_UsesTwoDifferentScrolls_EachBattle()
        {
            var run = new RunProgression();
            run.AddRelic(Jar());
            var pool = new[] { Scroll(3, 0.1f), Scroll(3, 0.2f), Scroll(3, 0.4f) };

            List<BuffScrollData> used = run.BeginBattle(pool, () => 0f);

            Assert.That(used, Is.EqualTo(new[] { pool[0], pool[1] }), "두 개가 서로 다르다");
            Assert.That(Attack(run), Is.EqualTo(0.3f).Within(0.0001f));

            run.PassNode();
            Assert.That(run.Buffs, Is.Empty, "스크롤에 3칸이라 적혀 있어도 그 전투에서 끝난다");
        }

        /// <summary>같은 칸을 재시작하면 칸이 안 끝난 채로 전투가 다시 시작된다.</summary>
        [Test]
        public void ChaosJar_DoesNotPileUp_OnRestart_AndKeepsFoundScrolls()
        {
            var run = new RunProgression();
            run.AddRelic(Jar());
            run.UseBuffScroll(Scroll(2, 0.5f));
            var pool = new[] { Scroll(1, 0.1f), Scroll(1, 0.1f) };

            run.BeginBattle(pool, () => 0f);
            run.BeginBattle(pool, () => 0f);

            Assert.That(run.Buffs.Count, Is.EqualTo(3), "주운 것 1 + 항아리 2");
            Assert.That(Attack(run), Is.EqualTo(0.7f).Within(0.0001f));
        }

        [Test]
        public void BeginBattle_WithoutTheRelic_OrWithoutScrolls_DoesNothing()
        {
            var run = new RunProgression();
            Assert.That(run.BeginBattle(new[] { Scroll(1, 0.1f) }, () => 0f), Is.Empty);

            run.AddRelic(Jar());
            Assert.That(run.BeginBattle(new BuffScrollData[0], () => 0f), Is.Empty);
            Assert.That(run.Buffs, Is.Empty);
        }

        private static RelicData Jar()
        {
            var jar = AssetDatabase.LoadAssetAtPath<RelicData>("Assets/Data/Relics/Relic_ChaosJar.asset");
            Assert.That(jar, Is.Not.Null);
            Assert.That(jar.battleStartScrolls, Is.EqualTo(2));
            return jar;
        }

        [Test]
        public void EveryScrollAsset_IsFilled()
        {
            Assert.That(Resources.Load<BuffScrollCatalog>(BuffScrollCatalog.ResourcePath), Is.Not.Null);

            foreach (string path in AssetDatabase.FindAssets("t:BuffScrollData").Select(AssetDatabase.GUIDToAssetPath))
            {
                var scroll = AssetDatabase.LoadAssetAtPath<BuffScrollData>(path);
                Assert.That(scroll.scrollName, Is.Not.Empty, $"{path}: 이름이 없다");
                Assert.That(scroll.bonuses, Is.Not.Empty, $"{path}: 효과가 없다");
                Assert.That(scroll.nodes, Is.GreaterThan(0), $"{path}: 노드 수가 없다");
                Assert.That(BuffScrollCatalog.All().Contains(scroll), Is.True, $"{path}: BuffScrollCatalog에 안 넣어 무작위로 안 나온다");
            }
        }

        private static float Attack(RunProgression run)
            => RelicRules.TotalPercent(run.Relics, run.Buffs, RelicStat.AttackPower);

        private BuffScrollData Scroll(int nodes, float attack)
        {
            var s = ScriptableObject.CreateInstance<BuffScrollData>();
            spawned.Add(s);
            s.scrollName = "힘의 스크롤";
            s.nodes = nodes;
            s.bonuses.Add(new RelicBonus { stat = RelicStat.AttackPower, percent = attack });
            return s;
        }
    }
}
