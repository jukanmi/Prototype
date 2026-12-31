using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 전사 파쇄 4종(어깨 들이받기 · 갑옷 부수기 · 분쇄 회전 · 파쇄 일격)과,
    /// 그 스킬들이 쓰는 그로기 확정 치명타 · 경직 보정 · 충격파를 검증한다.
    /// </summary>
    public class WarriorBreakSkillTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => BattleRegistry.Clear();

        [TearDown]
        public void TearDown()
        {
            BattleRegistry.Clear();
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // ── 에셋이 기획 표와 같은지 ──────────────────────

        /// <summary>강인도 피해는 보스 기본 한 대(6)의 배수다. 파쇄 일격은 배수가 없어 비워 둔다.</summary>
        [TestCase("어깨들이받기", SkillPhase.Starter, 2.5f, 0.2f, 1, 5f, 0.5f, 15f, 1.2f)]
        [TestCase("갑옷부수기", SkillPhase.Sustainer, 3f, 0.2f, 2, 4.5f, 0.3f, 10.8f, 0f)]
        [TestCase("분쇄회전", SkillPhase.Sustainer, 3.5f, 0.2f, 3, 3f, 0.25f, 9f, 0f)]
        [TestCase("파쇄일격", SkillPhase.Finisher, 6f, 0.35f, 1, 11.5f, 0.6f, 0f, 1.5f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown, float castTime,
                                                int hits, float damage, float stun, float guard, float push)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Warrior));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
            {
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
                Assert.That(h.hitStunDuration, Is.EqualTo(stun).Within(0.001f));
                Assert.That(h.guardDamage, Is.EqualTo(guard).Within(0.001f));
                Assert.That(h.pushDistance, Is.EqualTo(push).Within(0.001f));
            }
        }

        /// <summary>문서의 가로 · 세로 · 높이는 에셋에서 z · x · y다.</summary>
        [TestCase("어깨들이받기", 3.2f, 2.2f, 1.3f, false)]
        [TestCase("갑옷부수기", 3f, 2.2f, 1.4f, false)]
        [TestCase("분쇄회전", 4f, 3.2f, 1.5f, true)]
        [TestCase("파쇄일격", 4.5f, 3.5f, 1.8f, true)]
        public void Range_MatchesTheDesignTable(string name, float wide, float deep, float high, bool aroundTarget)
        {
            foreach (HitData h in Load(name).hitDataList)
            {
                Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(deep, high, wide)));
                Assert.That(h.HasTargetOrigin, Is.EqualTo(aroundTarget));
            }
        }

        [TestCase("갑옷부수기", 0.12f)]
        [TestCase("분쇄회전", 0.1f)]
        public void Interval_MatchesTheDesignTable(string name, float interval)
        {
            SkillData s = Load(name);
            Assert.That(s.HitTime(1) - s.HitTime(0), Is.EqualTo(interval).Within(0.001f));
        }

        [TestCase("어깨들이받기", TargetPriority.Guarded)]
        [TestCase("갑옷부수기", TargetPriority.Guarded, TargetPriority.Groggy)]
        [TestCase("분쇄회전", TargetPriority.Guarded)]
        [TestCase("파쇄일격", TargetPriority.Groggy, TargetPriority.Guarded)]
        public void Priorities_MatchTheDesignTable(string name, params TargetPriority[] want)
            => Assert.That(Load(name).targetPriorities, Is.EqualTo(want));

        /// <summary>SerializeReference는 클래스 이름이 어긋나면 조용히 null이 된다.</summary>
        [Test]
        public void EffectReferences_AreAlive()
        {
            Assert.That(Load("갑옷부수기").effects, Has.Some.InstanceOf<GroggyVulnerabilityEffect>());
            Assert.That(Load("분쇄회전").effects, Has.Some.InstanceOf<GroggyCritEffect>());
            Assert.That(Load("파쇄일격").effects, Has.Some.InstanceOf<GroggyShockwaveEffect>());
        }

        // ── 분쇄 회전 ────────────────────────────────────

        [Test]
        public void Spin_CritsOnlyGroggyEnemies()
        {
            Entity groggy = NewEnemy(new Vector3(3f, 0f, 0f));
            Entity guarded = NewEnemy(new Vector3(3.5f, 0f, 0.5f));
            Entity plain = NewEnemy(new Vector3(2.5f, 0f, 0.5f));
            Break(groggy);
            guarded.Combat.SetGuard(1000f, 4f);
            float a = groggy.Combat.Health.CurValue, b = guarded.Combat.Health.CurValue, c = plain.Combat.Health.CurValue;

            Cast("분쇄회전", groggy);

            Assert.That(a - groggy.Combat.Health.CurValue, Is.EqualTo(4.5f).Within(0.01f));
            Assert.That(b - guarded.Combat.Health.CurValue, Is.EqualTo(3f).Within(0.01f));
            Assert.That(c - plain.Combat.Health.CurValue, Is.EqualTo(3f).Within(0.01f));
            Assert.That(guarded.Combat.Guard.CurValue, Is.EqualTo(991f).Within(0.01f));
        }

        [Test]
        public void Spin_StunsEnemiesWithoutGuardLonger()
        {
            Entity plain = NewEnemy(new Vector3(3f, 0f, 0f));
            float stun = 0f;
            plain.Combat.OnHitTaken += (hit, _) => stun = hit.hitStunDuration;

            Cast("분쇄회전", plain);

            Assert.That(stun, Is.EqualTo(0.35f).Within(0.001f));
        }

        // ── 파쇄 일격 ────────────────────────────────────

        [Test]
        public void Smash_WithoutGroggy_HasNoShockwave()
        {
            Entity plain = NewEnemy(new Vector3(3f, 0f, 0f));
            float full = plain.Combat.Health.CurValue;
            Cast("파쇄일격", plain);
            Assert.That(full - plain.Combat.Health.CurValue, Is.EqualTo(11.5f).Within(0.01f));
        }

        /// <summary>그로기 둘의 충격파가 겹쳐도 한 번만 맞는다. 원래 범위 밖의 적도 충격파에는 닿는다.</summary>
        [Test]
        public void Smash_ShockwavesReachEveryoneNearby_Once()
        {
            Entity groggy = NewEnemy(new Vector3(3f, 0f, 0f));
            Entity groggyToo = NewEnemy(new Vector3(4.5f, 0f, 0f));
            Entity outside = NewEnemy(new Vector3(6f, 0f, 0f));
            Break(groggy);
            Break(groggyToo);
            outside.Combat.SetGuard(1000f, 4f);
            float a = groggy.Combat.Health.CurValue, b = groggyToo.Combat.Health.CurValue, c = outside.Combat.Health.CurValue;

            Cast("파쇄일격", groggy);

            Assert.That(a - groggy.Combat.Health.CurValue, Is.EqualTo(19.5f).Within(0.01f), "115% + 80%");
            Assert.That(b - groggyToo.Combat.Health.CurValue, Is.EqualTo(19.5f).Within(0.01f));
            Assert.That(c - outside.Combat.Health.CurValue, Is.EqualTo(8f).Within(0.01f));
            Assert.That(outside.Combat.Guard.CurValue, Is.LessThan(1000f), "주변 적의 강인도도 깎는다");
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_WR{name}.asset");
            Assert.IsNotNull(s, $"SK_WR{name} 에셋이 없다");
            return s;
        }

        /// <summary>강인도를 주고 바로 깨뜨린다.</summary>
        private static void Break(Entity enemy)
        {
            enemy.Combat.SetGuard(10f, 60f);
            var hit = new HitData { guardDamage = 100f, nextState = CombatState.LightHit };
            enemy.Combat.Hit(in hit, null);
            Assert.That(enemy.Combat.IsGuardBroken, Is.True);
        }

        private void Cast(string name, Entity target)
        {
            SkillData skill = Load(name);
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            spawned.Add(go);
            EditModeLifecycle.AwakeEntity(go.GetComponent<Entity>());
            var caster = go.GetComponent<Entity>();
            caster.Physics.Teleport(Vector3.zero, 0f);

            IState state = skill.CreateState(new SkillContext
            {
                data = skill, caster = caster, target = target, targetInfo = TargetInfo.None, damageScale = 1f,
            });
            state.Enter();
            state.Tick(skill.HitTime(0) + 0.01f);
        }

        private Entity NewEnemy(Vector3 pos, float height = 0f)
        {
            var go = new GameObject("Enemy");
            spawned.Add(go);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            var enemy = EditModeLifecycle.AwakeEntity(go.AddComponent<Enemy>());
            enemy.Physics.Teleport(pos, height);
            BattleRegistry.RegisterEnemy(enemy);
            UnityEngine.Physics.SyncTransforms();
            return enemy;
        }
    }
}
