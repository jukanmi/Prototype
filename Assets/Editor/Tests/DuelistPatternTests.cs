using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 이벤트 싸움의 검객 — 회전 베기 · 돌진 베기 · 연속 베기(<see cref="EnemyPatternAction"/>)를 쓰고, 가드가 있어 경직을 무시한다.
    /// 예고(멈춤 · "!" · 바닥 원)를 보고 피할 수 있어야 하므로, 예고 뒤에 자리를 옮기면 안 된다.
    /// </summary>
    public class DuelistPatternTests
    {
        private const string DataPath = "Assets/Data/Enemy/Enemy_Duelist.asset";
        private const string MeleeDataPath = "Assets/Data/Enemy/Enemy_Melee.asset";

        private static EnemyData Load()
        {
            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);
            Assert.That(data, Is.Not.Null, $"{DataPath} 가 없다");
            Assert.That(data.prefab, Is.Not.Null, "검객 데이터에 프리팹이 없다");
            return data;
        }

        private static EnemyPattern Spin(EnemyData data)
        {
            var action = data.prefab.GetComponent<EnemyPatternAction>();
            Assert.That(action, Is.Not.Null, "검객에 패턴 실행기가 없다");
            return action.Patterns[0];
        }

        [Test]
        public void Spin_HasATelegraph_AndStaysPut()
        {
            EnemyPattern p = Spin(Load());

            Assert.That(p.telegraph, Is.GreaterThan(0f), "예고 없이 나간다");
            Assert.That(p.advanceSpeed, Is.EqualTo(0f), "휘두르며 움직인다 — 예고한 자리를 벗어난다");
            Assert.That(p.hitCount, Is.GreaterThan(0));
        }

        [Test]
        public void Spin_HitsAllAround_AndIsUsedWithinReach()
        {
            EnemyData data = Load();
            EnemyPattern p = Spin(data);

            Assert.That(p.hitbox, Is.Not.Null, "패턴 히트박스가 비었다 — 평타 상자(앞쪽)로 때린다");
            Assert.That(AttackRangePreview.TryReadDisk(p.hitbox, out _, out float radius), Is.True,
                        "둘레 판정(원반)이 아니다 — 바닥 예고도 원으로 안 그려진다");

            Assert.That(data.specialRange, Is.GreaterThan(0f), "쓸 거리가 0이라 브레인이 안 고른다");
            Assert.That(data.specialRange, Is.LessThanOrEqualTo(radius),
                        $"쓰는 거리 {data.specialRange} > 맞는 반지름 {radius} — 못 맞히는 자리에서 휘두른다");
        }

        /// <summary>브레인의 규칙과 실행기의 패턴이 짝이 맞아야 한다 — 어긋나면 그 패턴만 조용히 안 나온다.</summary>
        [Test]
        public void EveryPattern_IsPickedByTheBrain_AndWarnsFirst()
        {
            EnemyData data = Load();
            var brain = data.brain as BossBrainAsset;
            Assert.That(brain, Is.Not.Null, "패턴을 골라 쓰는 브레인이 아니다");
            Assert.That(brain.IsBoss, Is.False, "이벤트 칸의 검객은 보스가 아니다");

            EnemyPattern[] patterns = data.prefab.GetComponent<EnemyPatternAction>().Patterns;
            Assert.That(patterns.Length, Is.EqualTo(3));

            for (int i = 0; i < patterns.Length; i++)
            {
                int index = i;
                Assert.That(brain.patterns, Has.Some.Matches<BossBrainAsset.PatternRule>(r => r.index == index),
                            $"'{patterns[i].label}'을 고르는 규칙이 없다");
                Assert.That(patterns[i].telegraph, Is.GreaterThanOrEqualTo(0.4f), $"'{patterns[i].label}' 예고가 너무 짧다");
                Assert.That(patterns[i].hitbox, Is.Not.Null, $"'{patterns[i].label}' 히트박스가 비었다 — 바닥 예고가 안 그려진다");
            }
        }

        [Test]
        public void Duelist_HasAGuard_ThatCanBeBroken()
        {
            Combat combat = Load().prefab.GetComponent<Combat>();
            Assert.That(combat.HasGuard, Is.True, "가드가 없으면 슈퍼아머도 없다");
        }

        [Test]
        public void Duelist_DoesNotChangeTheMeleeEnemy()
        {
            // 평타병 프리팹에 회전 베기를 달면 모든 근접 적이 쓴다 — 검객은 따로 프리팹을 둔다.
            // 근접 자리 프리팹은 데이터로 찾는다(지금은 도적 고블린 — 제 강타 패턴은 따로 있다).
            var melee = AssetDatabase.LoadAssetAtPath<EnemyData>(MeleeDataPath);
            Assert.That(melee, Is.Not.Null, $"{MeleeDataPath} 가 없다");
            Assert.That(melee.prefab, Is.Not.Null, "근접 데이터에 프리팹이 없다");

            Assert.That(Load().prefab, Is.Not.SameAs(melee.prefab));
        }
    }
}
