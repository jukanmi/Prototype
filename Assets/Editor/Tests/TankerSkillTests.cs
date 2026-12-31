using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 새 기획의 탱커 집결 4종(사슬 견인 · 성역 선포 · 수호 결계 · 성역 붕괴)과,
    /// 그 스킬들이 쓰는 장판(지속 · 받는 피해 증가 · 기폭)을 검증한다.
    /// </summary>
    public class TankerSkillTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            BattleRegistry.Clear();
            ResetInstallations();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Installation inst in new List<Installation>(Installation.Live))
                if (inst != null) Object.DestroyImmediate(inst.gameObject);
            ResetInstallations();
            BattleRegistry.Clear();

            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            foreach (Object a in assets) if (a != null) Object.DestroyImmediate(a);
            spawned.Clear();
            assets.Clear();
        }

        // ── 에셋이 기획 표와 같은지 ──────────────────────

        [TestCase("사슬견인", SkillPhase.Starter, 3f, 0.25f, 1, 6f)]
        [TestCase("성역선포", SkillPhase.Sustainer, 4f, 0.25f, 3, 4f)]
        [TestCase("수호결계", SkillPhase.Sustainer, 4.5f, 0.25f, 3, 4f)]
        [TestCase("성역붕괴", SkillPhase.Finisher, 6f, 0.35f, 1, 12f)]
        public void Asset_MatchesTheDesignTable(string name, SkillPhase phase, float cooldown,
                                                float castTime, int hits, float damage)
        {
            SkillData s = Load(name);

            Assert.That(s.role, Is.EqualTo(Role.Tanker));
            Assert.That(s.phase, Is.EqualTo(phase));
            Assert.That(s.triggerCooldown, Is.EqualTo(cooldown).Within(0.001f));
            Assert.That(s.HitTime(0), Is.EqualTo(castTime).Within(0.001f));
            Assert.That(s.hitDataList.Count, Is.EqualTo(hits));
            foreach (HitData h in s.hitDataList)
                Assert.That(h.damageData.damage, Is.EqualTo(damage).Within(0.001f));
        }

        [Test]
        public void Ranges_MatchTheDesignTable()
        {
            HitData chain = Load("사슬견인").hitDataList[0];
            Assert.That(chain.castRangeScale.x, Is.EqualTo(5f).Within(0.001f), "부채꼴 반지름");
            Assert.That(chain.castConeAngle, Is.EqualTo(90f).Within(0.001f));

            // 설치기는 방향이 고정이라 x가 가로다.
            foreach (string field in new[] { "성역선포", "수호결계" })
                foreach (HitData h in Load(field).hitDataList)
                    Assert.That(h.castRangeScale, Is.EqualTo(new Vector3(4.5f, 1.2f, 3.75f)));

            Assert.That(Load("성역붕괴").hitDataList[0].castRangeScale, Is.EqualTo(new Vector3(3.5f, 1.5f, 4.5f)));
        }

        [TestCase("성역선포", 1.3f)]
        [TestCase("수호결계", 0f)]
        public void FieldAssets_LastFourAndAHalfSeconds(string name, float damageTaken)
        {
            SkillData s = Load(name);

            Assert.That(s.IsField, Is.True);
            Assert.That(s.installDuration, Is.EqualTo(4.5f).Within(0.001f));
            Assert.That(s.hitInterval, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(s.installDamageTaken, Is.EqualTo(damageTaken).Within(0.001f));
        }

        /// <summary>SerializeReference는 클래스 이름이 어긋나면 조용히 null이 된다.</summary>
        [Test]
        public void EffectReferences_AreAlive()
        {
            Assert.That(Load("수호결계").effects, Has.Some.InstanceOf<ShieldEffect>());
            Assert.That(Load("성역붕괴").DetonatesFields, Is.True);
        }

        // ── 장판 ─────────────────────────────────────────

        [Test]
        public void Field_StaysAfterItsLastHit_ThenDisappears()
        {
            Installation field = Place(NewField(duration: 4f), Vector3.zero);

            field.Tick(2f);
            Assert.That(field.IsDone, Is.True, "두 타가 다 나갔어야 한다");
            Assert.That(Installation.Live, Has.Member(field), "마지막 타 뒤에도 남아야 한다");

            field.Tick(2.1f);
            Assert.That(Installation.Live, Is.Empty);
        }

        /// <summary>장판까지 기다리면 총공격이 몇 초씩 멈춘다.</summary>
        [Test]
        public void Field_DoesNotHoldTheTotalAttack()
        {
            Place(NewField(duration: 4f), Vector3.zero);
            Assert.That(Installation.HasCastEffects, Is.False);
        }

        [Test]
        public void Field_RaisesDamageOnlyInside_AndOnlyOnce()
        {
            Combat inside = NewEnemy(Vector3.zero);
            Combat outside = NewEnemy(new Vector3(10f, 0f, 0f));

            Installation a = Place(NewField(duration: 4f, damageTaken: 1.3f), Vector3.zero);
            Installation b = Place(NewField(duration: 4f, damageTaken: 1.3f), Vector3.zero);
            a.Tick(0.01f);
            b.Tick(0.01f);

            Assert.That(inside.IncomingDamageScale, Is.EqualTo(1.3f).Within(0.001f), "겹쳐도 한 번만 건다");
            Assert.That(outside.IncomingDamageScale, Is.EqualTo(1f).Within(0.001f));

            inside.transform.position = new Vector3(10f, 0f, 0f);
            a.Tick(0.01f);
            Assert.That(inside.IncomingDamageScale, Is.EqualTo(1f).Within(0.001f), "나가면 풀려야 한다");
        }

        [Test]
        public void Field_RestoresDamageTaken_WhenItEnds()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            enemy.IncomingDamageScale = 0.5f;   // 다른 데서 건 배율은 남아야 한다

            Installation field = Place(NewField(duration: 4f, damageTaken: 1.3f), Vector3.zero);
            field.Tick(0.01f);
            Assert.That(enemy.IncomingDamageScale, Is.EqualTo(0.65f).Within(0.001f));

            field.Tick(5f);
            Assert.That(enemy.IncomingDamageScale, Is.EqualTo(0.5f).Within(0.001f));
        }

        // ── 기폭 ─────────────────────────────────────────

        [Test]
        public void Detonate_BlowsEveryActiveField_AndRemovesThem()
        {
            Combat first = NewEnemy(Vector3.zero);
            Combat second = NewEnemy(new Vector3(10f, 0f, 0f));
            Entity caster = NewCaster();

            Place(NewField(duration: 4f, damage: 0f), Vector3.zero, caster).Tick(0.01f);
            Place(NewField(duration: 4f, damage: 0f), new Vector3(10f, 0f, 0f), caster).Tick(0.01f);
            SkillData late = NewField(duration: 4f, damage: 0f);
            late.castTime = 1f;
            Installation notYet = Place(late, Vector3.zero, caster);

            float firstFull = first.Health.CurValue, secondFull = second.Health.CurValue;
            var hit = new HitData { damageData = new DamageData(8f), nextState = CombatState.LightHit };
            SkillVfx style = SkillVfx.Default;
            int blown = Installation.DetonateFields(caster.Combat, in hit, in style);

            Assert.That(blown, Is.EqualTo(2));
            Assert.That(firstFull - first.Health.CurValue, Is.EqualTo(8f).Within(0.01f));
            Assert.That(secondFull - second.Health.CurValue, Is.EqualTo(8f).Within(0.01f));
            Assert.That(Installation.Live, Is.EqualTo(new[] { notYet }), "선딜 중인 장판은 안 터진다");
        }

        /// <summary>0초 타는 이미 나갔고 1초 타가 남아 있다. 그 피해까지 한꺼번에 들어간다.</summary>
        [Test]
        public void Detonate_PaysTheTicksThatWereLeft()
        {
            Combat enemy = NewEnemy(Vector3.zero);
            Entity caster = NewCaster();
            Installation field = Place(NewField(duration: 4f, damage: 3f), Vector3.zero, caster);
            field.Tick(0.01f);
            Assert.That(field.Fired, Is.EqualTo(1));

            float before = enemy.Health.CurValue;
            var hit = new HitData { damageData = new DamageData(4f), nextState = CombatState.LightHit };
            SkillVfx style = SkillVfx.Default;
            Installation.DetonateFields(caster.Combat, in hit, in style);

            Assert.That(before - enemy.Health.CurValue, Is.EqualTo(7f).Within(0.01f), "남은 1틱 3 + 기폭 4");
        }

        [Test]
        public void Detonate_LeavesTheMagesFieldAlone()
        {
            SkillData ice = NewField(duration: 4f, damage: 0f);
            ice.role = Role.Wizard;
            Entity caster = NewCaster();
            Installation field = Place(ice, Vector3.zero, caster);
            field.Tick(0.01f);

            var hit = new HitData { damageData = new DamageData(4f), nextState = CombatState.LightHit };
            SkillVfx style = SkillVfx.Default;

            Assert.That(Installation.TryNearestField(Vector3.zero, out _), Is.False);
            Assert.That(Installation.DetonateFields(caster.Combat, in hit, in style), Is.Zero);
            Assert.That(Installation.Live, Has.Member(field));
        }

        // ── 헬퍼 ─────────────────────────────────────────

        private static void ResetInstallations()
            => typeof(Installation).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic)
                                   .Invoke(null, null);

        private static SkillData Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillData>($"Assets/Data/Skills/SK_TK{name}.asset");
            Assert.IsNotNull(s, $"SK_TK{name} 에셋이 없다");
            return s;
        }

        /// <summary>0초와 1초에 두 번 때리는 4 x 4 장판.</summary>
        private SkillData NewField(float duration, float damageTaken = 0f, float damage = 1f)
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            assets.Add(data);
            data.skillName = "테스트장판";
            data.role = Role.Tanker;
            data.castTime = 0f;
            data.hitInterval = 1f;
            data.install = true;
            data.installDuration = duration;
            data.installDamageTaken = damageTaken;

            var hit = new HitData
            {
                damageData = new DamageData(damage),
                castRangeScale = new Vector3(4f, 4f, 4f),
                nextState = CombatState.LightHit,
            };
            data.hitDataList.Add(hit);
            data.hitDataList.Add(hit);
            return data;
        }

        private Installation Place(SkillData data, Vector3 center, Entity caster = null)
        {
            var ctx = new SkillContext
            {
                data = data, caster = caster != null ? caster : NewCaster(),
                targetInfo = TargetInfo.None, damageScale = 1f,
            };
            return Installation.Place(data, in ctx, center);
        }

        private Entity NewCaster()
        {
            var go = new GameObject("Caster", typeof(Rigidbody), typeof(Physics), typeof(Combat), typeof(Entity));
            spawned.Add(go);
            EditModeLifecycle.AwakeEntity(go.GetComponent<Entity>());
            go.GetComponent<Physics>().Teleport(new Vector3(0f, 0f, -20f), 0f);
            return go.GetComponent<Entity>();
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
