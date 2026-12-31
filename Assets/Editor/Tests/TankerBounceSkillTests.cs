using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 탱커 바운드 4종(방패 올려치기 · 방패 파동 · 철퇴 진동 · 성채 투하)과,
    /// 그 스킬들이 쓰는 양쪽 넉백 · 벽 추가 피해 · 강제 바운드 · 대상 우선 순위를 검증한다.
    /// </summary>
    public class TankerBounceSkillTests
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

        [TestCase("방패올려치기", SkillPhase.Starter, 2.5f, 0.2f, 1, 5.5f, 0.35f)]
        [TestCase("방패파동", SkillPhase.Sustainer, 3f, 0.25f, 1, 7.5f, 0.3f)]
        [TestCase("철퇴진동", SkillPhase.Sustainer, 3.5f, 0.2f, 2, 4.5f, 0.25f)]
        [TestCase("성채투하", SkillPhase.Finisher, 6f, 0.35f, 1, 12f, 0.45f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown,
                                                float castTime, int hits, float damage, float stun)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Tanker));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
            {
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
                Assert.That(h.hitStunDuration, Is.EqualTo(stun).Within(0.001f));
            }
        }

        /// <summary>문서의 가로 · 세로 · 높이는 에셋에서 z · x · y다.</summary>
        [TestCase("방패올려치기", 3.5f, 2.6f, 1.4f, false)]
        [TestCase("방패파동", 4.5f, 3f, 1.4f, true)]
        [TestCase("철퇴진동", 4.2f, 3.2f, 1.4f, true)]
        [TestCase("성채투하", 4.5f, 3.5f, 1.5f, true)]
        public void Range_MatchesTheDesignTable(string name, float wide, float deep, float high, bool aroundTarget)
        {
            foreach (HitData h in Load(name).hitDataList)
            {
                Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(deep, high, wide)));
                Assert.That(h.HasTargetOrigin, Is.EqualTo(aroundTarget));
            }
        }

        [Test]
        public void MaceQuake_LiftsTwice_AndReachesDownedEnemies()
        {
            SkillData s = Load("철퇴진동");

            Assert.That(s.hitDataList[0].airborneHeight, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(s.hitDataList[1].airborneHeight, Is.EqualTo(1f).Within(0.001f));
            Assert.That(s.HitTime(1) - s.HitTime(0), Is.EqualTo(0.15f).Within(0.001f));
            foreach (HitData h in s.hitDataList) Assert.That(h.canOtg, Is.True);
        }

        /// <summary>SerializeReference는 클래스 이름이 어긋나면 조용히 null이 된다.</summary>
        [Test]
        public void EffectReferences_AreAlive()
        {
            Assert.That(Load("방패파동").effects, Has.Some.InstanceOf<SplitPushEffect>());
            Assert.That(Load("성채투하").effects, Has.Some.InstanceOf<ForcedBounceEffect>());
            Assert.That(Load("성채투하").effects, Has.Some.InstanceOf<ShieldEffect>());
        }

        [TestCase("방패올려치기", TargetPriority.Telegraphing)]
        [TestCase("방패파동", TargetPriority.Airborne)]
        [TestCase("철퇴진동", TargetPriority.DownedOrBounced, TargetPriority.Airborne)]
        [TestCase("성채투하", TargetPriority.AirborneCluster)]
        public void Priorities_MatchTheDesignTable(string name, params TargetPriority[] want)
            => Assert.That(Load(name).targetPriorities, Is.EqualTo(want));

        // ── 방패 파동 ────────────────────────────────────

        [Test]
        public void ShieldWave_PushesEachSideOutward_AndWaitsForTheWall()
        {
            Entity target = NewEnemy(new Vector3(3f, 0f, 0f));
            Entity left = NewEnemy(new Vector3(1.5f, 0f, 0.5f));
            Entity right = NewEnemy(new Vector3(4.5f, 0f, -0.5f));
            Entity far = NewEnemy(new Vector3(9f, 0f, 0f));

            Cast("방패파동", target);

            Assert.That(left.Physics.HorizontalVelocity.x, Is.LessThan(-1f));
            Assert.That(right.Physics.HorizontalVelocity.x, Is.GreaterThan(1f));
            Assert.That(target.Physics.HorizontalVelocity.x, Is.GreaterThan(1f), "한가운데는 시전자 반대쪽");
            Assert.That(left.Physics.HorizontalVelocity.z, Is.EqualTo(0f).Within(0.01f), "좌우로만 민다");
            Assert.That(left.GetComponent<Bounce>().IsWaiting, Is.True);
            Assert.That(far.Combat.CombatState, Is.EqualTo(CombatState.Neutral));
        }

        [Test]
        public void ShieldWave_WallHitAddsDamageOnce()
        {
            Entity target = NewEnemy(new Vector3(3f, 0f, 0f));
            float full = target.Combat.Health.CurValue;
            Cast("방패파동", target);
            Assert.That(full - target.Combat.Health.CurValue, Is.EqualTo(7.5f).Within(0.01f));

            var bounce = target.GetComponent<Bounce>();
            bounce.HitWall(Vector3.left);
            bounce.HitWall(Vector3.left);

            Assert.That(full - target.Combat.Health.CurValue, Is.EqualTo(12f).Within(0.01f), "75% + 45%");
            Assert.That(target.Combat.CombatState, Is.EqualTo(CombatState.AerialHit));
            Assert.That(target.Physics.HorizontalVelocity.x, Is.LessThan(0f), "안쪽으로 튄다");
        }

        // ── 성채 투하 ────────────────────────────────────

        [Test]
        public void Fortress_HurtsAirborneMore_AndBouncesThemOffTheFloor()
        {
            Entity aerial = NewEnemy(new Vector3(3f, 0f, 0f), 1f);
            Entity ground = NewEnemy(new Vector3(4f, 0f, 0f));
            float aerialFull = aerial.Combat.Health.CurValue, groundFull = ground.Combat.Health.CurValue;

            Cast("성채투하", aerial);

            Assert.That(aerialFull - aerial.Combat.Health.CurValue, Is.EqualTo(19f).Within(0.01f), "120% + 70%");
            Assert.That(groundFull - ground.Combat.Health.CurValue, Is.EqualTo(12f).Within(0.01f));
            Assert.That(ground.Physics.PhysicsState, Is.EqualTo(PhysicsState.Aerial), "선 적은 바로 튀어 오른다");

            var bounce = aerial.GetComponent<Bounce>();
            Assert.That(bounce.IsWaiting, Is.True);
            bounce.HitFloor();
            Assert.That(aerialFull - aerial.Combat.Health.CurValue, Is.EqualTo(19f).Within(0.01f), "바닥에서 또 아프지 않다");
            Assert.That(bounce.IsWaiting, Is.False);
        }

        [Test]
        public void Cluster_PicksTheMostCrowdedAirborneEnemy()
        {
            NewEnemy(new Vector3(1f, 0f, 0f), 1f);                    // 가깝지만 혼자
            Entity a = NewEnemy(new Vector3(8f, 0f, 0f), 1f);
            Entity b = NewEnemy(new Vector3(9f, 0f, 0f), 1f);
            NewEnemy(new Vector3(2f, 0f, 0f));                        // 서 있는 적은 안 센다
            float full = a.Combat.Health.CurValue;

            Cast("성채투하", null);

            Assert.That(a.Combat.Health.CurValue, Is.LessThan(full));
            Assert.That(b.Combat.Health.CurValue, Is.LessThan(full));
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_TK{name}.asset");
            Assert.IsNotNull(s, $"SK_TK{name} 에셋이 없다");
            return s;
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
