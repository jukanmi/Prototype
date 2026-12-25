using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 원거리·돌진 수치를 준 보통 적 브레인(<see cref="StandardBrainAsset"/>)의 <b>판단</b>만 검증한다.
    /// 실행(투사체 발사·돌진 이동)은 여기 없다 — 브레인은 무상태 판단기다.
    /// </summary>
    public class EnemyBrainVariantTests
    {
        private GameObject targetObject;
        private StandardBrainAsset ranged;
        private StandardBrainAsset charger;

        private static readonly EnemyBrainParams RangedParams = new EnemyBrainParams
        {
            attackRange = 7f,
            preferredMinRange = 4f,
            leashRange = 12f,
        };

        private static readonly EnemyBrainParams ChargerParams = new EnemyBrainParams
        {
            attackRange = 2f,
            specialRange = 7f,
            leashRange = 12f,
        };

        [SetUp]
        public void SetUp()
        {
            targetObject = new GameObject("Target");
            targetObject.AddComponent<Ally>();

            ranged = ScriptableObject.CreateInstance<StandardBrainAsset>();
            charger = ScriptableObject.CreateInstance<StandardBrainAsset>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(ranged);
            Object.DestroyImmediate(charger);
        }

        /// <summary>타겟은 +X 방향으로 distance만큼 떨어져 있다.</summary>
        private EnemyBrainContext Ctx(float distance, in EnemyBrainParams p,
                                      bool attackReady = true, bool specialReady = true, bool hasTarget = true)
        {
            return new EnemyBrainContext
            {
                target = hasTarget ? targetObject.GetComponent<Ally>() : null,
                toTarget = Vector3.right * distance,
                distance = distance,
                attackReady = attackReady,
                specialReady = specialReady,
                // 이 적들은 특수가 0번 하나뿐이다. 마스크도 같은 값으로 맞춰 둔다.
                specialReadyMask = specialReady ? 1 : 0,
                healthRatio = 1f,
                p = p,
                dt = 0.02f,
            };
        }

        // ── 원거리 ──────────────────────────────────────

        [Test]
        public void Ranged_TooClose_BacksAway()
        {
            EnemyIntent intent = ranged.Decide(Ctx(3f, RangedParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Move));
            Assert.That(intent.moveDirection.x, Is.LessThan(0f), "선호 거리보다 가까우면 반대로 물러나야 한다");
        }

        [Test]
        public void Ranged_AtPreferredEdge_Attacks()
        {
            EnemyIntent intent = ranged.Decide(Ctx(4f, RangedParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Attack));
            Assert.That(intent.command, Is.EqualTo(Command.Attack));
        }

        [Test]
        public void Ranged_AtMaxRange_Attacks()
        {
            EnemyIntent intent = ranged.Decide(Ctx(7f, RangedParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Attack));
            Assert.That(intent.moveDirection.x, Is.GreaterThan(0f), "쏘는 방향으로 얼굴을 돌려야 한다");
        }

        [Test]
        public void Ranged_OutOfRange_Approaches()
        {
            EnemyIntent intent = ranged.Decide(Ctx(8f, RangedParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Move));
            Assert.That(intent.moveDirection.x, Is.GreaterThan(0f));
        }

        [Test]
        public void Ranged_OnCooldown_HoldsPosition()
        {
            EnemyIntent intent = ranged.Decide(Ctx(5f, RangedParams, attackReady: false));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.None));
        }

        [Test]
        public void Ranged_BeyondLeash_GivesUp()
        {
            EnemyIntent intent = ranged.Decide(Ctx(13f, RangedParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.None));
        }

        [Test]
        public void Ranged_NoTarget_DoesNothing()
        {
            EnemyIntent intent = ranged.Decide(Ctx(5f, RangedParams, hasTarget: false));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.None));
        }

        // ── 돌진 ────────────────────────────────────────

        [Test]
        public void Charger_InMeleeRange_UsesBasicAttack()
        {
            EnemyIntent intent = charger.Decide(Ctx(2f, ChargerParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Attack));
            Assert.That(intent.command, Is.EqualTo(Command.Attack));
        }

        [Test]
        public void Charger_InChargeBand_Charges()
        {
            EnemyIntent intent = charger.Decide(Ctx(3f, ChargerParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Special));
            Assert.That(intent.moveDirection.x, Is.GreaterThan(0f));
        }

        [Test]
        public void Charger_AtChargeEdge_Charges()
        {
            EnemyIntent intent = charger.Decide(Ctx(7f, ChargerParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Special));
        }

        /// <summary>돌진 실행기는 패턴이 하나뿐이다. 0번 말고 다른 번호를 지목하면 아무것도 안 나간다.</summary>
        [Test]
        public void Charger_ChargeIntent_TargetsSlotZero()
        {
            EnemyIntent intent = charger.Decide(Ctx(5f, ChargerParams));

            Assert.That(intent.specialIndex, Is.EqualTo(0));
        }

        [Test]
        public void Charger_SpecialOnCooldown_Approaches()
        {
            EnemyIntent intent = charger.Decide(Ctx(3f, ChargerParams, specialReady: false));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Move));
            Assert.That(intent.moveDirection.x, Is.GreaterThan(0f));
        }

        [Test]
        public void Charger_BeyondChargeBand_Approaches()
        {
            EnemyIntent intent = charger.Decide(Ctx(8f, ChargerParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.Move));
        }

        [Test]
        public void Charger_BeyondLeash_GivesUp()
        {
            EnemyIntent intent = charger.Decide(Ctx(13f, ChargerParams));

            Assert.That(intent.kind, Is.EqualTo(EnemyActionKind.None));
        }

        // ── 돌진만 하는 적(사냥개) ───────────────────────

        private static readonly EnemyBrainParams HoundParams = new EnemyBrainParams
        {
            attackRange = 0.8f,
            preferredMinRange = 4f,
            specialRange = 7f,
            leashRange = 18f,
            noBasicAttack = true,
        };

        /// <summary>쫓아온 플레이어나 벽 때문에 거리를 못 벌려도 공격은 나가야 한다.</summary>
        [TestCase(0.5f)]
        [TestCase(2f)]
        [TestCase(4.5f)]
        public void Hound_ChargeReady_ChargesAtAnyDistance(float distance)
        {
            EnemyBrainContext ctx = Ctx(distance, HoundParams, attackReady: false);

            Assert.That(ProwlRules.ShouldProwl(in ctx), Is.False);
            Assert.That(charger.Decide(ctx).kind, Is.EqualTo(EnemyActionKind.Special));
        }

        [TestCase(1f)]
        [TestCase(4.5f)]
        [TestCase(6.5f)]
        public void Hound_OnCooldown_Prowls(float distance)
        {
            EnemyBrainContext ctx = Ctx(distance, HoundParams, attackReady: false, specialReady: false);

            Assert.That(ProwlRules.ShouldProwl(in ctx), Is.True);
        }

        [Test]
        public void Hound_WaitingForSlot_ProwlsInsteadOfStanding()
        {
            EnemyBrainContext ctx = Ctx(5f, HoundParams, attackReady: false);
            ctx.specialSlotTaken = true;

            Assert.That(ProwlRules.ShouldProwl(in ctx), Is.True);
        }

        [Test]
        public void Hound_FarAway_Chases()
        {
            EnemyBrainContext ctx = Ctx(9f, HoundParams, attackReady: false, specialReady: false);

            Assert.That(ProwlRules.ShouldProwl(in ctx), Is.False);
            Assert.That(charger.Decide(ctx).moveDirection.x, Is.GreaterThan(0f));
        }

        [Test]
        public void RangedAndOrdinaryCharger_NeverProwl()
        {
            EnemyBrainContext rangedCtx = Ctx(3f, RangedParams, specialReady: false);
            EnemyBrainContext chargerCtx = Ctx(3f, ChargerParams, specialReady: false);

            Assert.That(ProwlRules.ShouldProwl(in rangedCtx), Is.False);
            Assert.That(ProwlRules.ShouldProwl(in chargerCtx), Is.False);
        }

        [TestCase(-1f, 1f)]
        [TestCase(1f, 1f)]
        [TestCase(-1f, -1f)]
        [TestCase(1f, -1f)]
        public void ProwlGoal_StaysOnOwnSide_InsideBand(float xSide, float zSide)
        {
            Vector3 goal = ProwlRules.Goal(new Vector3(xSide, 0f, 0f), Vector3.zero, 4f, zSide, wallBehind: false);

            Assert.That(Mathf.Sign(goal.x), Is.EqualTo(xSide), "대상을 가로질러 반대편으로 가면 안 된다");
            Assert.That(goal.magnitude, Is.InRange(4f, 4f + ProwlRules.Band));
        }

        [Test]
        public void ProwlGoal_WallBehind_MovesOnlyInDepth()
        {
            Vector3 goal = ProwlRules.Goal(new Vector3(2f, 0f, 0f), Vector3.zero, 4f, 1f, wallBehind: true);

            Assert.That(goal.x, Is.EqualTo(2f));
            Assert.That(goal.z, Is.GreaterThan(0f));
        }

        /// <summary>돌진 명령은 Command로 새지 않아야 한다 — 상태머신이 평타로 오인한다.</summary>
        [Test]
        public void Charger_ChargeIntent_DoesNotLeakAttackCommand()
        {
            EnemyIntent intent = charger.Decide(Ctx(5f, ChargerParams));

            Assert.That(intent.command, Is.EqualTo(Command.None));
        }
    }
}
