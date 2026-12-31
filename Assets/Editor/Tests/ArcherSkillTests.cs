using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 새 기획의 궁수 파쇄 4종(관통 연사 · 균열 화살 · 속사 · 저격)과,
    /// 그 스킬들이 쓰는 취약 · 상태 우선 조준을 검증한다.
    /// </summary>
    public class ArcherSkillTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();

        [SetUp]
        public void SetUp() => BattleRegistry.Clear();

        [TearDown]
        public void TearDown()
        {
            BattleRegistry.Clear();
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            foreach (Object a in assets) if (a != null) Object.DestroyImmediate(a);
            spawned.Clear();
            assets.Clear();
        }

        // ── 에셋이 기획 표와 같은지 ──────────────────────

        [TestCase("관통연사", SkillPhase.Starter, 2f, 0.2f, 3, 2.5f)]
        [TestCase("균열화살", SkillPhase.Sustainer, 3f, 0.2f, 2, 4.5f)]
        [TestCase("속사", SkillPhase.Sustainer, 2f, 0.15f, 2, 4.5f)]
        [TestCase("저격", SkillPhase.Finisher, 6f, 0.45f, 1, 14f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown,
                                                float castTime, int hits, float damage)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Archer));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
        }

        [TestCase("관통연사", 7f, true)]
        [TestCase("균열화살", 8f, false)]
        [TestCase("속사", 8f, false)]
        public void ShotAssets_FlyTheirRange(string name, float range, bool pierces)
        {
            SkillData s = Load(name);

            Assert.That(s.IsRanged, Is.True, "투사체 참조가 끊겼다");
            Assert.That(s.projectileRange, Is.EqualTo(range).Within(0.001f));
            Assert.That(s.projectilePierce > 0, Is.EqualTo(pierces));
            Assert.That(s.RadiusFor(s.hitDataList[0]), Is.Zero, "폭발하면 옆 적까지 맞는다");
        }

        /// <summary>기본 한 대(보스 6)의 2.5배를 깎는다.</summary>
        [Test]
        public void PierceShot_BreaksGuardTwoAndAHalfTimesFaster()
        {
            foreach (HitData h in Load("관통연사").hitDataList)
                Assert.That(h.guardDamage, Is.EqualTo(15f).Within(0.001f));
        }

        /// <summary>기본 한 대(보스 6)의 1.5배를 깎는다.</summary>
        [Test]
        public void CrackArrow_BreaksGuardOneAndAHalfTimesFaster()
        {
            foreach (HitData h in Load("균열화살").hitDataList)
                Assert.That(h.guardDamage, Is.EqualTo(9f).Within(0.001f));
        }

        [Test]
        public void Snipe_HitsOnlyItsTarget()
            => Assert.That(Load("저격").effects, Has.Some.InstanceOf<TargetOnlyEffect>());

        [Test]
        public void Priorities_AreReadFromTheAsset()
        {
            Assert.That(Load("관통연사").targetPriorities, Is.EqualTo(new[] { TargetPriority.Guarded }));
            Assert.That(Load("균열화살").targetPriorities,
                        Is.EqualTo(new[] { TargetPriority.Groggy, TargetPriority.Guarded }));
            Assert.That(Load("속사").targetPriorities, Is.EqualTo(new[] { TargetPriority.GroggyOrVulnerable }));
            Assert.That(Load("저격").targetPriorities,
                        Is.EqualTo(new[] { TargetPriority.GroggyOrVulnerable, TargetPriority.Guarded }));
        }

        [Test]
        public void CrackArrow_EffectReferenceIsAlive()
            => Assert.That(Load("균열화살").effects, Has.Some.InstanceOf<GroggyVulnerabilityEffect>());

        // ── 취약 ─────────────────────────────────────────

        [Test]
        public void Vulnerability_LandsOnlyOnGroggyEnemies()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            enemy.SetGuard(10f, 4f);
            var effect = new GroggyVulnerabilityEffect();

            effect.OnHit(default, enemy);
            Assert.That(Vulnerability.IsOn(enemy), Is.False, "강인도가 남아 있으면 안 걸린다");

            BreakGuard(enemy);
            effect.OnHit(default, enemy);
            Assert.That(Vulnerability.IsOn(enemy), Is.True);
            Assert.That(enemy.IncomingDamageScale, Is.EqualTo(1.3f).Within(0.001f));
        }

        [Test]
        public void Vulnerability_DoesNotStack_AndEndsAfterFourSeconds()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            enemy.IncomingDamageScale = 0.5f;   // 다른 데서 건 배율은 남아야 한다

            Vulnerability.Apply(enemy, 1.3f, 4f);
            var v = enemy.GetComponent<Vulnerability>();
            v.Tick(3f);
            Vulnerability.Apply(enemy, 1.3f, 4f);

            Assert.That(enemy.IncomingDamageScale, Is.EqualTo(0.65f).Within(0.001f), "두 번 곱해졌다");
            Assert.That(v.Remaining, Is.EqualTo(4f).Within(0.001f), "다시 걸면 시간이 갱신된다");

            v.Tick(4.1f);
            Assert.That(Vulnerability.IsOn(enemy), Is.False);
            Assert.That(enemy.IncomingDamageScale, Is.EqualTo(0.5f).Within(0.001f));
        }

        // ── 우선 조준 ────────────────────────────────────

        /// <summary>가까운 잡몹이 있어도 상태가 맞는 적을 먼저 친다.</summary>
        [Test]
        public void Priority_BeatsDistance_AndFallsBackToTheNearest()
        {
            Combat near = NewEnemy(new Vector3(0f, 0f, 2f));
            Combat boss = NewEnemy(new Vector3(0f, 0f, 6f));
            float nearFull = near.Health.CurValue, bossFull = boss.Health.CurValue;

            SkillData skill = NewSnipe();
            Cast(skill);
            Assert.That(near.Health.CurValue, Is.LessThan(nearFull), "맞는 상태가 없으면 가장 가까운 적이다");
            Assert.That(boss.Health.CurValue, Is.EqualTo(bossFull));

            nearFull = near.Health.CurValue;
            Vulnerability.Apply(boss, 1.3f, 4f);
            Cast(skill);
            Assert.That(boss.Health.CurValue, Is.LessThan(bossFull));
            Assert.That(near.Health.CurValue, Is.EqualTo(nearFull));
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_AR{name}.asset");
            Assert.IsNotNull(s, $"SK_AR{name} 에셋이 없다");
            return s;
        }

        private static void BreakGuard(Combat enemy)
        {
            var hit = new HitData { damageData = new DamageData(1f), guardDamage = 100f, nextState = CombatState.LightHit };
            enemy.Hit(in hit, null);
            Assert.That(enemy.IsGuardBroken, Is.True);
        }

        /// <summary>대상 자리에 즉시 터지는 한 발.</summary>
        private SkillData NewSnipe()
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            assets.Add(data);
            data.skillName = "테스트저격";
            data.role = Role.Archer;
            data.castTime = 0f;
            data.recoveryTime = 10f;
            data.approachDistance = 100f;   // 시전 전 자동 이동 방지
            data.targetPriorities.Add(TargetPriority.GroggyOrVulnerable);
            data.hitDataList.Add(new HitData
            {
                damageData = new DamageData(1f),
                castRangeScale = new Vector3(1.5f, 1.5f, 1.5f),
                impactOffset = new Vector3(0f, 0.01f, 0f),
                nextState = CombatState.LightHit,
            });
            return data;
        }

        private void Cast(SkillData skill)
        {
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            spawned.Add(go);
            EditModeLifecycle.AwakeEntity(go.GetComponent<Entity>());
            go.GetComponent<Physics>().Teleport(Vector3.zero, 0f);

            skill.CreateState(new SkillContext
            {
                data = skill, caster = go.GetComponent<Entity>(), targetInfo = TargetInfo.None, damageScale = 1f,
            }).Enter();
        }

        private Combat NewEnemy(Vector3 pos)
        {
            var go = new GameObject("Enemy");
            spawned.Add(go);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            var enemy = EditModeLifecycle.AwakeEntity(go.AddComponent<Enemy>());
            BattleRegistry.RegisterEnemy(enemy);

            // 에디트모드에는 물리 스텝이 없다. 방금 세운 콜라이더를 훑기가 보려면 직접 맞춰 준다.
            UnityEngine.Physics.SyncTransforms();
            return enemy.Combat;
        }
    }
}
