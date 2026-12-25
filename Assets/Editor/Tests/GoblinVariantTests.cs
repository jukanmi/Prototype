using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 고블린 변형 적의 규칙(docs/Goblin_Enemy_Plan.md) — 순수 판단만 본다. 애셋은 테스트 안에서 만든다.
    /// <list type="bullet">
    /// <item>자리마다 50%로 원본 대신 변형이 나온다 (<see cref="EnemyVariantRules"/>).</item>
    /// <item>수치는 원본을 그대로 쓴다 (<see cref="EnemyData.Resolve"/>).</item>
    /// <item>추가 공격은 평타 차례를 대신 쓴다 (<see cref="StandardBrainAsset"/> · <c>specialOnAttackTurn</c>).</item>
    /// <item>곡사 폭탄의 그림 높이 (<see cref="ProjectileArc"/>).</item>
    /// </list>
    /// </summary>
    public class GoblinVariantTests
    {
        private EnemyData original;
        private EnemyData variant;
        private GameObject prefab;

        [SetUp]
        public void SetUp()
        {
            prefab = new GameObject("VariantPrefab");
            original = ScriptableObject.CreateInstance<EnemyData>();
            variant = ScriptableObject.CreateInstance<EnemyData>();
            variant.prefab = prefab;
            brain = ScriptableObject.CreateInstance<StandardBrainAsset>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(original);
            Object.DestroyImmediate(variant);
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(brain);
            if (targetObject != null) Object.DestroyImmediate(targetObject);
        }

        // ── 자리 바꿔 끼우기 ──

        [Test]
        public void Pick_RollBelowChance_IsVariant()
        {
            Assert.That(EnemyVariantRules.Pick(original, variant, 0.5f, 0.49f), Is.SameAs(variant));
        }

        [Test]
        public void Pick_RollAtOrAboveChance_IsOriginal()
        {
            Assert.That(EnemyVariantRules.Pick(original, variant, 0.5f, 0.5f), Is.SameAs(original));
            Assert.That(EnemyVariantRules.Pick(original, variant, 0.5f, 0.99f), Is.SameAs(original));
        }

        [Test]
        public void Pick_ZeroChance_NeverVariant()
        {
            // 튜토리얼 씬은 확률 0으로 덮어 쓴다.
            Assert.That(EnemyVariantRules.Pick(original, variant, 0f, 0f), Is.SameAs(original));
        }

        [Test]
        public void Pick_NoVariantOrNoPrefab_IsOriginal()
        {
            Assert.That(EnemyVariantRules.Pick(original, null, 1f, 0f), Is.SameAs(original));

            variant.prefab = null;
            Assert.That(EnemyVariantRules.Pick(original, variant, 1f, 0f), Is.SameAs(original),
                "프리팹 없는 변형을 고르면 그 자리가 영영 안 나온다");
        }

        [Test]
        public void Pick_MissingOriginal_StaysNull()
        {
            // 원본이 빠진 건 배선 사고다. 변형으로 메우면 사고가 화면에서 안 보인다.
            Assert.That(EnemyVariantRules.Pick(null, variant, 1f, 0f), Is.Null);
        }

        // ── 수치 원본 ──

        [Test]
        public void Resolve_WithoutSource_IsSelf()
        {
            Assert.That(original.Resolve(), Is.SameAs(original));
        }

        [Test]
        public void Resolve_TakesStatsFromSource_KeepsOwnMechanism()
        {
            original.hp = 40f; original.atk = 5f; original.moveSpeed = 2f;
            original.attackRange = 0.8f; original.attackInterval = 4f; original.preferredMinRange = 3f;
            original.projectileSpeed = 14f; original.projectileRange = 9f;
            original.enemyName = "고블린";

            variant.statSource = original;
            variant.hp = 999f; variant.attackInterval = 0.1f;          // 무시돼야 한다
            variant.enemyName = "도적 고블린";
            variant.specialOnAttackTurn = true;
            variant.specialInterval = 10f;

            EnemyData r = variant.Resolve();
            try
            {
                Assert.That(r, Is.Not.SameAs(variant), "애셋을 건드리지 않고 사본을 쓴다");
                Assert.That(r.hp, Is.EqualTo(40f));
                Assert.That(r.atk, Is.EqualTo(5f));
                Assert.That(r.moveSpeed, Is.EqualTo(2f));
                Assert.That(r.attackRange, Is.EqualTo(0.8f));
                Assert.That(r.attackInterval, Is.EqualTo(4f), "공격 속도는 원본과 같아야 한다");
                Assert.That(r.preferredMinRange, Is.EqualTo(3f));
                Assert.That(r.projectileSpeed, Is.EqualTo(14f));

                Assert.That(r.enemyName, Is.EqualTo("도적 고블린"));
                Assert.That(r.specialOnAttackTurn, Is.True);
                Assert.That(r.specialInterval, Is.EqualTo(10f));
                Assert.That(r.prefab, Is.SameAs(prefab));

                Assert.That(variant.hp, Is.EqualTo(999f), "애셋 값은 그대로다");
            }
            finally { Object.DestroyImmediate(r); }
        }

        // ── 평타 차례를 대신 쓰는 특수 ──

        private GameObject targetObject;
        private StandardBrainAsset brain;

        private EnemyBrainContext Ctx(bool specialOnTurn, bool attackReady, bool specialReady, float distance = 0.5f,
                                      bool ranged = false)
        {
            if (targetObject == null)
            {
                targetObject = new GameObject("Target");
                targetObject.AddComponent<Ally>();
            }

            return new EnemyBrainContext
            {
                target = targetObject.GetComponent<Ally>(),
                toTarget = new Vector3(distance, 0f, ranged ? 3f : 0f),
                distance = distance,
                attackReady = attackReady,
                specialReady = specialReady,
                specialReadyMask = specialReady ? 1 : 0,
                healthRatio = 1f,
                p = new EnemyBrainParams { attackRange = 1f, specialOnAttackTurn = specialOnTurn },
            };
        }

        [Test]
        public void SpecialOnTurn_ReadyBoth_UsesSpecialInsteadOfBasic()
        {
            EnemyIntent intent = brain.Decide(Ctx(specialOnTurn: true, attackReady: true, specialReady: true));
            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Special));
            Assert.That(intent.specialIndex, Is.EqualTo(0));
        }

        [Test]
        public void SpecialOnTurn_SpecialOnCooldown_UsesBasic()
        {
            EnemyIntent intent = brain.Decide(Ctx(specialOnTurn: true, attackReady: true, specialReady: false));
            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Attack));
        }

        /// <summary>특수 자리가 찼을 때 특수를 고집하면 평타도 안 치고 서 있는다.</summary>
        [Test]
        public void SpecialOnTurn_SlotTaken_FallsBackToBasic()
        {
            EnemyBrainContext ctx = Ctx(specialOnTurn: true, attackReady: true, specialReady: true);
            ctx.specialSlotTaken = true;

            Assert.That(brain.Decide(ctx).kind, Is.EqualTo(EnemyActionKind.Attack));
        }

        [Test]
        public void SpecialOnTurn_AttackOnCooldown_DoesNotSpecial()
        {
            // 특수는 평타 차례에만 나온다 — 공격 빈도가 원본과 같다.
            EnemyIntent intent = brain.Decide(Ctx(specialOnTurn: true, attackReady: false, specialReady: true));
            Assert.That(intent.kind, Is.Not.EqualTo(EnemyActionKind.Special));
            Assert.That(intent.kind, Is.Not.EqualTo(EnemyActionKind.Attack));
        }

        [Test]
        public void SpecialOnTurn_Off_KeepsOldRule()
        {
            // 옵션이 꺼진 기존 적은 사거리 안에서 특수를 쓰지 않는다.
            EnemyIntent intent = brain.Decide(Ctx(specialOnTurn: false, attackReady: true, specialReady: true));
            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Attack));
        }

        // ── 누구를 노리나 ──

        /// <summary>어시스트로 나온 무적 동료가 더 가까워도 주인공을 노린다(EnemyControl.Retarget이 쓰는 함수).</summary>
        [Test]
        public void NearestAlly_SkipsUntargetableAssist()
        {
            var assistObject = new GameObject("Assist");
            var heroObject = new GameObject("Hero");
            try
            {
                Ally assist = assistObject.AddComponent<Ally>();
                Ally hero = heroObject.AddComponent<Ally>();
                assistObject.transform.position = new Vector3(1f, 0f, 0f);
                heroObject.transform.position = new Vector3(5f, 0f, 0f);
                assist.IsTargetable = false;

                BattleRegistry.Clear();
                BattleRegistry.RegisterAlly(assist);
                BattleRegistry.RegisterAlly(hero);

                Assert.That(BattleRegistry.NearestAlly(Vector3.zero), Is.SameAs(hero));
            }
            finally
            {
                BattleRegistry.Clear();
                Object.DestroyImmediate(assistObject);
                Object.DestroyImmediate(heroObject);
            }
        }

        // ── 곡사 높이 ──

        [Test]
        public void Arc_ZeroAtEnds_PeakInMiddle()
        {
            Assert.That(ProjectileArc.Height(0f, 2f), Is.EqualTo(0f));
            Assert.That(ProjectileArc.Height(1f, 2f), Is.EqualTo(0f));
            Assert.That(ProjectileArc.Height(0.5f, 2f), Is.EqualTo(2f).Within(1e-5f));
            Assert.That(ProjectileArc.Height(0.25f, 2f), Is.EqualTo(1.5f).Within(1e-5f));
        }

        [Test]
        public void Arc_NoPeak_IsFlat()
        {
            Assert.That(ProjectileArc.Height(0.5f, 0f), Is.EqualTo(0f));
        }
    }
}
