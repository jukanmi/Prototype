using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 새 기획의 전사 바운드 4종(올려베기 · 공중 연참 · 돌진 · 대지 강타)과,
    /// 그 스킬들이 쓰는 공중 추가타 · 같은 높이 시전을 검증한다.
    /// </summary>
    public class WarriorSkillTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            foreach (Object a in assets) if (a != null) Object.DestroyImmediate(a);
            spawned.Clear();
            assets.Clear();
        }

        // ── 에셋이 기획 표와 같은지 ──────────────────────

        [TestCase("올려베기", SkillPhase.Starter, 2.5f, 0.15f, 1, 6f)]
        [TestCase("공중연참", SkillPhase.Sustainer, 2.5f, 0.15f, 2, 4.5f)]
        [TestCase("돌진", SkillPhase.Sustainer, 3.5f, 0.2f, 2, 5.5f)]
        [TestCase("대지강타", SkillPhase.Finisher, 6f, 0.35f, 1, 13f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown,
                                                float castTime, int hits, float damage)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Warrior));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
        }

        /// <summary>문서의 가로 · 세로 · 높이는 에셋에서 z · x · y다.</summary>
        [TestCase("올려베기", 3f, 2f, 1.2f)]
        [TestCase("공중연참", 2.8f, 2f, 2f)]
        [TestCase("돌진", 4f, 2.2f, 1.5f)]
        [TestCase("대지강타", 4.5f, 3.5f, 1.8f)]
        public void Range_MatchesTheDesignTable(string name, float wide, float deep, float high)
        {
            foreach (HitData h in Load(name).hitDataList)
                Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(deep, high, wide)));
        }

        /// <summary>벽바운드는 넉백으로 날아가 벽에 닿아야 생긴다. 1타가 밀면 2타가 안 닿는다.</summary>
        [Test]
        public void Charge_PushesOnlyOnTheLastHit()
        {
            SkillData s = Load("돌진");

            Assert.That(s.hitDataList[0].pushDistance, Is.Zero);
            Assert.That(s.hitDataList[1].pushDistance, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(s.hitDataList[1].nextState, Is.EqualTo(CombatState.Knockback));
        }

        [Test]
        public void GroundSmash_SlamsFromAbove_AndReachesDownedEnemies()
        {
            SkillData s = Load("대지강타");

            Assert.That(s.CastsAboveTarget, Is.True);
            Assert.That(s.hitDataList[0].HasTargetOrigin, Is.True, "대상 중심 범위다");
            Assert.That(s.hitDataList[0].airborneHeight, Is.LessThan(0f), "뜬 적을 끌어내려야 한다");
            Assert.That(s.hitDataList[0].canOtg, Is.True);
        }

        [TestCase("공중연참")]
        [TestCase("돌진")]
        public void AerialSkills_FightAtTheTargetsHeight(string name)
        {
            SkillData s = Load(name);

            Assert.That(s.targetPick, Is.EqualTo(TargetPick.NearestAerial));
            Assert.That(s.CastsAboveTarget, Is.False, "머리 위로 올라가면 전방 상자가 빗나간다");
        }

        // ── 공중 추가타 ──────────────────────────────────

        [TestCase(0f, 2)]
        [TestCase(1f, 4)]
        public void AerialTarget_TakesTheBonusHits(float height, int expectedHits)
        {
            Entity caster = NewCaster();
            Entity enemy = NewEnemy(new Vector3(0f, 0f, 2f), height);
            float full = enemy.Combat.Health.CurValue;

            SkillData skill = NewSkill(hits: 2, bonus: 2);
            IState state = skill.CreateState(new SkillContext
            {
                data = skill, caster = caster, target = enemy, targetInfo = TargetInfo.None, damageScale = 1f,
            });

            state.Enter();
            state.Tick(1f);   // 후딜이 길어 모든 타가 나가고도 시전은 안 끝난다.

            Assert.That(full - enemy.Combat.Health.CurValue, Is.EqualTo(expectedHits).Within(0.01f));
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_WR{name}.asset");
            Assert.IsNotNull(s, $"SK_WR{name} 에셋이 없다");
            return s;
        }

        private SkillData NewSkill(int hits, int bonus)
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            assets.Add(data);
            data.skillName = "테스트";
            data.role = Role.Warrior;
            data.castTime = 0f;
            data.hitInterval = 0.1f;
            data.recoveryTime = 10f;
            data.approachDistance = 100f;   // 시전 전 자동 이동 방지
            data.aerialBonusHits = bonus;

            for (int i = 0; i < hits; i++)
                data.hitDataList.Add(new HitData
                {
                    damageData = new DamageData(1f),
                    castRangeScale = new Vector3(4f, 4f, 4f),
                    fixedOrigin = true,     // 히트박스 없이 상자로 바로 판정한다
                    stepDistance = i == 0 ? 0.01f : 0f,
                    nextState = CombatState.LightHit,
                    mode = KnockbackMode.Up,
                });

            return data;
        }

        private Entity NewCaster()
        {
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            spawned.Add(go);
            EditModeLifecycle.AwakeEntity(go.GetComponent<Entity>());
            var phys = go.GetComponent<Physics>();
            phys.Teleport(Vector3.zero, 0f);
            phys.Face(Vector3.forward);
            return go.GetComponent<Entity>();
        }

        private Entity NewEnemy(Vector3 pos, float height)
        {
            var go = new GameObject("Enemy");
            spawned.Add(go);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            var enemy = EditModeLifecycle.AwakeEntity(go.AddComponent<Enemy>());
            if (height > 0f) enemy.Physics.Teleport(pos, height);

            // 에디트모드에는 물리 스텝이 없다. 방금 세운 콜라이더를 훑기가 보려면 직접 맞춰 준다.
            UnityEngine.Physics.SyncTransforms();
            return enemy;
        }
    }
}
