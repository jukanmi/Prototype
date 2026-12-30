using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// HitData.stepDistance에 따른 시전자 이동(전방 돌진/파고들기 및 후방 백스탭)과,
    /// 공격력 강화가 스킬 피해에 실리는지 검증.
    /// </summary>
    public class SkillStepTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            for (int i = 0; i < assets.Count; i++)
                if (assets[i] != null) Object.DestroyImmediate(assets[i]);

            spawned.Clear();
            assets.Clear();
        }

        [Test]
        public void ForwardStep_MovesCasterForward()
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            SkillData skill = CreateSkill(stepDistance: 3f, fixedOrigin: false);

            ExecuteSkillFirstHit(skill, caster);

            Assert.That(caster.Physics.GroundPosition.z, Is.EqualTo(3f).Within(0.01f),
                        "양수 stepDistance는 전방으로 이동해야 한다");
            Assert.That(caster.Physics.Facing, Is.EqualTo(Vector3.forward),
                        "전방 이동 시 정면을 바라봐야 한다");
        }

        [Test]
        public void BackwardStep_MovesCasterBackward_KeepsFacing()
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            SkillData skill = CreateSkill(stepDistance: -2.5f, fixedOrigin: false);

            ExecuteSkillFirstHit(skill, caster);

            Assert.That(caster.Physics.GroundPosition.z, Is.EqualTo(-2.5f).Within(0.01f),
                        "음수 stepDistance는 후방(백스탭)으로 이동해야 한다");
            Assert.That(caster.Physics.Facing, Is.EqualTo(Vector3.forward),
                        "백스탭 시 시선(Facing)은 뒤로 돌지 않고 전방을 유지해야 한다");
        }

        [Test]
        public void LegacyFixedOrigin_MovesCasterByHitboxDepth()
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            // stepDistance가 0이지만 fixedOrigin이 켜져 있고 z배수가 2이면 2유닛 이동
            SkillData skill = CreateSkill(stepDistance: 0f, fixedOrigin: true, castRangeScaleZ: 2f);

            ExecuteSkillFirstHit(skill, caster);

            Assert.That(caster.Physics.GroundPosition.z, Is.EqualTo(2f).Within(0.01f),
                        "stepDistance가 0이어도 레거시 fixedOrigin 스킬은 판정 깊이만큼 파고들어야 한다");
        }

        [Test]
        public void ZeroStep_StaysInPlace()
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            SkillData skill = CreateSkill(stepDistance: 0f, fixedOrigin: false);

            ExecuteSkillFirstHit(skill, caster);

            Assert.That(caster.Physics.GroundPosition.z, Is.EqualTo(0f).Within(0.01f),
                        "stepDistance가 0이면 이동하지 않아야 한다");
        }

        /// <summary>먼저 물러나고 때리면 판정이 뒤에서 열려 앞의 적이 안 맞는다 — 고친 버그다(스탭샷).</summary>
        [Test]
        public void BackwardStep_HitsFromWhereItStood()
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            Combat front = CreateEnemy(new Vector3(0f, 0f, 3f));
            Combat behind = CreateEnemy(new Vector3(0f, 0f, -1.5f));
            float full = front.Health.CurValue;

            ExecuteSkillFirstHit(CreateSkill(stepDistance: -3f, fixedOrigin: false, castRangeScaleZ: 4f), caster);

            Assert.That(front.Health.CurValue, Is.LessThan(full), "앞의 적이 안 맞았다");
            Assert.That(behind.Health.CurValue, Is.EqualTo(full), "물러나면서 뒤의 적을 긁었다");
        }

        [Test]
        public void StepShot_ReachesFromItsApproachDistance()
        {
            SkillData s = LoadSkill("SK_AR스탭샷");

            Assert.That(s.hitDataList[0].castRangeScale.z, Is.GreaterThan(s.ApproachDistance),
                        "다가가서 멈춘 자리에서 화살이 안 닿는다");
        }

        [Test]
        public void ChainArrow_PushesOnlyOnTheLastHit()
        {
            SkillData s = LoadSkill("SK_AR연환파쇄궁");
            int last = s.hitDataList.Count - 1;

            for (int i = 0; i < last; i++)
                Assert.That(s.hitDataList[i].pushDistance, Is.Zero, $"{i + 1}타가 밀어내면 뒤 타가 안 닿는다");
            Assert.That(s.hitDataList[last].pushDistance, Is.GreaterThan(0f));
        }

        // ── 공격력 강화 → 실제 피해 ──────────────────────

        /// <summary>스킬 피해 10이 유물 비율과 카드 배율을 곱한 만큼 적의 체력을 깎는다.</summary>
        [TestCase(0f, 1f, 10f)]
        [TestCase(0.4f, 1f, 14f)]
        [TestCase(0.4f, 2f, 28f)]
        public void AttackRelic_RaisesDamageOfSkillHit(float relic, float card, float expected)
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            Combat enemy = CreateEnemy(new Vector3(0f, 0f, 3f));
            float full = enemy.Health.CurValue;
            GiveAttackRelic(caster, relic);

            // 물러나며 때리는 타는 몸에 붙은 히트박스 없이 그 자리에서 판정한다 — 에디트모드에서 바로 맞는다.
            ExecuteSkillFirstHit(CreateSkill(stepDistance: -3f, fixedOrigin: false, castRangeScaleZ: 4f), caster, card);

            Assert.That(full - enemy.Health.CurValue, Is.EqualTo(expected).Within(0.01f));
        }

        /// <summary>설치형은 피해를 따로 낸다(<see cref="Installation"/>). 여기만 배율이 빠질 수 있다.</summary>
        [TestCase(0f, 1f, 10f)]
        [TestCase(0.4f, 1f, 14f)]
        [TestCase(0.4f, 2f, 28f)]
        public void AttackRelic_RaisesDamageOfInstallation(float relic, float card, float expected)
        {
            Entity caster = CreateDummy(Vector3.zero, Vector3.forward);
            Combat enemy = CreateEnemy(new Vector3(0f, 0f, 3f));
            float full = enemy.Health.CurValue;
            GiveAttackRelic(caster, relic);

            SkillData skill = CreateSkill(stepDistance: 0f, fixedOrigin: false);
            skill.install = true;
            skill.radius = 4f;
            HitData hit = skill.hitDataList[0];
            hit.castRangeScale = Vector3.zero;   // 상자 대신 반경으로 때린다
            skill.hitDataList[0] = hit;

            // 두 번째 타를 남겨 둔다. 다 쏘면 Destroy를 부르는데 에디트모드에서는 에러가 난다.
            hit.castDelay = 10f;
            skill.hitDataList.Add(hit);

            MethodInfo reset = typeof(Installation).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic);
            reset.Invoke(null, null);
            try
            {
                ExecuteSkillFirstHit(skill, caster, card);
                Assert.That(Installation.Live.Count, Is.EqualTo(1));
                Installation placed = Installation.Live[0];
                spawned.Add(placed.gameObject);

                placed.Tick(0.01f);

                Assert.That(placed.Fired, Is.EqualTo(1));
                Assert.That(full - enemy.Health.CurValue, Is.EqualTo(expected).Within(0.01f));
            }
            finally
            {
                reset.Invoke(null, null);
            }
        }

        // ── 보호막 ───────────────────────────────────────

        /// <summary>동료는 무적이라 자기한테 건 보호막은 아무 일도 안 한다 — 고친 버그다(금강불괴).</summary>
        [Test]
        public void Shield_GoesToTheHero_NotTheCaster()
        {
            BattleRegistry.Clear();
            try
            {
                var ally = NewObject("Ally").AddComponent<Ally>();
                var hero = NewObject("Hero").AddComponent<Player>();
                BattleRegistry.RegisterAlly(ally);
                BattleRegistry.RegisterAlly(hero);
                hero.IsPiloted = true;

                new ShieldEffect().Apply(new SkillContext { caster = ally });

                Assert.That(hero.Combat.Shield, Is.GreaterThan(0f), "주인공이 보호막을 못 받았다");
                Assert.That(ally.Combat.Shield, Is.Zero);
            }
            finally
            {
                BattleRegistry.Clear();
            }
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static SkillData LoadSkill(string name)
        {
            var s = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/{name}.asset");
            Assert.IsNotNull(s, $"{name} 에셋이 없다");
            return s;
        }

        /// <summary>공격력 유물을 하나 건다. 0이면 효과 없는 유물이다.</summary>
        private void GiveAttackRelic(Entity body, float percent)
        {
            var relic = ScriptableObject.CreateInstance<RelicData>();
            assets.Add(relic);
            relic.bonuses.Add(new RelicBonus { stat = RelicStat.AttackPower, percent = percent });
            new BodyBonuses(body).Apply(new[] { relic });
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go;
        }

        private Combat CreateEnemy(Vector3 pos)
        {
            GameObject go = NewObject("Enemy");
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            var enemy = go.AddComponent<Enemy>();

            // 에디트모드에는 물리 스텝이 없다. 방금 세운 콜라이더를 훑기가 보려면 직접 맞춰 준다.
            UnityEngine.Physics.SyncTransforms();
            return enemy.Combat;
        }

        private void ExecuteSkillFirstHit(SkillData skill, Entity caster, float cardScale = 1f)
        {
            var ctx = new SkillContext
            {
                data = skill,
                caster = caster,
                targetInfo = TargetInfo.None,
                damageScale = cardScale,
            };

            IState state = skill.CreateState(in ctx);
            state.Enter(); // 선딜 0이므로 Enter()에서 즉시 첫 타 FireNextHit() 실행됨
        }

        private SkillData CreateSkill(float stepDistance, bool fixedOrigin, float castRangeScaleZ = 1f)
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            data.skillName = "테스트스킬";
            data.role = Role.Warrior;
            data.castTime = 0f; // 즉시 발동
            data.approachDistance = 100f; // 시전 전 자동 이동 방지

            var hit = new HitData
            {
                damageData = new DamageData(10f),
                castRangeScale = new Vector3(1f, 1f, castRangeScaleZ),
                fixedOrigin = fixedOrigin,
                stepDistance = stepDistance,
            };
            data.hitDataList = new List<HitData> { hit };

            assets.Add(data);
            return data;
        }

        private Entity CreateDummy(Vector3 pos, Vector3 facing)
        {
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            go.transform.position = pos;
            spawned.Add(go);

            var phys = go.GetComponent<Physics>();
            phys.Teleport(pos, 0f);
            phys.Face(facing);

            return go.GetComponent<Entity>();
        }
    }
}

